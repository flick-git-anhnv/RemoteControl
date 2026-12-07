using System.Text;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace IPGS.RemoteControl.CcuClient;

/// <summary>Cách mã hoá của file văn bản trên máy đích — giữ nguyên khi lưu lại.</summary>
public enum RemoteTextEncoding { Utf8, Utf8Bom, Utf16LeBom, Utf16BeBom }

/// <summary>Một file văn bản đang mở để sửa (nội dung đã chuẩn hoá xuống dòng về <c>\n</c>).</summary>
public sealed class RemoteTextDocument
{
    public required string Path { get; init; }
    public required string Text { get; set; }
    public required RemoteTextEncoding Encoding { get; init; }
    /// <summary>Kiểu xuống dòng sẽ ghi lại: <c>"\n"</c> hoặc <c>"\r\n"</c>.</summary>
    public required string LineEnding { get; init; }
    /// <summary>Kích thước + thời gian sửa (Unix giây) lúc mở / lưu gần nhất — để phát hiện file bị đổi bởi người khác.</summary>
    public long Size { get; set; }
    public long ModifiedUnix { get; set; }
    /// <summary>Đã phải dùng sudo để đọc (Linux, user SSH không có quyền đọc).</summary>
    public bool ReadWithSudo { get; set; }
    /// <summary>Lần lưu gần nhất phải dùng sudo.</summary>
    public bool SavedWithSudo { get; set; }
}

/// <summary>File trên máy đích đã bị thay đổi kể từ lúc mở — cần người dùng xác nhận ghi đè.</summary>
public sealed class RemoteFileChangedException(string message) : Exception(message);

/// <summary>Mã hoá / giải mã văn bản không phụ thuộc SSH (để kiểm thử).</summary>
public static class RemoteTextCodec
{
    /// <summary>Giới hạn kích thước file mở để sửa (ô soạn thảo không phù hợp file lớn hơn).</summary>
    public const long MaxEditableBytes = 2 * 1024 * 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Giải mã nội dung file. Nhận UTF-8 (có/không BOM) và UTF-16 có BOM; từ chối file nhị phân
    /// (có byte 0) hoặc không phải UTF-8 hợp lệ để không làm hỏng file khi lưu lại.
    /// </summary>
    public static bool TryDecode(byte[] bytes, string defaultLineEnding, out RemoteTextDocumentParts parts, out string error)
    {
        parts = default;
        error = string.Empty;
        string raw;
        RemoteTextEncoding encoding;
        try
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                encoding = RemoteTextEncoding.Utf8Bom;
                raw = StrictUtf8.GetString(bytes, 3, bytes.Length - 3);
            }
            else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                encoding = RemoteTextEncoding.Utf16LeBom;
                raw = new UnicodeEncoding(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true).GetString(bytes, 2, bytes.Length - 2);
            }
            else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                encoding = RemoteTextEncoding.Utf16BeBom;
                raw = new UnicodeEncoding(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true).GetString(bytes, 2, bytes.Length - 2);
            }
            else
            {
                if (Array.IndexOf(bytes, (byte)0) >= 0)
                {
                    error = "File nhị phân (không phải văn bản) — không mở để sửa.";
                    return false;
                }
                encoding = RemoteTextEncoding.Utf8;
                raw = StrictUtf8.GetString(bytes);
            }
        }
        catch (DecoderFallbackException)
        {
            error = "File không phải văn bản UTF-8 / UTF-16 — không mở để sửa (tránh làm hỏng file khi lưu).";
            return false;
        }

        if (raw.Contains('\0'))
        {
            error = "File nhị phân (không phải văn bản) — không mở để sửa.";
            return false;
        }

        parts = new RemoteTextDocumentParts(NormalizeNewlines(raw), encoding, DetectLineEnding(raw, defaultLineEnding));
        return true;
    }

    /// <summary>Kiểu xuống dòng chiếm đa số trong file (không có dòng nào → <paramref name="defaultLineEnding"/>).</summary>
    public static string DetectLineEnding(string raw, string defaultLineEnding)
    {
        int crlf = 0, lf = 0;
        for (int i = 0; i < raw.Length; i++)
        {
            if (raw[i] != '\n') continue;
            if (i > 0 && raw[i - 1] == '\r') crlf++; else lf++;
        }
        if (crlf == 0 && lf == 0) return defaultLineEnding;
        return crlf > lf ? "\r\n" : "\n";
    }

    /// <summary>Đưa mọi <c>\r\n</c> về <c>\n</c> để sửa trong ô soạn thảo.</summary>
    public static string NormalizeNewlines(string text) => text.Replace("\r\n", "\n");

    /// <summary>Mã hoá lại theo đúng cách mã hoá + kiểu xuống dòng ban đầu.</summary>
    public static byte[] Encode(string text, RemoteTextEncoding encoding, string lineEnding)
    {
        string normalized = NormalizeNewlines(text);
        string output = lineEnding == "\r\n" ? normalized.Replace("\n", "\r\n") : normalized;
        return encoding switch
        {
            RemoteTextEncoding.Utf8Bom => [0xEF, 0xBB, 0xBF, .. StrictUtf8.GetBytes(output)],
            RemoteTextEncoding.Utf16LeBom => [0xFF, 0xFE, .. new UnicodeEncoding(false, false).GetBytes(output)],
            RemoteTextEncoding.Utf16BeBom => [0xFE, 0xFF, .. new UnicodeEncoding(true, false).GetBytes(output)],
            _ => StrictUtf8.GetBytes(output),
        };
    }

    public static string Describe(RemoteTextEncoding encoding, string lineEnding)
    {
        string enc = encoding switch
        {
            RemoteTextEncoding.Utf8Bom => "UTF-8 BOM",
            RemoteTextEncoding.Utf16LeBom => "UTF-16 LE",
            RemoteTextEncoding.Utf16BeBom => "UTF-16 BE",
            _ => "UTF-8",
        };
        return $"{enc} · {(lineEnding == "\r\n" ? "CRLF" : "LF")}";
    }
}

