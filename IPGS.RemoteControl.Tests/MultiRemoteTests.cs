using System.ComponentModel;
using Avalonia.Media;
using IPGS.RemoteControl.CcuClient;
using IPGS.RemoteControl.CcuUI.ViewModels;
using IPGS.RemoteControl.CcuUI.Views;
using Xunit;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C09-CcuUI")]
public class MultiRemoteTests
{
    private static ComputerProfile MakeProfile(string name, string host, bool isSelected, bool agentReachable)
    {
        var p = new ComputerProfile
        {
            Name = name,
            Host = host,
            Port = 17600,
            IsSelected = isSelected
        };
        p.ApplyStatusResult(new ComputerStatusProbeResult(SshReachable: true, AgentReachable: agentReachable));
        return p;
    }

    [Fact]
    public void SelectMultiRemoteTargets_WhenNoneSelected_ReturnsEmpty_NeverFallsBackToAgentReachable()
    {
        var profiles = new[]
        {
            MakeProfile("Kiosk 01", "192.168.21.33", isSelected: false, agentReachable: true),
            MakeProfile("Kiosk 02", "192.168.21.34", isSelected: false, agentReachable: true),
        };

        var targets = ConnectionEntryWindow.SelectMultiRemoteTargets(profiles);

        Assert.Empty(targets);
        Assert.Empty(ConnectionEntryWindow.SelectMultiRemoteTargets(null));
        Assert.Empty(ConnectionEntryWindow.SelectMultiRemoteTargets(Array.Empty<ComputerProfile>()));
    }

