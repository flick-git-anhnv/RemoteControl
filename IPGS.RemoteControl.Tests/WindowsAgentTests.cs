using System.Text;
using Avalonia.Input;
using IPGS.RemoteControl.CcuUI;
using IPGS.RemoteControl.WinAgent.Input;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// Cụm C10 — Remote máy đích Windows (WinAgent): bàn phím (2 chế độ keysym / phím vật lý), chuột (toạ độ tuyệt đối trên
/// toàn virtual screen nhiều màn hình). Chỉ gọi phần tra bảng/tính toán — KHÔNG gọi SendInput nên không gõ phím thật
/// trên máy chạy test. Clipboard, che màn hình, chụp GDI kiểm ở bộ E2E trên máy thật.
/// </summary>
[Trait("Cluster", "C10-Windows")]
public class WinAgentKeyboardTests
{
    private static Win32KeyboardInjector NewInjector() => new(NullLogger<Win32KeyboardInjector>.Instance);

    // ── Chế độ phím vật lý (KeyEventRaw): CCU PhysicalKeyMapper → WinAgent scancode ──────────────

    public static IEnumerable<object[]> AllMappedPhysicalKeys() =>
        Enum.GetValues<PhysicalKey>().Distinct()
            .Where(k => PhysicalKeyMapper.ToX11Keycode(k) is not null)
            .Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(AllMappedPhysicalKeys))]
    public void EveryPhysicalKeyCcuSends_HasAWindowsScancode(PhysicalKey key)
    {
        var code = PhysicalKeyMapper.ToX11Keycode(key)!.Value;
        Assert.True(Win32KeyboardInjector.TryResolveRaw(code, out _, out _, out _),
            $"Phím {key} (X11 keycode {code}) bị WinAgent bỏ qua — gõ trên máy đích Windows sẽ mất phím này");
    }

    [Theory]
    [InlineData(PhysicalKey.Escape, 0x01, false)]
    [InlineData(PhysicalKey.A, 0x1E, false)]
    [InlineData(PhysicalKey.Enter, 0x1C, false)]
    [InlineData(PhysicalKey.Space, 0x39, false)]
    [InlineData(PhysicalKey.ShiftLeft, 0x2A, false)]
    [InlineData(PhysicalKey.F12, 0x58, false)]
    [InlineData(PhysicalKey.NumPadEnter, 0x1C, true)]
    [InlineData(PhysicalKey.ControlRight, 0x1D, true)]
    [InlineData(PhysicalKey.AltRight, 0x38, true)]
    [InlineData(PhysicalKey.NumPadDivide, 0x35, true)]
    [InlineData(PhysicalKey.PrintScreen, 0x37, true)]
    [InlineData(PhysicalKey.Home, 0x47, true)]
    [InlineData(PhysicalKey.ArrowUp, 0x48, true)]
    [InlineData(PhysicalKey.ArrowLeft, 0x4B, true)]
    [InlineData(PhysicalKey.ArrowRight, 0x4D, true)]
    [InlineData(PhysicalKey.ArrowDown, 0x50, true)]
    [InlineData(PhysicalKey.Delete, 0x53, true)]
    [InlineData(PhysicalKey.MetaLeft, 0x5B, true)]
    [InlineData(PhysicalKey.ContextMenu, 0x5D, true)]
    public void PhysicalKey_MapsToStandardScancodeSet1(PhysicalKey key, int expectedScan, bool expectedExtended)
    {
        Assert.True(Win32KeyboardInjector.TryResolveRaw(PhysicalKeyMapper.ToX11Keycode(key)!.Value, out var vk, out var scan, out var ext));
        Assert.Equal(0, vk);
        Assert.Equal(expectedScan, scan);
        Assert.Equal(expectedExtended, ext);
    }

    [Fact]
    public void Pause_UsesVirtualKey_BecauseItHasNoSingleScancode()
    {
        Assert.True(Win32KeyboardInjector.TryResolveRaw(PhysicalKeyMapper.ToX11Keycode(PhysicalKey.Pause)!.Value, out var vk, out _, out _));
        Assert.Equal(0x13, vk);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]   // keycode < 8 không tồn tại trong X11
    [InlineData(97)]  // evdev 89 — không phải phím chuẩn, không trong bảng mở rộng
    [InlineData(255)]
    public void UnknownRawKeycode_IsIgnored(int keycode)
    {
        Assert.False(Win32KeyboardInjector.TryResolveRaw((byte)keycode, out _, out _, out _));
    }

    // ── Chế độ ký tự (KeyEvent keysym): CCU KeyboardMapper → WinAgent ────────────────────────────

    public static IEnumerable<object[]> AllKeysCcuCanSend() =>
        Enum.GetValues<Key>().Distinct()
            .Where(k => KeyboardMapper.Resolve(k, null) is not null)
            .Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(AllKeysCcuCanSend))]
    public void EveryKeysymCcuSends_IsTypeableOnWindows(Key key)
    {
        var keysym = KeyboardMapper.Resolve(key, null)!.Value;
        Assert.True(NewInjector().TryResolve(keysym, out _),
            $"Phím {key} → keysym 0x{keysym:X} bị WinAgent bỏ qua");
    }

    [Theory]
    [InlineData(Key.Left, 0x25, true)]
    [InlineData(Key.Right, 0x27, true)]
    [InlineData(Key.Return, 0x0D, false)]
    [InlineData(Key.Back, 0x08, false)]
    [InlineData(Key.Tab, 0x09, false)]
    [InlineData(Key.Escape, 0x1B, false)]
    [InlineData(Key.Delete, 0x2E, true)]
    [InlineData(Key.PageDown, 0x22, true)]
    [InlineData(Key.F5, 0x74, false)]
    [InlineData(Key.F12, 0x7B, false)]
    [InlineData(Key.LeftCtrl, 0xA2, false)]
    [InlineData(Key.RightCtrl, 0xA3, true)]
    [InlineData(Key.RightAlt, 0xA5, true)]
    [InlineData(Key.LWin, 0x5B, true)]
    [InlineData(Key.Apps, 0x5D, true)]
    [InlineData(Key.CapsLock, 0x14, false)]
    public void SpecialKey_MapsToCorrectVirtualKey(Key key, int expectedVk, bool expectedExtended)
    {
        Assert.True(NewInjector().TryResolve(KeyboardMapper.Resolve(key, null)!.Value, out var sent));
        Assert.False(sent.Unicode);
        Assert.Equal((uint)expectedVk, sent.Code);
        Assert.Equal(expectedExtended, sent.Ext);
    }

    [Theory]
    [InlineData("ế", 0x1EBF)]
    [InlineData("ư", 0x01B0)]
    [InlineData("đ", 0x0111)]
    [InlineData("Ạ", 0x1EA0)]
    [InlineData("é", 0x00E9)]
    [InlineData("A", 0x0041)]
    [InlineData("@", 0x0040)]
    public void VietnameseAndPrintableCharacters_AreSentAsUnicode(string ch, int expectedCodepoint)
    {
        var keysym = KeyboardMapper.Resolve(Key.None, ch)!.Value;
        Assert.True(NewInjector().TryResolve(keysym, out var sent));
        Assert.True(sent.Unicode);
        Assert.Equal((uint)expectedCodepoint, sent.Code);
    }

    [Fact]
    public void SupplementaryPlaneKeysym_IsAccepted_ButLoneSurrogateIsRejected()
    {
        var inj = NewInjector();
        Assert.True(inj.TryResolve(0x0101F600, out var emoji));
        Assert.Equal(0x1F600u, emoji.Code);
        Assert.False(inj.TryResolve(0x0100D83D, out _));
    }

    [Theory]
    [InlineData(0xFE03u)] // ISO_Level3_Shift
    [InlineData(0x0000u)]
    [InlineData(0x001Fu)] // mã điều khiển ASCII
    public void UnknownKeysym_IsIgnored(uint keysym)
    {
        Assert.False(NewInjector().TryResolve(keysym, out _));
    }

    [Fact]
    public void AllSpecialKeysInCcuTable_ExistInWinAgentTable()
    {
        var specials = Enum.GetValues<Key>().Distinct()
            .Select(k => KeyboardMapper.Resolve(k, null)).Where(v => v is >= 0xFF00 and <= 0xFFFF).Select(v => v!.Value).Distinct();
        foreach (var ks in specials)
            Assert.True(Win32KeyboardInjector.SpecialKeys.ContainsKey(ks), $"keysym 0x{ks:X} thiếu trong bảng SpecialKeys của WinAgent");
    }
}

