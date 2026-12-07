using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Interactivity;
using Avalonia.Threading;
using IPGS.RemoteControl.CcuUI.Input;
using IPGS.RemoteControl.CcuUI.ViewModels;

namespace IPGS.RemoteControl.CcuUI.Views;

/// <summary>
/// UserControl that renders the incoming ZCU remote-desktop frame and
/// translates Avalonia pointer events into ZCU-space mouse commands,
/// and keyboard events into X11 keysym KEY_EVENT messages (TDD §17.5).
/// <para>
/// DataContext must be <see cref="RemoteScreenViewModel"/>; set by the parent
/// <see cref="RemoteScreenWindow"/> via inherited DataContext.
/// </para>
/// </summary>
public partial class RemoteScreenControl : UserControl
{
    public RemoteScreenControl()
    {
        InitializeComponent();

        // Register key handlers with Tunnel strategy so that Tab, Alt+F4, etc. are
        // intercepted BEFORE Avalonia's built-in focus-navigation processes them.
        // Without Tunnel, Tab would change focus between controls instead of being
        // forwarded as a keystroke to ZCU (TDD §17.5 gotcha).
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent,   OnKeyUp,   RoutingStrategies.Tunnel);

        // Release all held keys when this control loses keyboard focus to prevent
        // stuck keys on ZCU (CCU-side layer of the 2-layer protection — TDD §17).
        AddHandler(GotFocusEvent,  OnGotFocus,  RoutingStrategies.Bubble);
        AddHandler(LostFocusEvent, OnLostFocus, RoutingStrategies.Bubble);
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private static readonly Cursor HiddenCursor = new(StandardCursorType.None);
    private WindowsSystemKeyHook? _systemKeyHook;
    private Window? _hostWindow;

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        CleanupHostAndHook();

        _hostWindow = TopLevel.GetTopLevel(this) as Window;
        if (_hostWindow is not null)
        {
            _hostWindow.Activated += OnHostWindowActivationChanged;
            _hostWindow.Deactivated += OnHostWindowActivationChanged;
            _hostWindow.Closed += OnHostWindowClosed;
            _hostWindow.AddHandler(GotFocusEvent, OnHostFocusChanged, RoutingStrategies.Bubble, handledEventsToo: true);
            _hostWindow.AddHandler(LostFocusEvent, OnHostFocusChanged, RoutingStrategies.Bubble, handledEventsToo: true);
        }

        if (OperatingSystem.IsWindows() && _systemKeyHook is null)
        {
            _systemKeyHook = new WindowsSystemKeyHook(OnInterceptedSystemKey);
        }

        if (_systemKeyHook is not null)
        {
            _systemKeyHook.HostWindowHandle = _hostWindow?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        }

        if (DataContext is RemoteScreenViewModel vm)
            vm.PropertyChanged += OnVmPropertyChanged;

