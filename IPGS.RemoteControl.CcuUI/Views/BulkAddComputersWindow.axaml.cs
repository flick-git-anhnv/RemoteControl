using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net.Sockets;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using IPGS.RemoteControl.CcuClient;
using KztekComponentAvalonia.Controls;
using Renci.SshNet.Common;

namespace IPGS.RemoteControl.CcuUI.Views;

/// <summary>
/// Thêm nhiều máy một lần. Cột trái: dải IP (đến IP / số máy) + đăng nhập chung. Cột phải: bảng máy mới (lọc Tất cả /
/// SSH được / Đã cài remote), nút Quét (cổng SSH &amp; Remote) và "Kiểm tra &amp; lấy token" (1 lần SSH: đăng nhập +
/// đọc token). Máy đã có trong danh sách ở khung riêng, bị bỏ qua. Lưu chỉ thêm hồ sơ máy (không cài gì).
/// </summary>
public partial class BulkAddComputersWindow : Window
{
    private const int DefaultAgentPort = 17600;
    private const int DefaultSshPort = 22;
    private const int MaxParallelSsh = 16;
    private static readonly TimeSpan SshCheckTimeout = TimeSpan.FromSeconds(6);
    private static readonly IBrush NeutralTextBrush = Brush.Parse("#251C53");

    /// <summary>Bộ lọc bảng máy mới.</summary>
    internal enum RowFilter { All, SshOk, RemoteInstalled }

    private readonly ComputerProfileStore _store = ComputerProfileStore.Instance;
    private readonly ObservableCollection<BulkComputerRow> _rows = new();          // toàn bộ: máy mới + máy đã có
    private readonly ObservableCollection<BulkComputerRow> _visibleRows = new();   // máy mới khớp bộ lọc (bảng)
    private readonly ObservableCollection<BulkComputerRow> _existingRows = new();  // máy đã có (khung bỏ qua)
    private readonly CancellationTokenSource _lifetimeCts = new();
    private readonly DispatcherTimer _refreshTimer;
    private CancellationTokenSource? _scanCts;
    private bool _closed, _syncingSelectAll, _useCount, _scanDone, _checkDone, _bulkRunning, _saving;
    private RowFilter _filter = RowFilter.All;
    // Tiền tố + số đầu tiên của lần "Tạo danh sách" gần nhất — để đánh số lại sau khi quét bỏ máy không phản hồi.
    private string _namePrefix = "";
    private int _firstNumber = 1;

    /// <summary>Số máy đã thêm khi bấm lưu (0 = đóng/huỷ).</summary>
    public int AddedCount { get; private set; }

    public BulkAddComputersWindow()
    {
        InitializeComponent();

        PART_RowList.ItemsSource = _visibleRows;
        PART_ExistingList.ItemsSource = _existingRows;

        // Trạng thái dòng đổi liên tục khi quét / kiểm tra hàng loạt → gom lại cập nhật bảng + bộ đếm mỗi 120 ms.
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _refreshTimer.Tick += (_, _) =>
        {
            _refreshTimer.Stop();
            RefreshViews();
        };

        _rows.CollectionChanged += (_, e) =>
        {
            if (e.NewItems is not null)
                foreach (BulkComputerRow row in e.NewItems) row.PropertyChanged += OnRowPropertyChanged;
            if (e.OldItems is not null)
                foreach (BulkComputerRow row in e.OldItems) row.PropertyChanged -= OnRowPropertyChanged;
            ScheduleRefresh();
        };

        // Gợi ý 3 số đầu dải mạng của máy này — người dùng gõ tiếp số cuối.
        var subnets = ZcuAgentDiscoveryService.GetLocalSubnetBases();
        if (subnets.Count > 0) PART_StartIp.Text = subnets[0];

        foreach (var box in new TextBox[] { PART_StartIp, PART_EndIp, PART_Count })
        {
            box.PropertyChanged += (_, e) =>
            {
                if (e.Property.Name == nameof(TextBox.Text)) UpdateCreatePreview();
            };
        }

        PART_ModeEnd.Click += (_, _) => SetRangeMode(useCount: false);
        PART_ModeCount.Click += (_, _) => SetRangeMode(useCount: true);
        PART_BtnCreate.Click += OnCreateClick;
        PART_BtnApplyAll.Click += OnApplyAllClick;
        PART_BtnScan.Click += OnScanClick;
        PART_BtnCheckAll.Click += async (_, _) => await CheckAllVisibleAsync();
        PART_FilterAll.Click += (_, _) => SetFilter(RowFilter.All);
        PART_FilterSsh.Click += (_, _) => SetFilter(RowFilter.SshOk);
        PART_FilterRemote.Click += (_, _) => SetFilter(RowFilter.RemoteInstalled);
        PART_SelectAll.IsCheckedChanged += OnSelectAllChanged;
        PART_BtnCancel.Click += (_, _) => Close();
        PART_BtnSaveSelected.Click += (_, _) => SaveRows(onlyChecked: true);
        PART_BtnSaveAll.Click += (_, _) => SaveRows(onlyChecked: false);

        Closed += (_, _) =>
        {
            _closed = true;
            _refreshTimer.Stop();
            try { _lifetimeCts.Cancel(); } catch (ObjectDisposedException) { }
        };

        SetRangeMode(useCount: false);
        SetFilter(RowFilter.All);
    }

