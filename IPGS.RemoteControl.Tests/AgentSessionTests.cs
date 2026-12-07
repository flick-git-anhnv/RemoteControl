using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using IPGS.RemoteControl.Protocol;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Auth;
using IPGS.RemoteControl.ZcuAgent.Capture;
using IPGS.RemoteControl.ZcuAgent.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace IPGS.RemoteControl.Tests;

// ── Fake dùng chung cho cụm C03 (agent streaming + phiên) ────────────────────

internal sealed class FakeCapturer : IScreenCapturer
{
    public ScreenSize ScreenSize { get; set; } = new(200, 100);
    public CapturedFrame? Capture() => new()
    {
        PixelData = new byte[ScreenSize.Width * ScreenSize.Height * 4],
        Width = ScreenSize.Width, Height = ScreenSize.Height, BytesPerRow = ScreenSize.Width * 4,
    };
    public void Initialize() { }
    public void Dispose() { }
}

/// <summary>Encoder trả MẢNG MỚI mỗi lần — không dính lỗi dùng chung vùng đệm.</summary>
internal sealed class FreshArrayEncoder : IFrameEncoder
{
    public ReadOnlyMemory<byte> EncodeJpeg(CapturedFrame frame, int quality) => new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 };
}

/// <summary>
/// Encoder mô phỏng đúng hành vi TurboJpegEncoder/JpegEncoder thật: DÙNG LẠI 1 vùng đệm, mỗi lần nén
/// ghi đè nội dung (ở đây: số thứ tự lần nén) — kết quả chỉ hợp lệ tới lần EncodeJpeg kế tiếp.
/// </summary>
internal sealed class ReusingBufferEncoder : IFrameEncoder
{
    private readonly byte[] _buffer = new byte[16];
    private int _count;
    public int Count => Volatile.Read(ref _count);
    public ReadOnlyMemory<byte> EncodeJpeg(CapturedFrame frame, int quality)
    {
        var n = Interlocked.Increment(ref _count);
        Array.Fill(_buffer, (byte)n);
        return _buffer.AsMemory();
    }
}

internal sealed class FakePlatform : IDesktopPlatformService
{
    public string AgentName => "TestAgent";
    public string SysInfoJson { get; set; } = "{\"cpu\":\"TestCPU\",\"memory\":\"8192 MB\",\"os\":\"Linux\",\"arch\":\"x64\"}";
    public ConcurrentQueue<bool> PrivacyHistory { get; } = new();
    public ConcurrentQueue<string> ChatMessages { get; } = new();
    public IMachineLoadSampler CreateLoadSampler() => new Sampler();
    public Task ShowChatNotificationAsync(string message, CancellationToken ct)
    {
        ChatMessages.Enqueue(message);
        return Task.CompletedTask;
    }
    public string GatherSystemInfoJson() => SysInfoJson;
    public Task<bool> SetPrivacyModeAsync(bool enabled, CancellationToken ct)
    {
        PrivacyHistory.Enqueue(enabled);
        return Task.FromResult(enabled);
    }
    private sealed class Sampler : IMachineLoadSampler
    {
        public MachineLoad Current => new();
        public void Start(CancellationToken ct) { }
        public void Dispose() { }
    }
}

internal sealed class RecordingMouse : IMouseInjector
{
    public ConcurrentQueue<(int X, int Y)> Moves { get; } = new();
    public ConcurrentQueue<(MouseButton B, bool Down)> Buttons { get; } = new();
    public void Initialize() { }
    public void Move(int x, int y) => Moves.Enqueue((x, y));
    public void Button(MouseButton button, bool isDown) => Buttons.Enqueue((button, isDown));
    public void Dispose() { }
}

internal sealed class RecordingKeyboard : IKeyboardInjector
{
    public ConcurrentQueue<(uint Key, bool Down)> Keys { get; } = new();
    public int ReleaseAllCount;
    public void Initialize() { }
    public void SendKey(uint keysym, bool isDown) => Keys.Enqueue((keysym, isDown));
    public void SendRawKey(byte keycode, bool isDown) => Keys.Enqueue((keycode, isDown));
    public void ReleaseAllKeys() => Interlocked.Increment(ref ReleaseAllCount);
    public void Dispose() { }
}

internal sealed class NoClipboard : IClipboardService
{
    public Task<string?> GetTextAsync(CancellationToken ct) => Task.FromResult<string?>(null);
    public Task SetTextAsync(string text, CancellationToken ct) => Task.CompletedTask;
    public Task<List<string>?> GetFilePathsAsync(CancellationToken ct) => Task.FromResult<List<string>?>(null);
    public bool SetFiles(IReadOnlyList<string> absolutePaths) => true;
    public void ReleaseFiles() { }
}

