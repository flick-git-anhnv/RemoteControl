using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace IPGS.RemoteControl.CcuClient;

/// <summary>
/// Nơi duy nhất tạo <see cref="SshClient"/> / <see cref="SftpClient"/> / <see cref="ScpClient"/> trong CCU.
/// Áp dụng 2 lớp bảo vệ KEX khi khởi tạo và bắt tay SSH:
/// <list type="number">
/// <item><description>Loại bỏ ngay các thuật toán KEX hậu lượng tử gói lớn (<c>mlkem*</c>, <c>sntrup*</c>) trong <see cref="Harden{T}(T)"/> để tránh treo bắt tay qua cầu Wi-Fi↔Ethernet có PMTUD Black Hole.</description></item>
/// <item><description>Gắn bước đọc banner máy chủ (<see cref="BaseClient.ServerIdentificationReceived"/>, phát sinh TRƯỚC khi chọn thuật toán) để chỉ với <c>OpenSSH_for_Windows</c> mới loại <c>curve25519*</c> và fallback sang <c>ecdh-sha2-nistp256</c>, trong khi máy Linux (Debian/Ubuntu/Lubuntu) giữ nguyên <c>curve25519*</c>.</description></item>
/// </list>
/// </summary>
public static class SshClientFactory
{
    public static readonly string[] Curve25519Algorithms = { "curve25519-sha256", "curve25519-sha256@libssh.org" };

    public static readonly string[] PostQuantumKexPrefixes = { "mlkem", "sntrup" };

    public static readonly string[] PostQuantumKexAlgorithms =
    {
        "mlkem768x25519-sha256",
        "sntrup761x25519-sha512",
        "sntrup761x25519-sha512@openssh.com"
    };

    /// <summary>
    /// Kích thước buffer SCP mặc định (64 KB) để truyền luồng thô qua <c>scp -t</c> với 0 overhead hàng đợi SFTP,
    /// kết hợp clamp MTU = 1400 ở tầng TCP để tránh PMTUD Black Hole.
    /// </summary>
    public const uint DefaultScpBufferSize = 64 * 1024;
    public static readonly TimeSpan DefaultScpOperationTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Kích thước buffer SFTP mặc định (32 KB — an toàn khi đã clamp MTU = 1400 / TCP MSS = 1360),
    /// và mức compact (1 KB) khi retry qua cầu Wi-Fi↔Ethernet có PMTUD Black Hole (giữ mỗi gói
    /// <c>SSH_FXP_WRITE</c> nhỏ gọn, tránh tạo burst lớn làm nghẽn buffer AP/router).
    /// </summary>
    public const uint DefaultSftpBufferSize = 32 * 1024;
    public const uint PmtudSafeSftpBufferSize = 1024;
    public static readonly TimeSpan DefaultKeepAliveInterval = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan DefaultSftpOperationTimeout = TimeSpan.FromMinutes(3);

