using IPGS.RemoteControl.Protocol;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Auth;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// Cụm C02 — Xác thực &amp; bảo mật agent: IP whitelist (CIDR), so khớp token, khoá IP sau nhiều lần sai.
/// AuthManager được link thẳng từ ZcuAgent (dùng chung cho WinAgent).
/// </summary>
[Trait("Cluster", "C02-AuthSecurity")]
public class AuthManagerTests
{
    private const string Token = "0123456789abcdef0123456789abcdef";

    private static AuthManager Create(params string[] allowed) =>
        new(Options.Create(new AgentOptions { Token = Token, AllowedClientIPs = allowed.ToList() }),
            NullLogger<AuthManager>.Instance);

    [Fact]
    public void IsIpAllowed_EmptyWhitelist_DeniesEverything()
    {
        var auth = Create();
        Assert.False(auth.IsIpAllowed("127.0.0.1"));
        Assert.False(auth.IsIpAllowed("192.168.1.10"));
    }

    [Theory]
    [InlineData("192.168.1.10", "192.168.1.10", true)]
    [InlineData("192.168.1.10", "192.168.1.11", false)]
    [InlineData("192.168.1.0/24", "192.168.1.250", true)]
    [InlineData("192.168.1.0/24", "192.168.2.1", false)]
    [InlineData("10.0.0.0/8", "10.200.3.4", true)]
    [InlineData("172.16.0.0/12", "172.31.255.255", true)]
    [InlineData("172.16.0.0/12", "172.32.0.1", false)]
    [InlineData("192.168.21.16/30", "192.168.21.19", true)]
    [InlineData("192.168.21.16/30", "192.168.21.20", false)]
    [InlineData("0.0.0.0/0", "8.8.8.8", true)]
    [InlineData("192.168.1.10/32", "192.168.1.10", true)]
    public void IsIpAllowed_ExactAndCidr(string entry, string ip, bool expected)
    {
        Assert.Equal(expected, Create(entry).IsIpAllowed(ip));
    }

    [Fact]
    public void IsIpAllowed_Ipv4MappedIpv6Client_IsNormalized()
    {
        var auth = Create("192.168.1.0/24");
        Assert.True(auth.IsIpAllowed("::ffff:192.168.1.7"));
        Assert.False(auth.IsIpAllowed("::ffff:10.0.0.7"));
    }

    [Theory]
    [InlineData("not-an-ip")]
    [InlineData("")]
    [InlineData("999.1.1.1")]
    public void IsIpAllowed_GarbageRemoteIp_IsDenied(string ip)
    {
        Assert.False(Create("0.0.0.0/0").IsIpAllowed(ip));
    }

    [Theory]
    [InlineData("192.168.1.0/abc")]
    [InlineData("abc/24")]
    [InlineData("192.168.1.*")]
    public void IsIpAllowed_MalformedWhitelistEntry_NeverMatches(string entry)
    {
        Assert.False(Create(entry).IsIpAllowed("192.168.1.5"));
    }

    /// <summary>
    /// DEFECT D-SEC-01: tiền tố CIDR âm (gõ nhầm "/-24") làm vòng so khớp không chạy byte nào →
    /// coi như "0.0.0.0/0", mở cho MỌI IP. Kỳ vọng: entry không hợp lệ thì không khớp IP nào.
    /// </summary>
    [Theory]
    [Trait("Status", "KnownDefect")]
    [InlineData("192.168.1.0/-24")]
    [InlineData("192.168.1.0/-1")]
    public void IsIpAllowed_NegativeCidrPrefix_MustNotAllowAll(string entry)
    {
        Assert.False(Create(entry).IsIpAllowed("8.8.8.8"));
    }

    [Fact]
    public void ValidateToken_Correct_Succeeds()
    {
        var (ok, reason) = Create("0.0.0.0/0").ValidateToken("10.0.0.1", Token);
        Assert.True(ok);
        Assert.Equal(string.Empty, reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0123456789abcdef0123456789abcdeF")] // khác hoa/thường 1 ký tự
    [InlineData("0123456789abcdef0123456789abcde")]  // thiếu 1 ký tự
    [InlineData("0123456789abcdef0123456789abcdef ")] // thừa khoảng trắng
    public void ValidateToken_Wrong_Fails(string token)
    {
        var (ok, reason) = Create("0.0.0.0/0").ValidateToken("10.0.0.1", token);
        Assert.False(ok);
        Assert.Equal("Invalid token", reason);
    }

    [Fact]
    public void ValidateToken_BansIpAfterThreshold_EvenWithCorrectTokenAfterwards()
    {
        var auth = Create("0.0.0.0/0");
        for (var i = 0; i < RemoteControlConstants.AuthFailThreshold; i++)
            Assert.False(auth.ValidateToken("10.0.0.9", "wrong").Ok);

        Assert.True(auth.IsBanned("10.0.0.9"));
        var (ok, reason) = auth.ValidateToken("10.0.0.9", Token);
        Assert.False(ok);
        Assert.Contains("banned", reason);
    }

    [Fact]
    public void ValidateToken_BanIsPerIp_OtherIpsUnaffected()
    {
        var auth = Create("0.0.0.0/0");
        for (var i = 0; i < RemoteControlConstants.AuthFailThreshold; i++)
            auth.ValidateToken("10.0.0.9", "wrong");

        Assert.False(auth.IsBanned("10.0.0.10"));
        Assert.True(auth.ValidateToken("10.0.0.10", Token).Ok);
    }

    [Fact]
    public void ValidateToken_SuccessResetsFailureCounter()
    {
        var auth = Create("0.0.0.0/0");
        for (var i = 0; i < RemoteControlConstants.AuthFailThreshold - 1; i++)
            auth.ValidateToken("10.0.0.5", "wrong");

        Assert.True(auth.ValidateToken("10.0.0.5", Token).Ok);

        // Đếm lại từ 0: thêm (ngưỡng - 1) lần sai vẫn chưa bị khoá
        for (var i = 0; i < RemoteControlConstants.AuthFailThreshold - 1; i++)
            auth.ValidateToken("10.0.0.5", "wrong");
        Assert.False(auth.IsBanned("10.0.0.5"));
    }

    [Fact]
    public void IsBanned_UnknownIp_False()
    {
        Assert.False(Create("0.0.0.0/0").IsBanned("1.2.3.4"));
    }
}
