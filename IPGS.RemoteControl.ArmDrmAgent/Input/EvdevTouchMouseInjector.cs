using System.Runtime.InteropServices;
using IPGS.RemoteControl.Protocol;
using IPGS.RemoteControl.ZcuAgent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static IPGS.RemoteControl.ArmDrmAgent.Interop.LibDrmInterop;
using static IPGS.RemoteControl.ArmDrmAgent.Interop.LinuxInputInterop;

namespace IPGS.RemoteControl.ArmDrmAgent.Input;

/// <summary>
/// Tiêm sự kiện chạm/kéo vào touchscreen evdev (<c>/dev/input/event0</c>, <c>goodix-ts</c>) trên board ARM64
/// khi kernel không bật <c>CONFIG_INPUT_UINPUT</c>.
/// <para>
/// Khớp chuẩn <c>GoodixTouchBackend</c> của <c>ILocker.App</c>: KHÔNG hoán đổi X/Y
/// (<c>ABS_MT_POSITION_X</c> ánh xạ ngang, <c>ABS_MT_POSITION_Y</c> ánh xạ dọc) và luôn gửi
/// <c>ABS_MT_TRACKING_ID=0</c> + <c>ABS_MT_POSITION_X/Y</c> TRƯỚC <c>BTN_TOUCH=1</c> rồi mới <c>SYN_REPORT</c>.
/// </para>
/// </summary>
internal sealed unsafe class EvdevTouchMouseInjector : IMouseInjector
{
    internal delegate void EventWriter(ReadOnlySpan<InputEvent> events);

    private const int MaxEventIndex = 16;

    private readonly IScreenCapturer _capturer;
    private readonly ILogger<EvdevTouchMouseInjector> _logger;
    private readonly EventWriter? _customWriter;
    private readonly object _lock = new();

    private int _evdevFd = -1;
    private int _absMinX;
    private int _absMaxX = 1280;
    private int _absMinY;
    private int _absMaxY = 800;

    private int _lastX;
    private int _lastY;
    private bool _isPressed;
    private bool _initialized;
    private bool _disposed;

    [ActivatorUtilitiesConstructor]
    public EvdevTouchMouseInjector(IScreenCapturer capturer, ILogger<EvdevTouchMouseInjector> logger)
    {
        _capturer = capturer;
        _logger   = logger;
    }

