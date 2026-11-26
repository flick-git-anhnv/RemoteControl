using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using IPGS.RemoteControl.CcuClient;
using IPGS.RemoteControl.Protocol;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Auth;
using IPGS.RemoteControl.ZcuAgent.Capture;
using IPGS.RemoteControl.ZcuAgent.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// Cụm C03 — Giới hạn số CCU đồng thời của TcpServer (R1).
/// Lưu ý: TcpServer thật nghe trên mọi card mạng (IPAddress.Any) — lần chạy đầu Windows Firewall có thể hỏi cho phép
/// testhost; bấm Huỷ vẫn chạy được vì test chỉ kết nối qua 127.0.0.1.
/// </summary>
[Trait("Cluster", "C03-AgentStreaming")]
[Collection(TimingSensitive.Name)]
public class TcpServerSlotTests
{
    private static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    /// <summary>
    /// DEFECT D-STR-03 (R1): kết nối TCP CHƯA xác thực (chưa gửi HELLO/AUTH) vẫn được tính vào MaxConcurrentClients.
    /// Với giới hạn 1 (mặc định 3), một kết nối treo là CCU thật bị đóng ngay ~10 s cho tới khi kết nối treo hết hạn bắt tay.
    /// Kỳ vọng: CCU thật vẫn bắt tay được vì kết nối treo chưa phải một phiên remote.
    /// </summary>
    [Fact]
    [Trait("Status", "KnownDefect")]
    public async Task IdleUnauthenticatedConnection_DoesNotBlockRealClient()
    {
        var port = FreePort();
        var opts = new AgentOptions
        {
            Port = port, Token = LoopbackAgentHost.Token, AllowedClientIPs = ["127.0.0.1"], MaxConcurrentClients = 1,
            SkipUnchangedFrames = false, CpuAdaptive = false, EnableDesktopIntegration = false, EnableFileTransfer = false,
            TlsCertPath = Path.Combine(Path.GetTempPath(), "ipgs-tls-" + Guid.NewGuid().ToString("N") + ".pfx"),
        };
        var wrapped = Options.Create(opts);
        var broadcaster = new ScreenCaptureBroadcaster(new FakeCapturer(), new FreshArrayEncoder(), new FakePlatform(), wrapped,
            NullLogger<ScreenCaptureBroadcaster>.Instance);
        using var server = new TcpServer(wrapped, broadcaster, new RecordingMouse(), new RecordingKeyboard(), new NoClipboard(),
            new TwoMonitors(), new FakePlatform(), new AuthManager(wrapped, NullLogger<AuthManager>.Instance), NullLogger<TcpServer>.Instance);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await broadcaster.StartAsync(CancellationToken.None);
        var run = server.RunAsync(cts.Token);
        try
        {
            using var idle = new TcpClient();
            await idle.ConnectAsync(IPAddress.Loopback, port);
            Assert.True(await Wait.UntilAsync(() => server.ActiveSessionCount == 1, 2000),
                "Kết nối treo chưa được accept trước khi thử CCU thật");

            using var real = new TcpClient();
            await real.ConnectAsync(IPAddress.Loopback, port);
            var s = real.GetStream();
            await MessageCodec.WriteMessageAsync(s, MessageType.Hello, MessageCodec.EncodeHello("ccu"), cts.Token);

            using var hsTimeout = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
            hsTimeout.CancelAfter(3000);
            MessageType type;
            try { type = (await MessageCodec.ReadMessageAsync(s, hsTimeout.Token)).Type; }
            catch (Exception ex) when (ex is EndOfStreamException or IOException or OperationCanceledException)
            {
                Assert.Fail($"CCU thật bị từ chối/đóng kết nối trong khi slot đang bị 1 kết nối chưa xác thực chiếm ({ex.GetType().Name}).");
                return;
            }
            Assert.Equal(MessageType.HelloAck, type);
        }
        finally
        {
            cts.Cancel();
            try { await run.WaitAsync(TimeSpan.FromSeconds(5)); } catch { }
            await broadcaster.StopAsync(CancellationToken.None);
            try { File.Delete(opts.TlsCertPath); } catch { }
        }
    }
}

