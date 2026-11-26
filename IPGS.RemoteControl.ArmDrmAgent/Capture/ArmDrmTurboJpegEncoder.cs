using System.Runtime.InteropServices;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Capture;
using Microsoft.Extensions.Logging;

namespace IPGS.RemoteControl.ArmDrmAgent.Capture;

/// <summary>
/// Lớp trừu tượng hóa API <c>libturbojpeg</c> để hỗ trợ cả P/Invoke native ARM64 lẫn mock test trên Windows/x64.
/// </summary>
internal unsafe interface ITurboJpegApi : IDisposable
{
    IntPtr InitCompress();
    int Destroy(IntPtr handle);
    nuint BufSize(int width, int height, int jpegSubsamp);
    int Compress2(
        IntPtr handle,
        byte* srcBuf,
        int width,
        int pitch,
        int height,
        int pixelFormat,
        ref IntPtr jpegBuf,
        ref nuint jpegSize,
        int jpegSubsamp,
        int jpegQual,
        int flags);
    string GetErrorStr(IntPtr handle);
}

/// <summary>
/// Nạp trực tiếp <c>/oem/usr/lib/libturbojpeg.so</c> (hoặc biến thể hệ thống) bằng <see cref="NativeLibrary.TryLoad"/>
/// trên Linux ARM64 — tuyệt đối KHÔNG đụng <c>LD_LIBRARY_PATH</c> (tránh kéo <c>/oem/usr/lib/libfreetype.so.6</c> làm gãy SkiaSharp).
/// Tự động fallback sang <see cref="JpegEncoder"/> (SkiaSharp) nếu thư viện không tồn tại hoặc nén lỗi.
/// </summary>
internal sealed unsafe class ArmDrmTurboJpegEncoder : IFrameEncoder, IDisposable
{
    public const int TJPF_BGRX = 3;
    public const int TJSAMP_420 = 2;
    public const int TJFLAG_NOREALLOC = 1024;
    public const int TJFLAG_FASTDCT = 2048;

    private static readonly string[] NativeCandidatePaths =
    [
        "/oem/usr/lib/libturbojpeg.so",
        "libturbojpeg.so.0",
        "libturbojpeg.so",
    ];

    private readonly ILogger<ArmDrmTurboJpegEncoder> _logger;
    private readonly IFrameEncoder _fallback;
    private ITurboJpegApi? _api;
    private IntPtr _tjHandle;
    private byte[] _jpegBuffer = [];
    private bool _loggedCompressFallback;
    private bool _disposed;

    public bool IsUsingNativeTurboJpeg => _tjHandle != IntPtr.Zero && _api is not null;
    public string? LoadedLibraryPath { get; }

    public ArmDrmTurboJpegEncoder(
        ILogger<ArmDrmTurboJpegEncoder> logger,
        ILogger<JpegEncoder> skiaLogger)
        : this(logger, new JpegEncoder(skiaLogger), CreateDefaultNativeApi(out var loadedPath), loadedPath)
    {
    }

    internal ArmDrmTurboJpegEncoder(
        ILogger<ArmDrmTurboJpegEncoder> logger,
        IFrameEncoder fallbackEncoder,
        ITurboJpegApi? api,
        string? loadedLibraryPath = null)
    {
        _logger = logger;
        _fallback = fallbackEncoder;
        _api = api;
        LoadedLibraryPath = loadedLibraryPath;

        if (_api is not null)
        {
            try
            {
                _tjHandle = _api.InitCompress();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ArmDrmTurboJpegEncoder: tjInitCompress thất bại — fallback sang SkiaSharp");
                _tjHandle = IntPtr.Zero;
            }

            if (_tjHandle == IntPtr.Zero)
            {
                _logger.LogWarning("ArmDrmTurboJpegEncoder: tjInitCompress trả về NULL — fallback sang SkiaSharp");
                _api.Dispose();
                _api = null;
            }
            else
            {
                _logger.LogInformation("ArmDrmTurboJpegEncoder: kích hoạt libturbojpeg ({Path})",
                    LoadedLibraryPath ?? "custom");
            }
        }
        else
        {
            _logger.LogInformation("ArmDrmTurboJpegEncoder: không tìm thấy libturbojpeg native — dùng SkiaSharp fallback");
        }
    }

