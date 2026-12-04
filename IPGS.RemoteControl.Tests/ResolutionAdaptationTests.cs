using IPGS.RemoteControl.CcuUI.ViewModels;
using IPGS.RemoteControl.ZcuAgent.Capture;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C04-DisplayResolution")]
public sealed class ResolutionAdaptationTests
{
    [Theory]
    [InlineData(1024, 768, 1690, 884, 1.3333)]   // 4:3 Headless fallback
    [InlineData(1280, 1024, 1690, 884, 1.25)]    // 5:4 Physical monitor
    [InlineData(1920, 1080, 1690, 884, 1.7778)]  // 16:9 Full HD
    [InlineData(1080, 1920, 1690, 884, 0.5625)]  // 9:16 Portrait Kiosk
    public void CalculateAutoFitWindowSize_MatchesRemoteAspectRatioWithoutExceedingBounds(
        int remoteW, int remoteH, double maxW, double maxH, double expectedAspect)
    {
        var (w, h) = RemoteScreenViewModel.CalculateAutoFitWindowSize(remoteW, remoteH, maxW, maxH);

        Assert.True(w <= maxW + 1);
        Assert.True(h <= maxH + 1);

        double actualAspect = w / h;
        Assert.InRange(Math.Abs(actualAspect - expectedAspect), 0, 0.01);
    }

    [Fact]
    public void MapToZcuCoords_UniformvsFill_MapsAccurately()
    {
        // Cửa sổ 1600x900 (16:9) hiển thị máy đích 1200x900 (4:3):
        // Ở chế độ Uniform: vùng ảnh thực rộng 1200x900, viền đen mỗi bên 200px (offsetX = 200).
        RemoteScreenViewModel.MapToZcuCoords(
            controlX: 200, controlY: 450,
            controlW: 1600, controlH: 900,
            screenW: 1200, screenH: 900,
            RemoteDisplayMode.Uniform,
            out int zxUniformLeft, out int zyUniformMid);

        Assert.Equal(0, zxUniformLeft);
        Assert.Equal(450, zyUniformMid);

        // Ở chế độ Fill: ảnh kéo giãn toàn khung 1600x900, nên x=800 là chính giữa (600) và x=200 là 150.
        RemoteScreenViewModel.MapToZcuCoords(
            controlX: 200, controlY: 450,
            controlW: 1600, controlH: 900,
            screenW: 1200, screenH: 900,
            RemoteDisplayMode.Fill,
            out int zxFill, out int zyFill);

        Assert.Equal(150, zxFill);
        Assert.Equal(450, zyFill);
    }

    [Fact]
    public void HeadlessResolutionAdapter_DetectsHeadlessZeroMmFallback_ReturnsApplyHeadless1080p()
    {
        const string xrandrHeadless = """
            Screen 0: minimum 320 x 200, current 1024 x 768, maximum 16384 x 16384
            DP-1 disconnected (normal left inverted right x axis y axis)
            HDMI-1 connected primary 1024x768+0+0 (normal left inverted right x axis y axis) 0mm x 0mm
               1024x768      60.00* 
               800x600       60.32    56.25  
               848x480       60.00  
               640x480       59.94  
            """;

        var state = HeadlessResolutionAdapter.ParseXrandrOutput(xrandrHeadless);
        var decision = HeadlessResolutionAdapter.DecideAction(state);

        Assert.Equal(ResolutionAdaptationKind.ApplyHeadless1080p, decision.Kind);
        Assert.Equal("HDMI-1", decision.TargetOutput);
    }

    [Fact]
    public void HeadlessResolutionAdapter_WhenHeadlessAlready1080p_ReturnsNone()
    {
        const string xrandrHeadless1080 = """
            Screen 0: minimum 320 x 200, current 1920 x 1080, maximum 16384 x 16384
            DP-1 disconnected (normal left inverted right x axis y axis)
            HDMI-1 connected primary 1920x1080+0+0 (normal left inverted right x axis y axis) 0mm x 0mm
               1024x768      60.00  
               1920x1080_60.00  59.96* 
            """;

        var state = HeadlessResolutionAdapter.ParseXrandrOutput(xrandrHeadless1080);
        var decision = HeadlessResolutionAdapter.DecideAction(state);

        Assert.Equal(ResolutionAdaptationKind.None, decision.Kind);
    }