    // ── Cập nhật bảng / bộ đếm ───────────────────────────────────────────────

    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(BulkComputerRow.IsChecked):
                UpdateCounts();
                break;
            case nameof(BulkComputerRow.SshLoginOk):
            case nameof(BulkComputerRow.RemoteInstalled):
            case nameof(BulkComputerRow.CanAct):
                ScheduleRefresh();
                break;
        }
    }

    private void ScheduleRefresh()
    {
        if (_closed) return;
        _refreshTimer.Stop();
        _refreshTimer.Start();
    }

    private void RefreshViews()
    {
        if (_closed) return;
        SyncCollection(_visibleRows, _rows.Where(r => !r.IsExisting && MatchesFilter(r, _filter)).ToList());
        SyncCollection(_existingRows, _rows.Where(r => r.IsExisting).ToList());
        UpdateCounts();
    }

    /// <summary>Máy mới có khớp bộ lọc không: "SSH được" = đăng nhập SSH thành công; "Đã cài remote" = đã lấy được token.</summary>
    internal static bool MatchesFilter(BulkComputerRow row, RowFilter filter) => filter switch
    {
        RowFilter.SshOk => row.SshLoginOk == true,
        RowFilter.RemoteInstalled => row.RemoteInstalled == true,
        _ => true,
    };

    /// <summary>
    /// Đưa <paramref name="target"/> về đúng <paramref name="desired"/> bằng cách chỉ thêm/bớt phần khác (không xoá hết rồi
    /// nạp lại → bảng không nhảy về đầu khi chỉ vài dòng đổi). Hai danh sách cùng thứ tự gốc của bảng.
    /// </summary>
    internal static void SyncCollection<T>(ObservableCollection<T> target, IReadOnlyList<T> desired) where T : class
    {
        var keep = new HashSet<T>(desired, ReferenceEqualityComparer.Instance);
        for (int i = target.Count - 1; i >= 0; i--)
            if (!keep.Contains(target[i])) target.RemoveAt(i);
        for (int i = 0; i < desired.Count; i++)
            if (i >= target.Count || !ReferenceEquals(target[i], desired[i])) target.Insert(i, desired[i]);
    }

    private void UpdateCounts()
    {
        if (_closed) return;
        var newRows = _rows.Where(r => !r.IsExisting).ToList();
        int visible = _visibleRows.Count;
        int chosen = PickRowsToAdd(_visibleRows, onlyChecked: true).Count;
        int existing = _existingRows.Count;

        PART_CountAll.Text = newRows.Count.ToString();
        PART_CountSsh.Text = newRows.Count(r => r.SshLoginOk == true).ToString();
        PART_CountRemote.Text = newRows.Count(r => r.RemoteInstalled == true).ToString();

        PART_NewSectionText.Text = _filter == RowFilter.All
            ? $"Máy mới · {newRows.Count}"
            : $"Máy mới · đang hiện {visible}/{newRows.Count} ({FilterLabel(_filter)})";
        PART_SelectedText.Text = $"Đã chọn {chosen}";

        PART_FooterText.Foreground = Brushes.SlateGray;
        PART_FooterText.Text = newRows.Count == 0 && existing == 0
            ? "Chưa có máy nào — nhập dải IP rồi bấm \"Tạo danh sách\"."
            : $"Đang hiện {visible} · đã chọn {chosen}" + (existing > 0 ? $" · {existing} máy đã có bị bỏ qua" : "");
        PART_BtnSaveSelected.Content = chosen > 0 ? $"Thêm {chosen} máy đã chọn" : "Thêm máy đã chọn";
        PART_BtnSaveSelected.IsEnabled = chosen > 0;
        PART_BtnSaveAll.Content = visible > 0 ? $"Thêm tất cả ({visible} đang hiện)" : "Thêm tất cả";
        PART_BtnSaveAll.IsEnabled = visible > 0;

        PART_CheckAllText.Text = visible > 0 ? $"Kiểm tra & lấy token ({visible})" : "Kiểm tra & lấy token";
        PART_BtnCheckAll.IsEnabled = !_bulkRunning && _visibleRows.Any(r => r.CanAct);
        PART_BtnScan.IsEnabled = _scanCts != null || newRows.Count > 0;

        PART_EmptyState.IsVisible = visible == 0;
        if (newRows.Count == 0)
        {
            PART_EmptyTitle.Text = "Chưa có máy nào";
            PART_EmptyText.Text = existing > 0
                ? "Mọi IP trong dải đã có trong danh sách — xem khung bên dưới."
                : "Nhập dải IP ở cột trái rồi bấm \"Tạo danh sách\".";
        }
        else
        {
            PART_EmptyTitle.Text = "Không có máy khớp bộ lọc";
            PART_EmptyText.Text = "Chọn \"Tất cả\", hoặc bấm \"Kiểm tra & lấy token\" để cập nhật trạng thái.";
        }

        PART_ExistingCard.IsVisible = existing > 0;
        PART_ExistingText.Text = $"Đã có trong danh sách · {existing} — sẽ bỏ qua";

        bool allSelected = visible > 0 && chosen == visible;
        if (PART_SelectAll.IsChecked != allSelected)
        {
            _syncingSelectAll = true;
            try { PART_SelectAll.IsChecked = allSelected; }
            finally { _syncingSelectAll = false; }
        }

        PART_Step1.Classes.Set("done", newRows.Count > 0 || existing > 0);
        PART_Step2.Classes.Set("done", _scanDone);
        PART_Step3.Classes.Set("done", _checkDone);
    }

    private static string FilterLabel(RowFilter filter) => filter switch
    {
        RowFilter.SshOk => "SSH được",
        RowFilter.RemoteInstalled => "đã cài remote",
        _ => "tất cả",
    };

    private void SetFilter(RowFilter filter)
    {
        _filter = filter;
        PART_FilterAll.Classes.Set("kz-primary", filter == RowFilter.All);
        PART_FilterSsh.Classes.Set("kz-primary", filter == RowFilter.SshOk);
        PART_FilterRemote.Classes.Set("kz-primary", filter == RowFilter.RemoteInstalled);
        RefreshViews();
    }

    private void OnSelectAllChanged(object? sender, RoutedEventArgs e)
    {
        if (_syncingSelectAll) return;
        bool value = PART_SelectAll.IsChecked == true;
        foreach (var row in _visibleRows) row.IsChecked = value;
        UpdateCounts();
    }

    // ── Cột trái: dải IP ─────────────────────────────────────────────────────

    private void SetRangeMode(bool useCount)
    {
        _useCount = useCount;
        PART_ModeEnd.Classes.Set("kz-primary", !useCount);
        PART_ModeCount.Classes.Set("kz-primary", useCount);
        PART_EndIp.IsVisible = !useCount;
        PART_Count.IsVisible = useCount;
        UpdateCreatePreview();
    }

    private IReadOnlyList<string>? ExpandCurrentRange(out string error)
        => BulkComputerPlanner.ExpandRange(
            PART_StartIp.Text,
            _useCount ? null : PART_EndIp.Text,
            _useCount ? PART_Count.Text : null,
            out error);

    /// <summary>Nút "Tạo danh sách (N máy)" báo trước số máy sẽ tạo khi dải đang nhập hợp lệ.</summary>
    private void UpdateCreatePreview()
    {
        var ips = ExpandCurrentRange(out _);
        PART_CreateText.Text = ips is null ? "Tạo danh sách" : $"Tạo danh sách ({ips.Count} máy)";
    }

    private void OnCreateClick(object? sender, RoutedEventArgs e)
    {
        var ips = ExpandCurrentRange(out string error);
        if (ips is null)
        {
            PART_CreateMsg.Text = error;
            PART_CreateMsg.Foreground = Brushes.Red;
            return;
        }

        // Danh sách mới → kết quả quét / kiểm tra cũ không còn đúng.
        try { _scanCts?.Cancel(); } catch (ObjectDisposedException) { }

        string prefix = string.IsNullOrWhiteSpace(PART_Prefix.Text) ? "" : PART_Prefix.Text!;
        var existing = _store.GetAll();
        var byHost = existing
            .Where(p => !string.IsNullOrWhiteSpace(p.Host))
            .GroupBy(p => p.Host.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        int number = BulkComputerPlanner.NextNameNumber(prefix, existing.Select(p => p.Name));
        _namePrefix = prefix;
        _firstNumber = number;

        string user = PART_SharedUser.Text?.Trim() ?? "";
        string pass = PART_SharedPassword.Text ?? "";
        string token = PART_SharedToken.Text?.Trim() ?? "";
        string port = TryParsePort(PART_SharedPort.Text, out int sp) ? sp.ToString() : DefaultAgentPort.ToString();

        // Clear() báo Reset (không kèm danh sách dòng cũ) → tự gỡ handler của các dòng cũ trước.
        foreach (var old in _rows) old.PropertyChanged -= OnRowPropertyChanged;
        _rows.Clear();
        foreach (var ip in ips)
        {
            if (byHost.TryGetValue(ip, out var known))
            {
                _rows.Add(new BulkComputerRow
                {
                    IsExisting = true,
                    Name = known.DisplayName,
                    Host = ip,
                    SshUser = known.SshUsername ?? "",
                    PortText = known.Port.ToString(),
                });
                continue;
            }

            var newRow = new BulkComputerRow
            {
                Host = ip,
                SshUser = user,
                SshPassword = pass,
                Token = token,
                PortText = port,
            };
            newRow.SetAutoName(BulkComputerPlanner.BuildName(prefix, number++));
            _rows.Add(newRow);
        }

        _scanDone = false;
        _checkDone = false;
        int skipped = _rows.Count(r => r.IsExisting);
        PART_CreateMsg.Foreground = Brushes.Green;
        PART_CreateMsg.Text = $"Đã tạo {_rows.Count} dòng ({ips[0]} → {ips[^1]})" +
                              (skipped > 0 ? $", {skipped} máy đã có sẽ bỏ qua." : ".");
        ShowScanSummary("Đã tạo danh sách — bấm \"Quét\" để xem máy nào đang bật (máy không phản hồi sẽ bị bỏ).", null);
        PART_BulkMsg.IsVisible = false;
        SetFilter(RowFilter.All);
    }

    // ── Nút Quét: cổng SSH + cổng Remote Agent ───────────────────────────────

    private async void OnScanClick(object? sender, RoutedEventArgs e)
    {
        if (_scanCts is { } running)
        {
            try { running.Cancel(); } catch (ObjectDisposedException) { }   // đang quét → bấm lần nữa = dừng
            return;
        }

        var rows = _rows.Where(r => r.CanEdit && !string.IsNullOrWhiteSpace(r.Host)).ToList();
        if (rows.Count == 0)
        {
            ShowScanSummary("Không có máy nào để quét.", false);
            return;
        }

        var rowsByHost = rows
            .GroupBy(r => r.Host.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var targets = rowsByHost
            .Select(kv => new HostScanTarget(kv.Key, DefaultSshPort, ParsePortOrDefault(kv.Value[0].PortText)))
            .ToList();

        var cts = CancellationTokenSource.CreateLinkedTokenSource(_lifetimeCts.Token);
        _scanCts = cts;
        PART_ScanText.Text = "Dừng quét";
        foreach (var r in rows) r.SetScanning();

        // Kết quả gom vào đây (thread nền) — quét xong mới áp dụng đầy đủ + đếm,
        // không phụ thuộc thứ tự các lệnh Post về UI thread.
        var results = new ConcurrentDictionary<string, HostScanResult>(StringComparer.OrdinalIgnoreCase);
        int done = 0, total = targets.Count;
        ShowScanSummary($"Đang quét 0/{total} máy…", null);

        try
        {
            await ZcuAgentDiscoveryService.ScanHostsAsync(
                targets,
                result =>
                {
                    results[result.Host] = result;
                    int d = Interlocked.Increment(ref done);
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (_scanCts != cts) return;   // lượt quét đã kết thúc / bị thay
                        ApplyScanResult(rowsByHost, result);
                        ShowScanSummary($"Đang quét {d}/{total} máy…", null);
                    });
                },
                cancellationToken: cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Bấm Dừng / tạo danh sách mới / đóng cửa sổ.
        }
        catch (Exception ex)
        {
            if (!_closed) ShowScanSummary("Lỗi khi quét: " + ex.Message, false);
        }
        finally
        {
            if (_scanCts == cts) _scanCts = null;
            cts.Dispose();
        }

        if (_closed) return;
        PART_ScanText.Text = "Quét";
        foreach (var result in results.Values) ApplyScanResult(rowsByHost, result);
        foreach (var r in rows.Where(r => !results.ContainsKey(r.Host.Trim()))) r.ClearScan();

        bool stillListed = rows.Any(_rows.Contains);
        if (stillListed)
        {
            _scanDone = true;
            string summary = BuildScanSummary(results.Values, total);
            // Máy không phản hồi cả SSH lẫn Remote → bỏ khỏi danh sách sẽ thêm.
            int removed = RemoveUnresponsiveAndRenumber(_rows, results, _namePrefix, _firstNumber);
            if (removed > 0) summary += $" Đã bỏ {removed} máy không phản hồi khỏi danh sách.";
            ShowScanSummary(results.Count < total ? "Đã dừng quét. " + summary : summary, results.Count == total ? true : null);
        }
        RefreshViews();
    }

    /// <summary>
    /// Bỏ khỏi bảng các máy ĐÃ quét mà không phản hồi cả SSH lẫn Remote (máy chưa quét tới — VD bấm Dừng — và máy
    /// đã có trong danh sách thì giữ), rồi đánh số lại liền mạch các tên tự sinh (tên người dùng đã sửa thì giữ).
    /// Trả về số dòng đã bỏ.
    /// </summary>
    internal static int RemoveUnresponsiveAndRenumber(IList<BulkComputerRow> rows,
        IReadOnlyDictionary<string, HostScanResult> results, string prefix, int firstNumber)
    {
        int removed = 0;
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            var row = rows[i];
            if (row.IsExisting) continue;
            if (results.TryGetValue(row.Host.Trim(), out var result) && !result.SshAvailable && !result.AgentAvailable)
            {
                rows.RemoveAt(i);
                removed++;
            }
        }

        if (removed > 0)
        {
            int number = firstNumber;
            foreach (var row in rows.Where(r => !r.IsExisting && r.HasAutoName))
                row.SetAutoName(BulkComputerPlanner.BuildName(prefix, number++));
        }
        return removed;
    }

    private static void ApplyScanResult(Dictionary<string, List<BulkComputerRow>> rowsByHost, HostScanResult result)
    {
        if (!rowsByHost.TryGetValue(result.Host, out var list)) return;
        foreach (var r in list)
            r.ApplyScan(result.SshAvailable, result.AgentAvailable, result.Agent?.ServerName, result.Agent?.TlsCertFingerprint);
    }

    internal static string BuildScanSummary(IEnumerable<HostScanResult> results, int total)
    {
        var list = results.ToList();
        int ssh = list.Count(r => r.SshAvailable);
        int agent = list.Count(r => r.AgentAvailable);
        int both = list.Count(r => r.SshAvailable && r.AgentAvailable);
        int none = list.Count(r => !r.SshAvailable && !r.AgentAvailable);
        return $"Kết quả quét {list.Count}/{total} máy: có SSH {ssh} · đã cài Remote {agent} · có cả hai {both} · không phản hồi {none}.";
    }

    // ── Đăng nhập chung ──────────────────────────────────────────────────────

    private void OnApplyAllClick(object? sender, RoutedEventArgs e)
    {
        string user = PART_SharedUser.Text?.Trim() ?? "";
        string pass = PART_SharedPassword.Text ?? "";
        string token = PART_SharedToken.Text?.Trim() ?? "";
        string portRaw = PART_SharedPort.Text?.Trim() ?? "";
        bool portOk = TryParsePort(portRaw, out int port);
        if (portRaw.Length > 0 && !portOk)
        {
            ShowBulkMessage("Cổng TCP phải là số từ 1 đến 65535.", isError: true);
            return;
        }

        int count = 0;
        foreach (var row in _rows.Where(r => r.CanEdit))
        {
            if (user.Length > 0) row.SshUser = user;
            if (pass.Length > 0) row.SshPassword = pass;
            if (token.Length > 0) row.Token = token;
            if (portOk) row.PortText = port.ToString();
            count++;
        }

        ShowBulkMessage(count == 0
                ? "Chưa có dòng nào — bấm \"Tạo danh sách\" trước."
                : $"Đã áp dụng cho {count} máy mới (ô bỏ trống thì giữ nguyên giá trị từng dòng).",
            isError: count == 0);
    }

    // ── "Kiểm tra & lấy token" (gộp Kiểm tra SSH + Lấy token) ────────────────

    private async void OnRowCheckClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: BulkComputerRow row }) await CheckRowAsync(row);
    }

    private void OnRowRemoveClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: BulkComputerRow row } && row.CanAct) _rows.Remove(row);
    }

    private async Task CheckAllVisibleAsync()
    {
        var rows = _visibleRows.Where(r => r.CanAct).ToList();
        if (rows.Count == 0) return;

        _bulkRunning = true;
        UpdateCounts();
        ShowBulkMessage($"Đang kiểm tra SSH & lấy token cho {rows.Count} máy…", isError: false);
        int skipped = 0;
        try
        {
            using var throttle = new SemaphoreSlim(MaxParallelSsh);
            var tasks = rows.Select(async row =>
            {
                if (row.SshAvailable == false)
                {
                    row.SetStatus("Bỏ qua — quét thấy cổng SSH đóng", null);
                    Interlocked.Increment(ref skipped);
                    return;
                }
                await throttle.WaitAsync();
                try
                {
                    if (!_closed) await CheckRowAsync(row);
                }
                finally
                {
                    throttle.Release();
                }
            });
            await Task.WhenAll(tasks);
        }
        finally
        {
            _bulkRunning = false;
        }

        if (_closed) return;
        int sshOk = rows.Count(r => r.SshLoginOk == true);
        int remote = rows.Count(r => r.RemoteInstalled == true);
        int failed = rows.Count(r => r.SshLoginOk == false);
        ShowBulkMessage($"Kiểm tra xong {rows.Count} máy: SSH được {sshOk} · đã cài remote {remote} · lỗi {failed}" +
                        (skipped > 0 ? $" · bỏ qua {skipped} (cổng SSH đóng)." : "."), isError: failed > 0);
        RefreshViews();
    }

    private async Task CheckRowAsync(BulkComputerRow row)
    {
        if (!row.CanAct) return;
        if (string.IsNullOrWhiteSpace(row.Host) || string.IsNullOrWhiteSpace(row.SshUser))
        {
            row.ApplyCheckError("Thiếu IP / user", "Cần nhập IP và SSH user/password trước (ô Đăng nhập chung hoặc từng dòng).");
            return;
        }

        row.IsBusy = true;
        try
        {
            var result = await new ZcuRemoteInstallerService().CheckSshAndReadAgentConfigAsync(new SshInstallerOptions
            {
                Host = row.Host.Trim(),
                SshPort = DefaultSshPort,
                Username = row.SshUser.Trim(),
                Password = row.SshPassword,
            }, SshCheckTimeout);
            if (_closed) return;
            if (result.AgentConfig is { } cfg)
            {
                row.Token = cfg.Token;
                row.PortText = cfg.Port.ToString();
            }
            row.ApplyCheckSuccess(result.Os == RemoteOsType.Windows ? "Windows" : "Linux", result.AgentConfig is not null);
        }
        catch (Exception ex)
        {
            if (!_closed)
            {
                var (shortLabel, detail) = DescribeSshError(ex);
                row.ApplyCheckError(shortLabel, detail);
            }
        }
        finally
        {
            row.IsBusy = false;
            _checkDone = true;
            ScheduleRefresh();
        }
    }

    /// <summary>Nhãn ngắn (hiện trên dòng) + mô tả đầy đủ (tooltip) cho lỗi SSH.</summary>
    internal static (string Short, string Detail) DescribeSshError(Exception ex) => ex switch
    {
        SshAuthenticationException => ("Sai mật khẩu", "Tới được máy đích nhưng đăng nhập thất bại: sai SSH user hoặc password."),
        SocketException => ("Không kết nối", "Không kết nối được cổng SSH (máy tắt, sai IP hoặc chưa bật SSH)."),
        SshOperationTimeoutException => ("Hết thời gian", "Hết thời gian chờ SSH (máy tắt / sai IP?)."),
        ArgumentException => ("User không hợp lệ", ex.Message),
        _ => ("Lỗi SSH", "Lỗi SSH: " + ex.Message),
    };

    // ── Lưu ──────────────────────────────────────────────────────────────────

    /// <summary>Dòng sẽ được thêm: máy mới (chưa có trong danh sách), chỉ lấy dòng đã tick nếu <paramref name="onlyChecked"/>.</summary>
    internal static List<BulkComputerRow> PickRowsToAdd(IEnumerable<BulkComputerRow> rows, bool onlyChecked)
        => rows.Where(r => !r.IsExisting && (!onlyChecked || r.IsChecked)).ToList();

    private async void SaveRows(bool onlyChecked)
    {
        if (_saving || _closed) return;
        _saving = true;
        PART_BtnSaveSelected.IsEnabled = false;
        PART_BtnSaveAll.IsEnabled = false;
        try
        {
            // Chỉ các máy đang hiện (đúng bộ lọc) — như số đếm trên nút.
            var candidates = PickRowsToAdd(_visibleRows, onlyChecked);
            if (candidates.Count == 0)
            {
                ShowFooter(onlyChecked ? "Chưa tick máy nào đang hiện." : "Không có máy mới nào đang hiện để thêm.", isError: true);
                return;
            }
            if (candidates.Any(r => r.IsBusy))
            {
                ShowFooter("Đợi các máy đang kiểm tra chạy xong rồi thêm.", isError: true);
                return;
            }

            var knownHosts = new HashSet<string>(
                _store.GetAll().Where(p => !string.IsNullOrWhiteSpace(p.Host)).Select(p => p.Host.Trim()),
                StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var profiles = new List<ComputerProfile>();
            var dupErrors = new List<string>();
            int invalid = 0;

            foreach (var row in candidates)
            {
                string host = row.Host.Trim();
                string? error = null;
                int port = 0;
                if (host.Length == 0) error = "Thiếu IP";
                else if (host.Any(char.IsWhiteSpace)) error = "IP không hợp lệ";
                else if (!TryParsePort(row.PortText, out port)) error = "Cổng phải 1–65535";
                else if (knownHosts.Contains(host))
                {
                    error = "IP đã có trong danh sách";
                    dupErrors.Add($"{host} (đã có trong danh sách)");
                }
                else if (!seen.Add(host))
                {
                    error = "Trùng IP với dòng khác";
                    dupErrors.Add($"{host} (trùng với dòng khác)");
                }

                if (error != null)
                {
                    row.SetStatus("✕ " + error, false);
                    invalid++;
                    continue;
                }

                row.ClearMessage();
                profiles.Add(new ComputerProfile
                {
                    Name = row.Name.Trim(),
                    Host = host,
                    Port = port,
                    Token = row.Token.Trim(),
                    SshPort = DefaultSshPort,
                    SshUsername = row.SshUser.Trim(),
                    SshPassword = row.SshPassword,
                    TlsCertFingerprint = row.TlsCertFingerprint,
                });
            }

            if (invalid > 0)
            {
                ShowFooter($"{invalid} dòng chưa hợp lệ (nhãn đỏ ở cột Trạng thái) — sửa hoặc bỏ dòng rồi bấm lại.", isError: true);
                if (dupErrors.Count > 0)
                {
                    string listText = string.Join("\n• ", dupErrors.Take(5));
                    string extra = dupErrors.Count > 5 ? $"\n... và {dupErrors.Count - 5} IP trùng khác." : "";
                    string msg = $"Phát hiện {dupErrors.Count} dòng có địa chỉ IP bị trùng (không thể thêm):\n• {listText}{extra}\n\nVui lòng sửa IP khác hoặc bỏ chọn / xóa các dòng bị đánh dấu đỏ.";
                    await KzMessageBox.ShowAsync(this, "Trùng địa chỉ IP", msg, KzMessageBoxButtons.Ok, KzMessageBoxKind.Warning);
                }
                return;
            }

            _store.SaveMany(profiles);
            AddedCount = profiles.Count;
            Close();
        }
        finally
        {
            _saving = false;
            if (!_closed)
            {
                // Khôi phục trạng thái Enabled của nút lưu theo số dòng thực tế (tránh ghi đè ShowFooter nếu có).
                var vis = _visibleRows.Count;
                var ch = PickRowsToAdd(_visibleRows, onlyChecked: true).Count;
                PART_BtnSaveSelected.IsEnabled = ch > 0;
                PART_BtnSaveAll.IsEnabled = vis > 0;
            }
        }
    }

    // ── Tiện ích ─────────────────────────────────────────────────────────────

    private static bool TryParsePort(string? text, out int port)
        => int.TryParse(text?.Trim(), out port) && port is > 0 and <= 65535;

    private static int ParsePortOrDefault(string? text)
        => TryParsePort(text, out int port) ? port : DefaultAgentPort;

    private void ShowScanSummary(string text, bool? ok)
    {
        PART_ScanSummary.Text = text;
        PART_ScanSummary.Foreground = ok switch
        {
            true => Brushes.Green,
            false => Brushes.Red,
            _ => NeutralTextBrush,
        };
    }

    private void ShowBulkMessage(string text, bool isError)
    {
        PART_BulkMsg.Text = text;
        PART_BulkMsg.Foreground = isError ? Brushes.Red : Brushes.Green;
        PART_BulkMsg.IsVisible = true;
    }

    private void ShowFooter(string text, bool isError)
    {
        PART_FooterText.Text = text;
        PART_FooterText.Foreground = isError ? Brushes.Red : Brushes.SlateGray;
    }
}
