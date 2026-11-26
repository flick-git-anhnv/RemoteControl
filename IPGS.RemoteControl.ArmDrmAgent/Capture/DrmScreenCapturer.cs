using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Capture;
using Microsoft.Extensions.Logging;
using static IPGS.RemoteControl.ArmDrmAgent.Interop.LibDrmInterop;

namespace IPGS.RemoteControl.ArmDrmAgent.Capture;

/// <summary>
/// Mở rộng <see cref="IScreenCapturer"/> cho phép broadcaster truyền trực tiếp ping-pong buffer đích,
/// tránh cấp phát/copy thêm 4 MiB/frame giữa capturer và encoder pipeline.
/// </summary>
internal interface IBufferTargetScreenCapturer : IScreenCapturer
{
    CapturedFrame? CaptureIntoBuffer(byte[] targetBuffer);
}

internal struct DrmActivePlaneInfo
{
    public uint PlaneId;
    public uint FbId;
    public uint CrtcId;
    public int CrtcX;
    public int CrtcY;
    public int CrtcW;
    public int CrtcH;
    public bool HasCrtcRect;
    public ulong SrcX16;
    public ulong SrcY16;
    public ulong SrcW16;
    public ulong SrcH16;
    public bool HasSrcRect;
    public uint Zpos;
    public uint Alpha;
    public DrmBlendMode BlendMode;
    public DrmYuvColorEncoding ColorEncoding;
    public DrmYuvColorRange ColorRange;
}

/// <summary>
/// Chụp màn hình trực tiếp qua Linux DRM/KMS (<c>/dev/dri/card*</c>, <c>libdrm.so.2</c>).
/// Không phụ thuộc X11/Wayland, không đọc <c>/dev/fb0</c> dummy (G007), tái sử dụng buffer BGRA (G009)
/// và giải phóng triệt để mọi PRIME FD / GEM handle / FB struct trong <c>finally</c> (G003).
/// Hỗ trợ compositing đa plane (<c>zpos</c>, <c>pixel blend mode</c>, <c>alpha</c>, <c>NV12</c>/<c>NV21</c>)
/// trong khi vẫn giữ Fast Path khi chỉ có 1 plane RGB full-screen không crop/scale.
/// </summary>
internal sealed unsafe class DrmScreenCapturer : IBufferTargetScreenCapturer
{
    private const int MaxCardIndex = 8;

    private enum DrmPlanePropKind
    {
        Other = 0,
        FbId,
        CrtcId,
        CrtcX,
        CrtcY,
        CrtcW,
        CrtcH,
        SrcX,
        SrcY,
        SrcW,
        SrcH,
        Zpos,
        Alpha,
        PixelBlendMode,
        ColorEncoding,
        ColorRange,
    }

    private sealed class CachedPropMeta
    {
        public required DrmPlanePropKind Kind { get; init; }
        public Dictionary<ulong, int>? EnumMap { get; init; }
    }

    private sealed class ActivePlaneComparer : IComparer<DrmActivePlaneInfo>
    {
        public int Compare(DrmActivePlaneInfo x, DrmActivePlaneInfo y)
        {
            var cmp = x.Zpos.CompareTo(y.Zpos);
            return cmp != 0 ? cmp : x.PlaneId.CompareTo(y.PlaneId);
        }
    }

    private static readonly ActivePlaneComparer s_planeComparer = new();

    private readonly ILogger<DrmScreenCapturer> _logger;
    private readonly Dictionary<uint, CachedPropMeta> _propMetaCache = new();
    private readonly List<DrmActivePlaneInfo> _activePlanes = new(8);
    private uint[] _planeIds = [];
    private int _drmFd = -1;
    private uint _crtcId;
    private string _connectorName = "DSI-1";
    private ScreenSize _screenSize;
    private byte[] _pixelBuffer = [];
    private byte[] _rgbStagingBuffer = [];
    private byte[] _yuvStagingY = [];
    private byte[] _yuvStagingUv = [];

    private readonly object _workerInitLock = new();
    private readonly AutoResetEvent _yuvWorkReady = new(false);
    private readonly ManualResetEventSlim _yuvWorkDone = new(true);
    private Thread? _yuvWorkerThread;
    private volatile bool _yuvWorkerStop;
    private StagedPlaneParams _pendingYuvStaged;
    private byte[]? _pendingYuvTargetBuffer;
    private int _pendingYuvScreenW;
    private int _pendingYuvScreenH;
    private Func<bool>? _pendingCustomWorkerJob;
    private bool _pendingYuvResult;
    private Exception? _pendingYuvException;
    private bool _disposed;

    public DrmScreenCapturer(ILogger<DrmScreenCapturer> logger) => _logger = logger;