    [Fact]
    public void HeadlessResolutionAdapter_WhenPhysicalMonitorConnectedNative_LeavesUntouched()
    {
        const string xrandrPhysical = """
            Screen 0: minimum 320 x 200, current 1280 x 1024, maximum 16384 x 16384
            DP-1 disconnected (normal left inverted right x axis y axis)
            HDMI-1 connected primary 1280x1024+0+0 (normal left inverted right x axis y axis) 376mm x 301mm
               1280x1024     60.02*+  75.02  
               1024x768      75.03    60.00  
            """;

        var state = HeadlessResolutionAdapter.ParseXrandrOutput(xrandrPhysical);
        var decision = HeadlessResolutionAdapter.DecideAction(state);

        Assert.Equal(ResolutionAdaptationKind.None, decision.Kind);
    }

    [Fact]
    public void HeadlessResolutionAdapter_WhenPhysicalMonitorHotpluggedDuringSyntheticMode_RestoresAuto()
    {
        const string xrandrHotplug = """
            Screen 0: minimum 320 x 200, current 1920 x 1080, maximum 16384 x 16384
            DP-1 disconnected (normal left inverted right x axis y axis)
            HDMI-1 connected primary 1920x1080+0+0 (normal left inverted right x axis y axis) 376mm x 301mm
               1280x1024     60.02 +  75.02  
               1024x768      75.03    60.00  
               1920x1080_60.00  59.96* 
            """;

        var state = HeadlessResolutionAdapter.ParseXrandrOutput(xrandrHotplug);
        var decision = HeadlessResolutionAdapter.DecideAction(state);

        Assert.Equal(ResolutionAdaptationKind.RestorePhysicalMonitorAuto, decision.Kind);
        Assert.Equal("HDMI-1", decision.TargetOutput);
    }

    [Fact]
    public void HasUndersizedLxqtWindows_Real192_168_21_16StuckAt1024x768_ReturnsTrue()
    {
        const string xwininfoStuck = """
            xwininfo: Window id: 0x3a6 (the root window) (has no name)
              Root window id: 0x3a6 (the root window) (has no name)
              Parent window id: 0x0 (none)
                 15 children:
                 0x1200005 "pcmanfm-desktop0": ("pcmanfm-qt" "pcmanfm-qt")  1024x768+0+0  +0+0
                 0x1400008 "LXQt Panel": ("lxqt-panel" "lxqt-panel")  1024x32+0+736  +0+736
            """;

        Assert.True(HeadlessResolutionAdapter.HasUndersizedLxqtWindows(xwininfoStuck, 1920, 1080));
    }

    [Fact]
    public void HasUndersizedLxqtWindows_WhenResizedTo1920x1080_ReturnsFalse()
    {
        const string xwininfoFullHd = """
            xwininfo: Window id: 0x3a6 (the root window) (has no name)
              Root window id: 0x3a6 (the root window) (has no name)
              Parent window id: 0x0 (none)
                 15 children:
                 0x1200005 "pcmanfm-desktop0": ("pcmanfm-qt" "pcmanfm-qt")  1920x1080+0+0  +0+0
                 0x1400008 "LXQt Panel": ("lxqt-panel" "lxqt-panel")  1920x32+0+1048  +0+1048
            """;

        Assert.False(HeadlessResolutionAdapter.HasUndersizedLxqtWindows(xwininfoFullHd, 1920, 1080));
    }

    [Theory]
    [InlineData("")]
    [InlineData("xwininfo: Window id: 0x200 (the root window) (has no name)\n  0x400001 \"gnome-shell\": (\"gnome-shell\" \"Gnome-shell\")  1920x1080+0+0  +0+0")]
    [InlineData("  0x1200099 \"Downloads\": (\"pcmanfm-qt\" \"pcmanfm-qt\")  900x600+100+100  +100+100")]
    public void HasUndersizedLxqtWindows_EmptyOrNonLxqtDesktop_ReturnsFalse(string output)
    {
        Assert.False(HeadlessResolutionAdapter.HasUndersizedLxqtWindows(output, 1920, 1080));
    }

    [Fact]
    public void IsLxqtDesktopSession_DetectsLxqtAndNeverTriggersOnGnome()
    {
        Assert.True(HeadlessResolutionAdapter.IsLxqtDesktopSession("systemd\nopenbox\nlxqt-session\npcmanfm-qt\nlxqt-panel\n"));
        Assert.False(HeadlessResolutionAdapter.IsLxqtDesktopSession("systemd\ngnome-shell\npcmanfm-qt\n"));
        Assert.False(HeadlessResolutionAdapter.IsLxqtDesktopSession("systemd\ngnome-shell\n"));
        Assert.False(HeadlessResolutionAdapter.IsLxqtDesktopSession(""));
    }