    public ReadOnlyMemory<byte> EncodeJpeg(CapturedFrame frame, int quality)
    {
        if (_disposed) return ReadOnlyMemory<byte>.Empty;
        if (frame.Width <= 0 || frame.Height <= 0 || frame.BytesPerRow < frame.Width * 4)
            return ReadOnlyMemory<byte>.Empty;

        var clampedQuality = Math.Clamp(quality, 1, 100);

        if (_tjHandle != IntPtr.Zero && _api is not null)
        {
            try
            {
                var capacityUlong = _api.BufSize(frame.Width, frame.Height, TJSAMP_420);
                if (capacityUlong > 0 && capacityUlong <= int.MaxValue)
                {
                    var capacity = (int)capacityUlong;
                    if (_jpegBuffer.Length < capacity)
                        _jpegBuffer = GC.AllocateUninitializedArray<byte>(capacity);

                    var jpegSize = (nuint)_jpegBuffer.Length;
                    int rc;

                    fixed (byte* pOut = _jpegBuffer)
                    {
                        var jpegBuf = (IntPtr)pOut;
                        if (frame.PixelPtr != IntPtr.Zero)
                        {
                            rc = _api.Compress2(
                                _tjHandle,
                                (byte*)frame.PixelPtr,
                                frame.Width,
                                frame.BytesPerRow,
                                frame.Height,
                                TJPF_BGRX,
                                ref jpegBuf,
                                ref jpegSize,
                                TJSAMP_420,
                                clampedQuality,
                                TJFLAG_FASTDCT | TJFLAG_NOREALLOC);
                        }
                        else
                        {
                            var minSrcLen = (long)(frame.Height - 1) * frame.BytesPerRow + (long)frame.Width * 4;
                            if (frame.PixelData is null || frame.PixelData.Length < minSrcLen)
                                return ReadOnlyMemory<byte>.Empty;

                            fixed (byte* pSrc = frame.PixelData)
                            {
                                rc = _api.Compress2(
                                    _tjHandle,
                                    pSrc,
                                    frame.Width,
                                    frame.BytesPerRow,
                                    frame.Height,
                                    TJPF_BGRX,
                                    ref jpegBuf,
                                    ref jpegSize,
                                    TJSAMP_420,
                                    clampedQuality,
                                    TJFLAG_FASTDCT | TJFLAG_NOREALLOC);
                            }
                        }
                    }

                    if (rc == 0 && jpegSize > 0 && jpegSize <= (nuint)_jpegBuffer.Length)
                        return _jpegBuffer.AsMemory(0, (int)jpegSize);

                    if (!_loggedCompressFallback)
                    {
                        _loggedCompressFallback = true;
                        _logger.LogWarning("ArmDrmTurboJpegEncoder: tjCompress2 lỗi (rc={Rc}, size={Size}, msg={Msg}) — fallback SkiaSharp",
                            rc, jpegSize, _api.GetErrorStr(_tjHandle));
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedCompressFallback)
                {
                    _loggedCompressFallback = true;
                    _logger.LogWarning(ex, "ArmDrmTurboJpegEncoder: ngoại lệ khi gọi libturbojpeg — fallback SkiaSharp");
                }
            }
        }

        return _fallback.EncodeJpeg(frame, clampedQuality);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_tjHandle != IntPtr.Zero && _api is not null)
        {
            try { _api.Destroy(_tjHandle); } catch { /* ignore */ }
            _tjHandle = IntPtr.Zero;
        }

        _api?.Dispose();
        _api = null;
        (_fallback as IDisposable)?.Dispose();
        _jpegBuffer = [];
        JpegEncoder.TrimProcessMemory();
    }

