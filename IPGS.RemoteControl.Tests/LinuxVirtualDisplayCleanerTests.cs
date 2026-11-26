using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C04-DisplayResolution")]
public class LinuxVirtualDisplayCleanerTests
{
    [Fact]
    public void AnalyzeDisplayProbe_EdpAndHdmiConnected_DisablesEdpAndSetsHdmiPrimary()
    {
        const string probe =
            "DRM:card1-eDP-1:connected:0\n" +
            "DRM:card1-HDMI-A-1:connected:256\n" +
            "DRM:card1-DP-1:disconnected:0\n" +
            "XRANDR:eDP-1:connected:1\n" +
            "XRANDR:HDMI-1:connected:0\n" +
            "XRANDR:DP-1:disconnected:0\n";

        VirtualDisplayAnalysis result = LinuxVirtualDisplayCleaner.AnalyzeDisplayProbe(probe);

        Assert.True(result.ShouldDisable);
        Assert.Equal(new[] { "eDP-1" }, result.VirtualDrmConnectors);
        Assert.Equal(new[] { "eDP-1" }, result.VirtualXrandrOutputs);
        Assert.Equal("HDMI-1", result.PrimaryExternalXrandrOutput);
    }

    [Fact]
    public void AnalyzeDisplayProbe_OnlyEdpConnected_LaptopSafetyGuard_DoesNotDisable()
    {
        const string probe =
            "DRM:card1-eDP-1:connected:128\n" +
            "DRM:card1-HDMI-A-1:disconnected:0\n" +
            "XRANDR:eDP-1:connected:1\n" +
            "XRANDR:HDMI-1:disconnected:0\n";

        VirtualDisplayAnalysis result = LinuxVirtualDisplayCleaner.AnalyzeDisplayProbe(probe);

        Assert.False(result.ShouldDisable);
        Assert.Contains("KHÔNG có màn hình ngoài", result.Reason);
    }

    [Fact]
    public void AnalyzeDisplayProbe_OnlyHdmiConnected_NoVirtualDisplay_DoesNotDisable()
    {
        const string probe =
            "DRM:card1-eDP-1:disconnected:0\n" +
            "DRM:card1-HDMI-A-1:connected:256\n" +
            "XRANDR:eDP-1:disconnected:0\n" +
            "XRANDR:HDMI-1:connected:1\n";

        VirtualDisplayAnalysis result = LinuxVirtualDisplayCleaner.AnalyzeDisplayProbe(probe);

        Assert.False(result.ShouldDisable);
    }

    [Fact]
    public void AnalyzeDisplayProbe_LvdsAndVgaConnected_DisablesLvds()
    {
        const string probe =
            "DRM:card0-LVDS-1:connected:0\n" +
            "DRM:card0-VGA-1:connected:128\n" +
            "XRANDR:LVDS-1:connected:1\n" +
            "XRANDR:VGA-1:connected:0\n";

        VirtualDisplayAnalysis result = LinuxVirtualDisplayCleaner.AnalyzeDisplayProbe(probe);

        Assert.True(result.ShouldDisable);
        Assert.Equal(new[] { "LVDS-1" }, result.VirtualDrmConnectors);
        Assert.Equal("VGA-1", result.PrimaryExternalXrandrOutput);
    }

    [Fact]
    public void AnalyzeDisplayProbe_EmptyOutput_DoesNotDisable()
    {
        VirtualDisplayAnalysis result = LinuxVirtualDisplayCleaner.AnalyzeDisplayProbe("");
        Assert.False(result.ShouldDisable);
    }

    [Fact]
    public void BuildRuntimeDisableCommand_GeneratesXrandrPrimaryAndOff()
    {
        var analysis = new VirtualDisplayAnalysis(
            true,
            "ok",
            new[] { "eDP-1" },
            new[] { "eDP-1" },
            "HDMI-1");

        string? cmd = LinuxVirtualDisplayCleaner.BuildRuntimeDisableCommand(analysis, "kztek");

        Assert.NotNull(cmd);
        Assert.Contains("xrandr --output HDMI-1 --primary --auto", cmd);
        Assert.Contains("xrandr --output eDP-1 --off", cmd);
    }

    [Fact]
    public void BuildPersistentDisableSudoScript_UbuntuVsLubuntu_IncludesGrubAndXorgAndWaylandOnlyForUbuntu()
    {
        var analysis = new VirtualDisplayAnalysis(
            true,
            "ok",
            new[] { "eDP-1" },
            new[] { "eDP-1" },
            "HDMI-1");

        string? ubuntuScript = LinuxVirtualDisplayCleaner.BuildPersistentDisableSudoScript(analysis, KioskTargetOs.UbuntuGnome);
        string? lubuntuScript = LinuxVirtualDisplayCleaner.BuildPersistentDisableSudoScript(analysis, KioskTargetOs.Lubuntu);

        Assert.NotNull(ubuntuScript);
        Assert.Contains("video=eDP-1:d", ubuntuScript);
        Assert.Contains("/etc/X11/xorg.conf.d/10-monitor-ignore-virtual.conf", ubuntuScript);
        Assert.Contains("/etc/gdm3/custom.conf", ubuntuScript);
        Assert.Contains("WaylandEnable=false", ubuntuScript);

        Assert.NotNull(lubuntuScript);
        Assert.Contains("video=eDP-1:d", lubuntuScript);
        Assert.Contains("/etc/X11/xorg.conf.d/10-monitor-ignore-virtual.conf", lubuntuScript);
        Assert.DoesNotContain("/etc/gdm3/custom.conf", lubuntuScript);
    }