public readonly record struct RemoteTextDocumentParts(string Text, RemoteTextEncoding Encoding, string LineEnding);

/// <summary>
/// Đọc / ghi file văn bản trên máy đích qua SFTP. Linux: user SSH không có quyền đọc/ghi thì tự dùng
/// <c>sudo</c> (password SSH đi qua STDIN, không nằm trên dòng lệnh) và ghi bằng <c>cat tạm &gt; file</c>
/// để giữ nguyên chủ sở hữu / quyền của file. Windows: chỉ SFTP (user SSH thường là Administrator).
/// Mỗi phương thức chặn (blocking) — gọi qua <c>Task.Run</c> từ UI, không gọi song song trên cùng 1 instance.
/// </summary>
public sealed class RemoteTextFileService : IDisposable
{
    private readonly string _host, _user, _password;
    private readonly int _port;
    private SftpClient? _sftp;
    private SshClient? _ssh;

    public RemoteTextFileService(string host, int sshPort, string user, string password)
    {
        _host = host;
        _port = sshPort > 0 ? sshPort : 22;
        _user = user;
        _password = password ?? string.Empty;
    }

    public RemoteTextDocument Open(string path)
    {
        bool windows = ShellQuote.IsWindowsSftpPath(path);
        var sftp = Sftp();
        byte[] bytes;
        long size, modified;
        bool sudo = false;
        try
        {
            var attrs = sftp.GetAttributes(path);
            if (attrs.IsDirectory) throw new InvalidOperationException("Đây là thư mục, không phải file.");
            if (!attrs.IsRegularFile) throw new InvalidOperationException("Không phải file thường (thiết bị / socket…) — không mở để sửa.");
            EnsureEditableSize(attrs.Size);
            size = attrs.Size;
            modified = ToUnix(attrs.LastWriteTimeUtc);
            bytes = ReadAll(sftp, path);
        }
        catch (SftpPermissionDeniedException) when (!windows)
        {
            (bytes, size, modified) = SudoRead(path);
            sudo = true;
        }
        catch (SftpPermissionDeniedException)
        {
            throw new InvalidOperationException($"User SSH \"{_user}\" không có quyền đọc file này.");
        }
        catch (SftpPathNotFoundException)
        {
            throw new InvalidOperationException("File không tồn tại (có thể đã bị xoá / đổi tên).");
        }

        if (!RemoteTextCodec.TryDecode(bytes, windows ? "\r\n" : "\n", out var parts, out string error))
            throw new InvalidOperationException(error);

        return new RemoteTextDocument
        {
            Path = path,
            Text = parts.Text,
            Encoding = parts.Encoding,
            LineEnding = parts.LineEnding,
            Size = size,
            ModifiedUnix = modified,
            ReadWithSudo = sudo,
        };
    }

