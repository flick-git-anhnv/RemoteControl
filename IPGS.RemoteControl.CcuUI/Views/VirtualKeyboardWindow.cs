using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using IPGS.RemoteControl.CcuClient;
using IPGS.RemoteControl.CcuUI.ViewModels;

namespace IPGS.RemoteControl.CcuUI.Views;

/// <summary>
/// Bàn phím ảo: bấm phím trên cửa sổ này để gửi phím tới máy đích (kể cả phím/tổ hợp mà bàn phím thật của
/// máy này bị hệ điều hành chặn như Win, Alt+Tab, Ctrl+Shift+Esc). Ctrl/Alt/Win/Shift là phím "dính":
/// bật lên rồi bấm phím kế tiếp để gửi tổ hợp, sau đó tự nhả.
/// </summary>
public class VirtualKeyboardWindow : Window
{
    /// <param name="Label">Chữ trên phím.</param>
    /// <param name="Keysym">X11 keysym gửi đi.</param>
    /// <param name="ShiftLabel">Chữ khi bật Shift (phím ký tự).</param>
    /// <param name="ShiftKeysym">Keysym khi bật Shift; 0 = giữ nguyên <paramref name="Keysym"/>.</param>
    /// <param name="Width">Bề rộng tính theo số phím chuẩn.</param>
    private sealed record KeyDef(string Label, uint Keysym, string? ShiftLabel = null, uint ShiftKeysym = 0, double Width = 1);

    // X11 keysym của phím bổ trợ
    private const uint KsShift = 0xFFE1, KsCtrl = 0xFFE3, KsAlt = 0xFFE9, KsWin = 0xFFEB;
    private const double KeyUnit = 46;

    private readonly RemoteControlClient _client;
    private readonly List<(Button Button, KeyDef Key)> _keys = new();
    private readonly ToggleButton _shift = MakeModifier("Shift", 2.3);
    private readonly ToggleButton _caps = MakeModifier("Caps", 1.8);
    private readonly ToggleButton _ctrl = MakeModifier("Ctrl", 1.4);
    private readonly ToggleButton _win = MakeModifier("Win", 1.4);
    private readonly ToggleButton _alt = MakeModifier("Alt", 1.4);
    private readonly TextBlock _status = new()
    {
        FontSize = 12, Foreground = Avalonia.Media.Brushes.SlateGray, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        Text = "Bấm phím để gửi tới máy đích. Ctrl / Alt / Win / Shift: bật rồi bấm phím kế tiếp để gửi tổ hợp.",
    };
    private bool _sending;
    private CancellationTokenSource? _holdRepeatCts;

    // XAML loader/designer cần constructor không tham số.
    public VirtualKeyboardWindow() : this(new RemoteControlClient(), false, _ => false) { }

