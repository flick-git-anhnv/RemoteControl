using System;
using System.IO;
using System.Text.Json;
using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// Cụm C06 — Unit Tests cho nhánh cài đặt cô lập <c>ArmDrmAgent</c> trong
/// <see cref="ZcuRemoteInstallerService"/> (không cần kết nối SSH thật).
/// </summary>
[Trait("Cluster", "C06-ProvisioningInstall")]
public class ArmDrmInstallerTests
{
    [Theory]
    [InlineData("arch=aarch64\ndri=/dev/dri/card0\nxorg=0\nx11sock=\ndisplay=\nwayland=\nsession=")]
    [InlineData("arch=arm64\ndri=/dev/dri/card0\nxorg=0\nx11sock=\ndisplay=\nwayland=\nsession=tty")]
    public void TC_INST_01_ParseLinuxAgentTarget_Arm64WithDriAndNoX11OrWayland_ReturnsArm64Drm(string probeOutput)
    {
        var target = ZcuRemoteInstallerService.ParseLinuxAgentTarget(probeOutput);
        Assert.Equal(LinuxAgentTarget.Arm64Drm, target);
    }

    [Theory]
    [InlineData("arch=x86_64\ndri=/dev/dri/card0\nxorg=0\nx11sock=\ndisplay=\nwayland=\nsession=")]
    [InlineData("arch=x86_64\ndri=/dev/dri/card0\nxorg=1\nx11sock=/tmp/.X11-unix/X0\ndisplay=:0\nwayland=\nsession=x11")]
    [InlineData("arch=amd64\ndri=\nxorg=0\ndisplay=\n")]
    [InlineData("")]
    public void TC_INST_02_ParseLinuxAgentTarget_X64IncludingHeadless_ReturnsX64X11(string probeOutput)
    {
        var target = ZcuRemoteInstallerService.ParseLinuxAgentTarget(probeOutput);
        Assert.Equal(LinuxAgentTarget.X64X11, target);
    }

    [Theory]
    [InlineData("arch=aarch64\ndri=/dev/dri/card0\nxorg=1\nx11sock=\ndisplay=\nwayland=\nsession=")]
    [InlineData("arch=aarch64\ndri=/dev/dri/card0\nxorg=0\nx11sock=/tmp/.X11-unix/X0\ndisplay=\nwayland=\nsession=")]
    [InlineData("arch=aarch64\ndri=/dev/dri/card0\nxorg=0\nx11sock=\ndisplay=:0\nwayland=\nsession=")]
    [InlineData("arch=aarch64\ndri=/dev/dri/card0\nxorg=0\nx11sock=\ndisplay=\nwayland=wayland-0\nsession=")]
    [InlineData("arch=aarch64\ndri=/dev/dri/card0\nxorg=0\nx11sock=\ndisplay=\nwayland=\nsession=x11")]
    [InlineData("arch=aarch64\ndri=/dev/dri/card0\nxorg=0\nx11sock=\ndisplay=\nwayland=\nsession=wayland")]
    [InlineData("arch=aarch64\ndri=\nxorg=0\nx11sock=\ndisplay=\nwayland=\nsession=")]
    public void TC_INST_03_ParseLinuxAgentTarget_Arm64WithX11WaylandOrNoDri_ReturnsX64X11(string probeOutput)
    {
        var target = ZcuRemoteInstallerService.ParseLinuxAgentTarget(probeOutput);
        Assert.Equal(LinuxAgentTarget.X64X11, target);
    }

    [Fact]
    public void TC_INST_03b_RemoteOsDetector_WindowsBanner_StillSelectsWindowsBranch()
    {
        Assert.Equal(RemoteOsType.Windows, RemoteOsDetector.ParseOsDetectionOutput("SSH-2.0-OpenSSH_for_Windows_9.5"));
        Assert.Equal(RemoteOsType.Linux, RemoteOsDetector.ParseOsDetectionOutput("Linux"));
    }