    private static ITurboJpegApi? CreateDefaultNativeApi(out string? loadedPath)
    {
        loadedPath = null;
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture != Architecture.Arm64)
            return null;

        foreach (var path in NativeCandidatePaths)
        {
            if (NativeTurboJpegApi.TryLoad(path, out var api))
            {
                loadedPath = path;
                return api;
            }
        }

        return null;
    }

    private sealed class NativeTurboJpegApi : ITurboJpegApi
    {
        private IntPtr _libHandle;
        private readonly delegate* unmanaged[Cdecl]<IntPtr> _tjInitCompress;
        private readonly delegate* unmanaged[Cdecl]<IntPtr, int> _tjDestroy;
        private readonly delegate* unmanaged[Cdecl]<int, int, int, nuint> _tjBufSize;
        private readonly delegate* unmanaged[Cdecl]<IntPtr, byte*, int, int, int, int, byte**, nuint*, int, int, int, int> _tjCompress2;
        private readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr> _tjGetErrorStr2;

        private NativeTurboJpegApi(
            IntPtr libHandle,
            IntPtr pInitCompress,
            IntPtr pDestroy,
            IntPtr pBufSize,
            IntPtr pCompress2,
            IntPtr pGetErrorStr2)
        {
            _libHandle = libHandle;
            _tjInitCompress = (delegate* unmanaged[Cdecl]<IntPtr>)pInitCompress;
            _tjDestroy      = (delegate* unmanaged[Cdecl]<IntPtr, int>)pDestroy;
            _tjBufSize      = (delegate* unmanaged[Cdecl]<int, int, int, nuint>)pBufSize;
            _tjCompress2    = (delegate* unmanaged[Cdecl]<IntPtr, byte*, int, int, int, int, byte**, nuint*, int, int, int, int>)pCompress2;
            _tjGetErrorStr2 = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr>)pGetErrorStr2;
        }

        public static bool TryLoad(string path, out NativeTurboJpegApi? api)
        {
            api = null;
            if (!NativeLibrary.TryLoad(path, out var handle))
                return false;

            if (NativeLibrary.TryGetExport(handle, "tjInitCompress", out var pInit) &&
                NativeLibrary.TryGetExport(handle, "tjDestroy", out var pDestroy) &&
                NativeLibrary.TryGetExport(handle, "tjBufSize", out var pBufSize) &&
                NativeLibrary.TryGetExport(handle, "tjCompress2", out var pCompress2) &&
                NativeLibrary.TryGetExport(handle, "tjGetErrorStr2", out var pError))
            {
                api = new NativeTurboJpegApi(handle, pInit, pDestroy, pBufSize, pCompress2, pError);
                return true;
            }

            NativeLibrary.Free(handle);
            return false;
        }

        public IntPtr InitCompress() => _tjInitCompress();

        public int Destroy(IntPtr handle) => _tjDestroy(handle);

        public nuint BufSize(int width, int height, int jpegSubsamp) => _tjBufSize(width, height, jpegSubsamp);

        public int Compress2(
            IntPtr handle,
            byte* srcBuf,
            int width,
            int pitch,
            int height,
            int pixelFormat,
            ref IntPtr jpegBuf,
            ref nuint jpegSize,
            int jpegSubsamp,
            int jpegQual,
            int flags)
        {
            var outBuf = (byte*)jpegBuf;
            var outSize = jpegSize;
            var rc = _tjCompress2(handle, srcBuf, width, pitch, height, pixelFormat,
                &outBuf, &outSize, jpegSubsamp, jpegQual, flags);
            jpegBuf = (IntPtr)outBuf;
            jpegSize = outSize;
            return rc;
        }

        public string GetErrorStr(IntPtr handle) =>
            Marshal.PtrToStringAnsi(_tjGetErrorStr2(handle)) ?? "unknown TurboJPEG error";

        public void Dispose()
        {
            if (_libHandle == IntPtr.Zero) return;
            NativeLibrary.Free(_libHandle);
            _libHandle = IntPtr.Zero;
        }
    }
}