    public ScreenSize ScreenSize => _screenSize;
    public string ConnectorName => _connectorName;

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_drmFd >= 0) return;

        for (var i = 0; i < MaxCardIndex; i++)
        {
            var path = $"/dev/dri/card{i}";
            if (!File.Exists(path)) continue;

            var fd = Open(path, O_RDONLY | O_CLOEXEC);
            if (fd < 0)
            {
                _logger.LogDebug("DrmScreenCapturer: không mở được {Path} (errno={Err})", path, Marshal.GetLastWin32Error());
                continue;
            }

            if (TryBindActiveOutput(fd, path, out var crtcId, out var connName, out var size))
            {
                _drmFd         = fd;
                _crtcId        = crtcId;
                _connectorName = connName;
                _screenSize    = size;
                CachePlaneMetadata(fd);
                _logger.LogInformation(
                    "DrmScreenCapturer: đã gắn {Path} ({Conn}, CRTC {Crtc}, {W}x{H}, planes={PlaneCount})",
                    path, connName, crtcId, size.Width, size.Height, _planeIds.Length);
                return;
            }

            Close(fd);
        }

        throw new InvalidOperationException("Không tìm thấy đầu ra DRM/KMS active nào trong /dev/dri/card0..7");
    }

    public CapturedFrame? Capture() => CaptureCore(null);

    public CapturedFrame? CaptureIntoBuffer(byte[] targetBuffer)
    {
        if (targetBuffer is null || targetBuffer.Length == 0) return null;
        return CaptureCore(targetBuffer);
    }

    private CapturedFrame? CaptureCore(byte[]? externalTarget)
    {
        if (_disposed || _drmFd < 0) return null;

        RefreshCrtcScreenSize();
        var screenW = _screenSize.Width;
        var screenH = _screenSize.Height;
        if (screenW <= 0 || screenH <= 0) return null;

        if (_planeIds.Length == 0 || !TryCollectActivePlanes(out var anyAtomicPropsRead) || !anyAtomicPropsRead)
            return CaptureSingleFramebufferLegacy(externalTarget);

        if (_activePlanes.Count == 0) return null;

        SortActivePlanes(_activePlanes);

        if (_activePlanes.Count == 1)
            return CaptureSinglePlane(_activePlanes[0], externalTarget, screenW, screenH);

        return CaptureMultiPlane(externalTarget, screenW, screenH);
    }

    internal static void SortActivePlanes(List<DrmActivePlaneInfo> planes) =>
        planes.Sort(s_planeComparer);

    internal static bool ShouldUseSinglePlaneFastPath(
        int activePlaneCount,
        in DrmActivePlaneInfo plane,
        uint fourcc,
        int fbWidth,
        int fbHeight,
        int screenW,
        int screenH)
    {
        if (activePlaneCount != 1) return false;
        if (!DrmPixelConverter.IsSinglePlaneRgbFormat(fourcc)) return false;
        if (fbWidth <= 0 || fbHeight <= 0 || fbWidth != screenW || fbHeight != screenH) return false;
        if (plane.HasCrtcRect &&
            (plane.CrtcX != 0 || plane.CrtcY != 0 || plane.CrtcW != screenW || plane.CrtcH != screenH))
            return false;
        if (plane.HasSrcRect &&
            (plane.SrcX16 != 0 || plane.SrcY16 != 0 ||
             plane.SrcW16 != ((ulong)fbWidth << 16) || plane.SrcH16 != ((ulong)fbHeight << 16)))
            return false;
        if (plane.Alpha != 65535u) return false;
        return true;
    }

    private void CachePlaneMetadata(int fd)
    {
        _propMetaCache.Clear();
        _planeIds = [];

        var planeResPtr = DrmModeGetPlaneResources(fd);
        if (planeResPtr == IntPtr.Zero) return;

        try
        {
            var planeRes = Marshal.PtrToStructure<DrmModePlaneRes>(planeResPtr);
            var idsPtr = (uint*)planeRes.Planes;
            if (idsPtr is null || planeRes.CountPlanes == 0) return;

            _planeIds = new uint[planeRes.CountPlanes];
            for (var i = 0; i < _planeIds.Length; i++)
                _planeIds[i] = idsPtr[i];
        }
        finally
        {
            DrmModeFreePlaneResources(planeResPtr);
        }

        for (var i = 0; i < _planeIds.Length; i++)
        {
            var objPropsPtr = DrmModeObjectGetProperties(fd, _planeIds[i], DRM_MODE_OBJECT_PLANE);
            if (objPropsPtr == IntPtr.Zero) continue;

            try
            {
                var objProps = Marshal.PtrToStructure<DrmModeObjProps>(objPropsPtr);
                var propIds = (uint*)objProps.Props;
                if (propIds is null) continue;

                for (uint j = 0; j < objProps.CountProps; j++)
                {
                    if (!_propMetaCache.ContainsKey(propIds[j]))
                        InspectAndCacheProperty(fd, propIds[j]);
                }
            }
            finally
            {
                DrmModeFreeObjectProperties(objPropsPtr);
            }
        }
    }

    private CachedPropMeta? InspectAndCacheProperty(int fd, uint propId)
    {
        var propPtr = DrmModeGetProperty(fd, propId);
        if (propPtr == IntPtr.Zero) return null;

        try
        {
            var prop = Marshal.PtrToStructure<DrmModePropRes>(propPtr);
            var propName = ReadFixedAsciiName(prop.Name, 32);
            var kind = MapPropertyKind(propName);

            Dictionary<ulong, int>? enumMap = null;
            if (kind is DrmPlanePropKind.PixelBlendMode or DrmPlanePropKind.ColorEncoding or DrmPlanePropKind.ColorRange &&
                prop.CountEnums > 0 &&
                prop.Enums != IntPtr.Zero)
            {
                var enums = (DrmModePropEnum*)prop.Enums;
                enumMap = new Dictionary<ulong, int>(prop.CountEnums);
                for (var i = 0; i < prop.CountEnums; i++)
                {
                    var enumName = ReadFixedAsciiName(enums[i].Name, 32);
                    if (TryMapEnumValue(kind, enumName, out var mapped))
                        enumMap[enums[i].Value] = mapped;
                }
            }

            var meta = new CachedPropMeta { Kind = kind, EnumMap = enumMap };
            _propMetaCache[propId] = meta;
            return meta;
        }
        finally
        {
            DrmModeFreeProperty(propPtr);
        }
    }

    private static DrmPlanePropKind MapPropertyKind(string name) => name switch
    {
        "FB_ID"            => DrmPlanePropKind.FbId,
        "CRTC_ID"          => DrmPlanePropKind.CrtcId,
        "CRTC_X"           => DrmPlanePropKind.CrtcX,
        "CRTC_Y"           => DrmPlanePropKind.CrtcY,
        "CRTC_W"           => DrmPlanePropKind.CrtcW,
        "CRTC_H"           => DrmPlanePropKind.CrtcH,
        "SRC_X"            => DrmPlanePropKind.SrcX,
        "SRC_Y"            => DrmPlanePropKind.SrcY,
        "SRC_W"            => DrmPlanePropKind.SrcW,
        "SRC_H"            => DrmPlanePropKind.SrcH,
        "zpos"             => DrmPlanePropKind.Zpos,
        "alpha"            => DrmPlanePropKind.Alpha,
        "pixel blend mode" => DrmPlanePropKind.PixelBlendMode,
        "COLOR_ENCODING"   => DrmPlanePropKind.ColorEncoding,
        "COLOR_RANGE"      => DrmPlanePropKind.ColorRange,
        _                  => DrmPlanePropKind.Other,
    };

    private static bool TryMapEnumValue(DrmPlanePropKind kind, string enumName, out int mapped)
    {
        mapped = 0;
        switch (kind)
        {
            case DrmPlanePropKind.PixelBlendMode:
                if (enumName.Contains("Pre-multiplied", StringComparison.OrdinalIgnoreCase))
                {
                    mapped = (int)DrmBlendMode.PreMultiplied;
                    return true;
                }
                if (enumName.Contains("Coverage", StringComparison.OrdinalIgnoreCase))
                {
                    mapped = (int)DrmBlendMode.Coverage;
                    return true;
                }
                if (enumName.Contains("None", StringComparison.OrdinalIgnoreCase))
                {
                    mapped = (int)DrmBlendMode.None;
                    return true;
                }
                return false;

            case DrmPlanePropKind.ColorEncoding:
                if (enumName.Contains("709", StringComparison.OrdinalIgnoreCase))
                {
                    mapped = (int)DrmYuvColorEncoding.Bt709;
                    return true;
                }
                if (enumName.Contains("601", StringComparison.OrdinalIgnoreCase))
                {
                    mapped = (int)DrmYuvColorEncoding.Bt601;
                    return true;
                }
                return false;

            case DrmPlanePropKind.ColorRange:
                if (enumName.Contains("full", StringComparison.OrdinalIgnoreCase))
                {
                    mapped = (int)DrmYuvColorRange.Full;
                    return true;
                }
                if (enumName.Contains("limited", StringComparison.OrdinalIgnoreCase))
                {
                    mapped = (int)DrmYuvColorRange.Limited;
                    return true;
                }
                return false;

            default:
                return false;
        }
    }

    private void RefreshCrtcScreenSize()
    {
        var crtcPtr = DrmModeGetCrtc(_drmFd, _crtcId);
        if (crtcPtr == IntPtr.Zero) return;
        try
        {
            var crtc = Marshal.PtrToStructure<DrmModeCrtc>(crtcPtr);
            if (crtc.Width > 0 && crtc.Height > 0)
                _screenSize = new ScreenSize((int)crtc.Width, (int)crtc.Height);
        }
        finally
        {
            DrmModeFreeCrtc(crtcPtr);
        }
    }

    private bool TryCollectActivePlanes(out bool anyAtomicPropsRead)
    {
        _activePlanes.Clear();
        anyAtomicPropsRead = false;

        for (var p = 0; p < _planeIds.Length; p++)
        {
            var planeId = _planeIds[p];
            var objPropsPtr = DrmModeObjectGetProperties(_drmFd, planeId, DRM_MODE_OBJECT_PLANE);
            if (objPropsPtr == IntPtr.Zero) continue;

            try
            {
                var objProps = Marshal.PtrToStructure<DrmModeObjProps>(objPropsPtr);
                var propIds = (uint*)objProps.Props;
                var propVals = (ulong*)objProps.PropValues;
                if (propIds is null || propVals is null) continue;

                var info = new DrmActivePlaneInfo
                {
                    PlaneId       = planeId,
                    Alpha         = 65535u,
                    BlendMode     = DrmBlendMode.PreMultiplied,
                    ColorEncoding = DrmYuvColorEncoding.Bt601,
                    ColorRange    = DrmYuvColorRange.Limited,
                };

                bool hasFbIdProp = false, hasCrtcIdProp = false;
                bool hasCrtcX = false, hasCrtcY = false, hasCrtcW = false, hasCrtcH = false;
                bool hasSrcX = false, hasSrcY = false, hasSrcW = false, hasSrcH = false;
                var skipPlane = false;

                for (uint i = 0; i < objProps.CountProps; i++)
                {
                    var propId = propIds[i];
                    if (!_propMetaCache.TryGetValue(propId, out var meta))
                        meta = InspectAndCacheProperty(_drmFd, propId);
                    if (meta is null || meta.Kind == DrmPlanePropKind.Other) continue;

                    var rawVal = propVals[i];
                    switch (meta.Kind)
                    {
                        case DrmPlanePropKind.FbId:
                            info.FbId = (uint)rawVal;
                            hasFbIdProp = true;
                            break;
                        case DrmPlanePropKind.CrtcId:
                            info.CrtcId = (uint)rawVal;
                            hasCrtcIdProp = true;
                            break;
                        case DrmPlanePropKind.CrtcX:
                            info.CrtcX = unchecked((int)(long)rawVal);
                            hasCrtcX = true;
                            break;
                        case DrmPlanePropKind.CrtcY:
                            info.CrtcY = unchecked((int)(long)rawVal);
                            hasCrtcY = true;
                            break;
                        case DrmPlanePropKind.CrtcW:
                            info.CrtcW = unchecked((int)(long)rawVal);
                            hasCrtcW = true;
                            if (info.CrtcW <= 0) skipPlane = true;
                            break;
                        case DrmPlanePropKind.CrtcH:
                            info.CrtcH = unchecked((int)(long)rawVal);
                            hasCrtcH = true;
                            if (info.CrtcH <= 0) skipPlane = true;
                            break;
                        case DrmPlanePropKind.SrcX:
                            info.SrcX16 = rawVal;
                            hasSrcX = true;
                            break;
                        case DrmPlanePropKind.SrcY:
                            info.SrcY16 = rawVal;
                            hasSrcY = true;
                            break;
                        case DrmPlanePropKind.SrcW:
                            info.SrcW16 = rawVal;
                            hasSrcW = true;
                            if (info.SrcW16 == 0) skipPlane = true;
                            break;
                        case DrmPlanePropKind.SrcH:
                            info.SrcH16 = rawVal;
                            hasSrcH = true;
                            if (info.SrcH16 == 0) skipPlane = true;
                            break;
                        case DrmPlanePropKind.Zpos:
                            info.Zpos = (uint)rawVal;
                            break;
                        case DrmPlanePropKind.Alpha:
                            info.Alpha = (uint)Math.Min(rawVal, 65535UL);
                            break;
                        case DrmPlanePropKind.PixelBlendMode:
                            info.BlendMode = ResolveEnum(meta.EnumMap, rawVal, 2, DrmBlendMode.PreMultiplied);
                            break;
                        case DrmPlanePropKind.ColorEncoding:
                            info.ColorEncoding = ResolveEnum(meta.EnumMap, rawVal, 1, DrmYuvColorEncoding.Bt601);
                            break;
                        case DrmPlanePropKind.ColorRange:
                            info.ColorRange = ResolveEnum(meta.EnumMap, rawVal, 1, DrmYuvColorRange.Limited);
                            break;
                    }
                }

                if (hasFbIdProp && hasCrtcIdProp)
                    anyAtomicPropsRead = true;

                if (!skipPlane && info.CrtcId == _crtcId && info.FbId != 0)
                {
                    info.HasCrtcRect = hasCrtcX && hasCrtcY && hasCrtcW && hasCrtcH;
                    info.HasSrcRect  = hasSrcX && hasSrcY && hasSrcW && hasSrcH;
                    _activePlanes.Add(info);
                }
            }
            finally
            {
                DrmModeFreeObjectProperties(objPropsPtr);
            }
        }

        return true;
    }

    private static TEnum ResolveEnum<TEnum>(
        Dictionary<ulong, int>? enumMap,
        ulong rawVal,
        ulong maxNumericFallback,
        TEnum defaultVal) where TEnum : unmanaged, Enum
    {
        if (enumMap is not null && enumMap.TryGetValue(rawVal, out var mapped))
            return Unsafe.As<int, TEnum>(ref mapped);

        if (rawVal <= maxNumericFallback)
        {
            var numeric = (int)rawVal;
            return Unsafe.As<int, TEnum>(ref numeric);
        }

        return defaultVal;
    }

    private struct StagedPlaneParams
    {
        public int FbWidth;
        public int FbHeight;
        public uint Fourcc;
        public bool IsYuv;
        public bool IsSkipped;
        public ulong SrcX16;
        public ulong SrcY16;
        public ulong SrcW16;
        public ulong SrcH16;
        public int CrtcX;
        public int CrtcY;
        public int CrtcW;
        public int CrtcH;
        public DrmBlendMode BlendMode;
        public uint PlaneAlpha;
        public DrmYuvColorEncoding ColorEncoding;
        public DrmYuvColorRange ColorRange;
        public int StagedPitch0;
        public int StagedLen0;
        public int StagedPitch1;
        public int StagedLen1;
    }

    private CapturedFrame? CaptureSinglePlane(in DrmActivePlaneInfo plane, byte[]? externalTarget, int screenW, int screenH)
    {
        StagedPlaneParams staged;
        var fb2Ptr = DrmModeGetFB2(_drmFd, plane.FbId);
        if (fb2Ptr != IntPtr.Zero)
        {
            bool ok;
            try
            {
                var fb2 = Marshal.PtrToStructure<DrmModeFB2>(fb2Ptr);
                try
                {
                    var fbW = (int)fb2.Width;
                    var fbH = (int)fb2.Height;
                    if (ShouldUseSinglePlaneFastPath(1, in plane, fb2.PixelFormat, fbW, fbH, screenW, screenH))
                    {
                        return ReadPrimeFramebuffer(
                            fb2.Handles[0], fbW, fbH,
                            (int)fb2.Pitches[0], (int)fb2.Offsets[0], fb2.PixelFormat, externalTarget);
                    }

                    ok = TryStageFb2Plane(in plane, ref fb2, screenW, screenH, out staged);
                }
                finally
                {
                    CloseFb2Handles(ref fb2);
                }
            }
            finally
            {
                DrmModeFreeFB2(fb2Ptr);
            }

            return ok ? RenderSingleStagedPlane(in staged, externalTarget, screenW, screenH) : null;
        }

        var fbPtr = DrmModeGetFB(_drmFd, plane.FbId);
        if (fbPtr == IntPtr.Zero) return null;

        bool legacyOk;
        try
        {
            var fb = Marshal.PtrToStructure<DrmModeFB>(fbPtr);
            try
            {
                var fourcc = MapLegacyFbFourcc(fb.Bpp);
                if (fourcc == 0) return null;

                var fbW = (int)fb.Width;
                var fbH = (int)fb.Height;
                if (ShouldUseSinglePlaneFastPath(1, in plane, fourcc, fbW, fbH, screenW, screenH))
                    return ReadPrimeFramebuffer(fb.Handle, fbW, fbH, (int)fb.Pitch, 0, fourcc, externalTarget);

                legacyOk = TryStageLegacyFbPlane(in plane, ref fb, fourcc, screenW, screenH, out staged);
            }
            finally
            {
                if (fb.Handle != 0) DrmCloseBufferHandle(_drmFd, fb.Handle);
            }
        }
        finally
        {
            DrmModeFreeFB(fbPtr);
        }

        return legacyOk ? RenderSingleStagedPlane(in staged, externalTarget, screenW, screenH) : null;
    }

    private CapturedFrame? RenderSingleStagedPlane(in StagedPlaneParams staged, byte[]? externalTarget, int screenW, int screenH)
    {
        if (!EnsureTargetBuffer(externalTarget, screenW, screenH, out var targetBuffer)) return null;

        if (staged.IsSkipped)
        {
            DrmPixelConverter.ClearToOpaqueBlack(targetBuffer, screenW, screenH);
            return BuildCapturedFrame(targetBuffer, screenW, screenH, skipChangeDetection: false);
        }

        var coversOpaque = DrmPixelConverter.CoversScreenOpaquely(
            staged.CrtcX, staged.CrtcY, staged.CrtcW, staged.CrtcH,
            screenW, screenH, staged.Fourcc, staged.BlendMode, staged.PlaneAlpha);

        if (!coversOpaque)
            DrmPixelConverter.ClearToOpaqueBlack(targetBuffer, screenW, screenH);

        if (!CompositeStagedPlane(in staged, targetBuffer, screenW, screenH))
        {
            if (coversOpaque)
                DrmPixelConverter.ClearToOpaqueBlack(targetBuffer, screenW, screenH);
            return null;
        }

        return BuildCapturedFrame(targetBuffer, screenW, screenH, skipChangeDetection: staged.IsYuv);
    }

    private CapturedFrame? CaptureMultiPlane(byte[]? externalTarget, int screenW, int screenH)
    {
        if (!EnsureTargetBuffer(externalTarget, screenW, screenH, out var targetBuffer)) return null;

        // Overlap fast-path cho trường hợp phổ biến (2 active planes: Plane[0] YUV underlay + Plane[1] AR24 overlay):
        // Stage Plane[0] trước (đóng hết primeFd/FB2) rồi chạy convNv12_NEON trên worker thread SONG SONG
        // với TryStagePlane(Plane[1]) trên DRM thread (~35ms ẩn hoàn toàn ~11ms convNv12_NEON).
        if (_activePlanes.Count == 2)
        {
            var plane0 = _activePlanes[0];
            var plane1 = _activePlanes[1];
            if (plane0.Alpha != 0 &&
                plane1.Alpha != 0 &&
                TryStagePlane(in plane0, screenW, screenH, out var staged0))
            {
                if (staged0.IsYuv && !staged0.IsSkipped)
                {
                    var coversOpaque0 = DrmPixelConverter.CoversScreenOpaquely(
                        staged0.CrtcX, staged0.CrtcY, staged0.CrtcW, staged0.CrtcH,
                        screenW, screenH, staged0.Fourcc, staged0.BlendMode, staged0.PlaneAlpha);

                    if (!coversOpaque0)
                        DrmPixelConverter.ClearToOpaqueBlack(targetBuffer, screenW, screenH);

                    DispatchYuvCompositeWorker(in staged0, targetBuffer, screenW, screenH);

                    var workerCompleted = false;
                    var plane1Staged = false;
                    StagedPlaneParams staged1 = default;
                    try
                    {
                        // Guard beforeYuvStaging: nếu plane1 bất ngờ cũng là YUV, chờ worker xong trước khi ghi đè _yuvStaging*.
                        plane1Staged = TryStagePlane(
                            in plane1, screenW, screenH, out staged1,
                            beforeYuvStaging: WaitForYuvWorkerNoThrow);

                        var plane0Ok = WaitForYuvWorker();
                        workerCompleted = true;
                        if (!plane0Ok)
                            return null;
                    }
                    finally
                    {
                        if (!workerCompleted)
                            _yuvWorkDone.Wait();
                    }

                    if (plane1Staged && !staged1.IsSkipped &&
                        !CompositeStagedPlane(in staged1, targetBuffer, screenW, screenH))
                    {
                        return null;
                    }

                    return BuildCapturedFrame(targetBuffer, screenW, screenH, skipChangeDetection: true);
                }

                // Plane[0] không phải YUV hoặc bị skip → hoàn tất tuần tự với plane[1] mà không stage lại plane[0].
                return CaptureRemainingPlanesSequential(in staged0, hasStagedFirst: true, targetBuffer, screenW, screenH);
            }
        }

        return CaptureRemainingPlanesSequential(default, hasStagedFirst: false, targetBuffer, screenW, screenH);
    }

    private CapturedFrame? CaptureRemainingPlanesSequential(
        in StagedPlaneParams firstStaged,
        bool hasStagedFirst,
        byte[] targetBuffer,
        int screenW,
        int screenH)
    {
        var bufferCleared = false;
        var hasDrawnAny = false;
        var compositedAny = false;
        var hasYuv = false;

        for (var i = 0; i < _activePlanes.Count; i++)
        {
            StagedPlaneParams staged;
            if (i == 0 && hasStagedFirst)
            {
                staged = firstStaged;
            }
            else
            {
                var plane = _activePlanes[i];
                if (plane.Alpha == 0) continue;
                if (!TryStagePlane(in plane, screenW, screenH, out staged))
                    continue;
            }

            if (staged.IsSkipped)
            {
                compositedAny = true;
                continue;
            }

            // Nếu plane đầu tiên vẽ lên màn hình phủ kín đục 100%, hoãn ClearToOpaqueBlack để tiết kiệm băng thông ghi 4 MiB.
            var coversOpaque = !bufferCleared && !hasDrawnAny &&
                DrmPixelConverter.CoversScreenOpaquely(
                    staged.CrtcX, staged.CrtcY, staged.CrtcW, staged.CrtcH,
                    screenW, screenH, staged.Fourcc, staged.BlendMode, staged.PlaneAlpha);

            if (!bufferCleared && !coversOpaque)
            {
                DrmPixelConverter.ClearToOpaqueBlack(targetBuffer, screenW, screenH);
                bufferCleared = true;
            }

            if (CompositeStagedPlane(in staged, targetBuffer, screenW, screenH))
            {
                if (coversOpaque)
                    bufferCleared = true;
                hasDrawnAny = true;
                compositedAny = true;
                if (staged.IsYuv) hasYuv = true;
            }
            else if (!bufferCleared)
            {
                DrmPixelConverter.ClearToOpaqueBlack(targetBuffer, screenW, screenH);
                bufferCleared = true;
            }
        }

        if (!compositedAny) return null;
        if (!bufferCleared)
            DrmPixelConverter.ClearToOpaqueBlack(targetBuffer, screenW, screenH);

        return BuildCapturedFrame(targetBuffer, screenW, screenH, skipChangeDetection: hasYuv);
    }

    private bool TryStagePlane(
        in DrmActivePlaneInfo plane,
        int screenW,
        int screenH,
        out StagedPlaneParams staged,
        Action? beforeYuvStaging = null)
    {
        staged = default;

        var fb2Ptr = DrmModeGetFB2(_drmFd, plane.FbId);
        if (fb2Ptr != IntPtr.Zero)
        {
            try
            {
                var fb2 = Marshal.PtrToStructure<DrmModeFB2>(fb2Ptr);
                try
                {
                    return TryStageFb2Plane(in plane, ref fb2, screenW, screenH, out staged, beforeYuvStaging);
                }
                finally
                {
                    CloseFb2Handles(ref fb2);
                }
            }
            finally
            {
                DrmModeFreeFB2(fb2Ptr);
            }
        }

        var fbPtr = DrmModeGetFB(_drmFd, plane.FbId);
        if (fbPtr == IntPtr.Zero) return false;
        try
        {
            var fb = Marshal.PtrToStructure<DrmModeFB>(fbPtr);
            try
            {
                var fourcc = MapLegacyFbFourcc(fb.Bpp);
                return fourcc != 0 && TryStageLegacyFbPlane(in plane, ref fb, fourcc, screenW, screenH, out staged);
            }
            finally
            {
                if (fb.Handle != 0) DrmCloseBufferHandle(_drmFd, fb.Handle);
            }
        }
        finally
        {
            DrmModeFreeFB(fbPtr);
        }
    }

    private bool TryStageFb2Plane(
        in DrmActivePlaneInfo plane,
        ref DrmModeFB2 fb2,
        int screenW,
        int screenH,
        out StagedPlaneParams staged,
        Action? beforeYuvStaging = null)
    {
        staged = default;

        var fbW = (int)fb2.Width;
        var fbH = (int)fb2.Height;
        if (fbW <= 0 || fbH <= 0) return false;

        var h0 = fb2.Handles[0];
        if (h0 == 0) return false;

        var pitch0 = (int)fb2.Pitches[0];
        var offset0 = (int)fb2.Offsets[0];
        if (pitch0 <= 0 || offset0 < 0) return false;

        var fourcc = fb2.PixelFormat;
        if (DrmPixelConverter.IsSinglePlaneRgbFormat(fourcc))
            return TryStageRgbPlane(h0, fbW, fbH, fourcc, pitch0, offset0, in plane, screenW, screenH, out staged);

        if (!DrmPixelConverter.IsYuvSemiPlanarFormat(fourcc)) return false;

        var h1 = fb2.Handles[1] != 0 ? fb2.Handles[1] : h0;
        var pitch1 = (int)fb2.Pitches[1];
        var offset1 = (int)fb2.Offsets[1];
        if (pitch1 <= 0 || offset1 < 0 || pitch0 < fbW) return false;

        var chromaH = ((long)fbH + 1) / 2;
        var minChromaRow = (((long)fbW + 1) / 2) * 2;
        if (minChromaRow > int.MaxValue || pitch1 < minChromaRow) return false;

        var reqLen0 = (long)offset0 + (long)pitch0 * fbH;
        var reqLen1 = (long)offset1 + (long)pitch1 * chromaH;
        if (reqLen0 <= 0 || reqLen1 <= 0 || reqLen0 > int.MaxValue || reqLen1 > int.MaxValue) return false;

        if (!TryInitStagedPlaneParams(in plane, fbW, fbH, fourcc, isYuv: true, screenW, screenH,
                out staged, out var minSy, out var maxSy))
            return false;

        if (staged.IsSkipped) return true;

        beforeYuvStaging?.Invoke();

        if (h0 == h1)
        {
            var mapLenLong = Math.Max(reqLen0, reqLen1);
            if (mapLenLong > int.MaxValue) return false;
            return TryStageSingleGemYuv(
                h0, (int)mapLenLong,
                pitch0, offset0, pitch1, offset1,
                fbW, fbH, minSy, maxSy,
                out staged.StagedPitch0, out staged.StagedLen0,
                out staged.StagedPitch1, out staged.StagedLen1);
        }

        // Dual-GEM: stage lần lượt từng handle để chỉ giữ tối đa 1 primeFd mở tại mỗi thời điểm.
        return TryStageGemRegion(
                   h0, (int)reqLen0, pitch0, offset0, fbH, fbW,
                   minSy, maxSy, ref _yuvStagingY,
                   out staged.StagedPitch0, out staged.StagedLen0) &&
               TryStageGemRegion(
                   h1, (int)reqLen1, pitch1, offset1, (int)chromaH, (int)minChromaRow,
                   minSy >> 1, maxSy >> 1, ref _yuvStagingUv,
                   out staged.StagedPitch1, out staged.StagedLen1);
    }

    private bool TryStageLegacyFbPlane(
        in DrmActivePlaneInfo plane,
        ref DrmModeFB fb,
        uint fourcc,
        int screenW,
        int screenH,
        out StagedPlaneParams staged)
    {
        staged = default;
        var fbW = (int)fb.Width;
        var fbH = (int)fb.Height;
        var pitch = (int)fb.Pitch;
        if (fb.Handle == 0 || fbW <= 0 || fbH <= 0 || pitch <= 0) return false;

        return TryStageRgbPlane(fb.Handle, fbW, fbH, fourcc, pitch, 0, in plane, screenW, screenH, out staged);
    }

    private bool TryStageRgbPlane(
        uint handle,
        int fbW,
        int fbH,
        uint fourcc,
        int pitch,
        int offset,
        in DrmActivePlaneInfo plane,
        int screenW,
        int screenH,
        out StagedPlaneParams staged)
    {
        staged = default;
        var minRowBytesLong = (long)fbW * DrmPixelConverter.BytesPerPixel(fourcc);
        if (minRowBytesLong <= 0 || minRowBytesLong > int.MaxValue || pitch < minRowBytesLong) return false;

        var mapLenLong = (long)offset + (long)pitch * fbH;
        if (mapLenLong <= 0 || mapLenLong > int.MaxValue) return false;

        if (!TryInitStagedPlaneParams(in plane, fbW, fbH, fourcc, isYuv: false, screenW, screenH,
                out staged, out var minSy, out var maxSy))
            return false;

        if (staged.IsSkipped) return true;

        return TryStageGemRegion(
            handle, (int)mapLenLong, pitch, offset, fbH, (int)minRowBytesLong,
            minSy, maxSy, ref _rgbStagingBuffer,
            out staged.StagedPitch0, out staged.StagedLen0);
    }

    private static bool TryInitStagedPlaneParams(
        in DrmActivePlaneInfo plane,
        int fbW,
        int fbH,
        uint fourcc,
        bool isYuv,
        int screenW,
        int screenH,
        out StagedPlaneParams staged,
        out int minSy,
        out int maxSy)
    {
        staged = default;
        minSy = 0;
        maxSy = 0;

        ResolvePlaneRects(in plane, fbW, fbH,
            out var srcX16, out var srcY16, out var srcW16, out var srcH16,
            out var crtcX, out var crtcY, out var crtcW, out var crtcH);

        if (crtcW <= 0 || crtcH <= 0 || srcW16 == 0 || srcH16 == 0)
            return false;

        staged = new StagedPlaneParams
        {
            FbWidth       = fbW,
            FbHeight      = fbH,
            Fourcc        = fourcc,
            IsYuv         = isYuv,
            SrcX16        = srcX16,
            SrcY16        = srcY16,
            SrcW16        = srcW16,
            SrcH16        = srcH16,
            CrtcX         = crtcX,
            CrtcY         = crtcY,
            CrtcW         = crtcW,
            CrtcH         = crtcH,
            BlendMode     = plane.BlendMode,
            PlaneAlpha    = plane.Alpha,
            ColorEncoding = plane.ColorEncoding,
            ColorRange    = plane.ColorRange,
        };

        if (DrmPixelConverter.ScalePlaneAlpha(plane.Alpha) == 0 ||
            !DrmPixelConverter.TryComputeDestinationClipAndSourceRowRange(
                fbW, fbH, srcX16, srcY16, srcW16, srcH16,
                crtcX, crtcY, crtcW, crtcH, screenW, screenH,
                out _, out _, out _, out _, out minSy, out maxSy))
        {
            staged.IsSkipped = true;
        }

        return true;
    }

    private bool CompositeStagedPlane(in StagedPlaneParams staged, byte[] targetBuffer, int screenW, int screenH)
    {
        if (staged.IsYuv)
        {
            return DrmPixelConverter.CompositePlaneToBgra8888(
                _yuvStagingY.AsSpan(0, staged.StagedLen0), staged.StagedPitch0, 0,
                _yuvStagingUv.AsSpan(0, staged.StagedLen1), staged.StagedPitch1, 0,
                staged.FbWidth, staged.FbHeight, staged.Fourcc,
                staged.SrcX16, staged.SrcY16, staged.SrcW16, staged.SrcH16,
                staged.CrtcX, staged.CrtcY, staged.CrtcW, staged.CrtcH,
                targetBuffer, screenW, screenH,
                staged.BlendMode, staged.PlaneAlpha, staged.ColorEncoding, staged.ColorRange);
        }

        return DrmPixelConverter.CompositePlaneToBgra8888(
            _rgbStagingBuffer.AsSpan(0, staged.StagedLen0), staged.StagedPitch0, 0,
            ReadOnlySpan<byte>.Empty, 0, 0,
            staged.FbWidth, staged.FbHeight, staged.Fourcc,
            staged.SrcX16, staged.SrcY16, staged.SrcW16, staged.SrcH16,
            staged.CrtcX, staged.CrtcY, staged.CrtcW, staged.CrtcH,
            targetBuffer, screenW, screenH,
            staged.BlendMode, staged.PlaneAlpha, staged.ColorEncoding, staged.ColorRange);
    }

    private void EnsureYuvWorkerStarted()
    {
        if (_yuvWorkerThread is not null) return;
        lock (_workerInitLock)
        {
            if (_yuvWorkerThread is not null) return;
            _yuvWorkerStop = false;
            var t = new Thread(YuvWorkerLoop)
            {
                IsBackground = true,
                Name = "ArmDrm-YuvWorker",
            };
            t.Start();
            _yuvWorkerThread = t;
        }
    }

    private void DispatchYuvCompositeWorker(in StagedPlaneParams staged, byte[] targetBuffer, int screenW, int screenH)
    {
        EnsureYuvWorkerStarted();
        _pendingCustomWorkerJob = null;
        _pendingYuvStaged = staged;
        _pendingYuvTargetBuffer = targetBuffer;
        _pendingYuvScreenW = screenW;
        _pendingYuvScreenH = screenH;
        _pendingYuvResult = false;
        _pendingYuvException = null;
        _yuvWorkDone.Reset();
        _yuvWorkReady.Set();
    }

    private void WaitForYuvWorkerNoThrow() => _yuvWorkDone.Wait();

    private bool WaitForYuvWorker()
    {
        _yuvWorkDone.Wait();
        var ex = _pendingYuvException;
        _pendingYuvException = null;
        if (ex is not null)
            ExceptionDispatchInfo.Capture(ex).Throw();
        return _pendingYuvResult;
    }

    private void YuvWorkerLoop()
    {
        while (true)
        {
            _yuvWorkReady.WaitOne();
            if (_yuvWorkerStop) return;

            try
            {
                if (_pendingCustomWorkerJob is { } customJob)
                {
                    _pendingYuvResult = customJob();
                }
                else if (_pendingYuvTargetBuffer is { } targetBuffer)
                {
                    _pendingYuvResult = CompositeStagedPlane(
                        in _pendingYuvStaged, targetBuffer, _pendingYuvScreenW, _pendingYuvScreenH);
                }
                else
                {
                    _pendingYuvResult = false;
                }
            }
            catch (Exception ex)
            {
                _pendingYuvException = ex;
                _pendingYuvResult = false;
            }
            finally
            {
                _pendingCustomWorkerJob = null;
                _pendingYuvTargetBuffer = null;
                _yuvWorkDone.Set();
            }
        }
    }

    /// <summary>Hook nội bộ cho unit test kiểm chứng worker overlap bền vững &amp; lan truyền ngoại lệ.</summary>
    internal bool ExecuteOnYuvWorkerForTest(Func<bool> workerJob, Func<bool> callerParallelJob)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsureYuvWorkerStarted();
        _pendingCustomWorkerJob = workerJob;
        _pendingYuvTargetBuffer = null;
        _pendingYuvResult = false;
        _pendingYuvException = null;
        _yuvWorkDone.Reset();
        _yuvWorkReady.Set();

        var workerCompleted = false;
        try
        {
            var callerOk = callerParallelJob();
            var workerOk = WaitForYuvWorker();
            workerCompleted = true;
            return callerOk && workerOk;
        }
        finally
        {
            if (!workerCompleted)
                _yuvWorkDone.Wait();
        }
    }

    private bool TryStageGemRegion(
        uint handle,
        int mapLen,
        int srcPitch,
        int srcOffset,
        int fbHeight,
        int minRowBytes,
        int minSy,
        int maxSy,
        ref byte[] stagingBuffer,
        out int stagedPitch,
        out int stagedLen)
    {
        stagedPitch = 0;
        stagedLen = 0;
        if (handle == 0 || mapLen <= 0) return false;

        if (DrmPrimeHandleToFD(_drmFd, handle, DRM_CLOEXEC, out var primeFd) != 0 || primeFd < 0)
            return false;

        try
        {
            var mapPtr = Mmap(IntPtr.Zero, (nuint)mapLen, PROT_READ, MAP_SHARED, primeFd, 0);
            if (mapPtr == MAP_FAILED || mapPtr == IntPtr.Zero) return false;

            try
            {
                var syncStart = new DmaBufSync { Flags = DMA_BUF_SYNC_START | DMA_BUF_SYNC_READ };
                IoctlDmaBufSync(primeFd, DMA_BUF_IOCTL_SYNC, ref syncStart);

                try
                {
                    return DrmPixelConverter.CopyMappedRowsToStaging(
                        (byte*)mapPtr, mapLen, srcPitch, srcOffset, fbHeight,
                        minRowBytes, minSy, maxSy,
                        ref stagingBuffer, out stagedPitch, out stagedLen);
                }
                finally
                {
                    var syncEnd = new DmaBufSync { Flags = DMA_BUF_SYNC_END | DMA_BUF_SYNC_READ };
                    IoctlDmaBufSync(primeFd, DMA_BUF_IOCTL_SYNC, ref syncEnd);
                }
            }
            finally
            {
                Munmap(mapPtr, (nuint)mapLen);
            }
        }
        finally
        {
            Close(primeFd);
        }
    }

    private bool TryStageSingleGemYuv(
        uint handle,
        int mapLen,
        int pitch0,
        int offset0,
        int pitch1,
        int offset1,
        int fbWidth,
        int fbHeight,
        int minSy,
        int maxSy,
        out int stagedPitch0,
        out int stagedLen0,
        out int stagedPitch1,
        out int stagedLen1)
    {
        stagedPitch0 = 0;
        stagedLen0 = 0;
        stagedPitch1 = 0;
        stagedLen1 = 0;
        if (handle == 0 || mapLen <= 0) return false;

        if (DrmPrimeHandleToFD(_drmFd, handle, DRM_CLOEXEC, out var primeFd) != 0 || primeFd < 0)
            return false;

        try
        {
            var mapPtr = Mmap(IntPtr.Zero, (nuint)mapLen, PROT_READ, MAP_SHARED, primeFd, 0);
            if (mapPtr == MAP_FAILED || mapPtr == IntPtr.Zero) return false;

            try
            {
                var syncStart = new DmaBufSync { Flags = DMA_BUF_SYNC_START | DMA_BUF_SYNC_READ };
                IoctlDmaBufSync(primeFd, DMA_BUF_IOCTL_SYNC, ref syncStart);

                try
                {
                    var pBase = (byte*)mapPtr;
                    var chromaH = (fbHeight + 1) / 2;
                    var minChromaRow = ((fbWidth + 1) / 2) * 2;

                    return DrmPixelConverter.CopyMappedRowsToStaging(
                               pBase, mapLen, pitch0, offset0, fbHeight, fbWidth,
                               minSy, maxSy, ref _yuvStagingY,
                               out stagedPitch0, out stagedLen0) &&
                           DrmPixelConverter.CopyMappedRowsToStaging(
                               pBase, mapLen, pitch1, offset1, chromaH, minChromaRow,
                               minSy >> 1, maxSy >> 1, ref _yuvStagingUv,
                               out stagedPitch1, out stagedLen1);
                }
                finally
                {
                    var syncEnd = new DmaBufSync { Flags = DMA_BUF_SYNC_END | DMA_BUF_SYNC_READ };
                    IoctlDmaBufSync(primeFd, DMA_BUF_IOCTL_SYNC, ref syncEnd);
                }
            }
            finally
            {
                Munmap(mapPtr, (nuint)mapLen);
            }
        }
        finally
        {
            Close(primeFd);
        }
    }

    private static void ResolvePlaneRects(
        in DrmActivePlaneInfo plane,
        int fbW,
        int fbH,
        out ulong srcX16,
        out ulong srcY16,
        out ulong srcW16,
        out ulong srcH16,
        out int crtcX,
        out int crtcY,
        out int crtcW,
        out int crtcH)
    {
        if (plane.HasCrtcRect)
        {
            crtcX = plane.CrtcX;
            crtcY = plane.CrtcY;
            crtcW = plane.CrtcW;
            crtcH = plane.CrtcH;
        }
        else
        {
            crtcX = 0;
            crtcY = 0;
            crtcW = fbW;
            crtcH = fbH;
        }

        if (plane.HasSrcRect)
        {
            srcX16 = plane.SrcX16;
            srcY16 = plane.SrcY16;
            srcW16 = plane.SrcW16;
            srcH16 = plane.SrcH16;
        }
        else
        {
            srcX16 = 0UL;
            srcY16 = 0UL;
            srcW16 = (ulong)fbW << 16;
            srcH16 = (ulong)fbH << 16;
        }
    }

    private bool EnsureTargetBuffer(byte[]? externalTarget, int width, int height, out byte[] targetBuffer)
    {
        targetBuffer = [];
        var neededLong = (long)width * height * 4;
        if (neededLong <= 0 || neededLong > int.MaxValue) return false;
        var needed = (int)neededLong;

        if (externalTarget is not null)
        {
            if (externalTarget.Length < needed) return false;
            targetBuffer = externalTarget;
            return true;
        }

        if (_pixelBuffer.Length < needed)
            _pixelBuffer = GC.AllocateUninitializedArray<byte>(needed);
        targetBuffer = _pixelBuffer;
        return true;
    }

    private static CapturedFrame BuildCapturedFrame(byte[] targetBuffer, int width, int height, bool skipChangeDetection) => new()
    {
        PixelData           = targetBuffer,
        Width               = width,
        Height              = height,
        BytesPerRow         = width * 4,
        SkipChangeDetection = skipChangeDetection,
    };

    private static uint MapLegacyFbFourcc(uint bpp) => bpp switch
    {
        32 => DRM_FORMAT_ARGB8888,
        16 => DRM_FORMAT_RGB565,
        _  => 0u,
    };

    private CapturedFrame? CaptureSingleFramebufferLegacy(byte[]? externalTarget)
    {
        var fbId = GetActiveFramebufferId();
        if (fbId == 0) return null;

        // Ưu tiên drmModeGetFB2 (có pixel_format + offsets); fallback drmModeGetFB nếu kernel cũ.
        var fb2Ptr = DrmModeGetFB2(_drmFd, fbId);
        if (fb2Ptr != IntPtr.Zero)
        {
            try
            {
                var fb2 = Marshal.PtrToStructure<DrmModeFB2>(fb2Ptr);
                try
                {
                    return ReadPrimeFramebuffer(
                        fb2.Handles[0],
                        (int)fb2.Width,
                        (int)fb2.Height,
                        (int)fb2.Pitches[0],
                        (int)fb2.Offsets[0],
                        fb2.PixelFormat,
                        externalTarget);
                }
                finally
                {
                    CloseFb2Handles(ref fb2);
                }
            }
            finally
            {
                DrmModeFreeFB2(fb2Ptr);
            }
        }

        var fbPtr = DrmModeGetFB(_drmFd, fbId);
        if (fbPtr == IntPtr.Zero) return null;
        try
        {
            var fb = Marshal.PtrToStructure<DrmModeFB>(fbPtr);
            try
            {
                var fourcc = MapLegacyFbFourcc(fb.Bpp);
                if (fourcc == 0) return null;

                return ReadPrimeFramebuffer(fb.Handle, (int)fb.Width, (int)fb.Height, (int)fb.Pitch, 0, fourcc, externalTarget);
            }
            finally
            {
                if (fb.Handle != 0) DrmCloseBufferHandle(_drmFd, fb.Handle);
            }
        }
        finally
        {
            DrmModeFreeFB(fbPtr);
        }
    }

    private uint GetActiveFramebufferId()
    {
        var crtcPtr = DrmModeGetCrtc(_drmFd, _crtcId);
        if (crtcPtr != IntPtr.Zero)
        {
            try
            {
                var crtc = Marshal.PtrToStructure<DrmModeCrtc>(crtcPtr);
                if (crtc.Width > 0 && crtc.Height > 0)
                    _screenSize = new ScreenSize((int)crtc.Width, (int)crtc.Height);
                if (crtc.BufferId != 0) return crtc.BufferId;
            }
            finally
            {
                DrmModeFreeCrtc(crtcPtr);
            }
        }

        // Fallback: quét plane thuộc CRTC hiện tại
        var planeResPtr = DrmModeGetPlaneResources(_drmFd);
        if (planeResPtr == IntPtr.Zero) return 0;
        try
        {
            var planeRes = Marshal.PtrToStructure<DrmModePlaneRes>(planeResPtr);
            var planeIds = (uint*)planeRes.Planes;
            if (planeIds is null) return 0;

            for (uint i = 0; i < planeRes.CountPlanes; i++)
            {
                var planePtr = DrmModeGetPlane(_drmFd, planeIds[i]);
                if (planePtr == IntPtr.Zero) continue;
                try
                {
                    var plane = Marshal.PtrToStructure<DrmModePlane>(planePtr);
                    if (plane.CrtcId == _crtcId && plane.FbId != 0)
                        return plane.FbId;
                }
                finally
                {
                    DrmModeFreePlane(planePtr);
                }
            }
        }
        finally
        {
            DrmModeFreePlaneResources(planeResPtr);
        }

        return 0;
    }

    private CapturedFrame? ReadPrimeFramebuffer(uint handle, int width, int height, int pitch, int offset, uint fourcc, byte[]? externalTarget)
    {
        if (handle == 0 || width <= 0 || height <= 0 || pitch <= 0 || offset < 0 || !DrmPixelConverter.IsSinglePlaneRgbFormat(fourcc))
            return null;

        var mapLenLong = (long)offset + (long)pitch * height;
        if (mapLenLong <= 0 || mapLenLong > int.MaxValue) return null;
        var mapLen = (int)mapLenLong;

        // AR24/XR24 dùng CopyBgraRows (Buffer.MemoryCopy 1-pass trực tiếp từ mapPtr sang targetBuffer) → tránh double-copy.
        if (fourcc is DRM_FORMAT_ARGB8888 or DRM_FORMAT_XRGB8888)
        {
            if (DrmPrimeHandleToFD(_drmFd, handle, DRM_CLOEXEC, out var primeFd) != 0 || primeFd < 0)
                return null;

            try
            {
                var mapPtr = Mmap(IntPtr.Zero, (nuint)mapLen, PROT_READ, MAP_SHARED, primeFd, 0);
                if (mapPtr == MAP_FAILED || mapPtr == IntPtr.Zero) return null;

                try
                {
                    var syncStart = new DmaBufSync { Flags = DMA_BUF_SYNC_START | DMA_BUF_SYNC_READ };
                    IoctlDmaBufSync(primeFd, DMA_BUF_IOCTL_SYNC, ref syncStart);

                    try
                    {
                        if (!EnsureTargetBuffer(externalTarget, width, height, out var targetBuffer)) return null;

                        if (!DrmPixelConverter.ConvertToBgra8888((byte*)mapPtr, mapLen, width, height, pitch, offset, fourcc, targetBuffer))
                            return null;

                        _screenSize = new ScreenSize(width, height);
                        return BuildCapturedFrame(targetBuffer, width, height, skipChangeDetection: false);
                    }
                    finally
                    {
                        var syncEnd = new DmaBufSync { Flags = DMA_BUF_SYNC_END | DMA_BUF_SYNC_READ };
                        IoctlDmaBufSync(primeFd, DMA_BUF_IOCTL_SYNC, ref syncEnd);
                    }
                }
                finally
                {
                    Munmap(mapPtr, (nuint)mapLen);
                }
            }
            finally
            {
                Close(primeFd);
            }
        }

        // AB24/XB24/RG16 cần pixel loop → stage qua _rgbStagingBuffer cached rồi đóng primeFd/mmap trước khi convert.
        var minRowBytesLong = (long)width * DrmPixelConverter.BytesPerPixel(fourcc);
        if (minRowBytesLong <= 0 || minRowBytesLong > int.MaxValue) return null;

        if (!TryStageGemRegion(
                handle, mapLen, pitch, offset, height, (int)minRowBytesLong,
                0, height - 1, ref _rgbStagingBuffer, out var stagedPitch, out var stagedLen))
            return null;

        if (!EnsureTargetBuffer(externalTarget, width, height, out var rgbTarget)) return null;
        if (!DrmPixelConverter.ConvertToBgra8888(
                _rgbStagingBuffer.AsSpan(0, stagedLen), width, height, stagedPitch, 0, fourcc, rgbTarget))
            return null;

        _screenSize = new ScreenSize(width, height);
        return BuildCapturedFrame(rgbTarget, width, height, skipChangeDetection: false);
    }

    private void CloseFb2Handles(ref DrmModeFB2 fb2)
    {
        // Các plane khác nhau có thể trỏ cùng một GEM handle → khử trùng trước khi đóng.
        Span<uint> closed = stackalloc uint[4];
        var count = 0;
        for (var i = 0; i < 4; i++)
        {
            var h = fb2.Handles[i];
            if (h == 0) continue;

            var seen = false;
            for (var j = 0; j < count; j++)
            {
                if (closed[j] == h) { seen = true; break; }
            }
            if (seen) continue;

            closed[count++] = h;
            DrmCloseBufferHandle(_drmFd, h);
        }
    }

    private bool TryBindActiveOutput(int fd, string path, out uint crtcId, out string connectorName, out ScreenSize size)
    {
        crtcId = 0;
        connectorName = "DSI-1";
        size = default;

        _ = DrmSetClientCap(fd, DRM_CLIENT_CAP_UNIVERSAL_PLANES, 1);
        _ = DrmSetClientCap(fd, DRM_CLIENT_CAP_ATOMIC, 1);

        var resPtr = DrmModeGetResources(fd);
        if (resPtr == IntPtr.Zero)
        {
            _logger.LogDebug("DrmScreenCapturer: bỏ qua {Path} (drmModeGetResources == NULL)", path);
            return false;
        }

        try
        {
            var res = Marshal.PtrToStructure<DrmModeRes>(resPtr);

            // 1) Ưu tiên connector đang connected + encoder + CRTC active
            var connectors = (uint*)res.Connectors;
            if (connectors is not null)
            {
                for (var i = 0; i < res.CountConnectors; i++)
                {
                    var connPtr = DrmModeGetConnector(fd, connectors[i]);
                    if (connPtr == IntPtr.Zero) continue;
                    try
                    {
                        var conn = Marshal.PtrToStructure<DrmModeConnector>(connPtr);
                        if (conn.Connection != DRM_MODE_CONNECTED || conn.EncoderId == 0) continue;

                        var encPtr = DrmModeGetEncoder(fd, conn.EncoderId);
                        if (encPtr == IntPtr.Zero) continue;
                        try
                        {
                            var enc = Marshal.PtrToStructure<DrmModeEncoder>(encPtr);
                            if (enc.CrtcId == 0) continue;

                            if (TryReadCrtcSize(fd, enc.CrtcId, out size))
                            {
                                crtcId = enc.CrtcId;
                                connectorName = FormatConnectorName(conn.ConnectorType, conn.ConnectorTypeId);
                                return true;
                            }
                        }
                        finally
                        {
                            DrmModeFreeEncoder(encPtr);
                        }
                    }
                    finally
                    {
                        DrmModeFreeConnector(connPtr);
                    }
                }
            }

            // 2) Fallback: lấy CRTC đầu tiên có mode_valid != 0 và buffer_id != 0
            var crtcs = (uint*)res.Crtcs;
            if (crtcs is not null)
            {
                for (var i = 0; i < res.CountCrtcs; i++)
                {
                    if (TryReadCrtcSize(fd, crtcs[i], out size))
                    {
                        crtcId = crtcs[i];
                        connectorName = $"DRM-{i}";
                        return true;
                    }
                }
            }
        }
        finally
        {
            DrmModeFreeResources(resPtr);
        }

        return false;
    }

    private static bool TryReadCrtcSize(int fd, uint crtcId, out ScreenSize size)
    {
        size = default;
        var crtcPtr = DrmModeGetCrtc(fd, crtcId);
        if (crtcPtr == IntPtr.Zero) return false;
        try
        {
            var crtc = Marshal.PtrToStructure<DrmModeCrtc>(crtcPtr);
            if (crtc.ModeValid == 0 || crtc.Width == 0 || crtc.Height == 0) return false;
            size = new ScreenSize((int)crtc.Width, (int)crtc.Height);
            return true;
        }
        finally
        {
            DrmModeFreeCrtc(crtcPtr);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _yuvWorkerStop = true;
        if (_yuvWorkerThread is { } worker)
        {
            _yuvWorkDone.Wait();
            _yuvWorkReady.Set();
            worker.Join(TimeSpan.FromSeconds(2));
            _yuvWorkerThread = null;
        }
        _yuvWorkReady.Dispose();
        _yuvWorkDone.Dispose();

        _activePlanes.Clear();
        _propMetaCache.Clear();
        _planeIds = [];
        _pixelBuffer = [];
        _rgbStagingBuffer = [];
        _yuvStagingY = [];
        _yuvStagingUv = [];
        if (_drmFd >= 0)
        {
            Close(_drmFd);
            _drmFd = -1;
        }
        JpegEncoder.TrimProcessMemory();
    }
}