    [Fact]
    public void ShouldAttemptLxqtRefresh_EnforcesCooldownAndMaxAttempts()
    {
        var t0 = new DateTimeOffset(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);

        // First attempt allowed
        Assert.True(HeadlessResolutionAdapter.ShouldAttemptLxqtRefresh(t0, DateTimeOffset.MinValue, 0, false));
        // Within 2-minute cooldown -> blocked
        Assert.False(HeadlessResolutionAdapter.ShouldAttemptLxqtRefresh(t0.AddSeconds(15), t0, 1, false));
        // After cooldown -> second attempt allowed
        Assert.True(HeadlessResolutionAdapter.ShouldAttemptLxqtRefresh(t0.AddMinutes(3), t0, 1, false));
        // Max attempts reached (2) -> blocked during polling
        Assert.False(HeadlessResolutionAdapter.ShouldAttemptLxqtRefresh(t0.AddMinutes(10), t0, 2, false));
        // Just applied headless 1080p -> allowed
        Assert.True(HeadlessResolutionAdapter.ShouldAttemptLxqtRefresh(t0.AddSeconds(5), t0, 2, true));
    }

    [Fact]
    public void HeadlessResolutionAdapter_BuildEnvPreludeAndLxqtRefreshScript_ContainExpectedGuards()
    {
        string env = HeadlessResolutionAdapter.BuildX11AndDbusEnvPrelude();
        Assert.Contains("/tmp/xauth_*", env);
        Assert.Contains("systemctl --user show-environment", env);
        Assert.Contains("DBUS_SESSION_BUS_ADDRESS", env);
        Assert.Contains("XDG_CONFIG_DIRS", env);
        Assert.Contains("XDG_MENU_PREFIX", env);

        string refresh = HeadlessResolutionAdapter.BuildLxqtRefreshBashScript();
        Assert.Contains("pcmanfm-qt --desktop --profile=lxqt", refresh);
        Assert.Contains("lxqt-panel", refresh);
        Assert.Contains("XDG_CURRENT_DESKTOP", refresh);
    }

    // ── G052: Cài lại remote trên Lubuntu headless → cửa sổ remote đen tới khi reboot ──────────────────────

    [Fact]
    public void LxqtRefreshScript_StartsDesktopAndPanelInOwnSystemdScope_NotInsideAgentCgroup()
    {
        string refresh = HeadlessResolutionAdapter.BuildLxqtRefreshBashScript();

        Assert.Contains("systemd-run --user --scope", refresh);
        Assert.Contains("launch_detached pcmanfm-qt --desktop --profile=lxqt", refresh);
        Assert.Contains("launch_detached lxqt-panel", refresh);
        // Lỗi cũ: nohup thẳng từ agent → desktop/panel nằm trong cgroup ipgs-remote-agent.service, stop agent là chết theo.
        Assert.DoesNotContain("nohup pcmanfm-qt", refresh);
        Assert.DoesNotContain("nohup lxqt-panel", refresh);
    }

    [Fact]
    public void LxqtRefreshScript_ProbesSystemdRunFirst_AndFallsBackToNohup()
    {
        string refresh = HeadlessResolutionAdapter.BuildLxqtRefreshBashScript();

        Assert.Contains("command -v systemd-run", refresh);
        Assert.Contains("timeout 2 systemd-run --user --scope --quiet -- true", refresh);
        Assert.Contains("nohup \"$@\"", refresh); // máy không có systemd-run / user manager → chạy như cũ
        // Hàm phải được khai báo TRƯỚC chỗ dùng (bash đọc tuần tự).
        Assert.True(refresh.IndexOf("launch_detached() {", StringComparison.Ordinal)
                    < refresh.IndexOf("launch_detached pcmanfm-qt", StringComparison.Ordinal));
    }

    [Fact]
    public void LxqtRefreshScript_RespectsKioskHiddenAutostartOverrides()
    {
        string refresh = HeadlessResolutionAdapter.BuildLxqtRefreshBashScript();

        Assert.Contains("lxqt-desktop.desktop", refresh);
        Assert.Contains("pcmanfm-qt-desktop-pref.desktop", refresh);
        Assert.Contains("lxqt-panel.desktop", refresh);
        Assert.Contains("lxqtpanel.desktop", refresh);
        Assert.Contains("Hidden=true", refresh);
    }

    [Fact]
    public void LxqtRefreshScript_IsLfOnly()
    {
        Assert.DoesNotContain("\r", HeadlessResolutionAdapter.BuildLxqtRefreshBashScript());
    }
}