/// <summary>Desktop ảo 200x100 gồm 2 màn hình 100x100 đặt cạnh nhau.</summary>
internal sealed class TwoMonitors : IMonitorProvider
{
    public Task<List<MonitorInfo>> ListAsync(CancellationToken ct) => Task.FromResult(new List<MonitorInfo>
    {
        new(0, "LEFT", 0, 0, 100, 100),
        new(1, "RIGHT", 100, 0, 100, 100),
    });
}

/// <summary>
/// Cụm C03 — Bộ phát khung hình dùng chung (ScreenCaptureBroadcaster): tính toàn vẹn dữ liệu JPEG khi phát cho client.
/// </summary>
[Trait("Cluster", "C03-AgentStreaming")]
[Collection(TimingSensitive.Name)]
public class BroadcasterFrameIntegrityTests
{
    /// <summary>
    /// DEFECT D-STR-01: encoder thật của ZcuAgent (TurboJpeg/Skia) trả về vùng đệm dùng lại. Broadcaster đưa
    /// thẳng vùng đệm đó cho các phiên; phiên còn đang ghi socket khung N thì broadcaster đã nén khung N+1 đè
    /// lên → CCU nhận JPEG hỏng/lẫn khung. WinAgent đã bọc CopyingFrameEncoder, ZcuAgent (Linux) thì chưa.
    /// Kỳ vọng: dữ liệu của khung đã phát KHÔNG bị thay đổi bởi lần nén sau.
    /// </summary>
    [Fact]
    [Trait("Status", "KnownDefect")]
    public async Task PublishedFrame_IsNotOverwrittenByNextEncode()
    {
        var encoder = new ReusingBufferEncoder();
        var broadcaster = new ScreenCaptureBroadcaster(new FakeCapturer(), encoder, new FakePlatform(),
            Options.Create(new AgentOptions { TargetFps = 30, SkipUnchangedFrames = false, CpuAdaptive = false }),
            NullLogger<ScreenCaptureBroadcaster>.Instance);

        var reader = broadcaster.Subscribe("slow-client");
        await broadcaster.StartAsync(CancellationToken.None);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var frame = await reader.ReadAsync(timeout.Token);
            var snapshot = frame.JpegData.ToArray();

            // "Client chậm": chưa gửi xong khung này thì broadcaster đã nén thêm vài khung.
            var target = encoder.Count + 3;
            while (encoder.Count < target && !timeout.IsCancellationRequested) await Task.Delay(10);

            Assert.Equal(snapshot, frame.JpegData.ToArray());
        }
        finally
        {
            await broadcaster.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task NoSubscribers_CapturesNothing()
    {
        var capturer = new CountingCapturer();
        var broadcaster = new ScreenCaptureBroadcaster(capturer, new FreshArrayEncoder(), new FakePlatform(),
            Options.Create(new AgentOptions { SkipUnchangedFrames = false, CpuAdaptive = false }),
            NullLogger<ScreenCaptureBroadcaster>.Instance);
        await broadcaster.StartAsync(CancellationToken.None);
        await Task.Delay(300);
        await broadcaster.StopAsync(CancellationToken.None);
        Assert.Equal(0, capturer.Calls);
    }

    private sealed class CountingCapturer : IScreenCapturer
    {
        public int Calls;
        public ScreenSize ScreenSize => new(10, 10);
        public CapturedFrame? Capture() { Interlocked.Increment(ref Calls); return null; }
        public void Initialize() { }
        public void Dispose() { }
    }
}

/// <summary>
/// Cụm C03 — Một phiên CCU ↔ agent chạy thật qua TCP loopback (ClientSession): bắt tay, xác thực,
/// nhận khung, chuột/bàn phím, chọn màn hình, dọn dẹp khi ngắt.
/// </summary>
[Trait("Cluster", "C03-AgentStreaming")]
[Collection(TimingSensitive.Name)]
public sealed class ClientSessionLoopbackTests : IAsyncDisposable
{
    private const string Token = "test-token-0123456789abcdef-0123456789";

    private readonly RecordingMouse _mouse = new();
    private readonly RecordingKeyboard _keyboard = new();
    private readonly CancellationTokenSource _cts = new(TimeSpan.FromSeconds(30));
    private ScreenCaptureBroadcaster? _broadcaster;
    private TcpClient? _client;
    private Task? _session;