    [Fact]
    public void SelectMultiRemoteTargets_ReturnsOnlyTickedProfiles_RegardlessOfReachability()
    {
        var p1 = MakeProfile("Kiosk 01", "192.168.21.33", isSelected: true, agentReachable: false);
        var p2 = MakeProfile("Kiosk 02", "192.168.21.34", isSelected: false, agentReachable: true);
        var p3 = MakeProfile("Kiosk 03", "192.168.21.35", isSelected: true, agentReachable: true);

        var targets = ConnectionEntryWindow.SelectMultiRemoteTargets(new[] { p1, p2, p3 });

        Assert.Equal(2, targets.Count);
        Assert.Same(p1, targets[0]);
        Assert.Same(p3, targets[1]);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1, 2)]
    [InlineData(3, 2, 2)]
    [InlineData(4, 2, 2)]
    [InlineData(5, 2, 3)]
    [InlineData(6, 2, 3)]
    [InlineData(7, 3, 3)]
    [InlineData(8, 3, 3)]
    [InlineData(9, 3, 3)]
    [InlineData(10, 3, 4)]   // vuông → thêm cột: 3×3 → 3×4
    [InlineData(12, 3, 4)]
    [InlineData(13, 4, 4)]
    [InlineData(17, 4, 5)]
    [InlineData(21, 5, 5)]
    [InlineData(100, 10, 10)]
    [InlineData(101, 11, 10)] // quá 10 × 10 → thêm hàng (cuộn dọc)
    public void ComputeAutoGrid_ReturnsExpectedRowsAndColumns(int sessionCount, int expectedRows, int expectedCols)
    {
        var (rows, cols) = MultiRemoteWindow.ComputeAutoGrid(sessionCount);

        Assert.Equal(expectedRows, rows);
        Assert.Equal(expectedCols, cols);
    }

    [Theory]
    [InlineData(1, true, 1, 1, 1, 1, false)]
    [InlineData(4, true, 1, 1, 2, 2, false)]
    [InlineData(9, true, 1, 1, 3, 3, false)]
    [InlineData(10, true, 1, 1, 3, 4, false)]
    [InlineData(13, true, 1, 1, 4, 4, true)]
    [InlineData(5, false, 2, 2, 3, 2, false)]
    [InlineData(7, false, 2, 2, 4, 2, true)]
    [InlineData(2, false, 3, 3, 3, 3, false)]
    [InlineData(1, false, 0, 0, 1, 1, false)]
    public void ComputeGridDimensions_ComputesScrollAndOverflowRowsCorrectly(
        int sessionCount, bool isAuto, int customRows, int customCols,
        int expectedRows, int expectedCols, bool expectedAllowScroll)
    {
        var (rows, cols, allowScroll) = MultiRemoteWindow.ComputeGridDimensions(
            sessionCount, isAuto, customRows, customCols);

        Assert.Equal(expectedRows, rows);
        Assert.Equal(expectedCols, cols);
        Assert.Equal(expectedAllowScroll, allowScroll);
    }

    [Theory]
    [InlineData("3", 2, 3)]
    [InlineData(" 4 ", 2, 4)]
    [InlineData("0", 2, 2)]
    [InlineData("-5", 2, 2)]
    [InlineData("abc", 2, 2)]
    [InlineData("", 2, 2)]
    [InlineData(null, 2, 2)]
    [InlineData("99", 2, 10)]
    public void ParseGridDimension_ClampsAndFallsBackSafely(string? input, int fallback, int expected)
    {
        Assert.Equal(expected, MultiRemoteWindow.ParseGridDimension(input, fallback));
    }

    [Theory]
    [InlineData("Kiosk Tủ Đồ 01", "192.168.21.33", true, "All", "", true)]
    [InlineData("Kiosk Tủ Đồ 01", "192.168.21.33", true, "Active", "", true)]
    [InlineData("Kiosk Tủ Đồ 01", "192.168.21.33", true, "Idle", "", false)]
    [InlineData("Kiosk Tủ Đồ 01", "192.168.21.33", false, "Active", "", false)]
    [InlineData("Kiosk Tủ Đồ 01", "192.168.21.33", false, "Idle", "", true)]
    [InlineData("Kiosk Tủ Đồ 01", "192.168.21.33", true, "All", "tủ đồ", true)]
    [InlineData("Kiosk Tủ Đồ 01", "192.168.21.33", true, "All", "21.33", true)]
    [InlineData("Kiosk Tủ Đồ 01", "192.168.21.33", true, "All", "21.99", false)]
    public void MatchesSidebarFilter_FiltersByStatusAndCaseInsensitiveQuery(
        string displayName, string host, bool isActive,
        string filterName, string query, bool expected)
    {
        var filter = Enum.Parse<MultiRemoteWindow.SidebarFilter>(filterName);
        Assert.Equal(expected, MultiRemoteWindow.MatchesSidebarFilter(displayName, host, isActive, filter, query));
    }

    [Fact]
    public void RemoteScreenViewModel_UniformDisplayMode_DoesNotConflictAndPreservesAspect()
    {
        using var vm = new RemoteScreenViewModel
        {
            DisplayMode = RemoteDisplayMode.Uniform
        };

        Assert.Equal(RemoteDisplayMode.Uniform, vm.DisplayMode);
        Assert.Equal(Stretch.Uniform, vm.ImageStretch);

        // Portrait 1080x1920 inside 1600x900 cell (letterboxed horizontally)
        RemoteScreenViewModel.MapToZcuCoords(
            controlX: 800, controlY: 450,
            controlW: 1600, controlH: 900,
            screenW: 1080, screenH: 1920,
            vm.DisplayMode,
            out int zx, out int zy);

        Assert.InRange(zx, 538, 541);
        Assert.InRange(zy, 958, 961);
    }

    [Fact]
    public void RemoteScreenViewModel_PropertyChangedUnsubscription_AndDispose_AreCleanAndIdempotent()
    {
        var vm = new RemoteScreenViewModel { DisplayMode = RemoteDisplayMode.Uniform };
        int notifications = 0;
        PropertyChangedEventHandler handler = (_, _) => notifications++;

        vm.PropertyChanged += handler;
        vm.StatusText = "Đang kết nối...";
        Assert.Equal(1, notifications);

        vm.PropertyChanged -= handler;
        vm.StatusText = "Đã ngắt kết nối";
        Assert.Equal(1, notifications);

        vm.Dispose();
        vm.Dispose();
    }

    // ── Lưới theo ô cố định (ô trống + kéo thả) ──────────────────────────

    // ── Vùng: lưới Tự động / mở rộng lưới khi kéo thả (C09 · MultiRemote-Grid) ──

    [Fact]
    public void ComputeAutoGrid_GrowsInSameOrderAsExpandGrid()
    {
        // Lưới Tự động đầy, thêm 1 máy → đúng bằng mở rộng 1 bậc (vuông trước, vuông thì thêm cột).
        for (int n = 1; n < 100; n++)
        {
            var (r, c) = MultiRemoteWindow.ComputeAutoGrid(n);
            Assert.True(r * c >= n, $"{n} máy không đủ chỗ trong {r}×{c}");
            if (r * c == n) Assert.Equal(MultiRemoteWindow.ExpandGrid(r, c), MultiRemoteWindow.ComputeAutoGrid(n + 1));
        }
    }

    [Theory]
    [InlineData(4, true, 1, 1, 2, 3)]     // Tự động 2×2 đầy → 2×3 (vẫn Tự động)
    [InlineData(6, true, 1, 1, 3, 3)]     // Tự động 2×3 đầy → 3×3
    [InlineData(9, true, 1, 1, 3, 4)]
    [InlineData(100, true, 1, 1, 11, 10)] // Tự động vượt 10 × 10 → thêm hàng cuộn
    [InlineData(4, false, 2, 2, 2, 3)]    // thủ công 2×2 đầy → 2×3
    [InlineData(6, false, 2, 3, 3, 3)]
    [InlineData(9, false, 3, 3, 3, 4)]
    public void GrowGridForDrop_FullGrid_GrowsOneStep(int count, bool isAuto, int rows, int cols, int expRows, int expCols)
    {
        Assert.Equal((expRows, expCols), MultiRemoteWindow.GrowGridForDrop(count, isAuto, rows, cols));
    }

    [Fact]
    public void GrowGridForDrop_ManualGridAtMax_ReturnsNull()
    {
        Assert.Null(MultiRemoteWindow.GrowGridForDrop(100, isAuto: false, customRows: 10, customCols: 10));
    }

    [Fact]
    public void AutoGrid_DropOnFull2x2_NewMachineGoesTopRight_OthersKeepRowAndColumn()
    {
        // Mô phỏng RefreshLayout: đổi số cột → RemapSlots, rồi SyncSlots xếp máy mới.
        var slots = new List<string?> { "a", "b", "c", "d" };                    // Tự động 2×2
        var sessions = new List<string> { "a", "b", "c", "d", "e" };
        var (rows, cols) = MultiRemoteWindow.ComputeAutoGrid(sessions.Count);    // 2×3
        MultiRemoteWindow.RemapSlots(slots, 2, rows, cols);
        MultiRemoteWindow.SyncSlots(slots, sessions, rows * cols);
        Assert.Equal(new string?[] { "a", "b", "e", "c", "d", null }, slots);
    }

    [Fact]
    public void AutoGrid_CloseSession_GridShrinks_MachinesKeepRowAndColumn()
    {
        var slots = new List<string?> { "a", "b", "x", "c", "d", null };          // Tự động 2×3, đóng "x"
        var sessions = new List<string> { "a", "b", "c", "d" };
        var (rows, cols) = MultiRemoteWindow.ComputeAutoGrid(sessions.Count);    // 2×2
        MultiRemoteWindow.RemapSlots(slots, 3, rows, cols);
        MultiRemoteWindow.SyncSlots(slots, sessions, rows * cols);
        Assert.Equal(new string?[] { "a", "b", "c", "d" }, slots);
    }

    [Fact]
    public void AutoGrid_Shrink_MachineInRemovedColumn_MovesIntoFreeCell_NoMachineLost()
    {
        var slots = new List<string?> { "a", "b", "c", "x", "e", null };          // đóng "x"; "c" đang ở cột 3
        var sessions = new List<string> { "a", "b", "c", "e" };
        MultiRemoteWindow.RemapSlots(slots, 3, 2, 2);
        MultiRemoteWindow.SyncSlots(slots, sessions, 4);
        Assert.Equal(new string?[] { "a", "b", "c", "e" }, slots);
    }

    [Theory]
    [InlineData(2, 2, 2, 3)]   // vuông → thêm cột (mở theo hàng)
    [InlineData(2, 3, 3, 3)]   // chưa vuông → thêm vào chiều nhỏ hơn
    [InlineData(3, 2, 3, 3)]
    [InlineData(1, 1, 1, 2)]
    [InlineData(3, 4, 4, 4)]
    [InlineData(10, 10, 10, 10)] // tối đa
    [InlineData(9, 10, 10, 10)]
    public void ExpandGrid_PrefersSquare_ThenAddsColumn(int rows, int cols, int expRows, int expCols)
    {
        Assert.Equal((expRows, expCols), MultiRemoteWindow.ExpandGrid(rows, cols));
    }

    [Fact]
    public void RemapSlots_KeepsRowAndColumn_OfEachMachine_NewCellsEmpty()
    {
        var slots = new List<string?> { "a", "b", "c", "d" };          // 2×2
        MultiRemoteWindow.RemapSlots(slots, oldCols: 2, newRows: 2, newCols: 3);
        Assert.Equal(new string?[] { "a", "b", null, "c", "d", null }, slots);
        Assert.Equal(2, slots.IndexOf(null));                            // máy mới vào ô trên cùng bên phải

        MultiRemoteWindow.RemapSlots(slots, oldCols: 3, newRows: 3, newCols: 3);
        Assert.Equal(new string?[] { "a", "b", null, "c", "d", null, null, null, null }, slots);
    }

    [Fact]
    public void SyncSlots_NewSessions_FillFirstEmptySlots_AndPadToConfiguredCount()
    {
        var slots = new List<string?>();
        MultiRemoteWindow.SyncSlots(slots, new[] { "a", "b" }, 6);
        Assert.Equal(new string?[] { "a", "b", null, null, null, null }, slots);
    }

    [Fact]
    public void SyncSlots_NoSessions_StillShowsAllEmptySlots()
    {
        var slots = new List<string?>();
        MultiRemoteWindow.SyncSlots(slots, Array.Empty<string>(), 4);
        Assert.Equal(new string?[] { null, null, null, null }, slots);
    }

    [Fact]
    public void SyncSlots_ClosedSession_LeavesGap_OthersKeepTheirPlace()
    {
        var slots = new List<string?> { "a", "b", "c", null };
        MultiRemoteWindow.SyncSlots(slots, new[] { "a", "c" }, 4);
        Assert.Equal(new string?[] { "a", null, "c", null }, slots);
    }

    [Fact]
    public void SyncSlots_NewSessionGoesIntoFirstGap()
    {
        var slots = new List<string?> { "a", null, "c", null };
        MultiRemoteWindow.SyncSlots(slots, new[] { "a", "c", "d" }, 4);
        Assert.Equal(new string?[] { "a", "d", "c", null }, slots);
    }

    [Fact]
    public void SyncSlots_GridShrinks_SessionOutsideGridMovesIntoFreeSlot()
    {
        var slots = new List<string?> { "a", null, null, null, null, "f" };
        MultiRemoteWindow.SyncSlots(slots, new[] { "a", "f" }, 4);
        Assert.Equal(new string?[] { "a", "f", null, null }, slots);
    }

    [Fact]
    public void MoveSlot_ToEmptySlot_Moves_ToOccupiedSlot_Swaps()
    {
        var slots = new List<string?> { "a", "b", null, null };
        Assert.True(MultiRemoteWindow.MoveSlot(slots, "a", 3));
        Assert.Equal(new string?[] { null, "b", null, "a" }, slots);

        Assert.True(MultiRemoteWindow.MoveSlot(slots, "b", 3));
        Assert.Equal(new string?[] { null, "a", null, "b" }, slots);
    }

    [Theory]
    [InlineData("a", 0)]   // thả lại đúng ô cũ
    [InlineData("a", 9)]   // ngoài lưới
    [InlineData("x", 1)]   // máy không có trên lưới
    public void MoveSlot_InvalidTarget_ChangesNothing(string item, int slot)
    {
        var slots = new List<string?> { "a", null };
        Assert.False(MultiRemoteWindow.MoveSlot(slots, item, slot));
        Assert.Equal(new string?[] { "a", null }, slots);
    }
}