/// <summary>
/// Cụm C03 — Điều tiết của bộ phát hình dùng chung theo số CCU đang xem (R2, R3, R4 — chạy code THẬT, thay cho 2 test cũ
/// chỉ chép lại thuật toán).
/// </summary>
[Trait("Cluster", "C03-AgentStreaming")]
[Collection(TimingSensitive.Name)]
public class BroadcasterTuningTests
{
    private sealed class QualityRecordingEncoder : IFrameEncoder
    {
        public volatile int LastQuality = -1;
        public ReadOnlyMemory<byte> EncodeJpeg(CapturedFrame frame, int quality)
        {
            LastQuality = quality;
            return new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 };
        }
    }

    private sealed class CountingCapturer : IScreenCapturer
    {
        public int Calls;
        public ScreenSize ScreenSize => new(64, 32);
        public CapturedFrame? Capture()
        {
            Interlocked.Increment(ref Calls);
            return new CapturedFrame { PixelData = new byte[64 * 32 * 4], Width = 64, Height = 32, BytesPerRow = 64 * 4 };
        }
        public void Initialize() { }
        public void Dispose() { }
    }

    private static ScreenCaptureBroadcaster Create(IScreenCapturer cap, IFrameEncoder enc, bool skipUnchanged = false) =>
        new(cap, enc, new FakePlatform(),
            Options.Create(new AgentOptions { TargetFps = 30, JpegQuality = 70, SkipUnchangedFrames = skipUnchanged, CpuAdaptive = false }),
            NullLogger<ScreenCaptureBroadcaster>.Instance);

    /// <summary>R4 — thay DynamicAdaptiveTuning_CalculatesExpectedFpsAndQuality: đo chất lượng JPEG thật mà broadcaster dùng.</summary>
    [Theory]
    [InlineData(1, 70)]
    [InlineData(2, 65)]
    [InlineData(3, 65)]
    [InlineData(4, 55)]
    [InlineData(5, 55)]
    [InlineData(6, 45)]
    [InlineData(8, 45)]
    public async Task JpegQuality_IsCappedByNumberOfViewers(int viewers, int expectedQuality)
    {
        var enc = new QualityRecordingEncoder();
        var b = Create(new CountingCapturer(), enc);
        var readers = Enumerable.Range(0, viewers).Select(i => b.Subscribe("v" + i)).ToList();
        await b.StartAsync(CancellationToken.None);
        try
        {
            using var t = new CancellationTokenSource(3000);
            await readers[0].ReadAsync(t.Token);
            Assert.Equal(expectedQuality, enc.LastQuality);
        }
        finally { await b.StopAsync(CancellationToken.None); }
    }

    /// <summary>R4 — trần FPS theo số CCU: 1 CCU ~30 FPS, ≥6 CCU tối đa 8 FPS (để máy đích yếu không quá tải).</summary>
    [Theory]
    [InlineData(1, 18, int.MaxValue)]
    [InlineData(6, 2, 14)]
    public async Task CaptureRate_IsCappedByNumberOfViewers(int viewers, int minCapturesPerSecond, int maxCapturesPerSecond)
    {
        var cap = new CountingCapturer();
        var b = Create(cap, new QualityRecordingEncoder());
        for (var i = 0; i < viewers; i++) b.Subscribe("v" + i);
        await b.StartAsync(CancellationToken.None);
        await Task.Delay(300); // ổn định
        var start = Volatile.Read(ref cap.Calls);
        await Task.Delay(1000);
        var perSecond = Volatile.Read(ref cap.Calls) - start;
        await b.StopAsync(CancellationToken.None);

        Assert.InRange(perSecond, minCapturesPerSecond, maxCapturesPerSecond);
    }

    /// <summary>
    /// DEFECT D-STR-04 (R2): màn hình đứng yên, CCU thứ 2 vào sau phải chờ tới khung "làm mới" (~2 s) mới thấy hình
    /// vì bộ phát hiện khung tĩnh không biết có người xem mới. Kỳ vọng: người xem mới nhận khung đầu trong ≤ 700 ms.
    /// </summary>
    [Fact]
    [Trait("Status", "KnownDefect")]
    public async Task LateViewer_OnStaticScreen_GetsFirstFrameQuickly()
    {
        var b = Create(new CountingCapturer(), new QualityRecordingEncoder(), skipUnchanged: true);
        var first = b.Subscribe("first");
        await b.StartAsync(CancellationToken.None);
        try
        {
            using (var t = new CancellationTokenSource(3000)) await first.ReadAsync(t.Token);
            await Task.Delay(300); // màn hình tĩnh, không còn khung mới

            var late = b.Subscribe("late");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            using var t2 = new CancellationTokenSource(3000);
            await late.ReadAsync(t2.Token);
            Assert.True(sw.ElapsedMilliseconds <= 700, $"CCU vào sau phải chờ {sw.ElapsedMilliseconds} ms mới có khung đầu tiên");
        }
        finally { await b.StopAsync(CancellationToken.None); }
    }
}