/// <summary>Cụm C10 — Chuột WinAgent: pixel trong khung hình → toạ độ tuyệt đối 0..65535 của SendInput (kể cả nhiều màn hình).</summary>
[Trait("Cluster", "C10-Windows")]
public class WinAgentMouseTests
{
    /// <summary>Windows quy đổi ngược theo floor(n * size / 65536). Mọi pixel phải quay về đúng pixel đó — không lệch 1 px.</summary>
    [Theory]
    [InlineData(1024)]
    [InlineData(1366)]
    [InlineData(1920)]
    [InlineData(3840)]   // 2 màn hình 1920 cạnh nhau
    [InlineData(5760)]   // 3 màn hình 1920
    [InlineData(1080)]
    [InlineData(2160)]
    public void Normalize_EveryPixelRoundTripsExactly(int size)
    {
        for (var p = 0; p < size; p++)
        {
            var n = Win32MouseInjector.Normalize(p, size);
            Assert.InRange(n, 0, 65535);
            Assert.Equal(p, (int)((long)n * size / 65536));
        }
    }

    [Theory]
    [InlineData(-50, 1920, 0)]
    [InlineData(99999, 1920, 1919)]
    public void Normalize_ClampsOutsideCoordinatesToScreenEdge(int p, int size, int expectedPixel)
    {
        var n = Win32MouseInjector.Normalize(p, size);
        Assert.Equal(expectedPixel, (int)((long)n * size / 65536));
    }
}

