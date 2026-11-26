using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using IPGS.RemoteControl.CcuClient;
using KztekComponentAvalonia.Controls;

namespace IPGS.RemoteControl.CcuUI.Views;

/// <summary>
/// Cửa sổ chính phong cách VNC Viewer quản lý danh sách máy tính ZCU và lịch sử kết nối.
/// </summary>
public partial class ConnectionEntryWindow : Window
{
    private readonly IComputerProfileStore _store;
    private bool _showRecentOnly;

    // L7: chống "bão probe" theo keystroke — debounce search + hủy batch probe cũ khi có batch mới
    private CancellationTokenSource? _probeCts;
    private readonly DispatcherTimer _searchDebounceTimer;

    // Tự làm mới cột TÀI NGUYÊN (+ chấm SSH/Remote) theo chu kỳ, không cần thao tác gì trên danh sách.
    private static readonly TimeSpan ResourceRefreshInterval = TimeSpan.FromSeconds(30);
    private readonly DispatcherTimer _resourceRefreshTimer;
    private bool _periodicProbeRunning;

    public ConnectionEntryWindow()
    {
        InitializeComponent();
        _store = ComputerProfileStore.Instance;

        // L7: gõ liên tục chỉ refresh 1 lần sau khi ngừng gõ ~300ms
        _searchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _searchDebounceTimer.Tick += (_, _) =>
        {
            _searchDebounceTimer.Stop();
            RefreshList();
        };

        _resourceRefreshTimer = new DispatcherTimer { Interval = ResourceRefreshInterval };
        _resourceRefreshTimer.Tick += async (_, _) => await RefreshResourcesPeriodicallyAsync();
        _resourceRefreshTimer.Start();

        Closed += (_, _) =>
        {
            _searchDebounceTimer.Stop();
            _resourceRefreshTimer.Stop();
            try { _probeCts?.Cancel(); } catch { }
        };

        // Toolbar buttons
        if (this.FindControl<KzButton>("PART_BtnScanNetwork") is { } btnScan)
            btnScan.Click += OnScanNetworkClick;

        if (this.FindControl<KzButton>("PART_BtnMultiRemote") is { } btnMulti)
            btnMulti.Click += OnMultiRemoteClick;

        if (this.FindControl<KzButton>("PART_BtnAddComputer") is { } btnAdd)
            btnAdd.Click += OnAddComputerClick;

        // Tab buttons
        if (this.FindControl<KzButton>("PART_BtnTabAll") is { } btnAll)
            btnAll.Click += (_, _) => SwitchTab(recentOnly: false);

        if (this.FindControl<KzButton>("PART_BtnTabRecent") is { } btnRecent)
            btnRecent.Click += (_, _) => SwitchTab(recentOnly: true);

        // Search box — L7: debounce thay vì refresh + probe mỗi keystroke
        if (this.FindControl<KzTextBox>("PART_SearchBox") is { } searchBox)
        {
            searchBox.PropertyChanged += (_, e) =>
            {
                if (e.Property.Name == nameof(TextBox.Text))
                {
                    _searchDebounceTimer.Stop();
                    _searchDebounceTimer.Start();
                }
            };
        }

        // Quick connect button
        if (this.FindControl<KzButton>("PART_QuickConnectBtn") is { } btnQuick)
            btnQuick.Click += OnQuickConnectClick;

        // Double click on item in ListBox
        if (this.FindControl<ListBox>("PART_ComputerListBox") is { } listBox)
        {
            listBox.DoubleTapped += OnListBoxDoubleTapped;
        }

        RefreshList();
    }

    private void SwitchTab(bool recentOnly)
    {
        _showRecentOnly = recentOnly;

        if (this.FindControl<KzButton>("PART_BtnTabAll") is { } btnAll)
            btnAll.Classes.Set("kz-primary", !recentOnly);

        if (this.FindControl<KzButton>("PART_BtnTabRecent") is { } btnRecent)
            btnRecent.Classes.Set("kz-primary", recentOnly);

        RefreshList();
    }

    private void RefreshList()
    {
        var allProfiles = _store.GetAll();
        string filter = this.FindControl<KzTextBox>("PART_SearchBox")?.Text?.Trim() ?? "";

        IEnumerable<ComputerProfile> query = allProfiles;

        if (_showRecentOnly)
        {
            query = query.Where(p => p.LastConnectedAt.HasValue)
                         .OrderByDescending(p => p.LastConnectedAt);
        }

        if (!string.IsNullOrEmpty(filter))
        {
            query = query.Where(p =>
                (p.Name != null && p.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)) ||
                (p.Host != null && p.Host.Contains(filter, StringComparison.OrdinalIgnoreCase)) ||
                (p.Notes != null && p.Notes.Contains(filter, StringComparison.OrdinalIgnoreCase)));
        }