    /// <summary>
    /// Ghi <paramref name="newText"/> vào file. <paramref name="force"/> = false: nếu file trên máy đích đã khác
    /// lúc mở (kích thước / thời gian sửa) thì ném <see cref="RemoteFileChangedException"/>.
    /// </summary>
    public void Save(RemoteTextDocument doc, string newText, bool force)
    {
        bool windows = ShellQuote.IsWindowsSftpPath(doc.Path);
        if (!force)
        {
            var (exists, size, modified) = Stat(doc.Path, windows);
            if (!exists)
                throw new RemoteFileChangedException("File đã bị xoá hoặc đổi tên trên máy đích kể từ lúc mở.");
            if (size != doc.Size || modified != doc.ModifiedUnix)
                throw new RemoteFileChangedException("File trên máy đích đã bị thay đổi kể từ lúc mở (bởi người / chương trình khác).");
        }

        byte[] bytes = RemoteTextCodec.Encode(newText, doc.Encoding, doc.LineEnding);
        var sftp = Sftp();
        bool sudo = false;
        try
        {
            // Mở với cờ ghi + cắt ngắn trên CHÍNH file cũ (không xoá/tạo lại) → giữ chủ sở hữu, quyền, inode.
            // Không có quyền thì lỗi ngay lúc mở, nội dung cũ chưa bị đụng tới.
            using var stream = sftp.Open(doc.Path, FileMode.Create, FileAccess.Write);
            stream.Write(bytes, 0, bytes.Length);
        }
        catch (SftpPermissionDeniedException) when (!windows)
        {
            SudoWrite(doc.Path, bytes);
            sudo = true;
        }
        catch (SftpPermissionDeniedException)
        {
            throw new InvalidOperationException($"User SSH \"{_user}\" không có quyền ghi file này.");
        }

        doc.Text = RemoteTextCodec.NormalizeNewlines(newText);
        doc.SavedWithSudo = sudo;
        try
        {
            var (_, newSize, newModified) = Stat(doc.Path, windows);
            doc.Size = newSize;
            doc.ModifiedUnix = newModified;
        }
        catch
        {
            // Đã ghi xong; không đọc lại được thông tin file → lần lưu sau sẽ hỏi xác nhận ghi đè.
            doc.Size = -1;
            doc.ModifiedUnix = -1;
        }
    }

    // ── SFTP ────────────────────────────────────────────────────────────────

    private SftpClient Sftp()
    {
        if (_sftp is { IsConnected: true }) return _sftp;
        _sftp?.Dispose();
        var client = SshClientFactory.CreateSftp(_host, _port, _user, _password);
        client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(8);
        client.OperationTimeout = TimeSpan.FromSeconds(30);
        client.Connect();
        _sftp = client;
        return client;
    }

