using System.Runtime.InteropServices;

namespace IPGS.RemoteControl.ArmDrmAgent.Interop;

/// <summary>
/// P/Invoke và struct ABI chuẩn <c>aarch64</c> (LP64) cho Linux evdev (<c>/dev/input/event*</c>).
/// Kích thước <see cref="InputEvent"/> = 24 bytes, <see cref="InputAbsInfo"/> = 24 bytes.
/// </summary>
internal static class LinuxInputInterop
{
    private const string LibC = "libc";

    public const ushort EV_SYN = 0x00;
    public const ushort EV_KEY = 0x01;
    public const ushort EV_ABS = 0x03;

    public const ushort SYN_REPORT = 0x00;
    public const ushort BTN_TOUCH  = 0x14A;

    public const ushort ABS_MT_TOUCH_MAJOR = 0x30;
    public const ushort ABS_MT_WIDTH_MAJOR = 0x32;
    public const ushort ABS_MT_POSITION_X  = 0x35;
    public const ushort ABS_MT_POSITION_Y  = 0x36;
    public const ushort ABS_MT_TRACKING_ID = 0x39;

    /// <summary><c>_IOR('E', 0x40 + abs, struct input_absinfo)</c> trên aarch64 LP64.</summary>
    public static ulong Eviocgabs(int absCode) => 0x80184540UL + (uint)absCode;

    /// <summary><c>_IOC(_IOC_READ, 'E', 0x20 + ev, len)</c> đọc bitmask capability evdev.</summary>
    public static ulong Eviocgbit(int evType, int len) =>
        0x80004500UL | ((uint)len << 16) | (uint)(0x20 + evType);

    /// <summary><c>struct input_event</c> trên Linux aarch64 LP64 (24 bytes).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct InputEvent
    {
        public long TvSec;
        public long TvUsec;
        public ushort Type;
        public ushort Code;
        public int Value;
    }

    /// <summary><c>struct input_absinfo</c> trên Linux aarch64 LP64 (24 bytes).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct InputAbsInfo
    {
        public int Value;
        public int Minimum;
        public int Maximum;
        public int Fuzz;
        public int Flat;
        public int Resolution;
    }

    [DllImport(LibC, EntryPoint = "ioctl", SetLastError = true)]
    public static extern int IoctlAbsInfo(int fd, ulong request, out InputAbsInfo absInfo);

    [DllImport(LibC, EntryPoint = "ioctl", SetLastError = true)]
    public static extern unsafe int IoctlBytes(int fd, ulong request, byte* buffer);

    [DllImport(LibC, EntryPoint = "write", SetLastError = true)]
    public static extern unsafe nint Write(int fd, void* buf, nuint count);

    public static bool HasBit(ReadOnlySpan<byte> mask, int bit)
    {
        var byteIdx = bit >> 3;
        return byteIdx >= 0 && byteIdx < mask.Length && (mask[byteIdx] & (1 << (bit & 7))) != 0;
    }
}
