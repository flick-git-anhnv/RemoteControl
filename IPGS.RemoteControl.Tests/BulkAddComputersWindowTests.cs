using IPGS.RemoteControl.CcuClient;
using IPGS.RemoteControl.CcuUI.Views;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>Cửa sổ "Thêm nhiều máy": quét xong thì bỏ máy không phản hồi và đánh số lại tên tự sinh.</summary>
[Trait("Cluster", "C09-CcuUI")]
public class BulkAddComputersWindowTests
{
    private static BulkComputerRow Row(string host, string autoName)
    {
        var row = new BulkComputerRow { Host = host };
        row.SetAutoName(autoName);
        return row;
    }

    private static HostScanResult Result(string host, bool ssh, bool agent)
        => new(host, ssh, agent ? new DiscoveredZcuAgent(host, 17600, "agent", 1920, 1080) : null);

    [Fact]
    public void RemoveUnresponsive_DropsOnlyScannedRowsWithNeitherSshNorRemote()
    {
        var rows = new List<BulkComputerRow>
        {
            Row("192.168.1.10", "PC1"),   // SSH + Remote
            Row("192.168.1.11", "PC2"),   // không phản hồi → bỏ
            Row("192.168.1.12", "PC3"),   // chỉ SSH
            Row("192.168.1.13", "PC4"),   // chỉ Remote
            Row("192.168.1.14", "PC5"),   // chưa quét tới (bấm Dừng) → giữ
            new BulkComputerRow { IsExisting = true, Host = "192.168.1.15", Name = "Trạm cổng" },   // đã có → giữ
        };
        var results = new Dictionary<string, HostScanResult>(StringComparer.OrdinalIgnoreCase)
        {
            ["192.168.1.10"] = Result("192.168.1.10", true, true),
            ["192.168.1.11"] = Result("192.168.1.11", false, false),
            ["192.168.1.12"] = Result("192.168.1.12", true, false),
            ["192.168.1.13"] = Result("192.168.1.13", false, true),
            ["192.168.1.15"] = Result("192.168.1.15", false, false),
        };

        int removed = BulkAddComputersWindow.RemoveUnresponsiveAndRenumber(rows, results, "PC", 1);

        Assert.Equal(1, removed);
        Assert.Equal(new[] { "192.168.1.10", "192.168.1.12", "192.168.1.13", "192.168.1.14", "192.168.1.15" },
            rows.Select(r => r.Host));
    }

    [Fact]
    public void RemoveUnresponsive_RenumbersAutoNames_KeepsUserEditedNames()
    {
        var edited = Row("10.0.0.3", "PC8");
        edited.Name = "Cổng vào";
        var rows = new List<BulkComputerRow> { Row("10.0.0.1", "PC6"), Row("10.0.0.2", "PC7"), edited, Row("10.0.0.4", "PC9") };
        var results = new Dictionary<string, HostScanResult>
        {
            ["10.0.0.1"] = Result("10.0.0.1", false, false),
            ["10.0.0.2"] = Result("10.0.0.2", true, false),
            ["10.0.0.3"] = Result("10.0.0.3", true, true),
            ["10.0.0.4"] = Result("10.0.0.4", true, true),
        };

        BulkAddComputersWindow.RemoveUnresponsiveAndRenumber(rows, results, "PC", 6);

        Assert.Equal(new[] { "PC6", "Cổng vào", "PC7" }, rows.Select(r => r.Name));
    }

    [Fact]
    public void PickRowsToAdd_Selected_OnlyTickedNewRows_All_EveryNewRow()
    {
        var ticked = Row("10.0.0.1", "PC1");
        ticked.IsChecked = true;
        var notTicked = Row("10.0.0.2", "PC2");
        var existingTicked = new BulkComputerRow { IsExisting = true, Host = "10.0.0.3", Name = "Đã có", IsChecked = true };
        var rows = new[] { ticked, notTicked, existingTicked };

        Assert.Equal(new[] { ticked }, BulkAddComputersWindow.PickRowsToAdd(rows, onlyChecked: true));
        Assert.Equal(new[] { ticked, notTicked }, BulkAddComputersWindow.PickRowsToAdd(rows, onlyChecked: false));
    }

    [Fact]
    public void MatchesFilter_SshOk_IsLoginSuccess_RemoteInstalled_IsTokenRead()
    {
        var unchecked_ = Row("10.0.0.1", "PC1");
        var sshOnly = Row("10.0.0.2", "PC2");
        sshOnly.ApplyCheckSuccess("Linux", remoteInstalled: false);
        var withRemote = Row("10.0.0.3", "PC3");
        withRemote.ApplyCheckSuccess("Windows", remoteInstalled: true);
        var failed = Row("10.0.0.4", "PC4");
        failed.ApplyCheckError("Sai mật khẩu", "…");
        // Quét thấy cổng SSH mở nhưng chưa đăng nhập → KHÔNG tính là "SSH được".
        var scannedOnly = Row("10.0.0.5", "PC5");
        scannedOnly.ApplyScan(sshAvailable: true, agentAvailable: true, "agent", "AB");

        var all = new[] { unchecked_, sshOnly, withRemote, failed, scannedOnly };
        Assert.Equal(all, all.Where(r => BulkAddComputersWindow.MatchesFilter(r, BulkAddComputersWindow.RowFilter.All)));
        Assert.Equal(new[] { sshOnly, withRemote }, all.Where(r => BulkAddComputersWindow.MatchesFilter(r, BulkAddComputersWindow.RowFilter.SshOk)));
        Assert.Equal(new[] { withRemote }, all.Where(r => BulkAddComputersWindow.MatchesFilter(r, BulkAddComputersWindow.RowFilter.RemoteInstalled)));
    }

