using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using IPGS.RemoteControl.CcuClient;

namespace IPGS.RemoteControl.CcuUI.Views;

/// <summary>
/// Cấu hình mạng của máy đích (Windows và Ubuntu/Lubuntu) qua SSH, bố cục giống màn hình "Cấu hình mạng Ethernet" của thiết bị:
/// chọn cổng mạng → chế độ DHCP / IP tĩnh → danh sách IP (thêm/sửa/xoá) → danh sách gateway/route → DNS → Áp dụng.
/// Đổi IP làm đứt SSH nên lệnh chạy nền trên máy đích và tự hoàn tác nếu không ping được gateway mới;
/// sau đó CCU chờ SSH ở địa chỉ mới và (tuỳ chọn) cập nhật địa chỉ máy trong danh sách.
/// </summary>
public class NetworkConfigWindow : Window
{
    private static readonly IBrush Navy = Brush.Parse("#251C53");
    private static readonly IBrush Orange = Brush.Parse("#F05922");
    private static readonly IBrush Line = Brush.Parse("#DCDCE6");
    private static readonly IBrush Soft = Brush.Parse("#F5F5FA");

    private readonly ComputerProfile _profile;
    private readonly RemoteNetworkConfigService _service = new();

    private readonly ComboBox _adapters = new() { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 34 };
    private readonly Button _btnRead = new() { Content = "⟳ Đọc lại", Padding = new Thickness(12, 6) };
    private readonly Button _modeDhcp = new() { Content = "Tự động (DHCP)", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(10, 10) };
    private readonly Button _modeStatic = new() { Content = "IP tĩnh (Static IP)", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(10, 10) };
    private readonly StackPanel _staticPanel = new() { Spacing = 10 };
    private readonly StackPanel _ipList = new() { Spacing = 6 };
    private readonly StackPanel _gwList = new() { Spacing = 6 };
    private readonly Border _isolatedNote;
    private readonly TextBox _dns = new() { PlaceholderText = "8.8.8.8, 1.1.1.1, 1.0.0.1", Height = 34 };
    private readonly TextBox _sudo = new() { PasswordChar = '•', PlaceholderText = "Mật khẩu sudo (Linux) — để trống nếu giống mật khẩu SSH", Height = 34 };
    private readonly CheckBox _updateProfile = new() { Content = "Cập nhật địa chỉ máy trong danh sách sau khi đổi (nếu IP chính thay đổi)", IsChecked = true };
    private readonly Button _btnApply = new() { Content = "ÁP DỤNG CẤU HÌNH MẠNG", Padding = new Thickness(18, 11), Foreground = Brushes.White, Background = Navy, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, FontWeight = FontWeight.SemiBold, IsEnabled = false };
    private readonly TextBlock _status = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.SlateGray };
    private readonly TextBox _log = new()
    {
        IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 110,
        Background = Brush.Parse("#16132B"), Foreground = Brush.Parse("#D7D7E0"), FontFamily = new FontFamily("Consolas, Menlo, monospace"), FontSize = 12
    };

    private RemoteOsType _os = RemoteOsType.Linux;
    private List<NetworkAdapterInfo> _list = new();
    private bool _busy;
    private bool _dhcp;
    private bool _isClosed;

    /// <summary>Báo đã lưu địa chỉ mới vào thông tin máy (có thể xảy ra sau khi cửa sổ đã đóng) → danh sách máy làm mới.</summary>
    public event Action? ProfileUpdated;
    private readonly List<IpEntry> _addresses = new();
    private readonly List<GatewayEntry> _gateways = new();

    public NetworkConfigWindow(ComputerProfile profile)
    {
        _profile = profile;
        Title = $"Cấu hình mạng — {profile.DisplayName} ({profile.Host})";
        Width = 600; Height = 820; MinWidth = 500;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brushes.White;

        _isolatedNote = new Border
        {
            Background = Brush.Parse("#FFF4D6"), BorderBrush = Brush.Parse("#F0D58A"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6), Padding = new Thickness(10),
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = "CHẾ ĐỘ MẠNG NỘI BỘ ĐỘC LẬP (ISOLATED LAN)", FontSize = 11, FontWeight = FontWeight.Bold },
                    new TextBlock { Text = "Không có gateway: máy chỉ giao tiếp trong mạng LAN, không ra Internet. Phù hợp trạm độc lập chỉ giao tiếp với thiết bị nội bộ.", FontSize = 11, TextWrapping = TextWrapping.Wrap }
                }
            }
        };

        var root = new StackPanel { Margin = new Thickness(22), Spacing = 12 };
        root.Children.Add(new TextBlock { Text = "CẤU HÌNH MẠNG", FontSize = 20, FontWeight = FontWeight.Bold, Foreground = Navy });
        root.Children.Add(Hint($"Thiết lập địa chỉ IP card mạng của máy đích — {profile.SshUsername}@{profile.Host}:{(profile.SshPort > 0 ? profile.SshPort : 22)}. Hỗ trợ Windows và Ubuntu/Lubuntu (NetworkManager)."));

        root.Children.Add(Section("Cổng mạng vật lý"));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        row.Children.Add(_adapters);
        Grid.SetColumn(_btnRead, 1); _btnRead.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(_btnRead);
        root.Children.Add(row);

        root.Children.Add(Section("Chế độ gán địa chỉ IP"));
        var modes = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 10 };
        modes.Children.Add(_modeDhcp);
        Grid.SetColumn(_modeStatic, 1); modes.Children.Add(_modeStatic);
        root.Children.Add(modes);

        // ── Vùng IP tĩnh ──
        _staticPanel.Children.Add(SectionWithAction("1. DANH SÁCH ĐỊA CHỈ IP (IPv4)", "+ THÊM ĐỊA CHỈ IP", async () => await EditIpAsync(null)));
        _staticPanel.Children.Add(_ipList);
        _staticPanel.Children.Add(SectionWithAction("2. DANH SÁCH GATEWAY / TUYẾN ĐƯỜNG", "+ THÊM GATEWAY / ROUTE", async () => await EditGatewayAsync(null)));
        _staticPanel.Children.Add(Hint("Gateway có metric nhỏ nhất được ưu tiên dùng trước."));
        _staticPanel.Children.Add(_gwList);
        _staticPanel.Children.Add(_isolatedNote);
        _staticPanel.Children.Add(Section("3. MÁY CHỦ PHÂN GIẢI TÊN MIỀN (DNS)"));
        _staticPanel.Children.Add(_dns);
        _staticPanel.Children.Add(Hint("Nhập các địa chỉ máy chủ DNS, phân cách bởi dấu phẩy hoặc khoảng trắng."));
        root.Children.Add(_staticPanel);

        root.Children.Add(_sudo);
        root.Children.Add(_updateProfile);
        root.Children.Add(_btnApply);
        root.Children.Add(new Border
        {
            Background = Brush.Parse("#FFF4E5"), BorderBrush = Brush.Parse("#F5B461"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6), Padding = new Thickness(10),
            Child = new TextBlock
            {
                FontSize = 12, TextWrapping = TextWrapping.Wrap,
                Text = "Lưu ý: phiên SSH/Remote sẽ ngắt vài giây khi đổi IP. Nếu sau khi đổi không ping được gateway ưu tiên, máy đích tự hoàn tác về cấu hình cũ. " +
                       "Đổi sang mạng con khác có thể khiến máy này không còn truy cập được — hãy chắc chắn trước khi áp dụng."
            }
        });
        root.Children.Add(_status);
        root.Children.Add(_log);

        Content = new ScrollViewer { Content = root, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };

        _modeDhcp.Click += (_, _) => SetMode(true);
        _modeStatic.Click += (_, _) => SetMode(false);
        _adapters.SelectionChanged += (_, _) => FillFromSelected();
        _btnRead.Click += async (_, _) => await ReadAsync();
        _btnApply.Click += async (_, _) => await ApplyAsync();
        Closed += (_, _) => _isClosed = true;
        Opened += async (_, _) => await ReadAsync();

        SetMode(false);
        RenderLists();
    }

    // ── UI helpers ──

    private static TextBlock Hint(string t) => new() { Text = t, FontSize = 11, Foreground = Brushes.SlateGray, TextWrapping = TextWrapping.Wrap };

    private static TextBlock Section(string t) => new() { Text = t, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Navy, Margin = new Thickness(0, 4, 0, 0) };

    private static Control SectionWithAction(string title, string action, Func<Task> onClick)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 6, 0, 0) };
        g.Children.Add(new TextBlock { Text = title, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Navy, VerticalAlignment = VerticalAlignment.Center });
        var b = new Button { Content = action, FontSize = 11, Padding = new Thickness(10, 6), Background = Brush.Parse("#E8E8F4"), Foreground = Navy };
        b.Click += async (_, _) => await onClick();
        Grid.SetColumn(b, 1);
        g.Children.Add(b);
        return g;
    }

    private static Button SmallButton(string text, IBrush? bg = null, IBrush? fg = null)
        => new() { Content = text, FontSize = 11, Padding = new Thickness(10, 4), Background = bg ?? Soft, Foreground = fg ?? Navy };

    private static Border Badge(string text, bool primary) => new()
    {
        Background = primary ? Navy : Brush.Parse("#E8E8F4"), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeight.SemiBold, Foreground = primary ? Brushes.White : Navy }
    };

    private static Border Card(Control child) => new()
    {
        BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Background = Brushes.White, Child = child
    };

    private void SetMode(bool dhcp)
    {
        _dhcp = dhcp;
        void Style(Button b, bool on)
        {
            b.Background = on ? Brush.Parse("#EAF1FF") : Soft;
            b.BorderBrush = on ? Navy : Line;
            b.BorderThickness = new Thickness(on ? 2 : 1);
            b.Foreground = Navy;
            b.FontWeight = on ? FontWeight.Bold : FontWeight.Normal;
        }
        Style(_modeDhcp, dhcp);
        Style(_modeStatic, !dhcp);
        _staticPanel.IsVisible = !dhcp;
    }

    private void RenderLists()
    {
        _ipList.Children.Clear();
        if (_addresses.Count == 0)
            _ipList.Children.Add(Hint("Chưa có địa chỉ IP — bấm \"+ Thêm địa chỉ IP\"."));
        for (int i = 0; i < _addresses.Count; i++)
        {
            int idx = i;
            var a = _addresses[i];
            var edit = SmallButton("SỬA"); edit.Click += async (_, _) => await EditIpAsync(idx);
            var del = SmallButton("XÓA", Brush.Parse("#FDE3E3"), Brush.Parse("#B42318")); del.Click += (_, _) => { _addresses.RemoveAt(idx); RenderLists(); };
            // Tích = IP chính: đưa lên đầu danh sách (IP đầu tiên là IP chính của card, cũng là địa chỉ lưu vào thông tin máy).
            var primaryTick = new CheckBox { IsChecked = idx == 0, VerticalAlignment = VerticalAlignment.Center, MinWidth = 0 };
            ToolTip.SetTip(primaryTick, "Chọn làm IP chính");
            primaryTick.Click += (_, _) =>
            {
                if (idx > 0) { var e = _addresses[idx]; _addresses.RemoveAt(idx); _addresses.Insert(0, e); }
                RenderLists();
            };
            _ipList.Children.Add(Card(RowGrid(
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { primaryTick, Badge(idx == 0 ? "IP 1 (Chính)" : $"IP {idx + 1}", idx == 0) } },
                new StackPanel
                {
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock { Text = a.Ip, FontSize = 15, FontWeight = FontWeight.Bold },
                        new TextBlock { Text = $"Mask: {a.Mask}  •  Tiền tố: /{a.Prefix}", FontSize = 11, Foreground = Brushes.SlateGray }
                    }
                }, edit, del)));
        }

        _gwList.Children.Clear();
        for (int i = 0; i < _gateways.Count; i++)
        {
            int idx = i;
            var g = _gateways[i];
            var edit = SmallButton("SỬA"); edit.Click += async (_, _) => await EditGatewayAsync(idx);
            var del = SmallButton("XÓA", Brush.Parse("#FDE3E3"), Brush.Parse("#B42318")); del.Click += (_, _) => { _gateways.RemoveAt(idx); RenderLists(); };
            _gwList.Children.Add(Card(RowGrid(
                Badge("Gateway", false),
                new StackPanel
                {
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock { Text = g.Gateway, FontSize = 15, FontWeight = FontWeight.Bold },
                        new TextBlock { Text = $"Tuyến mặc định 0.0.0.0/0  •  Metric: {g.Metric}", FontSize = 11, Foreground = Brushes.SlateGray }
                    }
                }, edit, del)));
        }
        _isolatedNote.IsVisible = _gateways.Count == 0;
    }

    private static Grid RowGrid(Control badge, Control info, Control edit, Control del)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 10 };
        g.Children.Add(badge);
        Grid.SetColumn(info, 1); g.Children.Add(info);
        Grid.SetColumn(edit, 2); g.Children.Add(edit);
        Grid.SetColumn(del, 3); g.Children.Add(del);
        return g;
    }

    // ── Hộp thoại thêm/sửa ──

    private async Task EditIpAsync(int? index)
    {
        var cur = index is int i ? _addresses[i] : null;
        var result = await ShowFormAsync("THÊM ĐỊA CHỈ IP TĨNH", "Cấu hình địa chỉ IPv4 và mặt nạ mạng con",
            ("ĐỊA CHỈ IPV4:", cur?.Ip ?? string.Empty, "Ví dụ: 192.168.1.100 hoặc 10.0.20.45"),
            ("SUBNET MASK HOẶC TIỀN TỐ CIDR:", cur?.Mask ?? "255.255.255.0", "Nhập dạng chuẩn 255.255.255.0 hoặc số tiền tố từ 1 đến 32."),
            vals =>
            {
                if (!RemoteNetworkConfigService.TryParsePrefix(vals[1], out int p)) return "Subnet mask / tiền tố CIDR không hợp lệ (255.255.255.0 hoặc số 1–32).";
                string? e = RemoteNetworkConfigService.ValidateIp(vals[0], p);
                if (e != null) return e;
                for (int k = 0; k < _addresses.Count; k++)
                    if (k != index && _addresses[k].Ip == vals[0].Trim()) return "Địa chỉ IP này đã có trong danh sách.";
                return null;
            });
        if (result is null) return;
        RemoteNetworkConfigService.TryParsePrefix(result[1], out int prefix);
        var entry = new IpEntry(result[0].Trim(), prefix);
        if (index is int j) _addresses[j] = entry; else _addresses.Add(entry);
        RenderLists();
    }

    private async Task EditGatewayAsync(int? index)
    {
        var cur = index is int i ? _gateways[i] : null;
        var result = await ShowFormAsync("THÊM GATEWAY / ROUTE", "Gateway mặc định (0.0.0.0/0) và độ ưu tiên",
            ("ĐỊA CHỈ GATEWAY:", cur?.Gateway ?? string.Empty, "Ví dụ: 192.168.1.1"),
            ("METRIC (TUỲ CHỌN):", (cur?.Metric ?? 0).ToString(), "Số càng nhỏ càng được ưu tiên. Để 0 nếu chỉ có một gateway."),
            vals =>
            {
                if (!int.TryParse(vals[1].Trim(), out int m)) return "Metric phải là số nguyên (0–9999).";
                string? e = RemoteNetworkConfigService.ValidateGateway(vals[0], m);
                if (e != null) return e;
                for (int k = 0; k < _gateways.Count; k++)
                    if (k != index && _gateways[k].Gateway == vals[0].Trim()) return "Gateway này đã có trong danh sách.";
                return null;
            });
        if (result is null) return;
        var entry = new GatewayEntry(result[0].Trim(), int.Parse(result[1].Trim()));
        if (index is int j) _gateways[j] = entry; else _gateways.Add(entry);
        RenderLists();
    }

    /// <summary>Hộp thoại 2 ô nhập + Huỷ bỏ / Xác nhận; validate trước khi đóng. Trả null nếu huỷ.</summary>
    private Task<string[]?> ShowFormAsync(string title, string subtitle,
        (string Label, string Value, string Hint) f1, (string Label, string Value, string Hint) f2, Func<string[], string?> validate)
    {
        var tcs = new TaskCompletionSource<string[]?>();
        var dlg = new Window
        {
            Title = title, Width = 460, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Brushes.White
        };
        var t1 = new TextBox { Text = f1.Value, Height = 36, PlaceholderText = f1.Hint };
        var t2 = new TextBox { Text = f2.Value, Height = 36 };
        var error = new TextBlock { Foreground = Brushes.Red, FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false };
        var ok = new Button { Content = "XÁC NHẬN", Padding = new Thickness(16, 9), Background = Navy, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        var cancel = new Button { Content = "HỦY BỎ", Padding = new Thickness(16, 9), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Click += (_, _) =>
        {
            var vals = new[] { t1.Text ?? string.Empty, t2.Text ?? string.Empty };
            string? e = validate(vals);
            if (e != null) { error.Text = e; error.IsVisible = true; return; }
            tcs.TrySetResult(vals); dlg.Close();
        };
        cancel.Click += (_, _) => { tcs.TrySetResult(null); dlg.Close(); };
        dlg.Closed += (_, _) => tcs.TrySetResult(null);

        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 10 };
        buttons.Children.Add(cancel);
        Grid.SetColumn(ok, 1); buttons.Children.Add(ok);
        dlg.Content = new StackPanel
        {
            Margin = new Thickness(22), Spacing = 8,
            Children =
            {
                new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.Bold, Foreground = Navy },
                Hint(subtitle),
                new TextBlock { Text = f1.Label, FontSize = 11, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 8, 0, 0) }, t1,
                new TextBlock { Text = f2.Label, FontSize = 11, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 4, 0, 0) }, t2,
                Hint(f2.Hint), error, buttons
            }
        };
        _ = dlg.ShowDialog(this);
        return tcs.Task;
    }

    // ── Logic ──

    private RemoteAppInstallOptions Options() => new()
    {
        Host = _profile.Host,
        SshPort = _profile.SshPort > 0 ? _profile.SshPort : 22,
        Username = _profile.SshUsername ?? string.Empty,
        Password = _profile.SshPassword ?? string.Empty,
        SudoPassword = string.IsNullOrEmpty(_sudo.Text) ? (_profile.SshPassword ?? string.Empty) : _sudo.Text
    };

    private void Log(string text) => Dispatcher.UIThread.Post(() =>
    {
        _log.Text += $"[{DateTime.Now:HH:mm:ss}] {text}\n";
        _log.CaretIndex = _log.Text.Length;
    });

    private void SetStatus(string text, bool error = false) => Dispatcher.UIThread.Post(() =>
    {
        _status.Text = text;
        _status.Foreground = error ? Brushes.Red : Brushes.SlateGray;
    });

    private void SetBusy(bool busy) => Dispatcher.UIThread.Post(() =>
    {
        _busy = busy;
        _btnRead.IsEnabled = !busy;
        _btnApply.IsEnabled = !busy && _list.Count > 0;
    });

    private void FillFromSelected()
    {
        if (_adapters.SelectedItem is not NetworkAdapterInfo a) return;
        _addresses.Clear(); _addresses.AddRange(a.Addresses);
        _gateways.Clear(); _gateways.AddRange(a.Gateways);
        _dns.Text = a.Dns;
        SetMode(a.IsDhcp);
        RenderLists();
    }

    private async Task ReadAsync()
    {
        if (_busy) return;
        SetBusy(true);
        SetStatus("Đang đọc cấu hình mạng của máy đích...");
        try
        {
            var (os, list) = await _service.GetAdaptersAsync(Options());
            _os = os; _list = list;
            Dispatcher.UIThread.Post(() =>
            {
                _adapters.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(NetworkAdapterInfo.Display));
                _adapters.ItemsSource = list;
                // Ưu tiên card đang giữ địa chỉ mà CCU đang kết nối tới.
                _adapters.SelectedItem = list.FirstOrDefault(x => x.Addresses.Any(a => a.Ip == _profile.Host)) ?? list.FirstOrDefault();
            });
            SetStatus(list.Count == 0
                ? "Không tìm thấy card mạng IPv4 đang kết nối."
                : $"Máy đích: {(os == RemoteOsType.Windows ? "Windows" : "Linux")} — {list.Count} card mạng.");
        }
        catch (Exception ex)
        {
            SetStatus("Lỗi: " + ex.Message, error: true);
            Log("LỖI: " + ex.Message);
        }
        finally { SetBusy(false); }
    }

    private async Task ApplyAsync()
    {
        if (_busy || _adapters.SelectedItem is not NetworkAdapterInfo adapter) return;

        var req = new NetworkChangeRequest(_dhcp, _addresses.ToList(), _gateways.ToList(), (_dns.Text ?? string.Empty).Trim());
        string? err = RemoteNetworkConfigService.Validate(req);
        if (err != null) { SetStatus(err, error: true); return; }

        string primary = req.Addresses.Count > 0 ? req.Addresses[0].Ip : string.Empty;
        string applyMessage = _dhcp
            ? $"Chuyển card '{adapter.Name}' sang DHCP?\nĐịa chỉ IP mới do router cấp nên máy remote không biết trước — cần quét lại/sửa địa chỉ máy sau đó."
            : $"Áp dụng {req.Addresses.Count} địa chỉ IP (chính: {primary}) cho card '{adapter.Name}'?\nSSH/Remote sẽ ngắt vài giây." +
              (_updateProfile.IsChecked == true ? $"\nĐịa chỉ máy trong danh sách sẽ là IP chính {primary}." : string.Empty);
        if (!await ConfirmAsync(applyMessage))
            return;

        SetBusy(true);
        _log.Text = string.Empty;
        string oldHost = _profile.Host;
        var opt = Options();
        try
        {
            SetStatus("Đang gửi lệnh đổi IP...");
            await _service.LaunchApplyAsync(opt, _os, adapter, req, Log);

            if (_dhcp)
            {
                SetStatus("Đã gửi lệnh chuyển sang DHCP. Địa chỉ mới do router cấp — hãy xem trên router (hoặc 'Thêm nhiều máy' → Quét) rồi sửa địa chỉ máy.");
                Log("ℹ️ DHCP: máy remote không biết IP mới. Dùng 'Sửa thông tin' để nhập IP mới khi biết.");
                return;
            }

            // Địa chỉ CCU dùng để kết nối lại = IP chính (người dùng chọn bằng dấu tích trong danh sách IP).
            string target = primary;
            bool hostChanges = !string.Equals(oldHost, target, StringComparison.OrdinalIgnoreCase);
            int sshPort = opt.SshPort;
            SetStatus($"Đang chờ máy đích lên ở {target} (tối đa 90 giây)...");
            Log($"⏳ Chờ SSH tại {target}:{sshPort}...");
            await Task.Delay(TimeSpan.FromSeconds(4));
            bool up = await RemoteNetworkConfigService.WaitForTcpAsync(target, sshPort, TimeSpan.FromSeconds(90));
            if (up)
            {
                Log($"✅ Máy đích đã trả lời tại {target}:{sshPort}.");
                if (_updateProfile.IsChecked == true && hostChanges)
                    SaveHost(oldHost, target);
                SetStatus($"Áp dụng thành công: {target}. Đã xác nhận SSH hoạt động.");
            }
            else
            {
                Log("⚠️ Không thấy máy trả lời ở IP mới. Máy đích có thể đã tự hoàn tác về IP cũ (không ping được gateway) hoặc máy remote không cùng mạng với IP mới.");
                bool old = hostChanges
                           && await RemoteNetworkConfigService.WaitForTcpAsync(oldHost, sshPort, TimeSpan.FromSeconds(30));
                SetStatus(old
                    ? $"Máy vẫn ở IP cũ {oldHost} — đã hoàn tác (không ping được gateway mới). Địa chỉ trong danh sách máy giữ nguyên."
                    : "Chưa xác nhận được kết quả. Kiểm tra trực tiếp trên máy đích (log: kztek-netcfg.log / /tmp/kz-netcfg.log). Địa chỉ trong danh sách máy chưa đổi.",
                    error: true);
                // Không thấy máy ở cả IP mới lẫn IP cũ (VD máy remote khác dải mạng với IP mới) → để người dùng quyết định.
                if (!old && hostChanges && _updateProfile.IsChecked == true
                    && await ConfirmAsync($"Không xác nhận được máy đích ở {target}, và máy cũng không còn trả lời ở IP cũ {oldHost}.\n" +
                                          $"Vẫn cập nhật địa chỉ máy trong danh sách thành {target}?", "CẬP NHẬT"))
                {
                    SaveHost(oldHost, target);
                    SetStatus($"Đã cập nhật địa chỉ máy thành {target} (chưa xác nhận được SSH).", error: true);
                }
            }
        }
        catch (Exception ex)
        {
            SetStatus("Lỗi: " + ex.Message, error: true);
            Log("LỖI: " + ex.Message);
        }
        finally { SetBusy(false); }
    }

    private void SaveHost(string oldHost, string newHost)
    {
        _profile.Host = newHost;
        ComputerProfileStore.Instance.Save(_profile);
        Title = $"Cấu hình mạng — {_profile.DisplayName} ({_profile.Host})";
        Log($"💾 Đã cập nhật địa chỉ máy trong danh sách: {oldHost} → {newHost}.");
        ProfileUpdated?.Invoke();
    }

    private Task<bool> ConfirmAsync(string message, string okText = "ÁP DỤNG")
    {
        var tcs = new TaskCompletionSource<bool>();
        var dlg = new Window
        {
            Title = "Xác nhận đổi IP", Width = 440, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, Background = Brushes.White
        };
        var ok = new Button { Content = okText, Padding = new Thickness(16, 8), Background = Orange, Foreground = Brushes.White };
        var cancel = new Button { Content = "HỦY BỎ", Padding = new Thickness(16, 8) };
        ok.Click += (_, _) => { tcs.TrySetResult(true); dlg.Close(); };
        cancel.Click += (_, _) => { tcs.TrySetResult(false); dlg.Close(); };
        dlg.Closed += (_, _) => tcs.TrySetResult(false);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        dlg.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 16,
            Children = { new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap }, buttons }
        };
        // Câu hỏi sau khi áp dụng có thể đến lúc cửa sổ này đã đóng → hiện độc lập.
        if (_isClosed) { dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen; dlg.Show(); }
        else _ = dlg.ShowDialog(this);
        return tcs.Task;
    }
}
