using System.Net.NetworkInformation;
using System.Net.Sockets;
using IPGS.RemoteControl.Protocol;

namespace IPGS.RemoteControl.CcuClient;

/// <summary>Một máy ZCU đã cài ZcuAgent, tìm thấy qua quét mạng LAN.</summary>
public sealed record DiscoveredZcuAgent(string Host, int Port, string ServerName, int ScreenWidth, int ScreenHeight, string? TlsCertFingerprint = null);

/// <summary>Một máy cần quét: IP + cổng SSH + cổng Remote Agent.</summary>
public readonly record struct HostScanTarget(string Host, int SshPort, int AgentPort);

/// <summary>Kết quả quét 1 máy: có SSH chưa (máy chủ trả banner <c>SSH-</c>), có Remote Agent chưa (bắt tay HELLO thật).</summary>
public sealed record HostScanResult(string Host, bool SshAvailable, DiscoveredZcuAgent? Agent)
{
    public bool AgentAvailable => Agent is not null;
}

/// <summary>
/// Quét dải mạng LAN (subnet /24) để tìm các máy đã cài ZcuAgent — xác nhận bằng
/// bắt tay giao thức thật (HELLO → HELLO_ACK, TDD §5.2), KHÔNG chỉ dò cổng TCP mở,
/// để tránh nhận nhầm máy có port trùng nhưng không phải ZcuAgent.
/// </summary>
public static class ZcuAgentDiscoveryService
{
    /// <summary>
    /// Trả về danh sách các subnet base (dạng "192.168.1.") của các card mạng IPv4
    /// đang hoạt động trên máy hiện tại (bỏ qua loopback và APIPA 169.254.x.x).
    /// </summary>
    public static IReadOnlyList<string> GetLocalSubnetBases()
    {
        var result = new List<string>();

        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;

                var bytes = ua.Address.GetAddressBytes();
                if (bytes[0] == 169 && bytes[1] == 254) continue; // APIPA — bỏ qua

                string subnetBase = $"{bytes[0]}.{bytes[1]}.{bytes[2]}.";
                if (!result.Contains(subnetBase))
                    result.Add(subnetBase);
            }
        }

        return result;
    }

    /// <summary>
    /// Quét từng máy trong <paramref name="targets"/> theo CẢ 2 cổng: SSH (đọc banner <c>SSH-</c>, không đăng nhập)
    /// và Remote Agent (bắt tay HELLO thật, lấy luôn tên agent + vân tay TLS). Gọi <paramref name="onResult"/>
    /// cho MỌI máy (kể cả không phản hồi); <paramref name="progress"/> báo số máy đã quét xong.
    /// </summary>
    public static async Task ScanHostsAsync(
        IReadOnlyList<HostScanTarget> targets,
        Action<HostScanResult> onResult,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default,
        int maxConcurrency = 40,
        int connectTimeoutMs = 800,
        int handshakeTimeoutMs = 1500)
    {
        using var throttle = new SemaphoreSlim(maxConcurrency);
        int completed = 0;

        var tasks = targets.Select(async target =>
        {
            await throttle.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var sshTask = ProbeSshAsync(target.Host, target.SshPort, connectTimeoutMs, handshakeTimeoutMs, cancellationToken);
                var agentTask = ProbeHostAsync(target.Host, target.AgentPort, connectTimeoutMs, handshakeTimeoutMs, cancellationToken);
                await Task.WhenAll(sshTask, agentTask).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                onResult(new HostScanResult(target.Host, sshTask.Result, agentTask.Result));
            }
            finally
            {
                throttle.Release();
                int done = Interlocked.Increment(ref completed);
                progress?.Report(done);
            }
        });

        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    /// <summary>Có dòng nào bắt đầu bằng <c>SSH-</c> (RFC 4253 §4.2: máy chủ có thể gửi dòng khác trước dòng phiên bản).</summary>
    internal static bool IsSshBanner(string? text)
        => !string.IsNullOrEmpty(text)
           && text.Split('\n').Any(line => line.TrimStart().StartsWith("SSH-", StringComparison.Ordinal));

    /// <summary>Mở TCP tới cổng SSH và đọc banner — true nếu đúng là máy chủ SSH (không đăng nhập).</summary>
    internal static async Task<bool> ProbeSshAsync(
        string host, int port, int connectTimeoutMs, int bannerTimeoutMs, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(host) || port <= 0) return false;
        try
        {
            using var tcp = new TcpClient();
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectCts.CancelAfter(connectTimeoutMs);
            await tcp.ConnectAsync(host, port, connectCts.Token).ConfigureAwait(false);

            using var bannerCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            bannerCts.CancelAfter(bannerTimeoutMs);
            var stream = tcp.GetStream();
            var buffer = new byte[512];
            int length = 0;
            while (length < buffer.Length)
            {
                int read = await stream.ReadAsync(buffer.AsMemory(length), bannerCts.Token).ConfigureAwait(false);
                if (read == 0) break;
                length += read;
                string soFar = System.Text.Encoding.ASCII.GetString(buffer, 0, length);
                if (IsSshBanner(soFar) && soFar.Contains('\n')) break;
            }
            return IsSshBanner(System.Text.Encoding.ASCII.GetString(buffer, 0, length));
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Bắt tay TLS với agent chỉ để đọc vân tay SHA-256 chứng chỉ hiện tại (không HELLO/AUTH).
    /// Thử lại tới <paramref name="attempts"/> lần (agent vừa restart có thể chưa mở cổng).
    /// Trả về null nếu agent không chạy TLS hoặc không kết nối được.
    /// </summary>
    public static async Task<string?> ProbeTlsFingerprintAsync(
        string host, int port, int attempts = 6, int delayMs = 1500, int timeoutMs = 4000,
        CancellationToken cancellationToken = default)
    {
        for (var i = 0; i < Math.Max(1, attempts); i++)
        {
            if (i > 0)
            {
                try { await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false); }
                catch (OperationCanceledException) { return null; }
            }

            string? fingerprint = null;
            try
            {
                using var tcp = new TcpClient();
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(timeoutMs);
                await tcp.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);

                await using var ssl = new System.Net.Security.SslStream(tcp.GetStream(), leaveInnerStreamOpen: false);
                // G027: callback PHẢI nằm trong SslClientAuthenticationOptions.
                await ssl.AuthenticateAsClientAsync(new System.Net.Security.SslClientAuthenticationOptions
                {
                    TargetHost = host,
                    EnabledSslProtocols = System.Security.Authentication.SslProtocols.Tls12
                                        | System.Security.Authentication.SslProtocols.Tls13,
                    RemoteCertificateValidationCallback = (sender, cert, chain, errors) =>
                    {
                        if (cert is not null)
                            fingerprint = cert.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256);
                        return true;
                    },
                }, cts.Token).ConfigureAwait(false);
            }
            catch when (!cancellationToken.IsCancellationRequested)
            {
                // agent chưa sẵn sàng / không hỗ trợ TLS → thử lại
            }

            if (!string.IsNullOrEmpty(fingerprint)) return fingerprint;
        }
        return null;
    }

    private static async Task<DiscoveredZcuAgent?> ProbeHostAsync(
        string host, int port, int connectTimeoutMs, int handshakeTimeoutMs, CancellationToken cancellationToken)
    {
        try
        {
            using var tcp = new TcpClient();
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectCts.CancelAfter(connectTimeoutMs);
            await tcp.ConnectAsync(host, port, connectCts.Token).ConfigureAwait(false);

            using var hsCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            hsCts.CancelAfter(handshakeTimeoutMs);

            // Agent bản mới với RequireTls=true chỉ nhận TLS; bản cũ chỉ nhận TCP thường.
            // Thử TLS trước, thất bại thì mở lại socket dùng TCP thường.
            string? certFingerprint = null;
            Stream stream;
            try
            {
                var ssl = new System.Net.Security.SslStream(tcp.GetStream(), false, (sender, cert, chain, errors) =>
                {
                    if (cert is not null)
                    {
                        certFingerprint = cert.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256);
                    }
                    return true;
                });
                await ssl.AuthenticateAsClientAsync(new System.Net.Security.SslClientAuthenticationOptions
                {
                    TargetHost = host,
                    EnabledSslProtocols = System.Security.Authentication.SslProtocols.Tls12
                                        | System.Security.Authentication.SslProtocols.Tls13,
                }, hsCts.Token).ConfigureAwait(false);
                stream = ssl;
            }
            catch when (!cancellationToken.IsCancellationRequested)
            {
                tcp.Dispose();
                var plain = new TcpClient();
                using var reCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                reCts.CancelAfter(connectTimeoutMs);
                await plain.ConnectAsync(host, port, reCts.Token).ConfigureAwait(false);
                stream = new NetworkStream(plain.Client, ownsSocket: true);
            }
            await using var _ = stream;

            await MessageCodec.WriteMessageAsync(
                stream, MessageType.Hello, MessageCodec.EncodeHello("IPGS-CCU-Scan"), hsCts.Token)
                .ConfigureAwait(false);

            var (type, payload) = await MessageCodec.ReadMessageAsync(stream, hsCts.Token).ConfigureAwait(false);
            if (type != MessageType.HelloAck) return null;

            var (_, screenW, screenH, serverName) = MessageCodec.DecodeHelloAck(payload);
            return new DiscoveredZcuAgent(host, port, serverName, (int)screenW, (int)screenH, certFingerprint);
        }
        catch
        {
            return null;
        }
    }
}
