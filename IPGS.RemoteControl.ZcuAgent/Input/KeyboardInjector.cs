using IPGS.RemoteControl.ZcuAgent.Interop;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IPGS.RemoteControl.ZcuAgent.Input;

/// <summary>
/// Injects synthetic keyboard events into the X11 session via the XTest extension.
/// Uses a separate display connection from the capturer and mouse injector to avoid
/// X11 lock contention. See TDD §17.4.
/// <para>
/// GOTCHA: XFlush must be called after XTestFakeKeyEvent — same requirement as
/// XTestFakeButtonEvent — or the event is silently dropped by the X server.
/// </para>
/// <para>
/// GOTCHA: XKeysymToKeycode returning 0 is NOT an error; it means the keysym has no
/// physical key on the current keyboard layout. Log warning + skip, do NOT throw.
/// </para>
/// <para>
/// Stuck-key mitigation: all keys currently pressed are tracked in <see cref="_downKeys"/>.
/// Call <see cref="ReleaseAllKeys"/> on session end (disconnect / BYE / timeout / exception)
/// so the ZCU desktop does not see permanently pressed modifier keys. TDD §17.4.
/// </para>
/// </summary>
internal sealed class KeyboardInjector : IKeyboardInjector
{
    private readonly ILogger<KeyboardInjector> _logger;
    private readonly IOptions<AgentOptions>? _options;
    private IntPtr   _display = IntPtr.Zero;
    private bool     _initialized;
    private bool     _disposed;
    private readonly object _lock = new();

    /// <summary>
    /// Set of X11 keysyms currently in the "pressed" state — updated by SendKey.
    /// Used by ReleaseAllKeys to synthesize a release event for every stuck key.
    /// Protected by _lock for multi-client concurrent access.
    /// </summary>
    private readonly HashSet<uint> _downKeys = new();

    /// <summary>Keycode vật lý đang giữ (scan mode) — nhả hết khi kết thúc session.</summary>
    private readonly HashSet<byte> _downRawKeys = new();

    public KeyboardInjector(ILogger<KeyboardInjector> logger, IOptions<AgentOptions>? options = null)
    {
        _logger = logger;
        _options = options;
    }

    // ── IKeyboardInjector ─────────────────────────────────────────────────

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_initialized) return;

        // Separate display connection — capturer already called XInitThreads() globally.
        var preferred = _options?.Value?.Display;
        var (handle, resolved) = X11DisplayResolver.OpenAvailableDisplay(preferred, _logger);
        _display = handle;

        _logger.LogInformation("KeyboardInjector: XTest display '{Display}' opened for keyboard injection", resolved);
        _initialized = true;
    }

    /// <summary>
    /// Inject a key press (<paramref name="isDown"/>=true) or release (false) for the
    /// given X11 <paramref name="keysym"/>. Tracks pressed state for stuck-key protection.
    /// </summary>
    public void SendKey(uint keysym, bool isDown)
    {
        if (!_initialized || _disposed) return;

        lock (_lock)
        {
            if (!_initialized || _disposed) return;

            // XKeysymToKeycode returns 0 when the keysym has no physical key on the
            // current keyboard layout — this is NOT an error, just skip gracefully.
            var keycode = X11.XKeysymToKeycode(_display, keysym);
            if (keycode == 0)
            {
                _logger.LogWarning(
                    "KeyboardInjector: keysym 0x{Keysym:X} không map được keycode trên keymap hiện tại — bỏ qua",
                    keysym);
                return;
            }

            // Track pressed state BEFORE sending so ReleaseAllKeys stays consistent
            // even if XTest fails (rare, but defensive).
            if (isDown)
                _downKeys.Add(keysym);
            else
                _downKeys.Remove(keysym);

            XTest.XTestFakeKeyEvent(_display, keycode, isDown, 0);
            X11.XFlush(_display);
        }
    }

    /// <summary>Physical key injection (scan mode): keycode dùng thẳng, layout ZCU tự dịch ra ký tự.</summary>
    public void SendRawKey(byte keycode, bool isDown)
    {
        if (!_initialized || _disposed || keycode < 8) return;

        lock (_lock)
        {
            if (!_initialized || _disposed || keycode < 8) return;

            if (isDown) _downRawKeys.Add(keycode); else _downRawKeys.Remove(keycode);

            XTest.XTestFakeKeyEvent(_display, keycode, isDown, 0);
            X11.XFlush(_display);
        }
    }

    /// <summary>
    /// Release every key that is currently tracked as pressed.
    /// Called on session end (disconnect / BYE / timeout / exception) to prevent
    /// "stuck modifier keys" (Shift, Ctrl, Alt, …) on the ZCU desktop. TDD §17.4.
    /// </summary>
    public void ReleaseAllKeys()
    {
        if (!_initialized || _disposed) return;

        lock (_lock)
        {
            if (!_initialized || _disposed || (_downKeys.Count == 0 && _downRawKeys.Count == 0)) return;

            _logger.LogInformation(
                "KeyboardInjector: releasing {Count} stuck key(s) on session end",
                _downKeys.Count + _downRawKeys.Count);

            foreach (var kc in _downRawKeys.ToArray())
                XTest.XTestFakeKeyEvent(_display, kc, isPress: false, delay: 0);
            _downRawKeys.Clear();

            // Snapshot the set before iterating because SendKey modifies _downKeys.
            var stuck = _downKeys.ToArray();
            foreach (var keysym in stuck)
            {
                var keycode = X11.XKeysymToKeycode(_display, keysym);
                if (keycode == 0) continue;   // keysym no longer mappable — just discard

                XTest.XTestFakeKeyEvent(_display, keycode, isPress: false, delay: 0);
            }

            // One flush + sync covers all release events — saves round-trips.
            X11.XFlush(_display);
            X11.XSync(_display, false);

            _downKeys.Clear();
        }
    }

    // ── IDisposable ───────────────────────────────────────────────────────

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        // Best-effort release before closing display (display still open here).
        if (_initialized && (_downKeys.Count > 0 || _downRawKeys.Count > 0))
            ReleaseAllKeys();

        if (_display != IntPtr.Zero)
        {
            X11.XCloseDisplay(_display);
            _display = IntPtr.Zero;
        }
    }
}