/// <summary>Cụm C03 — Tuỳ chọn cấu hình của agent phải thật sự có tác dụng (R3).</summary>
[Trait("Cluster", "C03-AgentStreaming")]
public class AgentOptionsWiringTests
{
    /// <summary>
    /// DEFECT D-STR-05 (R3): AgentOptions.AdaptiveQuality ("tự hạ FPS/chất lượng khi mạng nghẽn") và AdaptiveRateController
    /// không còn được code agent nào dùng từ khi chuyển sang bộ phát hình dùng chung → bật/tắt trong appsettings không có tác dụng.
    /// Kỳ vọng: hoặc đưa lại vào vòng phát/gửi, hoặc bỏ hẳn option + class (khi đó xoá luôn test này).
    /// </summary>
    [Fact]
    [Trait("Status", "KnownDefect")]
    public void AdaptiveQualityOption_IsUsedByAgentCode_OrRemoved()
    {
        var root = Wait.RepoRoot();
        var options = File.ReadAllText(Path.Combine(root, "IPGS.RemoteControl.ZcuAgent", "AgentOptions.cs"));
        if (!options.Contains("bool AdaptiveQuality")) return; // đã bỏ option → đạt

        var users = new[] { "IPGS.RemoteControl.ZcuAgent", "IPGS.RemoteControl.WinAgent" }
            .SelectMany(p => Directory.GetFiles(Path.Combine(root, p), "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                     && !f.EndsWith("AgentOptions.cs") && !f.EndsWith("AdaptiveRateController.cs"))
            .Where(f => { var s = StripCSharpComments(File.ReadAllText(f)); return s.Contains("AdaptiveQuality") || s.Contains("AdaptiveRateController"); })
            .ToList();

        Assert.True(users.Count > 0, "AgentOptions.AdaptiveQuality / AdaptiveRateController không được code agent nào sử dụng (code chết).");
    }

    /// <summary>Bỏ comment // /// /* */ để một dòng chú thích nhắc tên option không làm test đạt giả.</summary>
    private static string StripCSharpComments(string code) =>
        System.Text.RegularExpressions.Regex.Replace(code, @"/\*[\s\S]*?\*/|//[^\n]*", "");
}

/// <summary>Cụm C03 — Gộp lệnh di chuột khi X server/SendInput đang chậm (R4 — thay CollaborativeInput_MouseMoveCoalescing, chạy ClientSession thật).</summary>
[Trait("Cluster", "C03-AgentStreaming")]
[Collection(TimingSensitive.Name)]
public class InputCoalescingTests
{
    private sealed class GatedMouse : IMouseInjector
    {
        public readonly ManualResetEventSlim Entered = new(false);
        public readonly ManualResetEventSlim Release = new(false);
        public readonly System.Collections.Concurrent.ConcurrentQueue<(int X, int Y)> Moves = new();
        public void Initialize() { }
        public void Move(int x, int y)
        {
            Moves.Enqueue((x, y));
            if (!Entered.IsSet) { Entered.Set(); Release.Wait(TimeSpan.FromSeconds(10)); } // lệnh đầu "kẹt" như X server đang chậm
        }
        public void Button(MouseButton button, bool isDown) { }
        public void Dispose() { }
    }

    [Fact]
    public async Task MouseMovesQueuedWhileInjectorBusy_AreCoalescedToLatest()
    {
        var mouse = new GatedMouse();
        await using var agent = await LoopbackAgentHost.StartAsync(o => { o.EnableDesktopIntegration = false; o.EnableFileTransfer = false; }, mouse);
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, agent.Port);
        var s = tcp.GetStream();
        await MessageCodec.WriteMessageAsync(s, MessageType.Hello, MessageCodec.EncodeHello("t"));
        await MessageCodec.ReadMessageAsync(s);
        await MessageCodec.WriteMessageAsync(s, MessageType.Auth, MessageCodec.EncodeAuth(LoopbackAgentHost.Token));
        Assert.Equal(MessageType.AuthOk, (await MessageCodec.ReadMessageAsync(s)).Type);

        await MessageCodec.WriteMessageAsync(s, MessageType.MouseMove, MessageCodec.EncodeMouseMove(1, 1));
        Assert.True(mouse.Entered.Wait(TimeSpan.FromSeconds(5)));
        for (var i = 2; i <= 51; i++)
            await MessageCodec.WriteMessageAsync(s, MessageType.MouseMove, MessageCodec.EncodeMouseMove(i, i));
        await Task.Delay(400); // để receive loop đưa hết 50 lệnh vào hàng đợi
        mouse.Release.Set();

        await Wait.UntilAsync(() => mouse.Moves.Count >= 2);
        await Task.Delay(200);
        Assert.Equal(new[] { (1, 1), (51, 51) }, mouse.Moves.ToArray());
    }
}

/// <summary>Cụm C05 — CCU tải file từ máy đích (RemoteControlClient) phải tự bảo vệ trước agent gửi sai/độc (R5).</summary>
[Trait("Cluster", "C05-FileTransfer")]
[Collection(TimingSensitive.Name)]
public class CcuDownloadGuardTests
{
    /// <summary>Agent giả: bắt tay đúng giao thức (từ chối TLS để CCU lùi về TCP), khi CCU xin file thì khai 3 byte nhưng gửi 10 byte và không gửi FileEnd.</summary>
    private static async Task RunFakeAgentAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient c;
            try { c = await listener.AcceptTcpClientAsync(ct); } catch { return; }
            _ = Task.Run(async () =>
            {
                using var _ = c;
                var peek = new byte[1];
                if (await c.Client.ReceiveAsync(peek, SocketFlags.Peek, ct) == 0 || peek[0] == 0x16) return; // không hỗ trợ TLS
                var s = c.GetStream();
                await MessageCodec.ReadMessageAsync(s, ct);
                await MessageCodec.WriteMessageAsync(s, MessageType.HelloAck, MessageCodec.EncodeHelloAck(64, 32, "FakeAgent/1.3"), ct);
                await MessageCodec.ReadMessageAsync(s, ct);
                await MessageCodec.WriteEmptyAsync(s, MessageType.AuthOk, ct);
                while (!ct.IsCancellationRequested)
                {
                    var (type, payload) = await MessageCodec.ReadMessageAsync(s, ct);
                    if (type == MessageType.Ping)
                        await MessageCodec.WriteMessageAsync(s, MessageType.Pong, payload, ct);
                    else if (type == MessageType.FileGet)
                    {
                        var name = Encoding.UTF8.GetBytes("x.bin");
                        var begin = new byte[9 + name.Length];
                        begin[0] = 0x80;
                        System.Buffers.Binary.BinaryPrimitives.WriteUInt64BigEndian(begin.AsSpan(1), 3);
                        name.CopyTo(begin, 9);
                        await MessageCodec.WriteMessageAsync(s, MessageType.FileBegin, begin, ct);
                        await MessageCodec.WriteMessageAsync(s, MessageType.FileChunk, new byte[] { 0x80, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, ct);
                    }
                }
            }, ct);
        }
    }