/// <summary>Cụm C10 — Service Broker (LocalSystem → Console Session) & InputDesktopSwitcher (UAC/Lock Screen).</summary>
[Trait("Cluster", "C10-Windows")]
public class WinAgentServiceAndDesktopTests
{
    [Theory]
    [InlineData(false, false, 0xFFFFFFFFu, 0xFFFFFFFFu, "None")]
    [InlineData(false, false, 0xFFFFFFFFu, 1u,          "Start")]
    [InlineData(true,  true,  1u,          1u,          "RespawnCrashed")]
    [InlineData(true,  false, 1u,          2u,          "SwitchSession")]
    [InlineData(true,  false, 2u,          2u,          "None")]
    public void SessionWorkerBroker_DecideAction_HandlesAllLifecycleStates(
        bool hasWorker, bool workerExited, uint workerSessionId, uint activeConsoleSessionId,
        string expectedAction)
    {
        var actual = IPGS.RemoteControl.WinAgent.Service.SessionWorkerBroker.DecideAction(
            hasWorker, workerExited, workerSessionId, activeConsoleSessionId);
        Assert.Equal(expectedAction, actual.ToString());
    }

    [Fact]
    public void SessionWorkerBroker_BuildWorkerCommandLine_QuotesPathsCorrectly()
    {
        string cmdWithLog = IPGS.RemoteControl.WinAgent.Service.SessionWorkerBroker.BuildWorkerCommandLine(
            @"C:\Program Files\KztekWinAgent\IPGS.RemoteControl.WinAgent.exe",
            @"C:\ProgramData\KztekWinAgent\agent.log");
        Assert.Equal(
            "\"C:\\Program Files\\KztekWinAgent\\IPGS.RemoteControl.WinAgent.exe\" --hide-console --log \"C:\\ProgramData\\KztekWinAgent\\agent.log\"",
            cmdWithLog);

        string cmdNoLog = IPGS.RemoteControl.WinAgent.Service.SessionWorkerBroker.BuildWorkerCommandLine(
            @"C:\Program Files\KztekWinAgent\IPGS.RemoteControl.WinAgent.exe",
            null);
        Assert.Equal(
            "\"C:\\Program Files\\KztekWinAgent\\IPGS.RemoteControl.WinAgent.exe\" --hide-console",
            cmdNoLog);
    }

    [Fact]
    public void InputDesktopSwitcher_SyncThreadToInputDesktop_SafeInNonSystemContext()
    {
        // Chạy dưới quyền user bình thường không được phép ném ngoại lệ
        var ex = Record.Exception(() =>
            IPGS.RemoteControl.WinAgent.Platform.InputDesktopSwitcher.SyncThreadToInputDesktop(out _));
        Assert.Null(ex);
    }
}