    [Fact]
    public void BuildDisplayProbeCommand_And_BuildRuntimeDisableCommand_SupportSddmAndDoNotSwallowDisableErrors()
    {
        string probeCmd = LinuxVirtualDisplayCleaner.BuildDisplayProbeCommand("kztek");
        Assert.Contains("/tmp/xauth_*", probeCmd);
        Assert.Contains("systemctl --user show-environment", probeCmd);
        Assert.Contains("XDG_RUNTIME_DIR=\"/run/user/$uid\"", probeCmd);
        Assert.Contains("-auth", probeCmd);
        Assert.Contains("Xorg", probeCmd);

        var analysis = new VirtualDisplayAnalysis(
            true,
            "ok",
            new[] { "eDP-1" },
            new[] { "eDP-1" },
            "HDMI-1");

        string? disableCmd = LinuxVirtualDisplayCleaner.BuildRuntimeDisableCommand(analysis, "kztek");
        Assert.NotNull(disableCmd);
        Assert.Contains("/tmp/xauth_*", disableCmd);
        Assert.Contains("systemctl --user show-environment", disableCmd);
        Assert.Contains("-auth", disableCmd);
        Assert.Contains("Xorg", disableCmd);
        Assert.Contains("xrandr --output eDP-1 --off || rc=$?", disableCmd);
        Assert.DoesNotContain("xrandr --output eDP-1 --off || true", disableCmd);
        Assert.Contains("exit $rc", disableCmd);
    }

    [Fact]
    public void AnalyzeDisplayProbe_WhenXrandrEmpty_MapsDrmHdmiAToXrandrHdmiAndTracksEdid()
    {
        const string probe =
            "DRM:card1-eDP-1:connected:0\n" +
            "DRM:card1-HDMI-A-1:connected:256\n";

        VirtualDisplayAnalysis result = LinuxVirtualDisplayCleaner.AnalyzeDisplayProbe(probe);

        Assert.True(result.ShouldDisable);
        Assert.Equal("HDMI-1", result.PrimaryExternalXrandrOutput);
        Assert.Equal(new[] { "eDP-1" }, result.VirtualDrmConnectors);
        Assert.Equal(new[] { "eDP-1" }, result.VirtualXrandrOutputs);
        Assert.Equal(new[] { "HDMI-A-1" }, result.ExternalDrmWithEdid);
    }

    [Fact]
    public void BuildPersistentDisableSudoScript_UbuntuGnome_WithExternalEdidAndNoVirtual_AddsGrubForceEnableAndWaylandFalse()
    {
        var analysis = new VirtualDisplayAnalysis(
            ShouldDisable: false,
            Reason: "no virtual",
            VirtualDrmConnectors: Array.Empty<string>(),
            VirtualXrandrOutputs: Array.Empty<string>(),
            PrimaryExternalXrandrOutput: "HDMI-1",
            ExternalDrmWithEdid: new[] { "HDMI-A-1" });

        string? script = LinuxVirtualDisplayCleaner.BuildPersistentDisableSudoScript(analysis, KioskTargetOs.UbuntuGnome);

        Assert.NotNull(script);
        Assert.Contains("video=HDMI-A-1:e", script);
        Assert.Contains("WaylandEnable=false", script);
        Assert.Contains("NEEDS_REBOOT=", script);
        Assert.DoesNotContain("10-monitor-ignore-virtual.conf", script);
    }

    [Fact]
    public void BuildPersistentDisableSudoScript_Lubuntu_WithExternalEdidAndVirtual_NeverAddsGrubForceEnable()
    {
        var analysis = new VirtualDisplayAnalysis(
            ShouldDisable: true,
            Reason: "ok",
            VirtualDrmConnectors: new[] { "eDP-1" },
            VirtualXrandrOutputs: new[] { "eDP-1" },
            PrimaryExternalXrandrOutput: "HDMI-1",
            ExternalDrmWithEdid: new[] { "HDMI-A-1" });

        string? script = LinuxVirtualDisplayCleaner.BuildPersistentDisableSudoScript(analysis, KioskTargetOs.Lubuntu);

        Assert.NotNull(script);
        Assert.Contains("video=eDP-1:d", script);
        Assert.Contains("10-monitor-ignore-virtual.conf", script);
        Assert.DoesNotContain("video=HDMI-A-1:e", script);
        Assert.DoesNotContain("video=HDMI-1:e", script);
    }

    [Fact]
    public void BuildPersistentDisableSudoScript_Lubuntu_WhenShouldDisableFalse_ReturnsNull()
    {
        var analysis = new VirtualDisplayAnalysis(
            ShouldDisable: false,
            Reason: "no virtual",
            VirtualDrmConnectors: Array.Empty<string>(),
            VirtualXrandrOutputs: Array.Empty<string>(),
            PrimaryExternalXrandrOutput: "HDMI-1",
            ExternalDrmWithEdid: new[] { "HDMI-A-1" });

        string? script = LinuxVirtualDisplayCleaner.BuildPersistentDisableSudoScript(analysis, KioskTargetOs.Lubuntu);

        Assert.Null(script);
    }
}
