using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Logging;

namespace IPGS.RemoteControl.ZcuAgent.Net;

/// <summary>
/// Cung cấp chứng chỉ TLS tự ký cho agent. Sinh 1 lần, lưu PFX cạnh agent (quyền 600) để
/// giữ nguyên qua các lần khởi động lại; nếu không ghi được đĩa thì dùng chứng chỉ trong bộ nhớ.
/// </summary>
internal static class TlsCertificateProvider
{
    private static readonly object Gate = new();
    private static X509Certificate2? _cached;

    public static X509Certificate2 GetOrCreate(AgentOptions options, ILogger logger)
    {
        lock (Gate)
        {
            if (_cached is not null) return _cached;

            var path = string.IsNullOrWhiteSpace(options.TlsCertPath)
                ? Path.Combine(AppContext.BaseDirectory, "agent-tls.pfx")
                : options.TlsCertPath;

            try
            {
                if (File.Exists(path))
                {
                    var loaded = new X509Certificate2(path);
                    if (loaded.NotAfter > DateTime.UtcNow.AddDays(30))
                        return _cached = loaded;
                    loaded.Dispose();
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "TLS: không đọc được chứng chỉ {Path} — sinh chứng chỉ mới", path);
            }

            // G034: lấy byte PFX TRỰC TIẾP từ chứng chỉ vừa sinh (khoá ephemeral còn export được),
            // KHÔNG Export lại từ bản đã import — trên Windows bản import mặc định có khoá non-exportable
            // → Export() ném "Key not valid for use in specified state" → chứng chỉ chỉ nằm trong bộ nhớ
            // → vân tay đổi mỗi lần agent khởi động → CCU (đã ghim) từ chối TLS.
            var pfxBytes = CreateSelfSignedPfx();
            var cert = new X509Certificate2(pfxBytes);
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, pfxBytes);
                if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                    File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                logger.LogInformation("TLS: đã tạo chứng chỉ tự ký, lưu tại {Path}", path);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "TLS: không lưu được chứng chỉ vào {Path} — dùng chứng chỉ tạm trong bộ nhớ", path);
            }
            return _cached = cert;
        }
    }

    /// <summary>Sinh chứng chỉ tự ký, trả về byte PFX (chứa private key) để vừa lưu đĩa vừa nạp dùng.</summary>
    internal static byte[] CreateSelfSignedPfx()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var req = new CertificateRequest(
            $"CN=ZcuAgent-{Environment.MachineName}", key, HashAlgorithmName.SHA256);
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, critical: false)); // serverAuth

        using var selfSigned = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10));
        // Round-trip qua PFX để private key dùng được với SslStream trên mọi nền tảng.
        return selfSigned.Export(X509ContentType.Pfx);
    }
}