    /// <summary>
    /// DEFECT D-FT-02 (R5): CCU không so số byte đã nhận với kích thước agent khai báo → agent lỗi/độc có thể ghi vô hạn
    /// lên ổ đĩa máy remote, và lượt tải không bao giờ kết thúc nếu agent không gửi FileEnd.
    /// Kỳ vọng: vượt kích thước khai báo là huỷ ngay (lỗi), file dở bị xoá.
    /// </summary>
    [Fact]
    [Trait("Status", "KnownDefect")]
    public async Task Download_MoreBytesThanDeclared_FailsImmediately_AndDeletesPartialFile()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var fake = RunFakeAgentAsync(listener, cts.Token);
        var local = Path.Combine(Path.GetTempPath(), "ipgs-dl-" + Guid.NewGuid().ToString("N") + ".bin");
        using var client = new RemoteControlClient();
        try
        {
            await client.ConnectAsync("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port, "any");
            Assert.True(await Wait.UntilAsync(() => client.State == ConnectionState.Streaming, 10000), "CCU không kết nối được agent giả");

            var download = client.DownloadFileAsync("x.bin", local);
            var finished = await Task.WhenAny(download, Task.Delay(3000)) == download;

            Assert.True(finished, "Lượt tải vẫn treo sau khi agent gửi 10 byte cho file khai báo 3 byte");
            Assert.True(download.IsFaulted, "Lượt tải phải báo lỗi khi nhận vượt kích thước khai báo");
            Assert.False(File.Exists(local), "File tải dở phải bị xoá");
        }
        finally
        {
            cts.Cancel();
            listener.Stop();
            await client.DisconnectAsync();
            try { File.Delete(local); } catch { }
        }
    }
}

