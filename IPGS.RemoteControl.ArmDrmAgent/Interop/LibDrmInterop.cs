using System.Runtime.InteropServices;

namespace IPGS.RemoteControl.ArmDrmAgent.Interop;

/// <summary>
/// P/Invoke và cấu trúc ABI chuẩn <c>aarch64</c> (LP64) cho <c>libdrm.so.2</c> và các syscall DMA-BUF / mmap.
/// Không bao giờ gọi trên Windows khi unit test (chỉ dùng struct/constants hoặc chạy thật trên Linux ARM64).
/// </summary>
internal static unsafe class LibDrmInterop
{
    private const string LibDrm = "libdrm.so.2";
    private const string LibC   = "libc";

    // ── Open / mmap / DMA-BUF constants (aarch64 asm-generic) ────────────
    public const int O_RDONLY  = 0;
    public const int O_WRONLY  = 1;
    public const int O_RDWR    = 2;
    public const int O_NONBLOCK = 0x800;
    public const int O_CLOEXEC = 0x80000;

    public const int PROT_READ  = 1;
    public const int MAP_SHARED = 1;
    public static readonly IntPtr MAP_FAILED = new(-1);

    public const uint  DRM_CLOEXEC = 0x80000;
    public const ulong DRM_CLIENT_CAP_UNIVERSAL_PLANES = 2;
    public const ulong DRM_CLIENT_CAP_ATOMIC           = 3;

    public const uint  DRM_MODE_OBJECT_PLANE = 0xEEEEEEEEu;

    /// <summary><c>_IOW('b', 0, struct dma_buf_sync)</c> trên Linux aarch64/x86_64 = 0x40086200.</summary>
    public const ulong DMA_BUF_IOCTL_SYNC = 0x40086200UL;
    public const ulong DMA_BUF_SYNC_READ  = 1UL << 0;
    public const ulong DMA_BUF_SYNC_WRITE = 1UL << 1;
    public const ulong DMA_BUF_SYNC_START = 0UL << 2;
    public const ulong DMA_BUF_SYNC_END   = 1UL << 2;

    public const int DRM_MODE_CONNECTED = 1;

    // ── DRM FourCC codes ──────────────────────────────────────────────────
    public const uint DRM_FORMAT_ARGB8888 = 0x34325241; // 'AR24' -> LE [B, G, R, A]
    public const uint DRM_FORMAT_XRGB8888 = 0x34325258; // 'XR24' -> LE [B, G, R, X]
    public const uint DRM_FORMAT_ABGR8888 = 0x34324241; // 'AB24' -> LE [R, G, B, A]
    public const uint DRM_FORMAT_XBGR8888 = 0x34324258; // 'XB24' -> LE [R, G, B, X]
    public const uint DRM_FORMAT_RGB565   = 0x36314752; // 'RG16' -> 16-bit RGB565
    public const uint DRM_FORMAT_NV12     = 0x3231564E; // 'NV12' -> Y full-res + interleaved [U, V] 2x2
    public const uint DRM_FORMAT_NV21     = 0x3132564E; // 'NV21' -> Y full-res + interleaved [V, U] 2x2

    // ── Structs (LP64 aarch64 layout) ─────────────────────────────────────

