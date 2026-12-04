using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>"Gỡ remote": lệnh gỡ Linux (user + root), script gỡ Windows, phạm vi gỡ (giữ autologon/linger/khoá màn hình).</summary>
[Trait("Cluster", "C06-ProvisioningInstall")]
public class AgentUninstallTests
{
    [Fact]
    public void LinuxUserCommand_StopsUserService_AndRemovesInstallerPaths()
    {
        string cmd = ZcuRemoteInstallerService.BuildLinuxUninstallUserCommand("futech");

        Assert.Contains("export XDG_RUNTIME_DIR=/run/user/$(id -u)", cmd);
        Assert.Contains("systemctl --user disable --now ipgs-remote-agent.service", cmd);
        Assert.Contains("rm -f /home/futech/.config/systemd/user/ipgs-remote-agent.service", cmd);
        Assert.Contains("rm -rf /home/futech/ipgs/remote-agent", cmd);
        Assert.DoesNotContain("sudo", cmd);
    }

    [Theory]
    [InlineData("a;rm -rf /")]
    [InlineData("../x")]
    [InlineData("")]
    public void LinuxUserCommand_RejectsUnsafeUsername(string username)
    {
        Assert.ThrowsAny<ArgumentException>(() => ZcuRemoteInstallerService.BuildLinuxUninstallUserCommand(username));
    }

    [Fact]
    public void LinuxRootScript_RemovesFirewallRule_CpuService_AndArmSystemService_ButKeepsLingerAndDotnet()
    {
        string script = ZcuRemoteInstallerService.BuildLinuxUninstallRootScript(17650);

        Assert.Contains("ufw delete allow 17650/tcp", script);
        Assert.Contains("comment 'IPGS Remote Agent'", script);
        Assert.Contains("systemctl disable --now ipgs-cpu-performance.service", script);
        Assert.Contains("rm -f /etc/systemd/system/ipgs-cpu-performance.service", script);
        Assert.Contains($"rm -f {ZcuRemoteInstallerService.ArmDrmSystemdUnitPath}", script);
        Assert.Contains($"rm -rf {ZcuRemoteInstallerService.ArmDrmDefaultInstallDir}", script);
        Assert.DoesNotContain("linger", script);
        Assert.DoesNotContain(".dotnet", script);
        Assert.DoesNotContain("grub", script, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("true", script);   // kết thúc mã 0 nếu sudo chạy được — lỗi sudo mới làm thất bại
    }

    [Fact]
    public void WindowsScript_RemovesServiceTaskFolderAndFirewall_ButKeepsAutoLogon()
    {
        string ps = ZcuRemoteInstallerService.BuildWindowsUninstallScript();

        Assert.Contains("$name = 'KztekWinAgent'", ps);
        Assert.Contains("sc.exe delete $name", ps);
        Assert.Contains("Unregister-ScheduledTask -TaskName $name", ps);
        Assert.Contains("Remove-NetFirewallRule -DisplayName 'Kztek WinAgent'", ps);
        Assert.Contains(@"C:\Program Files\KztekWinAgent", ps);
        Assert.Contains("Join-Path $env:ProgramData 'KztekWinAgent'", ps);
        Assert.Contains("UNINSTALL:OK", ps);
        Assert.DoesNotContain("Winlogon", ps);
        Assert.DoesNotContain("AutoAdminLogon", ps);
    }

    [Fact]
    public async Task UninstallAgentAsync_SshUnreachable_Throws()
    {
        var tmp = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        tmp.Start();
        int closedPort = ((System.Net.IPEndPoint)tmp.LocalEndpoint).Port;
        tmp.Stop();

        await Assert.ThrowsAnyAsync<Exception>(() => new ZcuRemoteInstallerService().UninstallAgentAsync(new SshInstallerOptions
        {
            Host = "127.0.0.1",
            SshPort = closedPort,
            Username = "kztek",
            Password = "x",
            AgentPort = 17600,
        }));
    }
}