    /// <param name="scanMode">Trạng thái hiện tại của chế độ "phím vật lý" (gửi vị trí phím) cho bàn phím thật.</param>
    /// <param name="trySetScanMode">Đổi chế độ phím vật lý; trả về trạng thái thực sự sau khi đổi (agent cũ có thể từ chối).</param>
    public VirtualKeyboardWindow(RemoteControlClient client, bool scanMode, Func<bool, bool> trySetScanMode)
    {
        _client = client;
        Title = "Bàn phím ảo — gửi phím tới máy đích";
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        Topmost = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var rows = new StackPanel { Spacing = 0 };

        rows.Children.Add(Row(
            K("Esc", 0xFF1B), K("F1", 0xFFBE), K("F2", 0xFFBF), K("F3", 0xFFC0), K("F4", 0xFFC1), K("F5", 0xFFC2), K("F6", 0xFFC3),
            K("F7", 0xFFC4), K("F8", 0xFFC5), K("F9", 0xFFC6), K("F10", 0xFFC7), K("F11", 0xFFC8), K("F12", 0xFFC9),
            K("PrtSc", 0xFF61, 1.2), K("Del", 0xFFFF, 1.2)));

        rows.Children.Add(Row(
            C('`', '~'), C('1', '!'), C('2', '@'), C('3', '#'), C('4', '$'), C('5', '%'), C('6', '^'), C('7', '&'),
            C('8', '*'), C('9', '('), C('0', ')'), C('-', '_'), C('=', '+'), K("⌫ Xoá", 0xFF08, 2.4)));

        rows.Children.Add(Row(
            K("Tab", 0xFF09, 1.6), L('q'), L('w'), L('e'), L('r'), L('t'), L('y'), L('u'), L('i'), L('o'), L('p'),
            C('[', '{'), C(']', '}'), C('\\', '|', 1.8)));

        rows.Children.Add(RowWith(_caps,
            L('a'), L('s'), L('d'), L('f'), L('g'), L('h'), L('j'), L('k'), L('l'), C(';', ':'), C('\'', '"'), K("Enter ↵", 0xFF0D, 2.6)));

        rows.Children.Add(RowWith(_shift,
            L('z'), L('x'), L('c'), L('v'), L('b'), L('n'), L('m'), C(',', '<'), C('.', '>'), C('/', '?'),
            K("↑", 0xFF52), K("Home", 0xFF50, 1.2), K("PgUp", 0xFF55, 1.2)));

        var bottom = new StackPanel { Orientation = Orientation.Horizontal };
        bottom.Children.Add(_ctrl);
        bottom.Children.Add(_win);
        bottom.Children.Add(_alt);
        foreach (var k in new[]
                 {
                     K("Space", 0x20, 5.2), K("Ins", 0xFF63, 1.1), K("←", 0xFF51), K("↓", 0xFF54), K("→", 0xFF53),
                     K("End", 0xFF57, 1.2), K("PgDn", 0xFF56, 1.2),
                 })
            bottom.Children.Add(MakeKey(k));
        rows.Children.Add(bottom);

        var chkScan = new CheckBox
        {
            Content = "Bàn phím thật: gửi theo vị trí phím (chế độ phím vật lý) — dùng khi layout hai máy khác nhau",
            IsChecked = scanMode,
            Margin = new Thickness(2, 8, 0, 0),
        };
        chkScan.Click += (_, _) => chkScan.IsChecked = trySetScanMode(chkScan.IsChecked == true);

        _shift.Click += (_, _) => UpdateLabels();
        _caps.Click += (_, _) => UpdateLabels();

        var root = new StackPanel { Margin = new Thickness(12), Spacing = 4 };
        root.Children.Add(rows);
        root.Children.Add(chkScan);
        root.Children.Add(_status);
        Content = root;

        Deactivated += (_, _) => StopHoldRepeat();
        Closed += (_, _) => StopHoldRepeat();
    }

    // ── Dựng phím ────────────────────────────────────────────────────────────

    private static KeyDef K(string label, uint keysym, double width = 1) => new(label, keysym, Width: width);

    /// <summary>Phím chữ cái: keysym = mã ASCII thường / hoa.</summary>
    private static KeyDef L(char lower) =>
        new(lower.ToString(), lower, char.ToUpperInvariant(lower).ToString(), char.ToUpperInvariant(lower));

    /// <summary>Phím số / ký hiệu có ký tự Shift riêng.</summary>
    private static KeyDef C(char normal, char shifted, double width = 1) =>
        new(normal.ToString(), normal, shifted.ToString(), shifted, width);

    private static ToggleButton MakeModifier(string text, double width) => new()
    {
        Content = text,
        Width = KeyUnit * width, Height = 40, Margin = new Thickness(2), Padding = new Thickness(0),
        HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
        Focusable = false,
    };

    private Button MakeKey(KeyDef key)
    {
        var b = new Button
        {
            Content = key.Label,
            Width = KeyUnit * key.Width, Height = 40, Margin = new Thickness(2), Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
        };
        if (IsRepeatableDeleteKey(key))
        {
            b.AddHandler(InputElement.PointerPressedEvent, async (_, e) =>
            {
                if (!e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) return;
                bool hasModifier = _ctrl.IsChecked == true || _alt.IsChecked == true ||
                                   _win.IsChecked == true || _shift.IsChecked == true;
                if (!hasModifier)
                    StartHoldRepeat(key);
                await PressAsync(key);
            }, RoutingStrategies.Bubble, handledEventsToo: true);
            b.AddHandler(InputElement.PointerReleasedEvent, (_, _) => StopHoldRepeat(),
                RoutingStrategies.Bubble, handledEventsToo: true);
            b.PointerCaptureLost += (_, _) => StopHoldRepeat();
            b.PointerExited += (_, _) => StopHoldRepeat();
        }
        else
        {
            b.Click += async (_, _) => await PressAsync(key);
        }
        _keys.Add((b, key));
        return b;
    }

