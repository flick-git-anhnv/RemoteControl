using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C08-DeviceMgmt")]
public class ComputerStatusCheckerTests
{
    [Fact]
    public void ProbeResult_BothReachable_ReturnsOnline()
    {
        var result = new ComputerStatusProbeResult(SshReachable: true, AgentReachable: true);
        Assert.Equal(ComputerConnectivityStatus.Online, result.Status);
    }

    [Fact]
    public void ProbeResult_SshReachableOnly_ReturnsOffline()
    {
        var result = new ComputerStatusProbeResult(SshReachable: true, AgentReachable: false);
        Assert.Equal(ComputerConnectivityStatus.Offline, result.Status);
    }

    [Fact]
    public void ProbeResult_AgentReachableOnly_ReturnsOffline()
    {
        var result = new ComputerStatusProbeResult(SshReachable: false, AgentReachable: true);
        Assert.Equal(ComputerConnectivityStatus.Offline, result.Status);
    }

    [Fact]
    public void ProbeResult_NeitherReachable_ReturnsOffline()
    {
        var result = new ComputerStatusProbeResult(SshReachable: false, AgentReachable: false);
        Assert.Equal(ComputerConnectivityStatus.Offline, result.Status);
    }

    [Fact]
    public async Task ProbeAsync_InvalidOrUnreachableHost_ReturnsBothFalse()
    {
        var profile = new ComputerProfile
        {
            Name = "Test Unreachable",
            Host = "192.0.2.1", // TEST-NET-1 (RFC 5737) non-routable IP
            Port = 65432,
            SshPort = 65433
        };

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var result = await ComputerStatusChecker.ProbeAsync(profile, cts.Token);

        Assert.False(result.SshReachable);
        Assert.False(result.AgentReachable);
        Assert.Equal(ComputerConnectivityStatus.Offline, result.Status);
    }

    [Fact]
    public async Task ProbeAsync_EmptyHost_ReturnsImmediatelyWithoutThrowing()
    {
        var profile = new ComputerProfile
        {
            Name = "Empty Host",
            Host = "",
            Port = 17600
        };

        var result = await ComputerStatusChecker.ProbeAsync(profile);

        Assert.False(result.SshReachable);
        Assert.False(result.AgentReachable);
        Assert.Equal(ComputerConnectivityStatus.Offline, result.Status);
    }

    [Theory]
    [InlineData(" 192.168.21.59 ", 0, "192.168.21.59:22")]
    [InlineData("ZCU-01.LOCAL", 22, "zcu-01.local:22")]
    [InlineData("zcu-01.local", 2222, "zcu-01.local:2222")]
    [InlineData("", -1, ":22")]
    public void BuildMetricsProbeKey_NormalizesHostCasingWhitespaceAndDefaultPort(string host, int sshPort, string expected)
        => Assert.Equal(expected, ComputerStatusChecker.BuildMetricsProbeKey(host, sshPort));

    [Fact]
    public void MetricsProbeGuard_PreventsConcurrentDuplicatesForSameHostPort_AndReleasesOnEnd()
    {
        string uniqueHost = $"dedupe-{Guid.NewGuid():N}.local";
        string keyPort22 = ComputerStatusChecker.BuildMetricsProbeKey(uniqueHost, 22);
        string keyPort2222 = ComputerStatusChecker.BuildMetricsProbeKey(uniqueHost, 2222);

        Assert.True(ComputerStatusChecker.TryBeginMetricsProbe(keyPort22));
        try
        {
            Assert.False(ComputerStatusChecker.TryBeginMetricsProbe(keyPort22));
            Assert.True(ComputerStatusChecker.TryBeginMetricsProbe(keyPort2222));
            ComputerStatusChecker.EndMetricsProbe(keyPort2222);
        }
        finally
        {
            ComputerStatusChecker.EndMetricsProbe(keyPort22);
        }

        Assert.True(ComputerStatusChecker.TryBeginMetricsProbe(keyPort22));
        ComputerStatusChecker.EndMetricsProbe(keyPort22);
    }
}
