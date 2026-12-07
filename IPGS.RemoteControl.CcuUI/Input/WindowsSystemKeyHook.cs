using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia.Input;

namespace IPGS.RemoteControl.CcuUI.Input;

/// <summary>
/// Cài đặt hook bàn phím cấp thấp (<c>WH_KEYBOARD_LL</c>) trên Windows để chặn các phím hệ thống
/// (<c>Win</c>, <c>Win+R</c>, <c>Win+E</c>, <c>Win+D</c>..., <c>Alt+Tab</c>, <c>Alt+Esc</c>, <c>Ctrl+Esc</c>)
/// không cho Windows cục bộ xử lý khi người dùng đang thao tác trên màn hình remote, đồng thời
/// chuyển tiếp chúng sang máy đích.
/// </summary>
internal sealed class WindowsSystemKeyHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private const uint LLKHF_EXTENDED = 0x01;
    private const uint LLKHF_INJECTED = 0x10;
    private const uint LLKHF_ALTDOWN = 0x20;
    private const uint LLKHF_UP = 0x80;

    internal const uint VK_BACK = 0x08;
    internal const uint VK_TAB = 0x09;
    internal const uint VK_RETURN = 0x0D;
    internal const uint VK_SHIFT = 0x10;
    internal const uint VK_CONTROL = 0x11;
    internal const uint VK_MENU = 0x12;
    internal const uint VK_PAUSE = 0x13;
    internal const uint VK_CAPITAL = 0x14;
    internal const uint VK_ESCAPE = 0x1B;
    internal const uint VK_SPACE = 0x20;
    internal const uint VK_PRIOR = 0x21;
    internal const uint VK_NEXT = 0x22;
    internal const uint VK_END = 0x23;
    internal const uint VK_HOME = 0x24;
    internal const uint VK_LEFT = 0x25;
    internal const uint VK_UP = 0x26;
    internal const uint VK_RIGHT = 0x27;
    internal const uint VK_DOWN = 0x28;
    internal const uint VK_SNAPSHOT = 0x2C;
    internal const uint VK_INSERT = 0x2D;
    internal const uint VK_DELETE = 0x2E;
    internal const uint VK_LWIN = 0x5B;
    internal const uint VK_RWIN = 0x5C;
    internal const uint VK_APPS = 0x5D;
    internal const uint VK_MULTIPLY = 0x6A;
    internal const uint VK_ADD = 0x6B;
    internal const uint VK_SUBTRACT = 0x6D;
    internal const uint VK_DECIMAL = 0x6E;
    internal const uint VK_DIVIDE = 0x6F;
    internal const uint VK_NUMLOCK = 0x90;
    internal const uint VK_SCROLL = 0x91;
    internal const uint VK_LSHIFT = 0xA0;
    internal const uint VK_RSHIFT = 0xA1;
    internal const uint VK_LCONTROL = 0xA2;
    internal const uint VK_RCONTROL = 0xA3;
    internal const uint VK_LMENU = 0xA4;
    internal const uint VK_RMENU = 0xA5;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    private readonly Action<Key, PhysicalKey, bool> _onInterceptedKey;
    private readonly LowLevelKeyboardProc _proc;
    private readonly HashSet<uint> _interceptedComboVks = new();
    private IntPtr _hookId;
    private bool _disposed;
    private bool _isCapturing;
    private bool _lWinDown;
    private bool _rWinDown;

    public bool IsHookInstalled => _hookId != IntPtr.Zero && !_disposed;

    public IntPtr HostWindowHandle { get; set; }

    internal static bool IsForegroundWindowMatch(IntPtr hostHwnd, IntPtr foregroundHwnd) =>
        hostHwnd == IntPtr.Zero || hostHwnd == foregroundHwnd;

    public bool IsCapturing
    {
        get => _isCapturing;
        set
        {
            if (_isCapturing == value) return;
            _isCapturing = value;
            if (!value)
                ResetHeldKeyState();
        }
    }

    private void ResetHeldKeyState()
    {
        _lWinDown = false;
        _rWinDown = false;
        _interceptedComboVks.Clear();
    }

    public WindowsSystemKeyHook(Action<Key, PhysicalKey, bool> onInterceptedKey, bool installHook = true)
    {
        _onInterceptedKey = onInterceptedKey;
        _proc = HookCallback;

        if (installHook && OperatingSystem.IsWindows())
        {
            using var curProcess = Process.GetCurrentProcess();
            using var curModule = curProcess.MainModule;
            IntPtr hMod = curModule is not null ? GetModuleHandle(curModule.ModuleName) : IntPtr.Zero;
            _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, hMod, 0);
            if (_hookId == IntPtr.Zero && hMod != IntPtr.Zero)
                _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, IntPtr.Zero, 0);
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _isCapturing && !_disposed)
        {
            if (HostWindowHandle != IntPtr.Zero && !IsForegroundWindowMatch(HostWindowHandle, GetForegroundWindow()))
            {
                ResetHeldKeyState();
                return CallNextHookEx(_hookId, nCode, wParam, lParam);
            }

            int msg = wParam.ToInt32();
            bool isKeyMsg = msg is WM_KEYDOWN or WM_KEYUP or WM_SYSKEYDOWN or WM_SYSKEYUP;
            if (isKeyMsg)
            {
                var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                if ((info.flags & LLKHF_INJECTED) == 0)
                {
                    bool isDown = (info.flags & LLKHF_UP) == 0;
                    bool isExtended = (info.flags & LLKHF_EXTENDED) != 0;
                    bool altDown = (info.flags & LLKHF_ALTDOWN) != 0;
                    bool ctrlDown = (GetAsyncKeyState((int)VK_CONTROL) & 0x8000) != 0;

                    if (ProcessKeyEvent(info.vkCode, isDown, isExtended, altDown, ctrlDown, out var key, out var physicalKey))
                    {
                        _onInterceptedKey(key, physicalKey, isDown);
                        return (IntPtr)1;
                    }
                }
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    /// <summary>
    /// Quyết định xem sự kiện phím Win32 có cần chặn ở hook cấp thấp và chuyển tiếp sang máy đích hay không.
    /// Chặn phím Win (trái/phải), tổ hợp Alt+Tab, Alt/Ctrl+Esc, và mọi phím bấm trong lúc Win đang được giữ
    /// (Win+R, Win+E, Win+D...) để Windows cục bộ không ăn mất phím thành hotkey hệ thống.
    /// </summary>
    internal bool ProcessKeyEvent(
        uint vkCode,
        bool isDown,
        bool isExtended,
        bool altDown,
        bool ctrlDown,
        out Key key,
        out PhysicalKey physicalKey)
    {
        if (vkCode == VK_LWIN)
        {
            _lWinDown = isDown;
            key = Key.LWin;
            physicalKey = PhysicalKey.MetaLeft;
            return true;
        }

        if (vkCode == VK_RWIN)
        {
            _rWinDown = isDown;
            key = Key.RWin;
            physicalKey = PhysicalKey.MetaRight;
            return true;
        }

        if (vkCode == VK_TAB && altDown)
        {
            TrackComboVk(vkCode, isDown);
            key = Key.Tab;
            physicalKey = PhysicalKey.Tab;
            return true;
        }

        if (vkCode == VK_ESCAPE && (altDown || ctrlDown))
        {
            TrackComboVk(vkCode, isDown);
            key = Key.Escape;
            physicalKey = PhysicalKey.Escape;
            return true;
        }

        // Bất kỳ phím nào bấm khi đang giữ Win (Win+R, Win+E, Win+D, Win+Tab...),
        // hoặc phím nhả của một tổ hợp vừa bị chặn lúc nhấn xuống.
        bool isWinHeld = _lWinDown || _rWinDown;
        bool wasInterceptedComboUp = !isDown && _interceptedComboVks.Contains(vkCode);
        if ((isWinHeld || wasInterceptedComboUp) && TryMapVirtualKey(vkCode, isExtended, out key, out physicalKey))
        {
            TrackComboVk(vkCode, isDown);
            return true;
        }

        key = Key.None;
        physicalKey = PhysicalKey.None;
        return false;
    }

    private void TrackComboVk(uint vkCode, bool isDown)
    {
        if (isDown)
            _interceptedComboVks.Add(vkCode);
        else
            _interceptedComboVks.Remove(vkCode);
    }

    internal static bool TryMapVirtualKey(uint vkCode, bool isExtended, out Key key, out PhysicalKey physicalKey)
    {
        // Chữ cái A..Z (0x41..0x5A)
        if (vkCode is >= 0x41 and <= 0x5A)
        {
            int offset = (int)(vkCode - 0x41);
            key = Key.A + offset;
            physicalKey = PhysicalKey.A + offset;
            return true;
        }

        // Số 0..9 (0x30..0x39)
        if (vkCode is >= 0x30 and <= 0x39)
        {
            int offset = (int)(vkCode - 0x30);
            key = Key.D0 + offset;
            physicalKey = offset == 0 ? PhysicalKey.Digit0 : PhysicalKey.Digit1 + (offset - 1);
            return true;
        }

        // Phím chức năng F1..F12 (0x70..0x7B)
        if (vkCode is >= 0x70 and <= 0x7B)
        {
            int offset = (int)(vkCode - 0x70);
            key = Key.F1 + offset;
            physicalKey = PhysicalKey.F1 + offset;
            return true;
        }

        // Numpad 0..9 (0x60..0x69)
        if (vkCode is >= 0x60 and <= 0x69)
        {
            int offset = (int)(vkCode - 0x60);
            key = Key.NumPad0 + offset;
            physicalKey = offset == 0 ? PhysicalKey.NumPad0 : PhysicalKey.NumPad1 + (offset - 1);
            return true;
        }

        switch (vkCode)
        {
            case VK_BACK:     key = Key.Back;     physicalKey = PhysicalKey.Backspace;   return true;
            case VK_TAB:      key = Key.Tab;      physicalKey = PhysicalKey.Tab;         return true;
            case VK_RETURN:
                key = isExtended ? Key.Enter : Key.Return;
                physicalKey = isExtended ? PhysicalKey.NumPadEnter : PhysicalKey.Enter;
                return true;
            case VK_PAUSE:    key = Key.Pause;    physicalKey = PhysicalKey.Pause;       return true;
            case VK_CAPITAL:  key = Key.CapsLock; physicalKey = PhysicalKey.CapsLock;    return true;
            case VK_ESCAPE:   key = Key.Escape;   physicalKey = PhysicalKey.Escape;      return true;
            case VK_SPACE:    key = Key.Space;    physicalKey = PhysicalKey.Space;       return true;
            case VK_PRIOR:    key = Key.PageUp;   physicalKey = PhysicalKey.PageUp;      return true;
            case VK_NEXT:     key = Key.PageDown; physicalKey = PhysicalKey.PageDown;    return true;
            case VK_END:      key = Key.End;      physicalKey = PhysicalKey.End;         return true;
            case VK_HOME:     key = Key.Home;     physicalKey = PhysicalKey.Home;        return true;
            case VK_LEFT:     key = Key.Left;     physicalKey = PhysicalKey.ArrowLeft;   return true;
            case VK_UP:       key = Key.Up;       physicalKey = PhysicalKey.ArrowUp;     return true;
            case VK_RIGHT:    key = Key.Right;    physicalKey = PhysicalKey.ArrowRight;  return true;
            case VK_DOWN:     key = Key.Down;     physicalKey = PhysicalKey.ArrowDown;   return true;
            case VK_SNAPSHOT: key = Key.Print;    physicalKey = PhysicalKey.PrintScreen; return true;
            case VK_INSERT:   key = Key.Insert;   physicalKey = PhysicalKey.Insert;      return true;
            case VK_DELETE:   key = Key.Delete;   physicalKey = PhysicalKey.Delete;      return true;
            case VK_APPS:     key = Key.Apps;     physicalKey = PhysicalKey.ContextMenu; return true;
            case VK_MULTIPLY: key = Key.Multiply; physicalKey = PhysicalKey.NumPadMultiply; return true;
            case VK_ADD:      key = Key.Add;      physicalKey = PhysicalKey.NumPadAdd;      return true;
            case VK_SUBTRACT: key = Key.Subtract; physicalKey = PhysicalKey.NumPadSubtract; return true;
            case VK_DECIMAL:  key = Key.Decimal;  physicalKey = PhysicalKey.NumPadDecimal;  return true;
            case VK_DIVIDE:   key = Key.Divide;   physicalKey = PhysicalKey.NumPadDivide;   return true;
            case VK_NUMLOCK:  key = Key.NumLock;  physicalKey = PhysicalKey.NumLock;     return true;
            case VK_SCROLL:   key = Key.Scroll;   physicalKey = PhysicalKey.ScrollLock;  return true;
            case VK_SHIFT:
            case VK_LSHIFT:   key = Key.LeftShift;  physicalKey = PhysicalKey.ShiftLeft;    return true;
            case VK_RSHIFT:   key = Key.RightShift; physicalKey = PhysicalKey.ShiftRight;   return true;
            case VK_CONTROL:
            case VK_LCONTROL: key = Key.LeftCtrl;   physicalKey = PhysicalKey.ControlLeft;  return true;
            case VK_RCONTROL: key = Key.RightCtrl;  physicalKey = PhysicalKey.ControlRight; return true;
            case VK_MENU:
            case VK_LMENU:    key = Key.LeftAlt;    physicalKey = PhysicalKey.AltLeft;      return true;
            case VK_RMENU:    key = Key.RightAlt;   physicalKey = PhysicalKey.AltRight;     return true;
            case 0xBA:        key = Key.OemSemicolon;    physicalKey = PhysicalKey.Semicolon;    return true;
            case 0xBB:        key = Key.OemPlus;         physicalKey = PhysicalKey.Equal;        return true;
            case 0xBC:        key = Key.OemComma;        physicalKey = PhysicalKey.Comma;        return true;
            case 0xBD:        key = Key.OemMinus;        physicalKey = PhysicalKey.Minus;        return true;
            case 0xBE:        key = Key.OemPeriod;       physicalKey = PhysicalKey.Period;       return true;
            case 0xBF:        key = Key.OemQuestion;     physicalKey = PhysicalKey.Slash;        return true;
            case 0xC0:        key = Key.OemTilde;        physicalKey = PhysicalKey.Backquote;    return true;
            case 0xDB:        key = Key.OemOpenBrackets; physicalKey = PhysicalKey.BracketLeft;  return true;
            case 0xDC:        key = Key.OemPipe;         physicalKey = PhysicalKey.Backslash;    return true;
            case 0xDD:        key = Key.Oem6;            physicalKey = PhysicalKey.BracketRight; return true;
            case 0xDE:        key = Key.OemQuotes;       physicalKey = PhysicalKey.Quote;        return true;
            default:
                key = Key.None;
                physicalKey = PhysicalKey.None;
                return false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        IsCapturing = false;

        if (_hookId != IntPtr.Zero && OperatingSystem.IsWindows())
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
}