    private static bool IsRepeatableDeleteKey(KeyDef key) => key.Keysym is 0xFF08 or 0xFFFF;

    private void StartHoldRepeat(KeyDef key)
    {
        StopHoldRepeat();
        var cts = new CancellationTokenSource();
        _holdRepeatCts = cts;
        _ = RunHoldRepeatLoopAsync(key, cts.Token);
    }

    private void StopHoldRepeat()
    {
        var cts = Interlocked.Exchange(ref _holdRepeatCts, null);
        if (cts is null) return;
        try { cts.Cancel(); } catch { /* ignored */ }
        cts.Dispose();
    }

    private async Task RunHoldRepeatLoopAsync(KeyDef key, CancellationToken ct)
    {
        try
        {
            int repeatIndex = 0;
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(RemoteScreenViewModel.GetDeleteRepeatIntervalMs(repeatIndex), ct);
                if (ct.IsCancellationRequested) break;
                await PressAsync(key);
                repeatIndex++;
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when pointer is released or leaves the button.
        }
    }

    private StackPanel Row(params KeyDef[] keys) => RowWith(null, keys);

    private StackPanel RowWith(Control? first, params KeyDef[] keys)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (first is not null) row.Children.Add(first);
        foreach (var k in keys) row.Children.Add(MakeKey(k));
        return row;
    }

    private static bool IsLetter(KeyDef k) => k.Label.Length == 1 && char.IsLetter(k.Label[0]);

    /// <summary>Phím này có đang ở trạng thái "Shift" (hiện/gửi ký tự trên) không: chữ cái = Shift XOR Caps, ký hiệu = Shift.</summary>
    private bool IsShifted(KeyDef k)
    {
        bool shift = _shift.IsChecked == true;
        return IsLetter(k) ? shift ^ (_caps.IsChecked == true) : shift;
    }

    private void UpdateLabels()
    {
        foreach (var (button, key) in _keys)
            button.Content = key.ShiftLabel is not null && IsShifted(key) ? key.ShiftLabel : key.Label;
    }

    // ── Gửi phím ─────────────────────────────────────────────────────────────

    private async Task PressAsync(KeyDef key)
    {
        if (_sending) return;
        _sending = true;

        bool ctrl = _ctrl.IsChecked == true, alt = _alt.IsChecked == true, win = _win.IsChecked == true;
        // Giống gõ bàn phím thật: giữ Shift rồi gửi keysym của ký tự đã Shift (vd Shift + 'A', Shift + '!').
        bool shifted = IsShifted(key);
        uint sym = shifted && key.ShiftKeysym != 0 ? key.ShiftKeysym : key.Keysym;

        try
        {
            if (ctrl) await _client.SendKeyEventAsync(KsCtrl, true);
            if (alt) await _client.SendKeyEventAsync(KsAlt, true);
            if (win) await _client.SendKeyEventAsync(KsWin, true);
            if (shifted) await _client.SendKeyEventAsync(KsShift, true);

            await _client.SendKeyEventAsync(sym, true);
            await _client.SendKeyEventAsync(sym, false);

            if (shifted) await _client.SendKeyEventAsync(KsShift, false);
            if (win) await _client.SendKeyEventAsync(KsWin, false);
            if (alt) await _client.SendKeyEventAsync(KsAlt, false);
            if (ctrl) await _client.SendKeyEventAsync(KsCtrl, false);

            string combo = (ctrl ? "Ctrl+" : "") + (alt ? "Alt+" : "") + (win ? "Win+" : "")
                           + (shifted && key.ShiftLabel is null ? "Shift+" : "")
                           + (shifted && key.ShiftLabel is not null ? key.ShiftLabel : key.Label);
            _status.Text = "Đã gửi: " + combo;
        }
        catch (Exception ex)
        {
            _status.Text = "Không gửi được phím (mất kết nối?): " + ex.Message;
        }
        finally
        {
            // Phím bổ trợ chỉ "dính" cho 1 lần bấm (Caps thì giữ nguyên).
            _shift.IsChecked = _ctrl.IsChecked = _alt.IsChecked = _win.IsChecked = false;
            UpdateLabels();
            _sending = false;
        }
    }
}