    /// <summary>Thuật toán KEX có thuộc nhóm hậu lượng tử kích thước gói lớn (dễ kẹt PMTUD Black Hole) hay không.</summary>
    public static bool IsPostQuantumKex(string? algorithmName)
    {
        if (string.IsNullOrWhiteSpace(algorithmName))
            return false;

        foreach (var exact in PostQuantumKexAlgorithms)
        {
            if (string.Equals(algorithmName, exact, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        foreach (var prefix in PostQuantumKexPrefixes)
        {
            if (algorithmName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Banner máy chủ có phải OpenSSH cho Windows (cần tránh curve25519) hay không.</summary>
    public static bool ShouldAvoidCurve25519(string? serverSoftwareVersion)
        => serverSoftwareVersion?.Contains("OpenSSH_for_Windows", StringComparison.OrdinalIgnoreCase) == true;

    public static SshClient CreateSsh(string host, int port, string username, string password)
        => Harden(new SshClient(host, port, username, password));

    public static SshClient CreateSsh(string host, int port, string username, params PrivateKeyFile[] keys)
        => Harden(new SshClient(host, port, username, keys));

    public static SftpClient CreateSftp(string host, int port, string username, string password)
        => Harden(new SftpClient(host, port, username, password));

    public static SftpClient CreateSftp(string host, int port, string username, params PrivateKeyFile[] keys)
        => Harden(new SftpClient(host, port, username, keys));

    public static ScpClient CreateScp(string host, int port, string username, string password)
        => Harden(new ScpClient(host, port, username, password, RemotePathTransformation.ShellQuote));

    public static ScpClient CreateScp(string host, int port, string username, params PrivateKeyFile[] keys)
        => Harden(new ScpClient(host, port, username, RemotePathTransformation.ShellQuote, keys));

    /// <summary>Loại bỏ PQ KEX ngay khi khởi tạo và gắn xử lý banner vào client (dùng predicate mặc định <see cref="ShouldAvoidCurve25519"/>).</summary>
    public static T Harden<T>(T client) where T : BaseClient => Harden(client, ShouldAvoidCurve25519);

    /// <summary>Như trên nhưng cho phép truyền điều kiện riêng (dùng trong kiểm thử).</summary>
    public static T Harden<T>(T client, Func<string?, bool> shouldAvoidCurve25519) where T : BaseClient
    {
        RemovePostQuantumKex(client.ConnectionInfo);

        client.KeepAliveInterval = DefaultKeepAliveInterval;
        if (client is SftpClient sftp)
        {
            sftp.BufferSize = DefaultSftpBufferSize;
            sftp.OperationTimeout = DefaultSftpOperationTimeout;
        }
        else if (client is ScpClient scp)
        {
            scp.BufferSize = DefaultScpBufferSize;
            scp.OperationTimeout = DefaultScpOperationTimeout;
        }

        client.ServerIdentificationReceived += (sender, e) =>
        {
            if (sender is BaseClient c && shouldAvoidCurve25519(e.SshIdentification?.SoftwareVersion))
                RemoveCurve25519(c.ConnectionInfo);
        };
        return client;
    }

    /// <summary>
    /// Loại bỏ các thuật toán KEX hậu lượng tử (<c>mlkem*</c>, <c>sntrup*</c>) khỏi <see cref="ConnectionInfo"/>,
    /// luôn bảo toàn tối thiểu 1 thuật toán KEX fallback (không bao giờ để danh sách rỗng).
    /// </summary>
    public static void RemovePostQuantumKex(ConnectionInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);

        var toRemove = info.KeyExchangeAlgorithms.Keys
            .Where(IsPostQuantumKex)
            .ToList();
        if (toRemove.Count == 0)
            return;

        // Guard an toàn: luôn bảo toàn ít nhất 1 thuật toán KEX (ưu tiên các thuật toán compact
        // như curve25519 / ecdh còn lại; nếu ConnectionInfo tùy biến chỉ có PQ KEX thì giữ lại 1).
        int nonPqRemaining = info.KeyExchangeAlgorithms.Count - toRemove.Count;
        int maxRemovable = nonPqRemaining > 0
            ? toRemove.Count
            : Math.Max(0, info.KeyExchangeAlgorithms.Count - 1);

        for (int i = 0; i < maxRemovable; i++)
            info.KeyExchangeAlgorithms.Remove(toRemove[i]);
    }

    public static void RemoveCurve25519(ConnectionInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);

        foreach (var name in Curve25519Algorithms)
        {
            if (info.KeyExchangeAlgorithms.Count <= 1)
                break;
            info.KeyExchangeAlgorithms.Remove(name);
        }
    }

    // Một số đường mạng / OpenSSH_for_Windows_9.5 bị rớt/treo SendExecRequest khi chuỗi lệnh exec > ~1400 byte.
    // Giữ mỗi lệnh EncodedCommand <= 950 ký tự; script dài hơn được ghi theo chunk <= 248 ký tự vào %TEMP% rồi chạy -File.
    // (Vì giới hạn này KHÔNG tăng được cỡ chunk — mọi lệnh phụ bên dưới cũng phải giữ <= 950 ký tự, có test kiểm tra.)
    internal const int MaxSafeExecLength = 950;
    // 248 (bội số của 4): tên file tạm có thêm mã lần tải → giữ lệnh ghi chunk dưới 950 ký tự còn dư.
    internal const int ChunkBase64Chars = 248;

    /// <summary>Mã thoát khi file script vừa tải lên không khớp SHA-256 (tải thiếu / bị ghi chồng).</summary>
    internal const int CorruptUploadExitCode = 97;
    internal const string MissingMarker = "__KZ_MISSING__";

    /// <summary>
    /// Trong cùng tiến trình CCU: mỗi (máy, script) chỉ có 1 lần tải tại một thời điểm — lần gọi sau chờ rồi dùng luôn
    /// file vừa tải. Chống chạy chồng giữa NHIỀU CCU thì nhờ file tạm tên riêng + kiểm tra SHA-256 bên dưới.
    /// </summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> UploadGates = new(StringComparer.OrdinalIgnoreCase);

    public static string EncodePowerShellCommand(string script)
        => "powershell.exe -NoProfile -NonInteractive -EncodedCommand " +
           Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

    /// <summary>
    /// Chạy script PowerShell trên máy đích Windows. Script ngắn gửi thẳng; script dài được tải lên <c>%TEMP%</c> theo chunk
    /// rồi chạy bằng <c>-File</c>.
    /// <para>
    /// An toàn khi nhiều lần gọi chạy chồng (kể cả từ nhiều CCU): mỗi lần tải ghi vào file tạm có tên riêng, file chỉ được
    /// dùng khi SHA-256 khớp đúng nội dung script. Với <paramref name="cacheOnRemote"/>: file cache đúng thì giữ nguyên và dùng
    /// lại (không tải lại); file cache sai/hỏng bị xoá rồi tải lại đè lên — không bao giờ chạy một script tải thiếu.
    /// </para>
    /// </summary>
    public static (string Result, string Error, int ExitStatus) ExecuteWindowsPowerShell(
        SshClient ssh,
        string script,
        string scriptKey,
        TimeSpan? timeout = null,
        bool cacheOnRemote = false)
    {
        var cmdTimeout = timeout ?? TimeSpan.FromSeconds(30);
        string direct = EncodePowerShellCommand(script);
        if (direct.Length <= MaxSafeExecLength)
            return RunExec(ssh, direct, cmdTimeout);

        string safeKey = string.Concat(scriptKey.Where(char.IsLetterOrDigit));
        if (string.IsNullOrEmpty(safeKey)) safeKey = "ps";
        byte[] scriptBytes = Encoding.UTF8.GetBytes(script);
        string sha256 = Convert.ToHexString(SHA256.HashData(scriptBytes)); // HOA — khớp Get-FileHash
        string baseName = $"kz_{safeKey}_{sha256[..8].ToLowerInvariant()}";

        var gate = UploadGates.GetOrAdd($"{ssh.ConnectionInfo.Host}:{ssh.ConnectionInfo.Port}|{baseName}", _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {
            if (cacheOnRemote)
            {
                var cached = RunExec(ssh, EncodePowerShellCommand(BuildCachedRunScript(baseName, sha256)), cmdTimeout);
                if (!cached.Result.Contains(MissingMarker, StringComparison.Ordinal))
                    return cached;
            }

            string uploadId = Guid.NewGuid().ToString("N")[..8];
            string b64 = Convert.ToBase64String(scriptBytes);
            for (int offset = 0; offset < b64.Length; offset += ChunkBase64Chars)
            {
                int len = Math.Min(ChunkBase64Chars, b64.Length - offset);
                string chunk = b64.Substring(offset, len);
                string writePs = BuildChunkWriteScript(baseName, uploadId, chunk, first: offset == 0);
                var wr = RunExec(ssh, EncodePowerShellCommand(writePs), cmdTimeout);
                if (wr.ExitStatus != 0)
                    return wr;
            }

            var fin = RunExec(ssh, EncodePowerShellCommand(BuildFinalizeScript(baseName, uploadId, sha256, cacheOnRemote)), cmdTimeout);
            if (fin.ExitStatus != 0)
            {
                string err = fin.ExitStatus == CorruptUploadExitCode && string.IsNullOrWhiteSpace(fin.Error)
                    ? "Script tải lên máy đích bị hỏng (sai SHA-256) — sẽ tải lại ở lần sau."
                    : fin.Error;
                return (fin.Result, err, fin.ExitStatus);
            }

            return RunExec(ssh, EncodePowerShellCommand(BuildUploadedRunScript(baseName, uploadId)), cmdTimeout);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Rút 1 dòng lỗi dễ đọc từ stderr của PowerShell (kể cả dạng <c>#&lt; CLIXML</c> mà powershell.exe xuất khi stderr bị
    /// chuyển hướng). Không có gì → null.
    /// </summary>
    public static string? SummarizeError(string? stderr, int maxLength = 200)
    {
        if (string.IsNullOrWhiteSpace(stderr)) return null;
        string text = stderr;
        if (text.Contains("#< CLIXML", StringComparison.Ordinal))
        {
            var errs = System.Text.RegularExpressions.Regex.Matches(text, "<S S=\"Error\">(.*?)</S>")
                .Select(m => m.Groups[1].Value.Replace("_x000D_", "").Replace("_x000A_", "\n"));
            text = System.Net.WebUtility.HtmlDecode(string.Join("\n", errs));
        }
        string? line = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .FirstOrDefault(l => l.Length > 0);
        if (line is null) return null;
        return line.Length > maxLength ? line[..maxLength] + "…" : line;
    }

    /// <summary>Ghi 1 chunk base64 vào file tạm riêng của lần tải này (chunk đầu ghi mới, các chunk sau nối thêm).</summary>
    internal static string BuildChunkWriteScript(string baseName, string uploadId, string chunk, bool first) =>
        $"[IO.File]::{(first ? "WriteAllText" : "AppendAllText")}(\"$env:TEMP\\{baseName}.{uploadId}.b64\",'{chunk}')";

    /// <summary>Chạy file cache nếu có và đúng SHA-256; sai/hỏng thì xoá và in <see cref="MissingMarker"/> để tải lại.</summary>
    internal static string BuildCachedRunScript(string baseName, string sha256) =>
        $"$f=\"$env:TEMP\\{baseName}.ps1\";" +
        $"if((Test-Path $f) -and ((Get-FileHash $f).Hash -eq '{sha256}')){{powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $f;exit $LASTEXITCODE}};" +
        $"ri $f -Fo -EA 0;'{MissingMarker}'";

    /// <summary>
    /// Ghép các chunk thành file tạm riêng của lần tải này, kiểm tra SHA-256 (sai → xoá, thoát <see cref="CorruptUploadExitCode"/>).
    /// Có cache: đổi tên đè lên file cache chung (đổi tên lỗi thì lần chạy dưới dùng luôn file tạm).
    /// </summary>
    internal static string BuildFinalizeScript(string baseName, string uploadId, string sha256, bool cacheOnRemote) =>
        $"$d=\"$env:TEMP\\{baseName}\";$t=\"$d.{uploadId}.ps1\";$b=\"$d.{uploadId}.b64\";" +
        "[IO.File]::WriteAllBytes($t,[Convert]::FromBase64String((gc $b)));ri $b -Fo -EA 0;" +
        $"if((Get-FileHash $t).Hash -ne '{sha256}'){{ri $t -Fo -EA 0;exit {CorruptUploadExitCode}}}" +
        (cacheOnRemote ? ";mv $t \"$d.ps1\" -Fo -EA 0" : string.Empty);

    /// <summary>Chạy file vừa tải: còn file tạm thì chạy file tạm (không cache / đổi tên lỗi), không thì chạy file cache; xong xoá file tạm.</summary>
    internal static string BuildUploadedRunScript(string baseName, string uploadId) =>
        $"$t=\"$env:TEMP\\{baseName}.{uploadId}.ps1\";$r=$t;if(!(Test-Path $t)){{$r=\"$env:TEMP\\{baseName}.ps1\"}};" +
        "powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $r;$ec=$LASTEXITCODE;ri $t -Fo -EA 0;exit $ec";

    private static (string Result, string Error, int ExitStatus) RunExec(SshClient ssh, string commandText, TimeSpan timeout)
    {
        using var cmd = ssh.CreateCommand(commandText, Encoding.UTF8);
        cmd.CommandTimeout = timeout;
        string result = cmd.Execute();
        return (result ?? string.Empty, cmd.Error ?? string.Empty, cmd.ExitStatus ?? -1);
    }
}