    [Fact]
    public void TC_INST_04_FindOrPublishArmDrmAgentFolder_RejectsX64ZcuAgentAndNonSelfContained_AcceptsValidArmDrm()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"arm-drm-inst-test-{Guid.NewGuid():N}");
        string x64Dir = Path.Combine(tempRoot, "zcu-x64");
        string nonScDir = Path.Combine(tempRoot, "arm-non-sc");
        string validArmDir = Path.Combine(tempRoot, "arm-valid-sc");

        try
        {
            Directory.CreateDirectory(x64Dir);
            File.WriteAllBytes(Path.Combine(x64Dir, ZcuRemoteInstallerService.LinuxAgentExeName), [1, 2, 3]);
            File.WriteAllBytes(Path.Combine(x64Dir, "libcoreclr.so"), [1, 2, 3]);

            Directory.CreateDirectory(nonScDir);
            File.WriteAllBytes(Path.Combine(nonScDir, ZcuRemoteInstallerService.ArmDrmAgentExeName), [1, 2, 3]);

            Directory.CreateDirectory(validArmDir);
            File.WriteAllBytes(Path.Combine(validArmDir, ZcuRemoteInstallerService.ArmDrmAgentExeName), [1, 2, 3]);
            File.WriteAllBytes(Path.Combine(validArmDir, "libcoreclr.so"), [1, 2, 3]);

            Assert.False(ZcuRemoteInstallerService.HasArmDrmAgentBinary(x64Dir));
            Assert.False(ZcuRemoteInstallerService.HasArmDrmAgentBinary(nonScDir));
            Assert.True(ZcuRemoteInstallerService.HasArmDrmAgentBinary(validArmDir));

            var service = new ZcuRemoteInstallerService();

            // Khi preferredDir là ZcuAgent linux-x64 hoặc thiếu libcoreclr.so → tuyệt đối không trả lại chính folder đó
            string? resolvedFromX64 = service.FindOrPublishArmDrmAgentFolder(x64Dir);
            Assert.NotEqual(x64Dir, resolvedFromX64);
            if (resolvedFromX64 is not null)
                Assert.True(ZcuRemoteInstallerService.HasArmDrmAgentBinary(resolvedFromX64));

            string? resolvedFromNonSc = service.FindOrPublishArmDrmAgentFolder(nonScDir);
            Assert.NotEqual(nonScDir, resolvedFromNonSc);
            if (resolvedFromNonSc is not null)
                Assert.True(ZcuRemoteInstallerService.HasArmDrmAgentBinary(resolvedFromNonSc));

            // Khi preferredDir hợp lệ (có cả ArmDrmAgent và libcoreclr.so) → trả về ngay
            string? resolvedValid = service.FindOrPublishArmDrmAgentFolder(validArmDir);
            Assert.Equal(validArmDir, resolvedValid);
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void TC_INST_05_BuildArmDrmSystemdUnit_ContainsRequiredMemoryTuningAndRootExec()
    {
        string unit = ZcuRemoteInstallerService.BuildArmDrmSystemdUnit();

        Assert.DoesNotContain("\r", unit);
        Assert.Contains("User=root", unit);
        Assert.Contains("After=network-online.target ilocker-fb.service", unit);
        Assert.Contains("WorkingDirectory=/opt/ipgs-remote-agent", unit);
        Assert.Contains("ExecStart=/opt/ipgs-remote-agent/IPGS.RemoteControl.ArmDrmAgent", unit);
        Assert.Contains("Environment=DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1", unit);
        Assert.Contains("Environment=DOTNET_GCConserveMemory=5", unit);
        Assert.Contains("Environment=MALLOC_ARENA_MAX=2", unit);
        Assert.Contains("Environment=MALLOC_TRIM_THRESHOLD_=131072", unit);
        Assert.Contains("Environment=MALLOC_MMAP_THRESHOLD_=131072", unit);
        Assert.Contains("Restart=on-failure", unit);
        Assert.Contains("RestartSec=5", unit);
    }

    [Fact]
    public void TC_INST_06_BuildArmDrmAgentConfigJson_ProducesValidJsonWithCpuAdaptiveFalseAndRoundTrips()
    {
        var opts = new SshInstallerOptions
        {
            AgentPort = 17605,
            AgentToken = "arm-drm-secret-token-1234",
            AllowedClientIPs = "192.168.21.0/24; 10.0.0.0/8",
            TargetFps = 15,
            JpegQuality = 68,
            MaxConcurrentClients = 3
        };

        string json = ZcuRemoteInstallerService.BuildArmDrmAgentConfigJson(opts);

        using var doc = JsonDocument.Parse(json);
        var rc = doc.RootElement.GetProperty("RemoteControl");
        Assert.False(rc.GetProperty("CpuAdaptive").GetBoolean());
        Assert.Equal(17605, rc.GetProperty("Port").GetInt32());
        Assert.Equal("arm-drm-secret-token-1234", rc.GetProperty("Token").GetString());
        Assert.Equal(15, rc.GetProperty("TargetFps").GetInt32());
        Assert.Equal(68, rc.GetProperty("JpegQuality").GetInt32());
        Assert.Equal(3, rc.GetProperty("MaxConcurrentClients").GetInt32());

        var ips = rc.GetProperty("AllowedClientIPs");
        Assert.Equal(2, ips.GetArrayLength());
        Assert.Equal("192.168.21.0/24", ips[0].GetString());
        Assert.Equal("10.0.0.0/8", ips[1].GetString());

        var parsed = ZcuRemoteInstallerService.ParseAgentConfigJson(json);
        Assert.NotNull(parsed);
        Assert.Equal(17605, parsed.Value.Port);
        Assert.Equal("arm-drm-secret-token-1234", parsed.Value.Token);
    }

    [Fact]
    public void TC_INST_07_BuildReadConfigAndRestartCommands_PrioritizeArmDrmSystemPathsAndKeepUserFallback()
    {
        string readCmd = ZcuRemoteInstallerService.BuildReadConfigCommand("kztek");
        int optIdx = readCmd.IndexOf("/opt/ipgs-remote-agent/appsettings.json", StringComparison.Ordinal);
        int homeIdx = readCmd.IndexOf("/home/kztek/ipgs/remote-agent/appsettings.json", StringComparison.Ordinal);
        int dollarHomeIdx = readCmd.IndexOf("$HOME/ipgs/remote-agent/appsettings.json", StringComparison.Ordinal);

        Assert.True(optIdx >= 0, "ReadConfig phải kiểm tra /opt/ipgs-remote-agent/appsettings.json");
        Assert.True(homeIdx > optIdx, "Fallback /home/<user>/ipgs/remote-agent phải đứng sau /opt/ipgs-remote-agent");
        Assert.True(dollarHomeIdx > homeIdx, "Fallback $HOME/ipgs/remote-agent phải đứng sau /home/<user>");

        string restartCmdWithPass = ZcuRemoteInstallerService.BuildRestartCommand("123456");
        Assert.Contains("/etc/systemd/system/ipgs-remote-agent.service", restartCmdWithPass);
        Assert.Contains("id -u", restartCmdWithPass);
        Assert.Contains("systemctl restart ipgs-remote-agent.service", restartCmdWithPass);
        Assert.Contains("sudo -S", restartCmdWithPass);
        Assert.Contains("systemctl --user restart ipgs-remote-agent.service", restartCmdWithPass);

        string statusCmd = ZcuRemoteInstallerService.BuildStatusCheckCommand();
        Assert.Contains("/etc/systemd/system/ipgs-remote-agent.service", statusCmd);
        Assert.Contains("systemctl is-active ipgs-remote-agent.service", statusCmd);
        Assert.Contains("systemctl --user is-active ipgs-remote-agent.service", statusCmd);
    }
}
