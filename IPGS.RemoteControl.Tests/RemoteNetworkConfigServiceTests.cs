using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C08-DeviceMgmt")]
public class RemoteNetworkConfigServiceTests
{
    [Theory]
    [InlineData("24", true, 24)]
    [InlineData("/16", true, 16)]
    [InlineData("255.255.255.0", true, 24)]
    [InlineData("255.255.255.252", true, 30)]
    [InlineData("255.0.255.0", false, 0)]
    [InlineData("0.0.0.0", false, 0)]
    [InlineData("33", false, 0)]
    [InlineData("abc", false, 0)]
    public void TryParsePrefix_AcceptsPrefixAndContiguousMaskOnly(string text, bool ok, int expected)
    {
        Assert.Equal(ok, RemoteNetworkConfigService.TryParsePrefix(text, out int prefix));
        if (ok) Assert.Equal(expected, prefix);
    }

    private static NetworkChangeRequest Req(string ip = "192.168.1.50", int prefix = 24, string? gw = "192.168.1.1", string dns = "8.8.8.8, 1.1.1.1")
        => new(false, new[] { new IpEntry(ip, prefix) },
               gw is null ? Array.Empty<GatewayEntry>() : new[] { new GatewayEntry(gw, 0) }, dns);

    [Fact]
    public void Validate_RejectsInjectionGatewayOutsideSubnetBadDnsAndLoopback()
    {
        Assert.NotNull(RemoteNetworkConfigService.Validate(Req(ip: "1.2.3.4;rm -rf /")));
        Assert.NotNull(RemoteNetworkConfigService.Validate(Req(ip: "127.0.0.1", gw: null)));
        Assert.NotNull(RemoteNetworkConfigService.Validate(Req(gw: "192.168.2.1")));
        Assert.NotNull(RemoteNetworkConfigService.Validate(Req(dns: "8.8.8.8, x$(id)")));
        Assert.NotNull(RemoteNetworkConfigService.Validate(new(false, Array.Empty<IpEntry>(), Array.Empty<GatewayEntry>(), "")));
        Assert.Null(RemoteNetworkConfigService.Validate(Req()));
        Assert.Null(RemoteNetworkConfigService.Validate(Req(gw: null))); // isolated LAN: không gateway
        Assert.Null(RemoteNetworkConfigService.Validate(new(true, Array.Empty<IpEntry>(), Array.Empty<GatewayEntry>(), "")));
    }

    [Fact]
    public void Validate_AcceptsMultipleAddressesAndGatewaysButRejectsDuplicates()
    {
        var ips = new[] { new IpEntry("192.168.1.50", 24), new IpEntry("10.0.0.5", 8) };
        var gws = new[] { new GatewayEntry("192.168.1.1", 100), new GatewayEntry("10.0.0.1", 200) };
        Assert.Null(RemoteNetworkConfigService.Validate(new(false, ips, gws, "")));
        Assert.NotNull(RemoteNetworkConfigService.Validate(new(false, new[] { ips[0], ips[0] }, gws, "")));
        Assert.NotNull(RemoteNetworkConfigService.Validate(new(false, ips, new[] { gws[0], gws[0] }, "")));
    }

    [Fact]
    public void IpEntry_Mask_MatchesPrefix()
    {
        Assert.Equal("255.255.255.0", new IpEntry("1.2.3.4", 24).Mask);
        Assert.Equal("255.255.255.252", new IpEntry("1.2.3.4", 30).Mask);
        Assert.Equal("255.0.0.0", new IpEntry("10.0.0.1", 8).Mask);
    }

    [Fact]
    public void ParseAdapters_ReadsLinuxAndWindowsLines()
    {
        var lin = RemoteNetworkConfigService.ParseAdapters("enp3s0|Wired connection 1|manual|192.168.1.50/24;10.0.0.5/8|192.168.1.1@100;10.0.0.1@200|8.8.8.8,1.1.1.1\n", RemoteOsType.Linux);
        Assert.Single(lin);
        Assert.False(lin[0].IsDhcp);
        Assert.Equal(2, lin[0].Addresses.Count);
        Assert.Equal(24, lin[0].Addresses[0].Prefix);
        Assert.Equal(new GatewayEntry("10.0.0.1", 200), lin[0].Gateways[1]);

        var win = RemoteNetworkConfigService.ParseAdapters("Ethernet|12|Enabled|192.168.21.14/24||192.168.21.1\r\n", RemoteOsType.Windows);
        Assert.Single(win);
        Assert.True(win[0].IsDhcp);
        Assert.Equal("12", win[0].Id);
        Assert.Empty(win[0].Gateways);
    }

    [Fact]
    public void ParseAdapters_SameGatewayWithDifferentMetrics_IsMergedKeepingLowestMetric()
    {
        // Thực tế: "default via 192.168.21.1 dev end0" + "default via 192.168.21.1 dev end0 proto dhcp ... metric 100"
        var lin = RemoteNetworkConfigService.ParseAdapters("end0|Wired connection 1|auto|192.168.21.53/24|192.168.21.1@0;192.168.21.1@100|192.168.21.1\n", RemoteOsType.Linux);
        Assert.Equal(new[] { new GatewayEntry("192.168.21.1", 0) }, lin[0].Gateways);

        var req = new NetworkChangeRequest(false, lin[0].Addresses, lin[0].Gateways, lin[0].Dns);
        Assert.Null(RemoteNetworkConfigService.Validate(req));   // cấu hình vừa đọc phải áp dụng lại được
    }

    [Fact]
    public void WindowsReadScript_ReadsOnlyActiveRoutes()
    {
        Assert.Contains("-PolicyStore ActiveStore", RemoteNetworkConfigService.BuildWindowsReadScript());
    }

    [Fact]
    public void BuildLinuxApplyScript_QuotesConnection_UsesRoutesAndRollsBack()
    {
        var req = new NetworkChangeRequest(false,
            new[] { new IpEntry("192.168.1.50", 24), new IpEntry("10.0.0.5", 8) },
            new[] { new GatewayEntry("10.0.0.1", 200), new GatewayEntry("192.168.1.1", 100) }, "8.8.8.8");
        string s = RemoteNetworkConfigService.BuildLinuxApplyScript("it's", req);
        Assert.Contains("CON='it'\\''s'", s);
        Assert.Contains("ipv4.addresses '192.168.1.50/24,10.0.0.5/8'", s);
        Assert.Contains("ipv4.gateway '192.168.1.1'", s);          // metric nhỏ nhất làm gateway chính
        Assert.Contains("ipv4.routes '0.0.0.0/0 10.0.0.1 200'", s);
        Assert.Contains("hoan tac", s);
    }

    [Fact]
    public void BuildWindowsApplyScript_ContainsAllAddressesAndGateways_AndIsAscii()
    {
        var req = new NetworkChangeRequest(false,
            new[] { new IpEntry("192.168.1.50", 24), new IpEntry("10.0.0.5", 8) },
            new[] { new GatewayEntry("192.168.1.1", 100) }, "8.8.8.8");
        string s = RemoteNetworkConfigService.BuildWindowsApplyScript(12, req);
        Assert.Contains("ip='192.168.1.50';p=24", s);
        Assert.Contains("ip='10.0.0.5';p=8", s);
        Assert.Contains("gw='192.168.1.1';m=100", s);
        Assert.All(s, c => Assert.True(c < 128, "Script ghi ra file không BOM nên phải thuần ASCII."));
    }
}