/// <summary>
/// Cụm C03 — CCU THẬT (RemoteControlClient) ↔ agent THẬT (ClientSession) qua 127.0.0.1: kiểm tương thích giao thức hai đầu
/// (TLS, khung hình, truyền file, clipboard, sai token) mà không cần máy đích.
/// </summary>
[Trait("Cluster", "C03-AgentStreaming")]
[Collection(TimingSensitive.Name)]
public class CcuAgentIntegrationTests
{
    internal static async Task<RemoteControlClient> ConnectAsync(LoopbackAgentHost agent, string token = LoopbackAgentHost.Token)
    {
        var client = new RemoteControlClient();
        await client.ConnectAsync("127.0.0.1", agent.Port, token);
        await Wait.UntilAsync(() => client.State is ConnectionState.Streaming or ConnectionState.Faulted, 15000);
        return client;
    }

    [Fact]
    public async Task Connect_UsesTls_ReportsAgent_AndReceivesFrames()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = await ConnectAsync(agent);
        FrameReceivedEventArgs? frame = null;
        client.FrameReceived += (_, e) => frame ??= e;

        Assert.Equal(ConnectionState.Streaming, client.State);
        Assert.True(client.IsEncrypted, "Kết nối CCU ↔ agent mới phải dùng TLS");
        Assert.StartsWith("TestAgent/", client.ServerName);
        Assert.Equal((200, 100), (client.ScreenWidth, client.ScreenHeight));
        Assert.True(await Wait.UntilAsync(() => frame is not null), "Không nhận được khung hình nào");
        Assert.Equal(200, frame!.Width);
        await client.DisconnectAsync();
    }

    [Fact]
    public async Task WrongToken_EndsFaulted_WithAuthFailReason()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        string? reason = null;
        var client = new RemoteControlClient();
        client.StateChanged += (_, e) => { if (e.Current == ConnectionState.Faulted) reason = e.Reason; };
        await client.ConnectAsync("127.0.0.1", agent.Port, "sai-token");
        Assert.True(await Wait.UntilAsync(() => client.State == ConnectionState.Faulted, 15000));
        Assert.Contains("AUTH_FAIL", reason);
        client.Dispose();
    }

    [Fact]
    public async Task UploadThenDownload_RoundTripsBytes_WithVietnameseName()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = await ConnectAsync(agent);
        var src = Path.Combine(agent.Root, "Báo cáo ngày.bin");
        var data = RandomNumberGenerator.GetBytes(300_000);
        await File.WriteAllBytesAsync(src, data);

        var remoteName = await client.UploadFileAsync(src);
        Assert.Equal("Báo cáo ngày.bin", remoteName);
        Assert.Equal(data, await File.ReadAllBytesAsync(Path.Combine(agent.Options.TransferDir, remoteName)));

        var back = Path.Combine(agent.Root, "back.bin");
        await client.DownloadFileAsync(remoteName, back).WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Equal(data, await File.ReadAllBytesAsync(back));
        await client.DisconnectAsync();
    }

    [Fact]
    public async Task Clipboard_BothDirections_UnicodeText()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = await ConnectAsync(agent);
        const string toTarget = "Xin chào máy đích — Tiếng Việt có dấu ✓";
        await client.SendClipboardTextAsync(toTarget);
        Assert.True(await Wait.UntilAsync(() => agent.Clipboard.Received.Contains(toTarget)), "Máy đích không nhận được clipboard");

        string? got = null;
        client.ClipboardDataReceived += (_, t) => got = t;
        agent.Clipboard.Current = "Từ máy đích gửi về: Đường số 1";
        await client.RequestClipboardAsync();
        Assert.True(await Wait.UntilAsync(() => got == "Từ máy đích gửi về: Đường số 1"), $"CCU nhận được '{got}'");
        await client.DisconnectAsync();
    }

    [Fact]
    public async Task PrivacyMode_OnOffFromCcu_AndDisconnectWhileOnRestoresScreen()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = await ConnectAsync(agent);
        var states = new List<bool>();
        bool[] Snapshot() { lock (states) return states.ToArray(); }
        client.PrivacyModeChanged += (_, on) => { lock (states) states.Add(on); };

        // CCU bật → agent xác nhận bật; CCU tắt → agent xác nhận tắt
        await client.SetPrivacyModeAsync(true);
        Assert.True(await Wait.UntilAsync(() => Snapshot().Length >= 1), "CCU không nhận được xác nhận bật che màn hình");
        await client.SetPrivacyModeAsync(false);
        Assert.True(await Wait.UntilAsync(() => Snapshot().Length >= 2), "CCU không nhận được xác nhận tắt che màn hình");
        Assert.Equal(new[] { true, false }, Snapshot());

        // Bật lại rồi ngắt kết nối khi đang che → agent phải tự tắt để màn hình máy đích không đen mãi
        await client.SetPrivacyModeAsync(true);
        Assert.True(await Wait.UntilAsync(() => Snapshot().Length >= 3));
        await client.DisconnectAsync();
        Assert.True(await Wait.UntilAsync(() => agent.Platform.PrivacyHistory.ToArray() is [true, false, true, false]),
            $"Agent không tự tắt che màn hình khi phiên kết thúc (lịch sử: {string.Join(",", agent.Platform.PrivacyHistory)})");
    }

    [Fact]
    public async Task SysInfo_And_Chat_AreDeliveredBetweenCcuAndAgent()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = await ConnectAsync(agent);
        string? sysInfo = null;
        client.SysInfoReceived += (_, json) => sysInfo = json;

        await client.RequestSysInfoAsync();
        Assert.True(await Wait.UntilAsync(() => sysInfo is not null), "Không nhận được SysInfoResp");
        Assert.Contains("TestCPU", sysInfo);

        await client.SendChatMessageAsync("Xin chào kỹ thuật viên");
        Assert.True(await Wait.UntilAsync(() => agent.Platform.ChatMessages.Contains("Xin chào kỹ thuật viên")),
            "Agent không nhận được tin nhắn ChatText");
        await client.DisconnectAsync();
    }

    [Fact]
    public async Task NetworkMetrics_AreRaisedDuringStreaming()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = await ConnectAsync(agent);
        NetworkMetricsEventArgs? metrics = null;
        client.NetworkMetricsUpdated += (_, e) => metrics ??= e;

        Assert.True(await Wait.UntilAsync(() => metrics is not null, 4000), "Không nhận được sự kiện NetworkMetricsUpdated");
        Assert.True(metrics!.Fps > 0, $"FPS đo được phải > 0, thực tế {metrics.Fps}");
        Assert.True(metrics.BitrateKbps > 0, $"Bitrate đo được phải > 0, thực tế {metrics.BitrateKbps}");
        await client.DisconnectAsync();
    }

    [Fact]
    public async Task Reconnect_AfterDisconnect_ReestablishesStreaming()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = await ConnectAsync(agent);
        Assert.Equal(ConnectionState.Streaming, client.State);

        await client.DisconnectAsync();
        Assert.Equal(ConnectionState.Disconnected, client.State);

        await client.ConnectAsync("127.0.0.1", agent.Port, LoopbackAgentHost.Token);
        Assert.True(await Wait.UntilAsync(() => client.State == ConnectionState.Streaming, 10000), "Không kết nối lại được sau DisconnectAsync");
        await client.DisconnectAsync();
    }
}

