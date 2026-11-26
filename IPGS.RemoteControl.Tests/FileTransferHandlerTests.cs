using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Text;
using IPGS.RemoteControl.Protocol;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// Cụm C05 — Truyền file qua giao thức remote (FileTransferHandler của agent): chặn thoát khỏi TransferDir,
/// giới hạn dung lượng, file .part, đổi tên khi trùng, chỉ cho tải file đã được "Copy" trên máy đích.
/// </summary>
[Trait("Cluster", "C05-FileTransfer")]
public sealed class FileTransferHandlerTests : IDisposable
{
    private readonly string _root;
    private readonly string _dir;
    private readonly ConcurrentQueue<(MessageType Type, byte[] Payload)> _sent = new();

    public FileTransferHandlerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "ipgs-ft-" + Guid.NewGuid().ToString("N"));
        _dir  = Path.Combine(_root, "transfer");
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch { /* ignore */ }
    }

    private sealed class NullClipboard : IClipboardService
    {
        public Task<string?> GetTextAsync(CancellationToken ct) => Task.FromResult<string?>(null);
        public Task SetTextAsync(string text, CancellationToken ct) => Task.CompletedTask;
        public Task<List<string>?> GetFilePathsAsync(CancellationToken ct) => Task.FromResult<List<string>?>(null);
        public bool SetFiles(IReadOnlyList<string> absolutePaths) => true;
        public void ReleaseFiles() { }
    }

    private FileTransferHandler Create(long maxBytes = 1024 * 1024) =>
        new(new AgentOptions { TransferDir = _dir, EnableFileTransfer = true, MaxTransferBytes = maxBytes },
            NullLogger.Instance, new NullClipboard(),
            (type, payload, _) => { _sent.Enqueue((type, payload.ToArray())); return Task.CompletedTask; });

    private static byte[] Begin(byte id, long size, string name)
    {
        var n = Encoding.UTF8.GetBytes(name);
        var buf = new byte[9 + n.Length];
        buf[0] = id;
        BinaryPrimitives.WriteUInt64BigEndian(buf.AsSpan(1), (ulong)size);
        n.CopyTo(buf, 9);
        return buf;
    }

    private static byte[] Chunk(byte id, string data) => [id, .. Encoding.UTF8.GetBytes(data)];

    private (byte Id, byte Status, string Msg) LastAck()
    {
        var ack = _sent.Last(m => m.Type == MessageType.FileAck).Payload;
        return (ack[0], ack[1], Encoding.UTF8.GetString(ack, 2, ack.Length - 2));
    }

    // ── Sanitize ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData("a.txt", "a.txt")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("thu muc\\bao cao.xlsx", "bao cao.xlsx")]
    [InlineData("Báo cáo.docx", "Báo cáo.docx")]
    public void SanitizeName_KeepsOnlyFileName(string raw, string expected)
    {
        Assert.Equal(expected, FileTransferHandler.SanitizeName(raw));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("x.part")]
    [InlineData("x.PART")]
    [InlineData("a\0b")]
    public void SanitizeName_RejectsInvalid(string raw)
    {
        Assert.Null(FileTransferHandler.SanitizeName(raw));
    }

    [Fact]
    public void SanitizeName_RejectsTooLong()
    {
        Assert.Null(FileTransferHandler.SanitizeName(new string('a', 201)));
        Assert.NotNull(FileTransferHandler.SanitizeName(new string('a', 200)));
    }

    [Theory]
    [InlineData("a/b/c.txt", new[] { "a", "b", "c.txt" })]
    [InlineData("a\\b\\c.txt", new[] { "a", "b", "c.txt" })]
    [InlineData("/etc/passwd", new[] { "etc", "passwd" })] // tuyệt đối → thành tương đối trong TransferDir
    [InlineData(".paste-ab12/Thư mục/", new[] { ".paste-ab12", "Thư mục" })]
    public void SanitizePath_SplitsIntoSafeSegments(string raw, string[] expected)
    {
        Assert.Equal(expected, FileTransferHandler.SanitizePath(raw));
    }

    [Theory]
    [InlineData("../x.txt")]
    [InlineData("a/../../x.txt")]
    [InlineData("a/./b.txt")]
    [InlineData("a/b.part")]
    [InlineData("")]
    [InlineData("///")]
    public void SanitizePath_RejectsTraversalAndInvalid(string raw)
    {
        Assert.Null(FileTransferHandler.SanitizePath(raw));
    }

    /// <summary>
    /// DEFECT D-FT-01: FileTransferHandler dùng chung cho WinAgent (máy đích Windows 10). Tên thiết bị dành riêng của
    /// Windows (CON, NUL, AUX, PRN, COM1…, LPT1…, kể cả có đuôi như "nul.txt") lọt qua kiểm tra → upload lỗi khó hiểu
    /// ("Could not find a part of the path '\\.\con'") hoặc ghi nhầm vào thiết bị. Kỳ vọng: bị từ chối ngay.
    /// </summary>
    [Theory]
    [Trait("Status", "KnownDefect")]
    [InlineData("con")]
    [InlineData("a/NUL.txt")]
    [InlineData("COM1")]
    [InlineData("thu muc/lpt1/x.txt")]
    [InlineData("aux.log")]
    public void SanitizePath_RejectsWindowsReservedDeviceNames(string raw)
    {
        Assert.Null(FileTransferHandler.SanitizePath(raw));
    }

    [Fact]
    public void SanitizePath_RejectsMoreThan32Levels()
    {
        Assert.Null(FileTransferHandler.SanitizePath(string.Join('/', Enumerable.Repeat("d", 33))));
        Assert.NotNull(FileTransferHandler.SanitizePath(string.Join('/', Enumerable.Repeat("d", 32))));
    }

    // ── Upload CCU → máy đích ────────────────────────────────────────────

    [Fact]
    public async Task Upload_HappyPath_WritesFileAndRemovesPart()
    {
        using var h = Create();
        await h.OnBeginAsync(Begin(1, 5, "hello.txt"), default);
        Assert.Equal(1, LastAck().Id);
        Assert.Equal(0, LastAck().Status);

        await h.OnChunkAsync(Chunk(1, "hel"), default);
        await h.OnChunkAsync(Chunk(1, "lo"), default);
        await h.OnEndAsync([1], default);

        var ack = LastAck();
        Assert.Equal(1, ack.Status);
        Assert.Equal("hello.txt", ack.Msg);
        Assert.Equal("hello", File.ReadAllText(Path.Combine(_dir, "hello.txt")));
        Assert.Empty(Directory.GetFiles(_dir, "*.part"));
    }

    [Fact]
    public async Task Upload_DuplicateName_IsRenamedNotOverwritten()
    {
        File.WriteAllText(Path.Combine(_dir, "a.txt"), "old");
        using var h = Create();
        await h.OnBeginAsync(Begin(2, 3, "a.txt"), default);
        await h.OnChunkAsync(Chunk(2, "new"), default);
        await h.OnEndAsync([2], default);

        Assert.Equal("old", File.ReadAllText(Path.Combine(_dir, "a.txt")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(_dir, "a (1).txt")));
        Assert.Equal("a (1).txt", LastAck().Msg);
    }

    [Fact]
    public async Task Upload_OverwriteFlag_ReplacesExistingFile()
    {
        File.WriteAllText(Path.Combine(_dir, "a.txt"), "old");
        using var h = Create();
        await h.OnBeginAsync(Begin(3, 3, "\u0001a.txt"), default);
        await h.OnChunkAsync(Chunk(3, "new"), default);
        await h.OnEndAsync([3], default);

        Assert.Equal("new", File.ReadAllText(Path.Combine(_dir, "a.txt")));
        Assert.False(File.Exists(Path.Combine(_dir, "a (1).txt")));
    }

    [Fact]
    public async Task Upload_TraversalName_IsRejected_AndNothingWrittenOutside()
    {
        using var h = Create();
        await h.OnBeginAsync(Begin(4, 1, "../evil.txt"), default);

        Assert.Equal(2, LastAck().Status);
        Assert.False(File.Exists(Path.Combine(_root, "evil.txt")));
        Assert.False(File.Exists(Path.Combine(_root, "evil.txt.part")));
    }

    [Fact]
    public async Task Upload_DeclaredSizeOverLimit_IsRejected()
    {
        using var h = Create(maxBytes: 10);
        await h.OnBeginAsync(Begin(5, 11, "big.bin"), default);
        Assert.Equal(2, LastAck().Status);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task Upload_MoreDataThanDeclared_AbortsAndDeletesPart()
    {
        using var h = Create();
        await h.OnBeginAsync(Begin(6, 2, "x.bin"), default);
        await h.OnChunkAsync(Chunk(6, "abc"), default);

        Assert.Equal(2, LastAck().Status);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task Upload_EndWithMissingData_FailsAndLeavesNoFile()
    {
        using var h = Create();
        await h.OnBeginAsync(Begin(7, 10, "short.bin"), default);
        await h.OnChunkAsync(Chunk(7, "abc"), default);
        await h.OnEndAsync([7], default);

        Assert.Equal(2, LastAck().Status);
        Assert.Contains("3/10", LastAck().Msg);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task Upload_SameIdTwiceWhileInProgress_SecondIsRejected()
    {
        using var h = Create();
        await h.OnBeginAsync(Begin(8, 5, "one.txt"), default);
        await h.OnBeginAsync(Begin(8, 5, "two.txt"), default);
        Assert.Equal(2, LastAck().Status);
    }

    [Fact]
    public async Task Upload_DirectoryEntry_CreatesFolderAndCompletesImmediately()
    {
        using var h = Create();
        await h.OnBeginAsync(Begin(9, 0, ".paste-1/Thư mục/thư mục con/"), default);
        var ack = LastAck();
        Assert.True(ack.Status == 1, $"status={ack.Status} msg={ack.Msg}");
        Assert.True(Directory.Exists(Path.Combine(_dir, ".paste-1", "Thư mục", "thư mục con")));
    }

    [Fact]
    public async Task Upload_BeginPayloadTooShort_IsRejected()
    {
        using var h = Create();
        await h.OnBeginAsync([1, 2, 3], default);
        Assert.Equal(2, LastAck().Status);
    }

    [Fact]
    public async Task Dispose_WithUploadInProgress_DeletesPartFile()
    {
        var h = Create();
        await h.OnBeginAsync(Begin(10, 100, "partial.bin"), default);
        await h.OnChunkAsync(Chunk(10, "abc"), default);
        Assert.NotEmpty(Directory.GetFiles(_dir, "*.part"));

        h.Dispose();
        Assert.Empty(Directory.GetFiles(_dir, "*.part"));
    }

    // ── Download máy đích → CCU ──────────────────────────────────────────

    [Fact]
    public async Task OnGet_UnknownFile_AcksError()
    {
        using var h = Create();
        await h.OnGetAsync(Encoding.UTF8.GetBytes("missing.txt"), default);
        Assert.Equal(2, LastAck().Status);
    }

    [Fact]
    public async Task OnGet_ExistingFile_StreamsBeginChunksEnd()
    {
        File.WriteAllText(Path.Combine(_dir, "r.txt"), "remote-data");
        using var h = Create();
        await h.OnGetAsync(Encoding.UTF8.GetBytes("r.txt"), default);

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!_sent.Any(m => m.Type == MessageType.FileEnd) && DateTime.UtcNow < deadline)
            await Task.Delay(20);

        var begin = _sent.Single(m => m.Type == MessageType.FileBegin).Payload;
        Assert.Equal(11UL, BinaryPrimitives.ReadUInt64BigEndian(begin.AsSpan(1)));
        Assert.Equal("r.txt", Encoding.UTF8.GetString(begin, 9, begin.Length - 9));
        var data = _sent.Where(m => m.Type == MessageType.FileChunk).SelectMany(m => m.Payload.Skip(1)).ToArray();
        Assert.Equal("remote-data", Encoding.UTF8.GetString(data));
        Assert.True(begin[0] >= 0x80, "id luồng do agent cấp phải ≥ 0x80 để không trùng id client");
    }

    [Fact]
    public async Task OnGetPath_NotAdvertised_IsRefused_EvenIfFileExists()
    {
        var secret = Path.Combine(_root, "secret.txt");
        File.WriteAllText(secret, "x");
        using var h = Create();

        await h.OnGetPathAsync(Encoding.UTF8.GetBytes(secret), default);
        Assert.Equal(2, LastAck().Status);
        Assert.DoesNotContain(_sent, m => m.Type == MessageType.FileBegin);
    }

    [Fact]
    public async Task OnGetPath_AdvertisedFile_IsStreamed()
    {
        var copied = Path.Combine(_root, "copied.txt");
        File.WriteAllText(copied, "ok");
        using var h = Create();
        h.SetAdvertised([copied]);

        await h.OnGetPathAsync(Encoding.UTF8.GetBytes(copied), default);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!_sent.Any(m => m.Type == MessageType.FileEnd) && DateTime.UtcNow < deadline)
            await Task.Delay(20);
        Assert.Contains(_sent, m => m.Type == MessageType.FileEnd);
    }

    [Fact]
    public async Task OnList_ExcludesPartFiles()
    {
        File.WriteAllText(Path.Combine(_dir, "done.txt"), "1");
        File.WriteAllText(Path.Combine(_dir, "wip.bin.part"), "1");
        using var h = Create();
        await h.OnListAsync(default);

        var json = MessageCodec.DecodeStringMessage(_sent.Last(m => m.Type == MessageType.FileList).Payload);
        Assert.Contains("done.txt", json);
        Assert.DoesNotContain(".part", json);
    }
}