    private async Task<NetworkStream> StartAsync()
    {
        var options = Options.Create(new AgentOptions
        {
            Token = Token,
            AllowedClientIPs = ["127.0.0.1"],
            TargetFps = 30,
            SkipUnchangedFrames = false,
            CpuAdaptive = false,
            EnableDesktopIntegration = false,
            EnableFileTransfer = false,
        });
        _broadcaster = new ScreenCaptureBroadcaster(new FakeCapturer(), new FreshArrayEncoder(), new FakePlatform(),
            options, NullLogger<ScreenCaptureBroadcaster>.Instance);
        await _broadcaster.StartAsync(CancellationToken.None);

        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        _client = new TcpClient();
        var connect = _client.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
        var server = await listener.AcceptTcpClientAsync();
        await connect;
        listener.Stop();

        var auth = new AuthManager(options, NullLogger<AuthManager>.Instance);
        var session = new ClientSession("s1", server, "127.0.0.1", _broadcaster, _mouse, _keyboard,
            new NoClipboard(), new TwoMonitors(), new FakePlatform(), auth, options, NullLogger.Instance);
        _session = session.RunAsync(_cts.Token);
        return _client.GetStream();
    }

    private async Task<NetworkStream> StartAuthenticatedAsync()
    {
        var s = await StartAsync();
        await MessageCodec.WriteMessageAsync(s, MessageType.Hello, MessageCodec.EncodeHello("tests"), _cts.Token);
        Assert.Equal(MessageType.HelloAck, (await MessageCodec.ReadMessageAsync(s, _cts.Token)).Type);
        await MessageCodec.WriteMessageAsync(s, MessageType.Auth, MessageCodec.EncodeAuth(Token), _cts.Token);
        Assert.Equal(MessageType.AuthOk, (await MessageCodec.ReadMessageAsync(s, _cts.Token)).Type);
        return s;
    }

    private async Task<byte[]> ReadUntilAsync(NetworkStream s, MessageType wanted)
    {
        while (true)
        {
            var (type, payload) = await MessageCodec.ReadMessageAsync(s, _cts.Token);
            if (type == wanted) return payload;
        }
    }

    private static async Task WaitForAsync(Func<bool> cond, int ms = 3000)
    {
        var until = DateTime.UtcNow.AddMilliseconds(ms);
        while (!cond() && DateTime.UtcNow < until) await Task.Delay(20);
    }

    public async ValueTask DisposeAsync()
    {
        try { _client?.Dispose(); } catch { }
        if (_session is not null) { try { await _session.WaitAsync(TimeSpan.FromSeconds(5)); } catch { } }
        if (_broadcaster is not null) await _broadcaster.StopAsync(CancellationToken.None);
        _cts.Dispose();
    }

    [Fact]
    public async Task Handshake_ReportsScreenSize_ThenStreamsFrames()
    {
        var s = await StartAsync();
        await MessageCodec.WriteMessageAsync(s, MessageType.Hello, MessageCodec.EncodeHello("tests"), _cts.Token);
        var (type, payload) = await MessageCodec.ReadMessageAsync(s, _cts.Token);
        Assert.Equal(MessageType.HelloAck, type);
        var ack = MessageCodec.DecodeHelloAck(payload);
        Assert.Equal((200u, 100u), (ack.ScreenW, ack.ScreenH));
        Assert.StartsWith("TestAgent/", ack.ServerName);

        await MessageCodec.WriteMessageAsync(s, MessageType.Auth, MessageCodec.EncodeAuth(Token), _cts.Token);
        Assert.Equal(MessageType.AuthOk, (await MessageCodec.ReadMessageAsync(s, _cts.Token)).Type);

        var frame = MessageCodec.DecodeFrameJpeg(await ReadUntilAsync(s, MessageType.FrameJpeg));
        Assert.Equal(200, frame.Width);
        Assert.Equal(100, frame.Height);
    }

    [Fact]
    public async Task WrongToken_GetsAuthFail_AndSessionCloses()
    {
        var s = await StartAsync();
        await MessageCodec.WriteMessageAsync(s, MessageType.Hello, MessageCodec.EncodeHello("tests"), _cts.Token);
        await MessageCodec.ReadMessageAsync(s, _cts.Token);
        await MessageCodec.WriteMessageAsync(s, MessageType.Auth, MessageCodec.EncodeAuth("sai-token"), _cts.Token);

        var (type, payload) = await MessageCodec.ReadMessageAsync(s, _cts.Token);
        Assert.Equal(MessageType.AuthFail, type);
        Assert.Equal("Invalid token", MessageCodec.DecodeAuthFail(payload));
        await _session!.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, _broadcaster!.ActiveSubscribersCount);
    }

    [Fact]
    public async Task FirstMessageNotHello_SessionCloses()
    {
        var s = await StartAsync();
        await MessageCodec.WriteMessageAsync(s, MessageType.Auth, MessageCodec.EncodeAuth(Token), _cts.Token);
        await _session!.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(_session.IsCompleted);
    }

