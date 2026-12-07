using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// G052: "Cài lại remote" trên Lubuntu headless làm cửa sổ remote đen tới khi reboot — desktop/panel LXQt do agent cũ
/// bật lại nằm trong cgroup của ipgs-remote-agent.service nên chết theo khi installer stop/restart agent.
/// </summary>
[Trait("Cluster", "C06-ProvisioningInstall")]
public class LxqtShellRestorerTests
{
    private const string Both = "LXQT_DESKTOP=1\nLXQT_PANEL=1\n";

    [Fact]
    public void Probe_ReportsDesktopAndPanelMarkers()
    {
        string probe = LxqtShellRestorer.BuildProbeCommand();

        Assert.Contains("echo " + LxqtShellRestorer.DesktopMarker, probe);
        Assert.Contains("echo " + LxqtShellRestorer.PanelMarker, probe);
        Assert.Contains("pgrep -u \"$uid\" -x lxqt-panel", probe);
    }

    [Fact]
    public void Probe_DetectsDesktopByProcessNameAndCmdline_NotPgrepF()
    {
        // pgrep -f "...--desktop" tự khớp chính dòng lệnh bash mà SSH chạy → luôn báo có desktop (đã thử thật).
        string probe = LxqtShellRestorer.BuildProbeCommand();

        Assert.DoesNotContain("pgrep -u \"$uid\" -f", probe);
        Assert.Contains("pgrep -u \"$uid\" -x pcmanfm-qt", probe);
        Assert.Contains("/proc/$p/cmdline", probe);
        Assert.Contains("--desktop", probe);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n")]
    [InlineData("LXQT_DESKTOP=0\nLXQT_PANEL=0")]
    [InlineData("XLXQT_DESKTOP=1")]
    public void Restore_ReturnsNull_WhenNothingWasRunningBeforeStop(string? probeOutput)
    {
        // VD máy Kiosk đã tắt cả desktop lẫn panel → không được tự bật lại.
        Assert.Null(LxqtShellRestorer.BuildRestoreCommand("kztek", probeOutput));
    }

    [Fact]
    public void Restore_BothWereRunning_RelaunchesBoth_InOwnSystemdScope_WithX11Env()
    {
        string cmd = LxqtShellRestorer.BuildRestoreCommand("kztek", Both)!;

        Assert.Contains("launch_detached pcmanfm-qt --desktop --profile=lxqt", cmd);
        Assert.Contains("launch_detached lxqt-panel", cmd);
        Assert.Contains("systemd-run --user --scope", cmd);
        Assert.Contains("nohup \"$@\"", cmd); // fallback khi không dùng được systemd-run
        Assert.Contains("export DISPLAY=\"$disp\"", cmd);
        Assert.Contains("XAUTHORITY=\"$xauth\"", cmd);
        Assert.Contains("DBUS_SESSION_BUS_ADDRESS", cmd);
        Assert.Contains("systemctl --user show-environment", cmd);
        Assert.Contains("XDG_CONFIG_DIRS", cmd);
        Assert.Contains("XDG_DATA_DIRS", cmd);
        Assert.Contains("XDG_MENU_PREFIX", cmd);
        Assert.Contains("XDG_SESSION_DESKTOP", cmd);
        Assert.Contains("XDG_CONFIG_HOME", cmd);
        Assert.Contains("XDG_DATA_HOME", cmd);
        Assert.Contains("QT_QPA_PLATFORMTHEME", cmd);
        Assert.Contains("/tmp/xauth_*", cmd); // SDDM (Lubuntu) — G041
        Assert.Contains("echo " + LxqtShellRestorer.RestoredMarker, cmd);
    }

    [Fact]
    public void Restore_PanelOnly_DoesNotStartDesktop()
    {
        // Kiosk đã tắt desktop icons (pcmanfm-qt --desktop) nhưng còn panel → chỉ bật lại panel.
        string cmd = LxqtShellRestorer.BuildRestoreCommand("kztek", "LXQT_PANEL=1")!;

        Assert.Contains("launch_detached lxqt-panel", cmd);
        Assert.DoesNotContain("launch_detached pcmanfm-qt", cmd);
    }

    [Fact]
    public void Restore_DesktopOnly_DoesNotStartPanel()
    {
        string cmd = LxqtShellRestorer.BuildRestoreCommand("kztek", "LXQT_DESKTOP=1")!;

        Assert.Contains("launch_detached pcmanfm-qt --desktop --profile=lxqt", cmd);
        Assert.DoesNotContain("launch_detached lxqt-panel", cmd);
    }

    [Fact]
    public void Restore_SkipsWhatIsStillRunning_NoDuplicates()
    {
        // Desktop/panel do lxqt-session bật (không bị giết theo agent) → không bật thêm bản thứ 2.
        string cmd = LxqtShellRestorer.BuildRestoreCommand("kztek", Both)!;

        Assert.Contains("has_desktop || {", cmd);
        Assert.Contains("pgrep -u \"$uid\" -x lxqt-panel >/dev/null 2>&1 || {", cmd);
    }

    [Fact]
    public void Restore_AcceptsCrLfProbeOutput()
    {
        Assert.NotNull(LxqtShellRestorer.BuildRestoreCommand("kztek", "LXQT_DESKTOP=1\r\nLXQT_PANEL=1\r\n"));
    }

    [Theory]
    [InlineData("kz;reboot")]
    [InlineData("a b")]
    [InlineData("$(id)")]
    public void Restore_RejectsUnsafeUsername(string username)
    {
        Assert.Throws<ArgumentException>(() => LxqtShellRestorer.BuildRestoreCommand(username, Both));
    }

    [Fact]
    public void ProbeAndRestore_AreSingleLineShellCommands()
    {
        Assert.DoesNotContain("\r", LxqtShellRestorer.BuildProbeCommand());
        Assert.DoesNotContain("\n", LxqtShellRestorer.BuildProbeCommand());
        string restore = LxqtShellRestorer.BuildRestoreCommand("kztek", Both)!;
        Assert.DoesNotContain("\r", restore);
        Assert.DoesNotContain("\n", restore);
    }
}