/// <summary>Cụm C05 — Truyền file CCU THẬT ↔ agent THẬT qua 127.0.0.1: ghi đè/đổi tên, thư mục lồng nhau, tải file vừa Copy trên máy đích.</summary>
[Trait("Cluster", "C05-FileTransfer")]
[Collection(TimingSensitive.Name)]
public class CcuAgentFileTransferIntegrationTests
{
    [Fact]
    public async Task UploadFile_WithOverwriteFlag_ReplacesExistingFile_WhileDefaultRenames()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = await CcuAgentIntegrationTests.ConnectAsync(agent);
        var src = Path.Combine(agent.Root, "config.txt");

        await File.WriteAllTextAsync(src, "v1");
        Assert.Equal("config.txt", await client.UploadFileAsync(src, overwrite: false));

        await File.WriteAllTextAsync(src, "v2-renamed");
        Assert.Equal("config (1).txt", await client.UploadFileAsync(src, overwrite: false));

        await File.WriteAllTextAsync(src, "v3-overwritten");
        Assert.Equal("config.txt", await client.UploadFileAsync(src, overwrite: true));

        Assert.Equal("v3-overwritten", await File.ReadAllTextAsync(Path.Combine(agent.Options.TransferDir, "config.txt")));
        Assert.Equal("v2-renamed", await File.ReadAllTextAsync(Path.Combine(agent.Options.TransferDir, "config (1).txt")));
        await client.DisconnectAsync();
    }

    [Fact]
    public async Task CreateRemoteDirectory_AndUploadIntoNestedFolder_WorksEndToEnd()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = await CcuAgentIntegrationTests.ConnectAsync(agent);

        var createdDir = await client.CreateRemoteDirectoryAsync(".paste-test/Thư mục con");
        Assert.Equal(".paste-test/Thư mục con", createdDir);
        Assert.True(Directory.Exists(Path.Combine(agent.Options.TransferDir, ".paste-test", "Thư mục con")));

        var src = Path.Combine(agent.Root, "local.txt");
        await File.WriteAllTextAsync(src, "nested-content");
        var uploaded = await client.UploadFileAsync(src, remoteName: ".paste-test/Thư mục con/tệp.txt");
        Assert.Equal(".paste-test/Thư mục con/tệp.txt", uploaded);
        Assert.Equal("nested-content", await File.ReadAllTextAsync(Path.Combine(agent.Options.TransferDir, ".paste-test", "Thư mục con", "tệp.txt")));
        await client.DisconnectAsync();
    }

    [Fact]
    public async Task CopyFilesOnTarget_AdvertisesClipboardFileList_AndDownloadsViaGetPath()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        var copiedFile = Path.Combine(agent.Root, "báo cáo.txt");
        await File.WriteAllTextAsync(copiedFile, "noi-dung-copy");
        agent.Clipboard.FilePaths = [copiedFile];

        using var client = await CcuAgentIntegrationTests.ConnectAsync(agent);
        string? listJson = null;
        client.ClipboardFileListReceived += (_, json) => listJson = json;

        await client.RequestClipboardAsync();
        Assert.True(await Wait.UntilAsync(() => listJson is not null, 5000), "Không nhận được ClipboardFileList từ agent");
        using (var doc = System.Text.Json.JsonDocument.Parse(listJson!))
        {
            var entry = doc.RootElement.EnumerateArray().Single();
            Assert.Equal("báo cáo.txt", entry.GetProperty("name").GetString());
        }

        var dest = Path.Combine(agent.Root, "downloaded.txt");
        await client.DownloadRemotePathAsync(copiedFile, dest).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("noi-dung-copy", await File.ReadAllTextAsync(dest));
        await client.DisconnectAsync();
    }
}

