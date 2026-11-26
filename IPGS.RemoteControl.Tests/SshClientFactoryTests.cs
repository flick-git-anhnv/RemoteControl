using System.Net;
using System.Net.Sockets;
using System.Text;
using IPGS.RemoteControl.CcuClient;
using Renci.SshNet;
using Xunit;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C06-ProvisioningInstall")]
public class SshClientFactoryTests
{
    [Theory]
    [InlineData("OpenSSH_for_Windows_9.5", true)]
    [InlineData("OpenSSH_for_Windows_8.6", true)]
    [InlineData("openssh_for_windows_9.5", true)]
    [InlineData("OpenSSH_8.9p1 Ubuntu-3ubuntu0.10", false)]
    [InlineData("OpenSSH_9.6p1 Ubuntu-3ubuntu13", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ShouldAvoidCurve25519_OnlyForOpenSshForWindows(string? banner, bool expected)
        => Assert.Equal(expected, SshClientFactory.ShouldAvoidCurve25519(banner));

    [Fact]
    public void CreateSsh_AndSftp_LeaveAlgorithmsUntouchedUntilBannerArrives()
    {
        using var ssh = SshClientFactory.CreateSsh("127.0.0.1", 22, "u", "p");
        using var sftp = SshClientFactory.CreateSftp("127.0.0.1", 22, "u", "p");
        Assert.True(ssh.ConnectionInfo.KeyExchangeAlgorithms.ContainsKey("curve25519-sha256"));
        Assert.True(sftp.ConnectionInfo.KeyExchangeAlgorithms.ContainsKey("curve25519-sha256@libssh.org"));
    }

    [Fact]
    public void RemoveCurve25519_KeepsEcdhFallbacks()
    {
        using var ssh = new SshClient("127.0.0.1", 22, "u", "p");
        SshClientFactory.RemoveCurve25519(ssh.ConnectionInfo);
        var kex = ssh.ConnectionInfo.KeyExchangeAlgorithms;
        Assert.False(kex.ContainsKey("curve25519-sha256"));
        Assert.False(kex.ContainsKey("curve25519-sha256@libssh.org"));
        Assert.True(kex.ContainsKey("ecdh-sha2-nistp256"));
    }

    // Lệnh exec > ~1400 byte bị treo trên OpenSSH_for_Windows — mọi lệnh phụ khi tải script phải <= MaxSafeExecLength,
    // kể cả với khoá dài nhất đang dùng ("netapply") và chunk đầy.
    [Theory]
    [InlineData("netapply", true)]
    [InlineData("netapply", false)]
    [InlineData("metrics", true)]
    [InlineData("health", true)]
    public void UploadHelperCommands_StayUnderSafeExecLength(string key, bool cacheOnRemote)
    {
        string sha = new string('A', 64);
        string baseName = $"kz_{key}_abcdef12";
        string uploadId = "0123abcd";
        string chunk = new string('Q', SshClientFactory.ChunkBase64Chars);
        string[] scripts =
        {
            SshClientFactory.BuildCachedRunScript(baseName, sha),
            SshClientFactory.BuildChunkWriteScript(baseName, uploadId, chunk, first: true),
            SshClientFactory.BuildChunkWriteScript(baseName, uploadId, chunk, first: false),
            SshClientFactory.BuildFinalizeScript(baseName, uploadId, sha, cacheOnRemote),
            SshClientFactory.BuildUploadedRunScript(baseName, uploadId),
        };
        foreach (var s in scripts)
            Assert.True(SshClientFactory.EncodePowerShellCommand(s).Length <= SshClientFactory.MaxSafeExecLength, s);
    }

    [Fact]
    public void FinalizeScript_VerifiesHash_AndOnlyMovesIntoCacheWhenCaching()
    {
        string sha = new string('B', 64);
        string withCache = SshClientFactory.BuildFinalizeScript("kz_health_abcdef12", "0123abcd", sha, cacheOnRemote: true);
        string noCache = SshClientFactory.BuildFinalizeScript("kz_health_abcdef12", "0123abcd", sha, cacheOnRemote: false);
        Assert.Contains($"(Get-FileHash $t).Hash -ne '{sha}'", withCache);
        Assert.Contains($"exit {SshClientFactory.CorruptUploadExitCode}", withCache);
        Assert.Contains("mv $t", withCache);
        Assert.DoesNotContain("mv $t", noCache);
        Assert.Contains($"(Get-FileHash $f).Hash -eq '{sha}'", SshClientFactory.BuildCachedRunScript("kz_health_abcdef12", sha));
    }

    [Theory]
    [InlineData("mlkem768x25519-sha256", true)]
    [InlineData("sntrup761x25519-sha512", true)]
    [InlineData("sntrup761x25519-sha512@openssh.com", true)]
    [InlineData("MLKEM1024-SHA384", true)]
    [InlineData("curve25519-sha256", false)]
    [InlineData("ecdh-sha2-nistp256", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsPostQuantumKex_MatchesMlKemAndSntrupAlgorithmsAndPrefixes(string? algorithm, bool expected)
        => Assert.Equal(expected, SshClientFactory.IsPostQuantumKex(algorithm));

    [Fact]
    public void CreateSsh_AndSftp_RemovePostQuantumKexOnCreation_WhileKeepingCurve25519AndEcdh()
    {
        using var ssh = SshClientFactory.CreateSsh("127.0.0.1", 22, "u", "p");
        using var sftp = SshClientFactory.CreateSftp("127.0.0.1", 22, "u", "p");

        foreach (var client in new BaseClient[] { ssh, sftp })
        {
            var kex = client.ConnectionInfo.KeyExchangeAlgorithms;
            Assert.DoesNotContain(kex.Keys, SshClientFactory.IsPostQuantumKex);
            Assert.True(kex.ContainsKey("curve25519-sha256"));
            Assert.True(kex.ContainsKey("curve25519-sha256@libssh.org"));
            Assert.True(kex.ContainsKey("ecdh-sha2-nistp256"));
        }
    }

    [Fact]
    public void RemovePostQuantumKex_LinuxVsOpenSshForWindows_PreservesCompactFallback()
    {
        Assert.False(SshClientFactory.ShouldAvoidCurve25519("OpenSSH_10.0p2 Debian-5"));
        using var linuxSsh = new SshClient("127.0.0.1", 22, "u", "p");
        SshClientFactory.RemovePostQuantumKex(linuxSsh.ConnectionInfo);
        var linuxKex = linuxSsh.ConnectionInfo.KeyExchangeAlgorithms;
        Assert.DoesNotContain(linuxKex.Keys, SshClientFactory.IsPostQuantumKex);
        Assert.True(linuxKex.ContainsKey("curve25519-sha256"));
        Assert.True(linuxKex.ContainsKey("curve25519-sha256@libssh.org"));
        Assert.True(linuxKex.ContainsKey("ecdh-sha2-nistp256"));

        Assert.True(SshClientFactory.ShouldAvoidCurve25519("OpenSSH_for_Windows_9.5"));
        using var winSsh = new SshClient("127.0.0.1", 22, "u", "p");
        SshClientFactory.RemovePostQuantumKex(winSsh.ConnectionInfo);
        SshClientFactory.RemoveCurve25519(winSsh.ConnectionInfo);
        var winKex = winSsh.ConnectionInfo.KeyExchangeAlgorithms;
        Assert.DoesNotContain(winKex.Keys, SshClientFactory.IsPostQuantumKex);
        Assert.False(winKex.ContainsKey("curve25519-sha256"));
        Assert.False(winKex.ContainsKey("curve25519-sha256@libssh.org"));
        Assert.True(winKex.ContainsKey("ecdh-sha2-nistp256"));
    }

    [Fact]
    public void RemovePostQuantumKex_WhenOnlyPostQuantumAlgorithmsPresent_KeepsAtLeastOneFallback()
    {
        using var ssh = new SshClient("127.0.0.1", 22, "u", "p");
        var kex = ssh.ConnectionInfo.KeyExchangeAlgorithms;
        foreach (var nonPq in kex.Keys.Where(k => !SshClientFactory.IsPostQuantumKex(k)).ToList())
            kex.Remove(nonPq);

        Assert.NotEmpty(kex);
        Assert.All(kex.Keys, k => Assert.True(SshClientFactory.IsPostQuantumKex(k)));

        SshClientFactory.RemovePostQuantumKex(ssh.ConnectionInfo);

        Assert.True(kex.Count >= 1);
    }

    [Fact]
    public async Task Harden_WhenServerSendsOpenSshForWindowsBanner_RemovesBothPostQuantumAndCurve25519()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var serverTask = Task.Run(async () =>
        {
            using TcpClient accepted = await listener.AcceptTcpClientAsync();
            await using NetworkStream stream = accepted.GetStream();
            byte[] banner = Encoding.ASCII.GetBytes("SSH-2.0-OpenSSH_for_Windows_9.5\r\n");
            await stream.WriteAsync(banner);
            await stream.FlushAsync();
            // Chờ client đọc banner và đóng kết nối sau khi lỗi bắt tay giả lập
            byte[] buf = new byte[256];
            try
            {
                while (await stream.ReadAsync(buf) > 0) { }
            }
            catch
            {
                // Client đóng socket sau khi nhận banner
            }
        });

        using var ssh = SshClientFactory.CreateSsh("127.0.0.1", port, "u", "p");
        ssh.ConnectionInfo.Timeout = TimeSpan.FromSeconds(2);
        using var bannerSeen = new ManualResetEventSlim(false);
        ssh.ServerIdentificationReceived += (_, _) => bannerSeen.Set();

        try
        {
            ssh.Connect();
        }
        catch
        {
            // Server giả lập chỉ gửi banner, không hoàn tất bắt tay SSH
        }

        Assert.True(bannerSeen.Wait(TimeSpan.FromSeconds(2)));
        var kex = ssh.ConnectionInfo.KeyExchangeAlgorithms;
        Assert.DoesNotContain(kex.Keys, SshClientFactory.IsPostQuantumKex);
        Assert.False(kex.ContainsKey("curve25519-sha256"));
        Assert.False(kex.ContainsKey("curve25519-sha256@libssh.org"));
        Assert.True(kex.ContainsKey("ecdh-sha2-nistp256"));

        listener.Stop();
        await serverTask;
    }

    [Fact]
    public void CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive()
    {
        using var ssh = SshClientFactory.CreateSsh("127.0.0.1", 22, "u", "p");
        using var sftp = SshClientFactory.CreateSftp("127.0.0.1", 22, "u", "p");

        Assert.Equal(32768u, SshClientFactory.DefaultSftpBufferSize);
        Assert.Equal(1024u, SshClientFactory.PmtudSafeSftpBufferSize);
        Assert.Equal(TimeSpan.FromSeconds(15), SshClientFactory.DefaultKeepAliveInterval);
        Assert.Equal(TimeSpan.FromMinutes(3), SshClientFactory.DefaultSftpOperationTimeout);

        Assert.Equal(SshClientFactory.DefaultKeepAliveInterval, ssh.KeepAliveInterval);
        Assert.Equal(SshClientFactory.DefaultKeepAliveInterval, sftp.KeepAliveInterval);
        Assert.Equal(SshClientFactory.DefaultSftpBufferSize, sftp.BufferSize);
        Assert.Equal(SshClientFactory.DefaultSftpOperationTimeout, sftp.OperationTimeout);
    }

    [Fact]
    public void TC_APP_15_CreateScp_Configures64KbBufferSize_OperationTimeout_KeepAlive_AndHardenedKex()
    {
        Assert.Equal(65536u, SshClientFactory.DefaultScpBufferSize);
        Assert.Equal(TimeSpan.FromMinutes(5), SshClientFactory.DefaultScpOperationTimeout);

        using var scp = SshClientFactory.CreateScp("127.0.0.1", 22, "u", "p");

        Assert.Equal(65536u, scp.BufferSize);
        Assert.Equal(TimeSpan.FromMinutes(5), scp.OperationTimeout);
        Assert.Equal(TimeSpan.FromSeconds(15), scp.KeepAliveInterval);
        Assert.Same(RemotePathTransformation.ShellQuote, scp.RemotePathTransformation);

        var kex = scp.ConnectionInfo.KeyExchangeAlgorithms;
        Assert.DoesNotContain(kex.Keys, SshClientFactory.IsPostQuantumKex);
        Assert.True(kex.ContainsKey("curve25519-sha256"));
        Assert.True(kex.ContainsKey("curve25519-sha256@libssh.org"));
        Assert.True(kex.ContainsKey("ecdh-sha2-nistp256"));
    }
}