    private static byte[] ReadAll(SftpClient sftp, string path)
    {
        using var stream = sftp.OpenRead(path);
        using var ms = new MemoryStream();
        var buffer = new byte[64 * 1024];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            ms.Write(buffer, 0, read);
            EnsureEditableSize(ms.Length);   // file lớn lên trong lúc đọc
        }
        return ms.ToArray();
    }

    private (bool Exists, long Size, long ModifiedUnix) Stat(string path, bool windows)
    {
        try
        {
            var attrs = Sftp().GetAttributes(path);
            return (true, attrs.Size, ToUnix(attrs.LastWriteTimeUtc));
        }
        catch (SftpPathNotFoundException)
        {
            return (false, 0, 0);
        }
        catch (SftpPermissionDeniedException) when (!windows)
        {
            // Thư mục cha không cho user SSH đi vào → hỏi qua sudo.
            var (exit, output, error) = RunSudo(BuildSudoStatScript(), path);
            if (exit == 3) return (false, 0, 0);
            if (exit != 0) throw SudoFailure(error, output);
            var meta = ParseMeta(output);
            return (true, meta.Size, meta.ModifiedUnix);
        }
    }

    private static void EnsureEditableSize(long size)
    {
        if (size > RemoteTextCodec.MaxEditableBytes)
            throw new InvalidOperationException(
                $"File quá lớn để sửa trực tiếp ({size / 1024.0 / 1024.0:0.#} MB > {RemoteTextCodec.MaxEditableBytes / 1024 / 1024} MB) — hãy tải về để xem.");
    }

    private static long ToUnix(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds();

    // ── sudo (Linux) ────────────────────────────────────────────────────────

    /// <summary>Script <c>sh</c> in "META size mtime" (exit 3 = không có file). Đường dẫn truyền qua <c>$1</c>.</summary>
    internal static string BuildSudoStatScript()
        => "[ -f \"$1\" ] || exit 3; echo \"META $(stat -c %s -- \"$1\") $(stat -c %Y -- \"$1\")\"";

    /// <summary>Script đọc file qua sudo: dòng đầu META, sau đó nội dung base64. Exit 3 = không có file, 4 = quá lớn.</summary>
    internal static string BuildSudoReadScript()
        => "[ -f \"$1\" ] || exit 3; s=$(stat -c %s -- \"$1\") || exit 5; " +
           $"[ \"$s\" -le {RemoteTextCodec.MaxEditableBytes} ] || exit 4; " +
           "echo \"META $s $(stat -c %Y -- \"$1\")\"; base64 -- \"$1\"";

    /// <summary>Script ghi qua sudo: <c>cat tạm &gt; file</c> (giữ chủ sở hữu/quyền file đích). $1 = file tạm, $2 = file đích.</summary>
    internal static string BuildSudoWriteScript() => "cat -- \"$1\" > \"$2\"";

    /// <summary>
    /// Lệnh SSH chạy <paramref name="script"/> bằng <c>sudo sh -c</c>; tham số được quote POSIX và đi qua <c>$1..$n</c>
    /// (không ghép đường dẫn vào script). <c>-S -p ''</c>: đọc password từ STDIN, không in prompt.
    /// </summary>
    internal static string BuildSudoCommand(string script, params string[] args)
        => "sudo -S -p '' sh -c " + ShellQuote.Quote(script) + " sh " + string.Join(" ", args.Select(ShellQuote.Quote));

    internal static (long Size, long ModifiedUnix) ParseMeta(string output)
    {
        string? line = output.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("META ", StringComparison.Ordinal));
        var parts = line?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts is not { Length: 3 } || !long.TryParse(parts[1], out long size) || !long.TryParse(parts[2], out long mtime))
            throw new InvalidOperationException("Không đọc được thông tin file qua sudo.");
        return (size, mtime);
    }

    /// <summary>Tách phần base64 sau dòng META và giải mã.</summary>
    internal static byte[] DecodeSudoReadOutput(string output)
    {
        int meta;
        if (output.StartsWith("META ", StringComparison.Ordinal)) meta = 0;
        else
        {
            int newline = output.IndexOf("\nMETA ", StringComparison.Ordinal);
            meta = newline < 0 ? -1 : newline + 1;
        }
        int metaEnd = meta < 0 ? -1 : output.IndexOf('\n', meta);
        string b64 = metaEnd < 0 ? string.Empty : output[(metaEnd + 1)..];
        var sb = new StringBuilder(b64.Length);
        foreach (char c in b64) if (!char.IsWhiteSpace(c)) sb.Append(c);
        return Convert.FromBase64String(sb.ToString());
    }

    private (byte[] Bytes, long Size, long ModifiedUnix) SudoRead(string path)
    {
        var (exit, output, error) = RunSudo(BuildSudoReadScript(), path);
        if (exit == 3) throw new InvalidOperationException("File không tồn tại (có thể đã bị xoá / đổi tên).");
        if (exit == 4) throw new InvalidOperationException($"File quá lớn để sửa trực tiếp (> {RemoteTextCodec.MaxEditableBytes / 1024 / 1024} MB) — hãy tải về để xem.");
        if (exit != 0) throw SudoFailure(error, output);
        var (size, mtime) = ParseMeta(output);
        return (DecodeSudoReadOutput(output), size, mtime);
    }

    private void SudoWrite(string path, byte[] bytes)
    {
        var sftp = Sftp();
        string home = ShellQuote.NormalizeSftpPath(sftp.WorkingDirectory);
        string tmp = ShellQuote.CombineSftpPath(home, $".ipgs-edit-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = sftp.Create(tmp))
            {
                sftp.ChangePermissions(tmp, 600);   // chỉ user SSH đọc được nội dung tạm
                stream.Write(bytes, 0, bytes.Length);
            }
            var (exit, output, error) = RunSudo(BuildSudoWriteScript(), tmp, path);
            if (exit != 0) throw SudoFailure(error, output);
        }
        finally
        {
            try { sftp.DeleteFile(tmp); } catch { /* best-effort: dọn file tạm */ }
        }
    }

    private (int Exit, string Output, string Error) RunSudo(string script, params string[] args)
    {
        if (_ssh is not { IsConnected: true })
        {
            _ssh?.Dispose();
            var client = SshClientFactory.CreateSsh(_host, _port, _user, _password);
            client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(8);
            client.Connect();
            _ssh = client;
        }

        using var cmd = _ssh.CreateCommand(BuildSudoCommand(script, args), Encoding.UTF8);
        cmd.CommandTimeout = TimeSpan.FromSeconds(60);
        var async = cmd.BeginExecute();
        if (!string.IsNullOrEmpty(_password))
        {
            // Channel mở bất đồng bộ — CreateInputStream có thể sớm vài ms.
            for (int attempt = 0; attempt < 40; attempt++)
            {
                try
                {
                    using var input = cmd.CreateInputStream();
                    var pass = Encoding.UTF8.GetBytes(_password + "\n");
                    input.Write(pass, 0, pass.Length);
                    input.Flush();
                    break;
                }
                catch (InvalidOperationException) when (attempt < 39)
                {
                    Thread.Sleep(25);
                }
            }
        }
        cmd.EndExecute(async);
        return (cmd.ExitStatus ?? -1, cmd.Result ?? string.Empty, cmd.Error ?? string.Empty);
    }

    private static Exception SudoFailure(string error, string output)
    {
        string e = (error + "\n" + output).Trim();
        if (e.Contains("incorrect password", StringComparison.OrdinalIgnoreCase)
            || e.Contains("Sorry, try again", StringComparison.OrdinalIgnoreCase)
            || e.Contains("a password is required", StringComparison.OrdinalIgnoreCase))
            return new InvalidOperationException("Cần quyền sudo nhưng mật khẩu SSH không dùng được cho sudo.");
        if (e.Contains("not in the sudoers", StringComparison.OrdinalIgnoreCase)
            || e.Contains("not allowed to run sudo", StringComparison.OrdinalIgnoreCase))
            return new InvalidOperationException("User SSH không có quyền sudo trên máy đích.");
        string first = e.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "không rõ lỗi";
        return new InvalidOperationException("Lỗi khi dùng sudo: " + first);
    }

    public void Dispose()
    {
        try { if (_sftp?.IsConnected == true) _sftp.Disconnect(); } catch { }
        try { _sftp?.Dispose(); } catch { }
        try { if (_ssh?.IsConnected == true) _ssh.Disconnect(); } catch { }
        try { _ssh?.Dispose(); } catch { }
        _sftp = null;
        _ssh = null;
    }
}