/// <summary>Cụm C02 — Ghim vân tay chứng chỉ TLS (Certificate Pinning) trên RemoteControlClient.</summary>
[Trait("Cluster", "C02-AuthSecurity")]
[Collection(TimingSensitive.Name)]
public class TlsPinningTests
{
    [Fact]
    public async Task Connect_WithMatchingExpectedFingerprint_SucceedsOverTls()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        string? learnedFingerprint = null;

        using (var probe = new RemoteControlClient())
        {
            probe.TlsCertificateValidated += (_, fp) => learnedFingerprint = fp;
            await probe.ConnectAsync("127.0.0.1", agent.Port, LoopbackAgentHost.Token);
            Assert.True(await Wait.UntilAsync(() => probe.State == ConnectionState.Streaming, 10000));
            await probe.DisconnectAsync();
        }

        Assert.False(string.IsNullOrWhiteSpace(learnedFingerprint));

        using var pinned = new RemoteControlClient { ExpectedCertFingerprint = learnedFingerprint };
        await pinned.ConnectAsync("127.0.0.1", agent.Port, LoopbackAgentHost.Token);
        Assert.True(await Wait.UntilAsync(() => pinned.State == ConnectionState.Streaming, 10000));
        Assert.True(pinned.IsEncrypted);
        await pinned.DisconnectAsync();
    }

    /// <summary>Vân tay sai (agent bị thay/giả mạo): dù CCU thử lại bao nhiêu lần cũng KHÔNG được lùi về TCP không mã hoá.</summary>
    [Fact]
    public async Task Connect_WithMismatchedFingerprint_NeverFallsBackToPlaintext_AcrossRetries()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = new RemoteControlClient { ExpectedCertFingerprint = new string('0', 64) };
        await client.ConnectAsync("127.0.0.1", agent.Port, LoopbackAgentHost.Token);

        // Chờ hết lần thử đầu + ít nhất 1 lần thử lại (hoặc CCU dừng hẳn ở Faulted).
        await Wait.UntilAsync(() => Volatile.Read(ref agent.TlsConnections) >= 2 || client.State == ConnectionState.Faulted, 12000);
        await Task.Delay(500);

        Assert.True(Volatile.Read(ref agent.TlsConnections) >= 1, "CCU chưa từng thử bắt tay TLS");
        Assert.Equal(0, Volatile.Read(ref agent.PlaintextConnections));
        Assert.NotEqual(ConnectionState.Streaming, client.State);
        Assert.Equal(0, agent.Broadcaster.ActiveSubscribersCount);
        await client.DisconnectAsync();
    }

    /// <summary>
    /// DEFECT D-SEC-02: vân tay TLS không khớp là sự cố an ninh (agent bị thay hoặc bị giả mạo), không phải lỗi mạng tạm thời,
    /// nhưng CCU coi như lỗi kết nối thường và thử lại tới 10 lần (~30 s) trước khi dừng. Kỳ vọng: dừng ngay ở Faulted,
    /// lý do nêu rõ vân tay không khớp, chỉ 1 lần bắt tay.
    /// </summary>
    [Fact]
    [Trait("Status", "KnownDefect")]
    public async Task Connect_WithMismatchedFingerprint_FaultsImmediately_WithoutRetrying()
    {
        await using var agent = await LoopbackAgentHost.StartAsync();
        using var client = new RemoteControlClient { ExpectedCertFingerprint = new string('0', 64) };
        string? reason = null;
        client.StateChanged += (_, e) => { if (e.Current == ConnectionState.Faulted) reason = e.Reason; };
        await client.ConnectAsync("127.0.0.1", agent.Port, LoopbackAgentHost.Token);

        Assert.True(await Wait.UntilAsync(() => client.State == ConnectionState.Faulted, 5000),
            $"Vân tay sai nhưng CCU vẫn ở trạng thái {client.State} và thử lại (agent đã nhận {agent.TlsConnections} lần bắt tay TLS)");
        Assert.Equal(1, Volatile.Read(ref agent.TlsConnections));
        Assert.False(string.IsNullOrWhiteSpace(reason));
        await client.DisconnectAsync();
    }
}