    internal EvdevTouchMouseInjector(
        IScreenCapturer capturer,
        ILogger<EvdevTouchMouseInjector> logger,
        EventWriter customWriter,
        int absMinX = 0,
        int absMaxX = 1280,
        int absMinY = 0,
        int absMaxY = 800)
    {
        _capturer     = capturer;
        _logger       = logger;
        _customWriter = customWriter;
        _absMinX      = absMinX;
        _absMaxX      = absMaxX;
        _absMinY      = absMinY;
        _absMaxY      = absMaxY;
        _initialized  = true;
    }

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_initialized) return;

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            _initialized = true;
            return;
        }

        for (var i = 0; i < MaxEventIndex; i++)
        {
            var path = $"/dev/input/event{i}";
            if (!File.Exists(path)) continue;

            var fd = Open(path, O_RDWR | O_NONBLOCK | O_CLOEXEC);
            if (fd < 0)
            {
                _logger.LogDebug("EvdevTouchMouseInjector: không mở được {Path} (errno={Err})", path, Marshal.GetLastWin32Error());
                continue;
            }

            if (TryProbeTouchDevice(fd, out var minX, out var maxX, out var minY, out var maxY))
            {
                _evdevFd = fd;
                _absMinX = minX;
                _absMaxX = maxX;
                _absMinY = minY;
                _absMaxY = maxY;
                _logger.LogInformation(
                    "EvdevTouchMouseInjector: đã gắn {Path} (ABS_X={MinX}..{MaxX}, ABS_Y={MinY}..{MaxY})",
                    path, minX, maxX, minY, maxY);
                _initialized = true;
                return;
            }

            Close(fd);
        }

        _logger.LogWarning("EvdevTouchMouseInjector: không tìm thấy thiết bị touchscreen evdev có BTN_TOUCH + ABS_MT_POSITION_X/Y — chuột sẽ là no-op");
        _initialized = true;
    }

    public void Move(int x, int y)
    {
        if (!_initialized || _disposed) return;

        lock (_lock)
        {
            if (!_initialized || _disposed) return;
            _lastX = x;
            _lastY = y;

            // Touchscreen chỉ gửi chuyển động khi đang chạm (kéo/vuốt); hover không gửi event.
            if (!_isPressed) return;

            var (absX, absY) = MapScreenToAbs(_lastX, _lastY);
            Span<InputEvent> events = stackalloc InputEvent[3];
            FillMoveEvents(events, absX, absY);
            WriteEvents(events);
        }
    }

    public void Button(MouseButton button, bool isDown)
    {
        if (!_initialized || _disposed) return;
        if (button != MouseButton.Left) return;

        lock (_lock)
        {
            if (!_initialized || _disposed) return;

            if (isDown)
            {
                var (absX, absY) = MapScreenToAbs(_lastX, _lastY);
                if (!_isPressed)
                {
                    _isPressed = true;
                    Span<InputEvent> events = stackalloc InputEvent[5];
                    FillPressEvents(events, absX, absY);
                    WriteEvents(events);
                }
                else
                {
                    Span<InputEvent> events = stackalloc InputEvent[3];
                    FillMoveEvents(events, absX, absY);
                    WriteEvents(events);
                }
            }
            else if (_isPressed)
            {
                _isPressed = false;
                Span<InputEvent> events = stackalloc InputEvent[3];
                FillReleaseEvents(events);
                WriteEvents(events);
            }
        }
    }

    /// <summary>Ánh xạ tuyến tính tọa độ pixel [0, screenSize-1] sang dải evdev [absMin, absMax] kèm clamp biên.</summary>
    public static int MapToAbs(int coord, int screenSize, int absMin, int absMax)
    {
        if (absMax <= absMin) return absMin;
        if (screenSize <= 1) return absMin;

        var clamped = Math.Clamp(coord, 0, screenSize - 1);
        var span = (double)(absMax - absMin);
        return absMin + (int)Math.Round(clamped * span / (screenSize - 1));
    }

    public static InputEvent[] BuildPressEvents(int absX, int absY)
    {
        var events = new InputEvent[5];
        FillPressEvents(events, absX, absY);
        return events;
    }

    public static InputEvent[] BuildMoveEvents(int absX, int absY)
    {
        var events = new InputEvent[3];
        FillMoveEvents(events, absX, absY);
        return events;
    }

    public static InputEvent[] BuildReleaseEvents()
    {
        var events = new InputEvent[3];
        FillReleaseEvents(events);
        return events;
    }

    private static void FillPressEvents(Span<InputEvent> dst, int absX, int absY)
    {
        dst[0] = new InputEvent { Type = EV_ABS, Code = ABS_MT_TRACKING_ID, Value = 0 };
        dst[1] = new InputEvent { Type = EV_ABS, Code = ABS_MT_POSITION_X,  Value = absX };
        dst[2] = new InputEvent { Type = EV_ABS, Code = ABS_MT_POSITION_Y,  Value = absY };
        dst[3] = new InputEvent { Type = EV_KEY, Code = BTN_TOUCH,          Value = 1 };
        dst[4] = new InputEvent { Type = EV_SYN, Code = SYN_REPORT,         Value = 0 };
    }

    private static void FillMoveEvents(Span<InputEvent> dst, int absX, int absY)
    {
        dst[0] = new InputEvent { Type = EV_ABS, Code = ABS_MT_POSITION_X, Value = absX };
        dst[1] = new InputEvent { Type = EV_ABS, Code = ABS_MT_POSITION_Y, Value = absY };
        dst[2] = new InputEvent { Type = EV_SYN, Code = SYN_REPORT,        Value = 0 };
    }

    private static void FillReleaseEvents(Span<InputEvent> dst)
    {
        dst[0] = new InputEvent { Type = EV_ABS, Code = ABS_MT_TRACKING_ID, Value = -1 };
        dst[1] = new InputEvent { Type = EV_KEY, Code = BTN_TOUCH,          Value = 0 };
        dst[2] = new InputEvent { Type = EV_SYN, Code = SYN_REPORT,         Value = 0 };
    }

    private (int AbsX, int AbsY) MapScreenToAbs(int x, int y)
    {
        var size = _capturer.ScreenSize;
        var w = size.Width > 0 ? size.Width : 800;
        var h = size.Height > 0 ? size.Height : 1280;
        return (MapToAbs(x, w, _absMinX, _absMaxX), MapToAbs(y, h, _absMinY, _absMaxY));
    }

    private void WriteEvents(ReadOnlySpan<InputEvent> events)
    {
        if (_customWriter is not null)
        {
            _customWriter(events);
            return;
        }

        if (_evdevFd < 0) return;
        fixed (InputEvent* p = events)
        {
            var bytes = (nuint)(events.Length * sizeof(InputEvent));
            var written = Write(_evdevFd, p, bytes);
            if (written < 0)
                _logger.LogDebug("EvdevTouchMouseInjector: write thất bại (errno={Err})", Marshal.GetLastWin32Error());
        }
    }

    private static bool TryProbeTouchDevice(int fd, out int minX, out int maxX, out int minY, out int maxY)
    {
        minX = 0; maxX = 1280; minY = 0; maxY = 800;

        byte* keyBits = stackalloc byte[96]; // đủ tới bit 767 (> BTN_TOUCH 0x14A = 330)
        byte* absBits = stackalloc byte[16]; // đủ tới bit 127 (> ABS_MT_POSITION_Y 0x36 = 54)
        new Span<byte>(keyBits, 96).Clear();
        new Span<byte>(absBits, 16).Clear();

        if (IoctlBytes(fd, Eviocgbit(EV_KEY, 96), keyBits) < 0) return false;
        if (IoctlBytes(fd, Eviocgbit(EV_ABS, 16), absBits) < 0) return false;

        var keySpan = new ReadOnlySpan<byte>(keyBits, 96);
        var absSpan = new ReadOnlySpan<byte>(absBits, 16);
        if (!HasBit(keySpan, BTN_TOUCH) || !HasBit(absSpan, ABS_MT_POSITION_X) || !HasBit(absSpan, ABS_MT_POSITION_Y))
            return false;

        if (IoctlAbsInfo(fd, Eviocgabs(ABS_MT_POSITION_X), out var absX) == 0 && absX.Maximum > absX.Minimum)
        {
            minX = absX.Minimum;
            maxX = absX.Maximum;
        }
        if (IoctlAbsInfo(fd, Eviocgabs(ABS_MT_POSITION_Y), out var absY) == 0 && absY.Maximum > absY.Minimum)
        {
            minY = absY.Minimum;
            maxY = absY.Maximum;
        }
        return true;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            if (_isPressed)
            {
                _isPressed = false;
                Span<InputEvent> events = stackalloc InputEvent[3];
                FillReleaseEvents(events);
                WriteEvents(events);
            }
            _disposed = true;
            if (_evdevFd >= 0)
            {
                Close(_evdevFd);
                _evdevFd = -1;
            }
        }
    }
}