    [Fact]
    public void SyncCollection_OnlyAddsAndRemovesDifferences_KeepingOrder()
    {
        var a = Row("1", "A"); var b = Row("2", "B"); var c = Row("3", "C"); var d = Row("4", "D");
        var target = new System.Collections.ObjectModel.ObservableCollection<BulkComputerRow> { a, b, c };
        var resets = 0;
        target.CollectionChanged += (_, e) =>
        {
            if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset) resets++;
        };

        BulkAddComputersWindow.SyncCollection(target, new[] { a, c, d });
        Assert.Equal(new[] { a, c, d }, target);

        BulkAddComputersWindow.SyncCollection(target, new[] { b, d });
        Assert.Equal(new[] { b, d }, target);
        Assert.Equal(0, resets);   // không xoá hết rồi nạp lại (bảng không nhảy về đầu)
    }

    [Fact]
    public void RowPills_ReflectCheckResult()
    {
        var row = Row("10.0.0.1", "PC1");
        Assert.Equal("Chưa kiểm tra", row.Pill1Text);
        Assert.False(row.HasPill2);

        row.IsBusy = true;
        Assert.StartsWith("⟳", row.Pill1Text);
        Assert.False(row.CanAct);
        row.IsBusy = false;

        row.ApplyCheckSuccess("Linux", remoteInstalled: true);
        Assert.Equal("✓ SSH", row.Pill1Text);
        Assert.Equal("✓ Remote", row.Pill2Text);
        Assert.Equal(true, row.SshLoginOk);
        Assert.Equal(true, row.RemoteInstalled);

        row.ApplyCheckSuccess("Linux", remoteInstalled: false);
        Assert.Equal("– Chưa cài", row.Pill2Text);

        row.ApplyCheckError("Sai mật khẩu", "Tới được máy đích nhưng đăng nhập thất bại");
        Assert.Equal("✕ Sai mật khẩu", row.Pill1Text);
        Assert.False(row.HasPill2);
        Assert.Equal(false, row.SshLoginOk);
        Assert.Contains("đăng nhập thất bại", row.StatusTooltip);
    }

    [Fact]
    public void DescribeSshError_MapsToShortLabels()
    {
        Assert.Equal("Sai mật khẩu", BulkAddComputersWindow.DescribeSshError(new Renci.SshNet.Common.SshAuthenticationException("x")).Short);
        Assert.Equal("Không kết nối", BulkAddComputersWindow.DescribeSshError(new System.Net.Sockets.SocketException()).Short);
        Assert.Equal("Hết thời gian", BulkAddComputersWindow.DescribeSshError(new Renci.SshNet.Common.SshOperationTimeoutException("x")).Short);
        Assert.Equal("User không hợp lệ", BulkAddComputersWindow.DescribeSshError(new ArgumentException("bad user")).Short);
        Assert.Equal("Lỗi SSH", BulkAddComputersWindow.DescribeSshError(new InvalidOperationException("x")).Short);
    }

    [Fact]
    public void RemoveUnresponsive_AllResponding_KeepsRowsAndNames()
    {
        var rows = new List<BulkComputerRow> { Row("10.0.0.1", "PC1"), Row("10.0.0.2", "PC2") };
        var results = new Dictionary<string, HostScanResult>
        {
            ["10.0.0.1"] = Result("10.0.0.1", true, false),
            ["10.0.0.2"] = Result("10.0.0.2", false, true),
        };

        Assert.Equal(0, BulkAddComputersWindow.RemoveUnresponsiveAndRenumber(rows, results, "PC", 1));
        Assert.Equal(new[] { "PC1", "PC2" }, rows.Select(r => r.Name));
    }

    [Fact]
    public void ClearMessage_ClearsSaveValidationError_RestoringCheckPill()
    {
        var row = Row("10.0.0.5", "PC5");
        row.ApplyCheckSuccess("Linux", remoteInstalled: true);
        row.SetStatus("✕ IP đã có trong danh sách", false);
        Assert.Equal("✕ IP đã có trong danh sách", row.Pill1Text);
        Assert.False(row.HasPill2);

        row.ClearMessage();

        Assert.Equal("✓ SSH", row.Pill1Text);
        Assert.True(row.HasPill2);
        Assert.Equal("✓ Remote", row.Pill2Text);
    }
}