    [StructLayout(LayoutKind.Sequential)]
    public struct DmaBufSync
    {
        public ulong Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModeRes
    {
        public int CountFbs;
        public IntPtr Fbs;
        public int CountCrtcs;
        public IntPtr Crtcs;
        public int CountConnectors;
        public IntPtr Connectors;
        public int CountEncoders;
        public IntPtr Encoders;
        public uint MinWidth;
        public uint MaxWidth;
        public uint MinHeight;
        public uint MaxHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModeModeInfo
    {
        public uint Clock;
        public ushort HDisplay, HSyncStart, HSyncEnd, HTotal, HSkew;
        public ushort VDisplay, VSyncStart, VSyncEnd, VTotal, VScan;
        public uint VRefresh;
        public uint Flags;
        public uint Type;
        public fixed byte Name[32];
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModeConnector
    {
        public uint ConnectorId;
        public uint EncoderId;
        public uint ConnectorType;
        public uint ConnectorTypeId;
        public int Connection;
        public uint MmWidth;
        public uint MmHeight;
        public int Subpixel;
        public int CountModes;
        public IntPtr Modes;
        public int CountProps;
        public IntPtr Props;
        public IntPtr PropValues;
        public int CountEncoders;
        public IntPtr Encoders;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModeEncoder
    {
        public uint EncoderId;
        public uint EncoderType;
        public uint CrtcId;
        public uint PossibleCrtcs;
        public uint PossibleClones;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModeCrtc
    {
        public uint CrtcId;
        public uint BufferId;
        public uint X;
        public uint Y;
        public uint Width;
        public uint Height;
        public int ModeValid;
        public DrmModeModeInfo Mode;
        public int GammaSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModePlaneRes
    {
        public uint CountPlanes;
        public IntPtr Planes;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModePlane
    {
        public uint CountFormats;
        public IntPtr Formats;
        public uint PlaneId;
        public uint CrtcId;
        public uint FbId;
        public uint CrtcX;
        public uint CrtcY;
        public uint X;
        public uint Y;
        public uint PossibleCrtcs;
        public uint GammaSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModeFB
    {
        public uint FbId;
        public uint Width;
        public uint Height;
        public uint Pitch;
        public uint Bpp;
        public uint Depth;
        public uint Handle;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModeFB2
    {
        public uint FbId;
        public uint Width;
        public uint Height;
        public uint PixelFormat;
        public ulong Modifier;
        // libdrm xf86drmMode.h đặt uint32_t flags (vd: DRM_MODE_FB_MODIFIERS = 0x2) ngay sau modifier (offset 24)
        public uint Flags;
        public fixed uint Handles[4];
        public fixed uint Pitches[4];
        public fixed uint Offsets[4];
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModeObjProps
    {
        public uint CountProps;
        public IntPtr Props;
        public IntPtr PropValues;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModePropRes
    {
        public uint PropId;
        public uint Flags;
        public fixed byte Name[32];
        public int CountValues;
        public IntPtr Values;
        public int CountEnums;
        public IntPtr Enums;
        public int CountBlobs;
        public IntPtr BlobIds;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DrmModePropEnum
    {
        public ulong Value;
        public fixed byte Name[32];
    }

    // ── libc P/Invoke ─────────────────────────────────────────────────────

    [DllImport(LibC, EntryPoint = "open", SetLastError = true, CharSet = CharSet.Ansi)]
    public static extern int Open(string pathname, int flags);

    [DllImport(LibC, EntryPoint = "close", SetLastError = true)]
    public static extern int Close(int fd);

    [DllImport(LibC, EntryPoint = "mmap", SetLastError = true)]
    public static extern IntPtr Mmap(IntPtr addr, nuint length, int prot, int flags, int fd, nint offset);

    [DllImport(LibC, EntryPoint = "munmap", SetLastError = true)]
    public static extern int Munmap(IntPtr addr, nuint length);

    [DllImport(LibC, EntryPoint = "ioctl", SetLastError = true)]
    public static extern int IoctlDmaBufSync(int fd, ulong request, ref DmaBufSync arg);

    // ── libdrm.so.2 P/Invoke ──────────────────────────────────────────────

    [DllImport(LibDrm, EntryPoint = "drmSetClientCap")]
    public static extern int DrmSetClientCap(int fd, ulong capability, ulong value);

    [DllImport(LibDrm, EntryPoint = "drmModeGetResources")]
    public static extern IntPtr DrmModeGetResources(int fd);

    [DllImport(LibDrm, EntryPoint = "drmModeFreeResources")]
    public static extern void DrmModeFreeResources(IntPtr ptr);

    [DllImport(LibDrm, EntryPoint = "drmModeGetConnector")]
    public static extern IntPtr DrmModeGetConnector(int fd, uint connectorId);

    [DllImport(LibDrm, EntryPoint = "drmModeFreeConnector")]
    public static extern void DrmModeFreeConnector(IntPtr ptr);

    [DllImport(LibDrm, EntryPoint = "drmModeGetEncoder")]
    public static extern IntPtr DrmModeGetEncoder(int fd, uint encoderId);

    [DllImport(LibDrm, EntryPoint = "drmModeFreeEncoder")]
    public static extern void DrmModeFreeEncoder(IntPtr ptr);

    [DllImport(LibDrm, EntryPoint = "drmModeGetCrtc")]
    public static extern IntPtr DrmModeGetCrtc(int fd, uint crtcId);

    [DllImport(LibDrm, EntryPoint = "drmModeFreeCrtc")]
    public static extern void DrmModeFreeCrtc(IntPtr ptr);

    [DllImport(LibDrm, EntryPoint = "drmModeGetPlaneResources")]
    public static extern IntPtr DrmModeGetPlaneResources(int fd);

    [DllImport(LibDrm, EntryPoint = "drmModeFreePlaneResources")]
    public static extern void DrmModeFreePlaneResources(IntPtr ptr);

    [DllImport(LibDrm, EntryPoint = "drmModeGetPlane")]
    public static extern IntPtr DrmModeGetPlane(int fd, uint planeId);

    [DllImport(LibDrm, EntryPoint = "drmModeFreePlane")]
    public static extern void DrmModeFreePlane(IntPtr ptr);

    [DllImport(LibDrm, EntryPoint = "drmModeGetFB")]
    public static extern IntPtr DrmModeGetFB(int fd, uint bufferId);

    [DllImport(LibDrm, EntryPoint = "drmModeFreeFB")]
    public static extern void DrmModeFreeFB(IntPtr ptr);

    [DllImport(LibDrm, EntryPoint = "drmModeGetFB2")]
    public static extern IntPtr DrmModeGetFB2(int fd, uint bufferId);

    [DllImport(LibDrm, EntryPoint = "drmModeFreeFB2")]
    public static extern void DrmModeFreeFB2(IntPtr ptr);

    [DllImport(LibDrm, EntryPoint = "drmPrimeHandleToFD")]
    public static extern int DrmPrimeHandleToFD(int fd, uint handle, uint flags, out int primeFd);

    [DllImport(LibDrm, EntryPoint = "drmCloseBufferHandle")]
    public static extern int DrmCloseBufferHandle(int fd, uint handle);

    [DllImport(LibDrm, EntryPoint = "drmModeObjectGetProperties")]
    public static extern IntPtr DrmModeObjectGetProperties(int fd, uint objectId, uint objectType);

    [DllImport(LibDrm, EntryPoint = "drmModeFreeObjectProperties")]
    public static extern void DrmModeFreeObjectProperties(IntPtr ptr);

    [DllImport(LibDrm, EntryPoint = "drmModeGetProperty")]
    public static extern IntPtr DrmModeGetProperty(int fd, uint propertyId);

    [DllImport(LibDrm, EntryPoint = "drmModeFreeProperty")]
    public static extern void DrmModeFreeProperty(IntPtr ptr);

    /// <summary>Đọc chuỗi ASCII null-terminated từ buffer cố định (vd: <c>char name[32]</c> trong libdrm).</summary>
    public static string ReadFixedAsciiName(byte* ptr, int maxLen = 32)
    {
        if (ptr is null || maxLen <= 0) return string.Empty;
        var len = 0;
        while (len < maxLen && ptr[len] != 0) len++;
        return len == 0 ? string.Empty : System.Text.Encoding.ASCII.GetString(ptr, len);
    }

    /// <summary>Đọc tên chuẩn theo kiểu connector của DRM (vd: <c>DSI-1</c>, <c>HDMI-A-1</c>).</summary>
    public static string FormatConnectorName(uint connectorType, uint connectorTypeId)
    {
        var prefix = connectorType switch
        {
            1  => "VGA",
            2  => "DVI-I",
            3  => "DVI-D",
            4  => "DVI-A",
            5  => "Composite",
            6  => "SVIDEO",
            7  => "LVDS",
            8  => "Component",
            9  => "9PinDIN",
            10 => "DP",
            11 => "HDMI-A",
            12 => "HDMI-B",
            13 => "TV",
            14 => "eDP",
            15 => "Virtual",
            16 => "DSI",
            17 => "DPI",
            18 => "Writeback",
            19 => "SPI",
            20 => "USB",
            _  => "Unknown",
        };
        return $"{prefix}-{connectorTypeId}";
    }
}