        UpdateSystemKeyCapture();
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RemoteScreenViewModel.IsStreaming))
        {
            void Sync()
            {
                if (_hostWindow is RemoteScreenWindow { IsActive: true } && DataContext is RemoteScreenViewModel { IsStreaming: true } && !IsTextInputFocused())
                    Focus();
                UpdateSystemKeyCapture();
            }

            if (Dispatcher.UIThread.CheckAccess())
                Sync();
            else
                Dispatcher.UIThread.Post(Sync);
        }
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e) =>
        CleanupHostAndHook();

    private void OnHostWindowClosed(object? sender, EventArgs e) =>
        CleanupHostAndHook();

    private void CleanupHostAndHook()
    {
        if (DataContext is RemoteScreenViewModel vm)
            vm.PropertyChanged -= OnVmPropertyChanged;
        if (_hostWindow is not null)
        {
            _hostWindow.Activated -= OnHostWindowActivationChanged;
            _hostWindow.Deactivated -= OnHostWindowActivationChanged;
            _hostWindow.Closed -= OnHostWindowClosed;
            _hostWindow.RemoveHandler(GotFocusEvent, OnHostFocusChanged);
            _hostWindow.RemoveHandler(LostFocusEvent, OnHostFocusChanged);
            _hostWindow = null;
        }

        if (_systemKeyHook is not null)
        {
            _systemKeyHook.HostWindowHandle = IntPtr.Zero;
            _systemKeyHook.Dispose();
            _systemKeyHook = null;
        }
    }

    private void OnHostWindowActivationChanged(object? sender, EventArgs e)
    {
        if (_hostWindow is RemoteScreenWindow { IsActive: true } && !IsTextInputFocused())
        {
            Focus();
            Dispatcher.UIThread.Post(UpdateSystemKeyCapture);
        }
        UpdateSystemKeyCapture();
        if (_hostWindow is { IsActive: false } && DataContext is RemoteScreenViewModel vm)
            vm.ReleaseAllDownKeys();
    }

    private void OnGotFocus(object? sender, RoutedEventArgs e) => UpdateSystemKeyCapture();

    private void OnHostFocusChanged(object? sender, RoutedEventArgs e) => UpdateSystemKeyCapture();

    private bool IsTextInputFocused() => _hostWindow?.FocusManager?.GetFocusedElement() is TextBox;

    private void UpdateSystemKeyCapture()
    {
        var vm = DataContext as RemoteScreenViewModel;
        bool isStreaming = vm?.IsStreaming == true;
        RemoteImage.Cursor = ShouldHideLocalCursor(isStreaming, vm?.Client.ServerName)
            ? HiddenCursor
            : null;

        if (_systemKeyHook is null) return;
        if (_systemKeyHook.HostWindowHandle == IntPtr.Zero && _hostWindow is not null)
        {
            _systemKeyHook.HostWindowHandle = _hostWindow.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        }
        bool winActive = _hostWindow?.IsActive ?? false;
        bool isSingleWindow = _hostWindow is RemoteScreenWindow;
        bool isControlActive = IsEffectivelyVisible && (isSingleWindow || IsKeyboardFocusWithin);
        _systemKeyHook.IsCapturing = ShouldCaptureSystemKeys(isStreaming, winActive, IsTextInputFocused(), isControlActive);
    }

    public static bool ShouldCaptureSystemKeys(bool isStreaming, bool windowActive, bool isTextInputFocused) =>
        ShouldCaptureSystemKeys(isStreaming, windowActive, isTextInputFocused, isControlActive: true);

    public static bool ShouldCaptureSystemKeys(bool isStreaming, bool windowActive, bool isTextInputFocused, bool isControlActive) =>
        isStreaming && windowActive && !isTextInputFocused && isControlActive;

    public static bool ShouldSwallowWinKey(bool isHookInstalled, bool isCapturing, Key key) =>
        isHookInstalled && isCapturing && key is Key.LWin or Key.RWin;

    public static bool ShouldHideLocalCursor(bool isStreaming, string? serverName) =>
        isStreaming &&
        !string.IsNullOrEmpty(serverName) &&
        serverName.StartsWith("WinAgent", StringComparison.OrdinalIgnoreCase);

    private void OnInterceptedSystemKey(Key key, PhysicalKey physicalKey, bool isDown)
    {
        void Dispatch()
        {
            if (DataContext is not RemoteScreenViewModel vm || !vm.IsStreaming) return;
            if (isDown)
                vm.HandleKeyDown(key, null, KeyModifiers.None, physicalKey);
            else
                vm.HandleKeyUp(key, null, KeyModifiers.None, physicalKey);
        }

        Dispatcher.UIThread.Post(Dispatch);
    }

    // ── Pointer event handlers ───────────────────────────────────────────────
    // Coordinate mapping (Avalonia control space → ZCU screen space) is
    // delegated to the ViewModel to keep it testable and in one place.

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (DataContext is not RemoteScreenViewModel vm) return;

        var pos = e.GetPosition(this);
        vm.HandleMouseMove(pos.X, pos.Y, Bounds.Width, Bounds.Height);

        // Mark handled so the move does not bubble to the local Window (drag,
        // hover-highlight on local controls, etc.) — this control owns all pointer
        // interaction inside the remote-screen area.
        e.Handled = true;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // Request keyboard focus here (not in an OnPointerPressed override) because
        // once e.Handled is set below, Avalonia will not invoke ancestor class
        // handlers for this routed event — focusing later would never run.
        Focus();
        UpdateSystemKeyCapture();
        Dispatcher.UIThread.Post(UpdateSystemKeyCapture);

        if (DataContext is not RemoteScreenViewModel vm) { e.Handled = true; return; }

        var point = e.GetCurrentPoint(this);
        var kind  = point.Properties.PointerUpdateKind;
        var pos   = point.Position;

        vm.HandleMouseButton(kind, isDown: true,
            pos.X, pos.Y, Bounds.Width, Bounds.Height);

        // Without this, the click also bubbles to the local Window/parent controls —
        // the reported "both sides receive the click" bug: the CCU side reacts to the
        // click as ordinary local UI input in addition to it being forwarded to ZCU.
        e.Handled = true;
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (DataContext is not RemoteScreenViewModel vm) { e.Handled = true; return; }

        var point = e.GetCurrentPoint(this);
        var kind  = point.Properties.PointerUpdateKind;
        var pos   = point.Position;

        vm.HandleMouseButton(kind, isDown: false,
            pos.X, pos.Y, Bounds.Width, Bounds.Height);

        e.Handled = true;
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (DataContext is RemoteScreenViewModel vm)
        {
            var pos = e.GetPosition(this);
            vm.HandleMouseWheel(e.Delta.X, e.Delta.Y, pos.X, pos.Y, Bounds.Width, Bounds.Height);
        }

        // Chặn cuộn cục bộ của cửa sổ cha — sự kiện thuộc về màn hình từ xa.
        e.Handled = true;
    }

    // ── Keyboard event handlers (Tunnel — registered in constructor) ─────────

    // Ctrl+V: nội dung clipboard máy này phải sang ZCU TRƯỚC khi phím V tới nơi, nên giữ phím V lại, đồng bộ
    // clipboard xong mới gửi cặp nhấn+nhả V. _swallowVUp nuốt sự kiện nhả V thật của người dùng (đã gửi bù).
    private bool _swallowVUp;
    private const int ClipboardApplyDelayMs = 200;  // chờ agent đặt xong clipboard (xclip)
    private const int ClipboardPullDelayMs  = 350;  // chờ ứng dụng trên ZCU copy xong rồi mới kéo về

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (ShouldSwallowWinKey(_systemKeyHook?.IsHookInstalled == true, _systemKeyHook?.IsCapturing == true, e.Key))
        {
            e.Handled = true;
            return;
        }

        if (DataContext is not RemoteScreenViewModel vm) return;

        var ctrlOnly = e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Alt);

        if (ctrlOnly && e.Key == Key.V && vm.IsStreaming)
        {
            e.Handled = true;
            if (!_swallowVUp) // bỏ qua auto-repeat khi giữ phím
            {
                _swallowVUp = true;
                _ = PasteAsync(vm, e.Key, e.KeySymbol, e.KeyModifiers, e.PhysicalKey);
            }
            return;
        }

        // Ctrl+C / Ctrl+X: sau khi ZCU copy xong, kéo clipboard của ZCU về máy này ngay (không đợi chu kỳ poll).
        if (ctrlOnly && (e.Key == Key.C || e.Key == Key.X) && vm.IsStreaming)
            _ = PullClipboardLaterAsync(vm);

        vm.HandleKeyDown(e.Key, e.KeySymbol, e.KeyModifiers, e.PhysicalKey);

        // Mark handled so Avalonia does not additionally process Tab for
        // focus-navigation or trigger menu mnemonics (TDD §17.5).
        e.Handled = true;
    }

    private async Task PasteAsync(RemoteScreenViewModel vm, Key key, string? symbol, KeyModifiers mods, PhysicalKey physical)
    {
        var sendKey = true;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                // File vừa Copy trong Explorer → gửi sang ZCU, đặt lên clipboard ZCU, rồi mới gửi phím V để dán.
                var filesOk = await TryPasteFilesAsync(vm, clipboard); // null = không phải file
                if (filesOk == false) sendKey = false;                 // lỗi → không gửi V (tránh dán nhầm nội dung cũ)
                else if (filesOk is null)
                {
                    var text = await clipboard.TryGetTextAsync();
                    if (!string.IsNullOrEmpty(text))
                    {
                        await vm.Client.SendClipboardTextAsync(text);
                        await Task.Delay(ClipboardApplyDelayMs);
                    }
                }
            }
        }
        catch { /* clipboard Windows đang bị tiến trình khác giữ — vẫn gửi phím V */ }
        finally
        {
            if (sendKey)
            {
                // Việc đồng bộ/gửi file có thể mất vài giây — lúc đó người dùng thường đã nhả Ctrl (Shift) và lệnh
                // nhả đã tới ZCU, khiến phím V bị hiểu là gõ chữ "v" (Nautilus mở ô tìm kiếm). Nếu Ctrl/Shift không
                // còn giữ, bấm bù chúng quanh phím V rồi nhả ngay.
                // Luôn giữ Ctrl (và Shift nếu có) với độ trễ tối thiểu để Xorg / Qt / GTK kịp cập nhật
                // modifier state mask trước khi nhận phím V, tránh gửi dồn trong cùng 1 micro-giây làm mất Ctrl.
                await vm.Client.SendKeyEventAsync(0xFFE3, true);
                if (mods.HasFlag(KeyModifiers.Shift))
                    await vm.Client.SendKeyEventAsync(0xFFE1, true);

                await Task.Delay(100);

                vm.HandleKeyDown(key, symbol, mods, physical);
                await Task.Delay(100);
                vm.HandleKeyUp(key, symbol, mods, physical);

                await Task.Delay(100);

                if (!vm.IsShiftHeld) await vm.Client.SendKeyEventAsync(0xFFE1, false);
                if (!vm.IsCtrlHeld)  await vm.Client.SendKeyEventAsync(0xFFE3, false);
            }
        }
    }

    /// <summary>Trạng thái dán file (tiến độ/kết quả) — cửa sổ cha hiển thị trên thanh tiêu đề. null = xoá.</summary>
    public event Action<string?>? PasteStatus;

    private const int MaxPasteEntries = 5_000;

    private sealed record PasteOp(string Local, string Remote, bool IsDir);

    /// <summary>
    /// Clipboard Windows có file/thư mục? → upload lên ZCU (giữ cấu trúc thư mục), rồi đặt lên clipboard ZCU như vừa
    /// "Copy". Mỗi lần dán nằm trong một thư mục tạm riêng ".paste-xxxx" trong thư mục nhận, nên giữ NGUYÊN tên gốc
    /// và trình quản lý file ZCU tự hỏi ghi đè khi nơi dán đã có tên trùng.
    /// Trả null = clipboard không có file; true = đã chuẩn bị xong (gửi phím V); false = lỗi (không gửi V).
    /// </summary>
    private async Task<bool?> TryPasteFilesAsync(RemoteScreenViewModel vm, IClipboard clipboard)
    {
        var items = await clipboard.TryGetFilesAsync();
        var locals = items?.Select(i => i.TryGetLocalPath()).Where(p => p is not null && (File.Exists(p) || Directory.Exists(p)))
                           .Cast<string>().ToList();
        if (locals is null || locals.Count == 0) return null;

        if (vm.Client.ServerName is { } sn && !AgentSupportsFiles(sn))
        {
            PasteStatus?.Invoke("Agent cũ (<1.2) chưa hỗ trợ dán file — cập nhật qua “Cài remote”");
            return false;
        }

        try
        {
            var batch = ".paste-" + Guid.NewGuid().ToString("N")[..8];
            var ops   = new List<PasteOp>();
            var tops  = new List<string>();
            var enumOpts = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip      = FileAttributes.ReparsePoint, // không theo liên kết
                IgnoreInaccessible    = true,
            };

            foreach (var local in locals)
            {
                if (File.Exists(local))
                {
                    var remote = $"{batch}/{Path.GetFileName(local)}";
                    ops.Add(new PasteOp(local, remote, false));
                    tops.Add(remote);
                    continue;
                }

                var root = new DirectoryInfo(local.TrimEnd('\\', '/'));
                if (root.Parent is null) continue; // ổ đĩa gốc (C:\) — không hỗ trợ
                var topRemote = $"{batch}/{root.Name}";
                ops.Add(new PasteOp(root.FullName, topRemote, true));
                tops.Add(topRemote);
                foreach (var fsi in root.EnumerateFileSystemInfos("*", enumOpts))
                {
                    var rel = Path.GetRelativePath(root.FullName, fsi.FullName).Replace('\\', '/');
                    ops.Add(new PasteOp(fsi.FullName, $"{topRemote}/{rel}", fsi is DirectoryInfo));
                    if (ops.Count > MaxPasteEntries)
                        throw new InvalidOperationException($"Quá nhiều mục (> {MaxPasteEntries}) — hãy nén thành 1 file .zip rồi Copy/Dán lại");
                }
            }
            if (tops.Count == 0) return null;

            for (var i = 0; i < ops.Count; i++)
            {
                var op = ops[i];
                var idx = i;
                var label = Path.GetFileName(op.Local.TrimEnd('\\', '/'));
                if (op.IsDir)
                {
                    PasteStatus?.Invoke($"Đang tạo thư mục {label} ({idx + 1}/{ops.Count})");
                    await vm.Client.CreateRemoteDirectoryAsync(op.Remote);
                }
                else
                {
                    var progress = new Progress<(long Done, long Total)>(p =>
                        PasteStatus?.Invoke($"Đang gửi {label} ({idx + 1}/{ops.Count}) — {(p.Total <= 0 ? 0 : p.Done * 100 / p.Total)}%"));
                    await vm.Client.UploadFileAsync(op.Local, progress, op.Remote);
                }
            }
            await vm.Client.SetRemoteClipboardFilesAsync(tops);
            await Task.Delay(300); // chờ agent chiếm xong clipboard
            PasteStatus?.Invoke($"Đã gửi {tops.Count} mục — đang dán trên máy đích");
        }
        catch (Exception ex)
        {
            PasteStatus?.Invoke("Dán file lỗi: " + ex.Message);
            return false; // lỗi — PasteAsync sẽ không gửi phím V
        }
        finally
        {
            _ = Task.Delay(6000).ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Post(() => PasteStatus?.Invoke(null)));
        }

        return true;  // thành công → PasteAsync gửi phím V để ZCU dán
    }

    private static bool AgentSupportsFiles(string serverName)
    {
        var idx = serverName.LastIndexOf('/');
        return idx >= 0 && Version.TryParse(serverName[(idx + 1)..], out var v) && v >= new Version(1, 2);
    }

    private async Task PullClipboardLaterAsync(RemoteScreenViewModel vm)
    {
        await Task.Delay(ClipboardPullDelayMs);
        await vm.Client.RequestClipboardAsync();
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (ShouldSwallowWinKey(_systemKeyHook?.IsHookInstalled == true, _systemKeyHook?.IsCapturing == true, e.Key))
        {
            e.Handled = true;
            return;
        }

        if (DataContext is not RemoteScreenViewModel vm) return;

        if (e.Key == Key.V && _swallowVUp)
        {
            _swallowVUp = false;
            e.Handled = true;
            return;
        }

        vm.HandleKeyUp(e.Key, e.KeySymbol, e.KeyModifiers, e.PhysicalKey);
        e.Handled = true;
    }

    // ── LostFocus handler ────────────────────────────────────────────────────

    private void OnLostFocus(object? sender, RoutedEventArgs e)
    {
        _swallowVUp = false;
        UpdateSystemKeyCapture();
        // Release all held keys so ZCU does not get stuck keys when the user
        // alt-tabs away or clicks outside the remote screen area.
        if (DataContext is RemoteScreenViewModel vm)
            vm.ReleaseAllDownKeys();
    }
}
