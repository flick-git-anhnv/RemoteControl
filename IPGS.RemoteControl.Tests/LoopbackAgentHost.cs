using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using IPGS.RemoteControl.Protocol;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Auth;
using IPGS.RemoteControl.ZcuAgent.Capture;
using IPGS.RemoteControl.ZcuAgent.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace IPGS.RemoteControl.Tests;

/// <summary>Clipboard giả của máy đích: ghi lại text CCU đẩy sang, trả text/file cấu hình sẵn khi CCU hỏi.</summary>
internal sealed class FakeClipboard : IClipboardService
{
    public volatile string? Current;
    public volatile List<string>? FilePaths;
    public ConcurrentQueue<string> Received { get; } = new();
    public Task<string?> GetTextAsync(CancellationToken ct) => Task.FromResult(Current);
    public Task SetTextAsync(string text, CancellationToken ct) { Received.Enqueue(text); Current = text; return Task.CompletedTask; }
    public Task<List<string>?> GetFilePathsAsync(CancellationToken ct) => Task.FromResult(FilePaths);
    public bool SetFiles(IReadOnlyList<string> absolutePaths) => true;
    public void ReleaseFiles() { }
}

/// <summary>
/// "Máy đích giả" chạy trong tiến trình test: agent THẬT (ClientSession + ScreenCaptureBroadcaster + FileTransferHandler
/// + AuthManager + TLS) nghe trên 127.0.0.1, chỉ thay phần chụp màn hình / chuột / phím / clipboard bằng bản giả.
/// Mỗi kết nối TCP được phục vụ bởi 1 ClientSession như TcpServer thật.
/// </summary>
internal sealed class LoopbackAgentHost : IAsyncDisposable
{
    public const string Token = "loopback-token-0123456789abcdef-0123";

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _cts = new();
    private readonly List<Task> _sessions = new();
    private Task? _acceptLoop;

    public required AgentOptions Options { get; init; }
    public required ScreenCaptureBroadcaster Broadcaster { get; init; }
    public required IMouseInjector Mouse { get; init; }
    public required FakePlatform Platform { get; init; }
    public RecordingKeyboard Keyboard { get; } = new();
    public FakeClipboard Clipboard { get; } = new();
    private IKeyboardInjector? _keyboardOverride;
    private IClipboardService? _clipboardOverride;
    private IMonitorProvider? _monitorsOverride;
    private IDesktopPlatformService? _platformOverride;
    public required string Root { get; init; }
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>Số kết nối mở đầu bằng TLS ClientHello (0x16) / bằng giao thức thường (không mã hoá).</summary>
    public int TlsConnections, PlaintextConnections;

    public static async Task<LoopbackAgentHost> StartAsync(
        Action<AgentOptions>? configure = null,
        IMouseInjector? mouse = null,
        IFrameEncoder? encoder = null,
        IScreenCapturer? capturer = null,
        IKeyboardInjector? keyboard = null,
        IClipboardService? clipboard = null,
        IMonitorProvider? monitors = null,
        IDesktopPlatformService? platformOverride = null)
    {
        var root = Path.Combine(Path.GetTempPath(), "ipgs-loopback-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var options = new AgentOptions
        {
            Token = Token,
            AllowedClientIPs = ["127.0.0.1"],
            TargetFps = 30,
            SkipUnchangedFrames = false,
            CpuAdaptive = false,
            EnableDesktopIntegration = true,
            EnableFileTransfer = true,
            TransferDir = Path.Combine(root, "transfer"),
            TlsCertPath = Path.Combine(root, "agent-tls.pfx"),
        };
        configure?.Invoke(options);

        var platform = new FakePlatform();
        var effectivePlatform = platformOverride ?? platform;
        var broadcaster = new ScreenCaptureBroadcaster(capturer ?? new FakeCapturer(), encoder ?? new FreshArrayEncoder(), effectivePlatform,
            Microsoft.Extensions.Options.Options.Create(options), NullLogger<ScreenCaptureBroadcaster>.Instance);
        await broadcaster.StartAsync(CancellationToken.None);

        var host = new LoopbackAgentHost
        {
            Options = options,
            Broadcaster = broadcaster,
            Mouse = mouse ?? new RecordingMouse(),
            Platform = platform,
            Root = root,
            _keyboardOverride = keyboard,
            _clipboardOverride = clipboard,
            _monitorsOverride = monitors,
            _platformOverride = platformOverride,
        };
        host._listener.Start();
        host._acceptLoop = host.AcceptLoopAsync();
        return host;
    }

    private async Task AcceptLoopAsync()
    {
        var wrapped = Microsoft.Extensions.Options.Options.Create(Options);
        var auth = new AuthManager(wrapped, NullLogger<AuthManager>.Instance);
        var effectiveKeyboard = _keyboardOverride ?? Keyboard;
        var effectiveClipboard = _clipboardOverride ?? Clipboard;
        var effectiveMonitors = _monitorsOverride ?? new TwoMonitors();
        var effectivePlatform = _platformOverride ?? Platform;
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var tcp = await _listener.AcceptTcpClientAsync(_cts.Token);
                var session = new ClientSession(Guid.NewGuid().ToString("N"), tcp, "127.0.0.1", Broadcaster, Mouse, effectiveKeyboard,
                    effectiveClipboard, effectiveMonitors, effectivePlatform, auth, wrapped, NullLogger.Instance);
                lock (_sessions) _sessions.Add(Task.Run(async () =>
                {
                    await CountFirstByteAsync(tcp);
                    await session.RunAsync(_cts.Token);
                }));
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
    }

    /// <summary>Nhìn trước (peek, không tiêu thụ) byte đầu để biết client dùng TLS hay TCP thường — ClientSession vẫn đọc lại được.</summary>
    private async Task CountFirstByteAsync(TcpClient tcp)
    {
        try
        {
            using var t = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            t.CancelAfter(3000);
            var b = new byte[1];
            if (await tcp.Client.ReceiveAsync(b, SocketFlags.Peek, t.Token) == 1)
            {
                if (b[0] == 0x16) Interlocked.Increment(ref TlsConnections);
                else Interlocked.Increment(ref PlaintextConnections);
            }
        }
        catch { /* client im lặng / đã đóng — không đếm */ }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();
        Task[] all;
        lock (_sessions) all = _sessions.ToArray();
        try { await Task.WhenAll(all).WaitAsync(TimeSpan.FromSeconds(5)); } catch { /* ignore */ }
        await Broadcaster.StopAsync(CancellationToken.None);
        try { Directory.Delete(Root, true); } catch { /* ignore */ }
    }
}

internal static class Wait
{
    public static async Task<bool> UntilAsync(Func<bool> cond, int timeoutMs = 5000)
    {
        var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!cond())
        {
            if (DateTime.UtcNow > until) return false;
            await Task.Delay(20);
        }
        return true;
    }

    public static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "IPGS.RemoteControl.sln")))
            dir = Directory.GetParent(dir)?.FullName;
        return dir ?? throw new InvalidOperationException("Không tìm thấy thư mục gốc repo (IPGS.RemoteControl.sln)");
    }
}

/// <summary>
/// Nhóm test phụ thuộc thời gian (đo FPS, độ trễ, timeout) hoặc dựng agent phát 30 FPS: chạy TUẦN TỰ, không song song với
/// nhau, để máy bận không làm test trượt oan.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimingSensitive
{
    public const string Name = "TimingSensitive";
}