        var resultList = query.ToList();

        if (this.FindControl<ListBox>("PART_ComputerListBox") is { } listBox)
        {
            listBox.ItemsSource = resultList;
        }

        if (this.FindControl<StackPanel>("PART_EmptyState") is { } emptyState)
        {
            emptyState.IsVisible = resultList.Count == 0;
        }

        // L7: hủy batch probe cũ trước khi chạy batch mới — batch cũ hoàn thành muộn
        // không được ghi đè trạng thái bằng kết quả lỗi thời.
        // Không Dispose CTS cũ ngay: task in-flight còn giữ token (tránh ObjectDisposedException).
        _probeCts?.Cancel();
        _probeCts = new CancellationTokenSource();
        _ = CheckAllStatusesAsync(resultList, _probeCts.Token);
    }

    /// <summary>
    /// Làm mới định kỳ: dò lại đúng danh sách đang hiển thị, KHÔNG đưa máy về trạng thái "đang kiểm tra"
    /// (tránh nút Kết nối / chấm trạng thái nhấp nháy mỗi 30 giây). Lượt trước chưa xong thì bỏ qua lượt này.
    /// Danh sách được làm mới giữa chừng (tìm kiếm, đổi tab…) thì token bị huỷ → kết quả cũ bị bỏ.
    /// </summary>
    private async Task RefreshResourcesPeriodicallyAsync()
    {
        if (_periodicProbeRunning || _probeCts is not { IsCancellationRequested: false } cts) return;
        if (this.FindControl<ListBox>("PART_ComputerListBox")?.ItemsSource is not List<ComputerProfile> { Count: > 0 } shown) return;

        _periodicProbeRunning = true;
        try
        {
            await CheckAllStatusesAsync(shown, cts.Token, markChecking: false);
        }
        finally
        {
            _periodicProbeRunning = false;
        }
    }

    private async Task CheckAllStatusesAsync(List<ComputerProfile> profiles, CancellationToken ct, bool markChecking = true)
    {
        // L7: fire-and-forget PHẢI có try/catch — tránh unobserved task exception
        try
        {
            if (markChecking)
            {
                foreach (var profile in profiles)
                {
                    profile.MarkChecking();
                }
            }

            var tasks = profiles.Select(async profile =>
            {
                // Truyền uiDispatch để mutation CpuUsage/RamUsage/DiskUsage xảy ra trên UI thread
                // (param mới của ProbeAsync — xem bước 1.1)
                var result = await ComputerStatusChecker.ProbeAsync(
                    profile, ct, action => Dispatcher.UIThread.Post(action));

                if (ct.IsCancellationRequested) return; // batch đã bị thay thế — bỏ kết quả cũ

                Dispatcher.UIThread.Post(() =>
                {
                    if (!ct.IsCancellationRequested)
                        profile.ApplyStatusResult(result);
                });
            });

            await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException)
        {
            // batch bị hủy do có batch mới / cửa sổ đóng — bình thường
        }
        catch (Exception)
        {
            // lỗi probe nền không được làm crash app; trạng thái giữ nguyên "checking/unknown"
        }
    }

    private async void OnAddComputerClick(object? sender, RoutedEventArgs e)
    {
        var dlg = new ComputerEditWindow(new ComputerProfile());
        var updated = await dlg.ShowDialog<ComputerProfile?>(this);
        if (updated != null && dlg.IsSaved)
        {
            _store.Save(updated);
            RefreshList();
        }
    }

    public async void OnItemEditClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: ComputerProfile profile })
        {
            var dlg = new ComputerEditWindow(new ComputerProfile
            {
                Id = profile.Id,
                Name = profile.Name,
                Host = profile.Host,
                Port = profile.Port,
                Token = profile.Token,
                Notes = profile.Notes,
                SshPort = profile.SshPort,
                SshUsername = profile.SshUsername,
                SshPassword = profile.SshPassword,
                MacAddress = profile.MacAddress,
                // Save() ghi đè mọi field này lên hồ sơ gốc — thiếu là mất lịch sử của cửa sổ Cài/gỡ app.
                LastAppInstallerPath = profile.LastAppInstallerPath,
                LastUninstallPackage = profile.LastUninstallPackage,
                LastLaunchPackage = profile.LastLaunchPackage,
                LastConnectedAt = profile.LastConnectedAt,
                CreatedAt = profile.CreatedAt
            });

            var updated = await dlg.ShowDialog<ComputerProfile?>(this);
            if (updated != null && dlg.IsSaved)
            {
                _store.Save(updated);
                RefreshList();
            }
        }
    }

    public async void OnItemSetupWizardClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: ComputerProfile profile }) return;

        var dlg = new ZcuSetupWizardWindow(profile);
        var created = await dlg.ShowDialog<ComputerProfile?>(this);
        if (created != null)
        {
            RefreshList();
        }
    }

    public async void OnItemNetworkConfigClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: ComputerProfile profile }) return;

        var dlg = new NetworkConfigWindow(profile);
        dlg.ProfileUpdated += RefreshList; // địa chỉ có thể được lưu sau khi cửa sổ cấu hình mạng đã đóng
        await dlg.ShowDialog(this);
        RefreshList(); // Host có thể đã đổi sau khi cấu hình IP.
    }

    public void OnItemKioskDeployClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: ComputerProfile profile }) return;

        var dlg = new KioskDeployWindow(profile);
        dlg.Show();
    }

    public void OnItemAppInstallClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: ComputerProfile profile }) return;

        var dlg = new RemoteAppInstallWindow(profile);
        dlg.Show();
    }

    public void OnItemFileAndCommandClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: ComputerProfile profile }) return;
        var dlg = new RemoteCommandWindow(profile);
        dlg.Show();
    }

    public void OnItemFileManagerClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: ComputerProfile profile }) return;
        var dlg = new RemoteCommandWindow(profile, initialTabIndex: 1);
        dlg.Show();
    }

    // Máy đang mở cửa sổ Giám sát — chặn mở cửa sổ thứ 2 cho cùng máy (VD bấm đúp nút) làm 2 luồng cùng lấy số liệu.
    private readonly HashSet<string> _openHealthMonitors = new();

    private void OnItemHealthMonitorClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ComputerProfile profile })
        {
            if (!_openHealthMonitors.Add(profile.Id)) return;
            var win = new HealthMonitorWindow(profile);
            win.Closed += (_, _) => _openHealthMonitors.Remove(profile.Id);
            win.ShowDialog(this);
        }
    }

    public void OnItemRunCommandClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: ComputerProfile profile }) return;

        var dlg = new RemoteCommandWindow(profile);
        dlg.Show();
    }

    public async void OnItemDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: ComputerProfile profile })
        {
            bool ok = await ConfirmDialog.ShowAsync(this, "Xóa máy",
                $"Xóa \"{profile.DisplayName}\" ({profile.Host}) khỏi danh sách?\n\n" +
                "Token, thông tin SSH và cấu hình cài đặt đã lưu của máy này sẽ mất. " +
                "Remote Agent trên máy đích KHÔNG bị gỡ.",
                "Xóa máy");
            if (!ok) return;

            _store.Delete(profile.Id);
            RefreshList();
        }
    }

    public void OnItemConnectClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: ComputerProfile profile })
        {
            StartRemoteControl(profile.Host, profile.Port, profile.Token, profile.Name, profile.SshReachable);
        }
    }

    private void OnListBoxDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (this.FindControl<ListBox>("PART_ComputerListBox") is { SelectedItem: ComputerProfile profile })
        {
            StartRemoteControl(profile.Host, profile.Port, profile.Token, profile.Name, profile.SshReachable);
        }
    }

    private void OnQuickConnectClick(object? sender, RoutedEventArgs e)
    {
        string host  = this.FindControl<KzTextBox>("PART_QuickHost")?.Text?.Trim()  ?? "";
        string portS = this.FindControl<KzTextBox>("PART_QuickPort")?.Text?.Trim()  ?? "17600";
        string token = this.FindControl<KzTextBox>("PART_QuickToken")?.Text?.Trim() ?? "";
        bool save    = this.FindControl<CheckBox>("PART_QuickSaveCheck")?.IsChecked ?? true;

        if (string.IsNullOrEmpty(host)) return;

        int port = int.TryParse(portS, out int p) ? p : 17600;

        // Bỏ tick "Lưu vào danh sách" → chỉ kết nối, không tạo/cập nhật hồ sơ máy.
        StartRemoteControl(host, port, token, null, null, recordConnection: save);
    }

    private void OnScanNetworkClick(object? sender, RoutedEventArgs e)
    {
        var dlg = new NetworkScanWindow();
        dlg.Closed += (_, _) => RefreshList();
        dlg.Show();
    }

    private void OnSelectionChanged(object? sender, RoutedEventArgs e)
    {
        var listBox = this.FindControl<ListBox>("PART_ComputerListBox");
        if (listBox?.ItemsSource is IEnumerable<ComputerProfile> items)
        {
            int count = items.Count(p => p.IsSelected);
            var bulkBar = this.FindControl<Border>("PART_BulkActionBar");
            var bulkText = this.FindControl<TextBlock>("PART_BulkActionText");
            
            if (bulkBar != null) bulkBar.IsVisible = count > 0;
            if (bulkText != null) bulkText.Text = $"Đã chọn {count} máy tính";
        }
    }

    private void OnSelectAllChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox cb) return;
        bool value = cb.IsChecked == true;
        if (this.FindControl<ListBox>("PART_ComputerListBox")?.ItemsSource is IEnumerable<ComputerProfile> items)
        {
            foreach (var p in items) p.IsSelected = value;
        }
        OnSelectionChanged(null, e);
    }

    public async void OnItemRestartAgentClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: ComputerProfile profile } ctl) return;
        ctl.IsEnabled = false;
        string title, text;
        try
        {
            string status = await new ZcuRemoteInstallerService().RestartAgentAsync(new SshInstallerOptions
            {
                Host = profile.Host,
                SshPort = profile.SshPort > 0 ? profile.SshPort : 22,
                Username = profile.SshUsername ?? "",
                Password = profile.SshPassword ?? ""
            });
            title = status == "active" ? "Thành công" : "Cảnh báo";
            text = $"Đã khởi động lại Remote Agent trên {profile.DisplayName}.\nTrạng thái service: {status}";
        }
        catch (Exception ex)
        {
            title = "Lỗi khởi động lại";
            text = $"Không khởi động lại được Remote Agent trên {profile.DisplayName}:\n{ex.Message}";
        }
        finally
        {
            ctl.IsEnabled = true;
        }
        var w = new Window { Title = title, Width = 420, Height = 160, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        w.Content = new TextBlock { Text = text, Margin = new Avalonia.Thickness(20), TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        await w.ShowDialog(this);
    }

    private void OnBulkActionClick(object? sender, RoutedEventArgs e)
    {
        var listBox = this.FindControl<ListBox>("PART_ComputerListBox");
        if (listBox?.ItemsSource is IEnumerable<ComputerProfile> items)
        {
            var selectedProfiles = items.Where(p => p.IsSelected).ToList();
            if (selectedProfiles.Count > 0)
            {
                var bulkWin = new BulkActionWindow(selectedProfiles);
                bulkWin.Show();
            }
        }
    }

    /// <summary>
    /// Lọc danh sách máy được người dùng tick chọn để mở Multi-Remote (tuyệt đối không fallback sang AgentReachable).
    /// </summary>
    internal static List<ComputerProfile> SelectMultiRemoteTargets(IEnumerable<ComputerProfile>? shownProfiles)
    {
        if (shownProfiles is null)
            return new List<ComputerProfile>();

        return shownProfiles.Where(p => p.IsSelected).ToList();
    }

    private async void OnMultiRemoteClick(object? sender, RoutedEventArgs e)
    {
        // Bắt buộc người dùng tick chọn ít nhất 1 máy trong danh sách; không tự động mở hàng loạt.
        var shown = this.FindControl<ListBox>("PART_ComputerListBox")?.ItemsSource as IEnumerable<ComputerProfile>;
        var targets = SelectMultiRemoteTargets(shown);
        if (targets.Count == 0)
        {
            await KzMessageBox.ShowAsync(
                this,
                "Chưa chọn thiết bị",
                "Vui lòng tick chọn ít nhất 1 thiết bị trong danh sách để mở Remote nhiều máy.",
                KzMessageBoxButtons.Ok,
                KzMessageBoxKind.Warning);
            return;
        }

        var multiWin = new MultiRemoteWindow();
        multiWin.AddSessions(targets);
        multiWin.Show();
    }

    private void StartRemoteControl(string host, int port, string token, string? name, bool? isSshReachable,
        bool recordConnection = true)
    {
        // Ghi nhận lịch sử kết nối
        if (recordConnection)
            _store.RecordConnection(host, port, token, name);

        // Hiển thị HD cài SSH nếu đã thăm dò và chắc chắn không kết nối được
        bool showSshHelp = isSshReachable == false;
        var existingProf = _store.GetAll().FirstOrDefault(p => p.Host.Equals(host, StringComparison.OrdinalIgnoreCase) && p.Port == port);
        string? expectedFp = existingProf?.TlsCertFingerprint;
        var screenWin = new RemoteScreenWindow(host, port, token, showSshHelp, expectedFp);

        screenWin.Closed += (_, _) =>
        {
            RefreshList();
        };
        screenWin.Show();
    }
}