    [Fact]
    public async Task MouseButton_OutsideScreen_IsClampedToEdges()
    {
        var s = await StartAuthenticatedAsync();
        await MessageCodec.WriteMessageAsync(s, MessageType.MouseButton,
            MessageCodec.EncodeMouseButton(MouseButton.Left, true, 5000, -50), _cts.Token);

        await WaitForAsync(() => !_mouse.Buttons.IsEmpty);
        Assert.Contains((199, 0), _mouse.Moves);
        Assert.Equal((MouseButton.Left, true), _mouse.Buttons.Single());
    }

    [Fact]
    public async Task KeyEvent_IsForwardedToKeyboardInjector()
    {
        var s = await StartAuthenticatedAsync();
        await MessageCodec.WriteMessageAsync(s, MessageType.KeyEvent, MessageCodec.EncodeKeyEvent(0x61, true), _cts.Token);
        await MessageCodec.WriteMessageAsync(s, MessageType.KeyEvent, MessageCodec.EncodeKeyEvent(0x61, false), _cts.Token);

        await WaitForAsync(() => _keyboard.Keys.Count >= 2);
        Assert.Equal(new[] { (0x61u, true), (0x61u, false) }, _keyboard.Keys.ToArray());
    }

    [Fact]
    public async Task Ping_IsAnsweredWithSameNonce()
    {
        var s = await StartAuthenticatedAsync();
        await MessageCodec.WriteMessageAsync(s, MessageType.Ping, MessageCodec.EncodePingPong(424242), _cts.Token);
        var pong = await ReadUntilAsync(s, MessageType.Pong);
        Assert.Equal(424242UL, MessageCodec.DecodePingPong(pong));
    }

    [Fact]
    public async Task ClientDisconnect_ReleasesAllKeys_AndUnsubscribes()
    {
        var s = await StartAuthenticatedAsync();
        await ReadUntilAsync(s, MessageType.FrameJpeg);
        _client!.Dispose();

        await _session!.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(1, _keyboard.ReleaseAllCount);
        await WaitForAsync(() => _broadcaster!.ActiveSubscribersCount == 0);
        Assert.Equal(0, _broadcaster!.ActiveSubscribersCount);
    }

    [Fact]
    public async Task MonitorSelect_AddsMonitorOffsetToMouseInput()
    {
        var s = await StartAuthenticatedAsync();
        await MessageCodec.WriteMessageAsync(s, MessageType.MonitorListReq, Array.Empty<byte>(), _cts.Token);
        var json = MessageCodec.DecodeStringMessage(await ReadUntilAsync(s, MessageType.MonitorList));
        Assert.Contains("RIGHT", json);

        await MessageCodec.WriteMessageAsync(s, MessageType.MonitorSelect, new byte[] { 1 }, _cts.Token);
        await MessageCodec.WriteMessageAsync(s, MessageType.MouseMove, MessageCodec.EncodeMouseMove(10, 20), _cts.Token);

        await WaitForAsync(() => !_mouse.Moves.IsEmpty);
        Assert.Equal((110, 20), _mouse.Moves.Last());
    }

    /// <summary>
    /// DEFECT D-STR-02 (hồi quy từ bản phát đa client): trước đây mỗi phiên cắt khung theo màn hình đã chọn
    /// (CropToMonitor). Bản broadcaster gửi nguyên desktop cho mọi phiên, CropToMonitor không còn được gọi,
    /// nhưng toạ độ chuột vẫn cộng offset màn hình → CCU chọn màn hình 2 thì thấy cả desktop mà click lệch.
    /// Kỳ vọng: sau khi chọn màn hình 1 (100x100), khung nhận được phải có kích thước 100x100.
    /// </summary>
    [Fact]
    [Trait("Status", "KnownDefect")]
    public async Task MonitorSelect_FramesAreCroppedToSelectedMonitor()
    {
        var s = await StartAuthenticatedAsync();
        await MessageCodec.WriteMessageAsync(s, MessageType.MonitorListReq, Array.Empty<byte>(), _cts.Token);
        await ReadUntilAsync(s, MessageType.MonitorList);
        await MessageCodec.WriteMessageAsync(s, MessageType.MonitorSelect, new byte[] { 1 }, _cts.Token);

        // Bỏ qua vài khung có thể đã nằm trong hàng đợi trước khi lệnh chọn màn hình có hiệu lực.
        FrameJpegMessage frame = null!;
        for (var i = 0; i < 10; i++)
            frame = MessageCodec.DecodeFrameJpeg(await ReadUntilAsync(s, MessageType.FrameJpeg));

        Assert.Equal((100, 100), (frame.Width, frame.Height));
    }
}
