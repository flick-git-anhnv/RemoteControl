using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C08-DeviceMgmt")]
public class ZcuAgentDiscoveryServiceTests
{
    [Fact]
    public void GetLocalSubnetBases_DoesNotThrow_AndReturnsValidFormat()
    {
        var subnets = ZcuAgentDiscoveryService.GetLocalSubnetBases();
        Assert.NotNull(subnets);

        foreach (var subnet in subnets)
        {
            // Subnet base must end with a dot, e.g. "192.168.1."
            Assert.EndsWith(".", subnet);
            var parts = subnet.Split('.', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(3, parts.Length);
            foreach (var part in parts)
            {
                Assert.True(int.TryParse(part, out int octet));
                Assert.InRange(octet, 0, 255);
            }
        }
    }

    [Fact]
    public void DiscoveredZcuAgent_RecordEquality_WorksCorrectly()
    {
        var a1 = new DiscoveredZcuAgent("192.168.1.100", 17600, "ZCU-Kiosk-1", 1920, 1080, "SHA256:ABCDEF");
        var a2 = new DiscoveredZcuAgent("192.168.1.100", 17600, "ZCU-Kiosk-1", 1920, 1080, "SHA256:ABCDEF");
        var a3 = new DiscoveredZcuAgent("192.168.1.100", 17600, "ZCU-Kiosk-1", 1920, 1080, "SHA256:DIFFERENT");

        Assert.Equal(a1, a2);
        Assert.NotEqual(a1, a3);
        Assert.Equal("SHA256:ABCDEF", a1.TlsCertFingerprint);
    }

    [Fact]
    public void DiscoveredZcuAgent_WithoutFingerprint_DefaultsToNull()
    {
        var agent = new DiscoveredZcuAgent("10.0.0.5", 17600, "ZCU-Agent", 1280, 720);
        Assert.Null(agent.TlsCertFingerprint);
        Assert.Equal("10.0.0.5", agent.Host);
        Assert.Equal(17600, agent.Port);
        Assert.Equal("ZCU-Agent", agent.ServerName);
        Assert.Equal(1280, agent.ScreenWidth);
        Assert.Equal(720, agent.ScreenHeight);
    }

    [Fact]
    public async Task ScanHostsAsync_WithCancelledToken_ThrowsOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel(); // Pre-cancelled

        var results = new List<HostScanResult>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ZcuAgentDiscoveryService.ScanHostsAsync(
                new[] { new HostScanTarget("192.168.99.1", 22, 17600) },
                r => results.Add(r),
                cancellationToken: cts.Token));

        Assert.Empty(results);
    }

    [Theory]
    [InlineData("SSH-2.0-OpenSSH_8.9p1 Ubuntu-3ubuntu0.10\r\n", true)]
    [InlineData("SSH-2.0-OpenSSH_for_Windows_9.5\r\n", true)]
    [InlineData("Welcome to host\r\nSSH-2.0-dropbear\r\n", true)]   // RFC 4253: dòng khác trước dòng phiên bản
    [InlineData("HTTP/1.1 400 Bad Request\r\n", false)]
    [InlineData("", false)]
    public void IsSshBanner_DetectsSshVersionLine(string text, bool expected)
    {
        Assert.Equal(expected, ZcuAgentDiscoveryService.IsSshBanner(text));
    }

    [Fact]
    public async Task ScanHostsAsync_ReportsSshAndRemoteAgent_PerHost_IncludingUnreachable()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();

        // Máy chủ SSH giả: nhận kết nối là gửi banner rồi đóng.
        var sshListener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        sshListener.Start();
        int sshPort = ((System.Net.IPEndPoint)sshListener.LocalEndpoint).Port;
        var serveSsh = Task.Run(async () =>
        {
            using var c = await sshListener.AcceptTcpClientAsync();
            var bytes = System.Text.Encoding.ASCII.GetBytes("SSH-2.0-FakeSsh\r\n");
            await c.GetStream().WriteAsync(bytes);
        });

        // Cổng đóng (không có gì lắng nghe)
        var tmp = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        tmp.Start();
        int closedPort = ((System.Net.IPEndPoint)tmp.LocalEndpoint).Port;
        tmp.Stop();

        var results = new System.Collections.Concurrent.ConcurrentBag<HostScanResult>();
        int lastProgress = 0;
        await ZcuAgentDiscoveryService.ScanHostsAsync(
            new[]
            {
                new HostScanTarget("127.0.0.1", sshPort, agent.Port),     // có cả SSH lẫn Remote
                new HostScanTarget("localhost", closedPort, closedPort),   // không có gì
            },
            r => results.Add(r),
            new SyncProgress(v => { lock (results) lastProgress = Math.Max(lastProgress, v); }),   // 2 luồng báo lệch thứ tự → lấy max
            connectTimeoutMs: 2000,
            handshakeTimeoutMs: 3000);

        await serveSsh;
        sshListener.Stop();
        Assert.Equal(2, results.Count);
        Assert.Equal(2, lastProgress);

        var both = Assert.Single(results, r => r.Host == "127.0.0.1");
        Assert.True(both.SshAvailable);
        Assert.True(both.AgentAvailable);
        Assert.Equal(agent.Port, both.Agent!.Port);
        Assert.False(string.IsNullOrEmpty(both.Agent.TlsCertFingerprint));

        var none = Assert.Single(results, r => r.Host == "localhost");
        Assert.False(none.SshAvailable);
        Assert.False(none.AgentAvailable);
    }

    private sealed class SyncProgress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }

    [Fact]
    public async Task ProbeTlsFingerprintAsync_OnTlsAgent_ReturnsSha256Hex_AndNullWhenUnreachable()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();

        string? fp = await ZcuAgentDiscoveryService.ProbeTlsFingerprintAsync(
            "127.0.0.1", agent.Port, attempts: 2, delayMs: 50, timeoutMs: 3000);
        Assert.NotNull(fp);
        Assert.Equal(64, fp!.Length);
        Assert.Matches("^[0-9A-Fa-f]{64}$", fp);

        // Cổng không có server TLS -> trả null
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int closedPort = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        string? missing = await ZcuAgentDiscoveryService.ProbeTlsFingerprintAsync(
            "127.0.0.1", closedPort, attempts: 1, delayMs: 10, timeoutMs: 500);
        Assert.Null(missing);
    }
}
