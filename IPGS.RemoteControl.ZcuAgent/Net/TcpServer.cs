using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using IPGS.RemoteControl.ZcuAgent.Auth;
using IPGS.RemoteControl.ZcuAgent.Capture;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IPGS.RemoteControl.ZcuAgent.Net;

/// <summary>
/// Listens on TCP port <see cref="AgentOptions.Port"/> and manages active
/// client sessions concurrently (up to <see cref="AgentOptions.MaxConcurrentClients"/>).
/// Enforces IP whitelist before reading any data (TDD §8.2).
/// All connected clients share video frames from <see cref="IScreenCaptureBroadcaster"/>.
/// </summary>
internal sealed class TcpServer : IDisposable
{
    private readonly ILogger<TcpServer>          _logger;
    private readonly AgentOptions                _options;
    private readonly IScreenCaptureBroadcaster   _broadcaster;
    private readonly IMouseInjector              _injector;
    private readonly IKeyboardInjector           _keyboard;
    private readonly IClipboardService           _clipboard;
    private readonly IMonitorProvider            _monitorProvider;
    private readonly IDesktopPlatformService     _platform;
    private readonly AuthManager                 _auth;
    private readonly IOptions<AgentOptions>      _optionsWrapper;

    private readonly ConcurrentDictionary<string, ClientSession> _sessions = new();
    private TcpListener? _listener;
    private bool _disposed;

    public int ActiveSessionCount => _sessions.Count;

    public TcpServer(
        IOptions<AgentOptions>    options,
        IScreenCaptureBroadcaster broadcaster,
        IMouseInjector            injector,
        IKeyboardInjector         keyboard,
        IClipboardService         clipboard,
        IMonitorProvider          monitorProvider,
        IDesktopPlatformService   platform,
        AuthManager               auth,
        ILogger<TcpServer>        logger)
    {
        _optionsWrapper = options;
        _options        = options.Value;
        _broadcaster    = broadcaster;
        _injector       = injector;
        _keyboard       = keyboard;
        _clipboard      = clipboard;
        _monitorProvider = monitorProvider;
        _platform       = platform;
        _auth           = auth;
        _logger         = logger;
    }

    /// <summary>
    /// Constructor dùng cho DI ở các host chỉ đăng ký <see cref="ScreenCaptureBroadcaster"/> cụ thể
    /// (<c>ZcuAgent</c>, <c>WinAgent</c>) hoặc chỉ đăng ký <see cref="IScreenCaptureBroadcaster"/> (<c>ArmDrmAgent</c>).
    /// </summary>
    public TcpServer(
        IOptions<AgentOptions>     options,
        IMouseInjector             injector,
        IKeyboardInjector          keyboard,
        IClipboardService          clipboard,
        IMonitorProvider           monitorProvider,
        IDesktopPlatformService    platform,
        AuthManager                auth,
        ILogger<TcpServer>         logger,
        IScreenCaptureBroadcaster? broadcaster = null,
        ScreenCaptureBroadcaster?  concreteBroadcaster = null)
        : this(
            options,
            broadcaster ?? concreteBroadcaster ?? throw new InvalidOperationException(
                "IScreenCaptureBroadcaster or ScreenCaptureBroadcaster must be registered in DI."),
            injector,
            keyboard,
            clipboard,
            monitorProvider,
            platform,
            auth,
            logger)
    {
    }

    // ── Entry point ───────────────────────────────────────────────────────

    /// <summary>
    /// Accept and serve clients concurrently until <paramref name="ct"/> is cancelled.
    /// Rejects connections exceeding MaxConcurrentClients.
    /// </summary>
    public async Task RunAsync(CancellationToken ct)
    {
        var effectiveMax = _options.EffectiveMaxConcurrentClients;
        var maxDisplay = effectiveMax == 0 ? "Unlimited" : effectiveMax.ToString();

        _listener = new TcpListener(IPAddress.Any, _options.Port);
        _listener.Start();
        _logger.LogInformation("TcpServer: listening on port {Port} (max clients: {Max})",
            _options.Port, maxDisplay);

        try
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                var remoteEndpoint = client.Client.RemoteEndPoint as IPEndPoint;
                var remoteIp = remoteEndpoint?.Address.ToString() ?? "unknown";

                // IP whitelist check (TDD §8.2) — close socket before reading anything
                if (!_auth.IsIpAllowed(remoteIp))
                {
                    _logger.LogWarning("TcpServer: connection from {IP} rejected by whitelist", remoteIp);
                    client.Close();
                    continue;
                }

                if (_auth.IsBanned(remoteIp))
                {
                    _logger.LogWarning("TcpServer: connection from {IP} rejected — temporarily banned", remoteIp);
                    client.Close();
                    continue;
                }

                // MaxConcurrentClients check (0 = Unlimited, không giới hạn)
                if (effectiveMax > 0 && _sessions.Count >= effectiveMax)
                {
                    _logger.LogWarning("TcpServer: connection from {IP} rejected — max concurrent sessions ({Max}) reached",
                        remoteIp, effectiveMax);
                    client.Close();
                    continue;
                }

                // Socket tuning: NoDelay triệt tiêu trễ Nagle 40ms, buffer 256KB cho video stream (F-ROUND4-2)
                client.NoDelay = true;
                client.SendBufferSize = 256 * 1024;
                client.ReceiveBufferSize = 64 * 1024;
                client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);

                var sessionId = Guid.NewGuid().ToString("N");
                var session = new ClientSession(
                    sessionId, client, remoteIp,
                    _broadcaster, _injector, _keyboard,
                    _clipboard, _monitorProvider, _platform,
                    _auth, _optionsWrapper, _logger);

                _sessions[sessionId] = session;
                _logger.LogInformation("TcpServer: accepted connection from {IP} (session {SessionId}, active {Count}/{Max})",
                    remoteIp, sessionId, _sessions.Count, maxDisplay);

                // Run session non-blocking so AcceptTcpClientAsync continues accepting other clients
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await session.RunAsync(ct);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogError(ex, "TcpServer: session {SessionId} from {IP} ended with error", sessionId, remoteIp);
                    }
                    finally
                    {
                        _sessions.TryRemove(sessionId, out _);
                        _logger.LogInformation("TcpServer: session {SessionId} from {IP} ended (remaining {Count}/{Max})",
                            sessionId, remoteIp, _sessions.Count, _options.MaxConcurrentClients);
                    }
                }, ct);
            }
        }
        finally
        {
            _listener.Stop();
            _logger.LogInformation("TcpServer: stopped");
        }
    }

    // ── IDisposable ───────────────────────────────────────────────────────

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _listener?.Stop();
    }
}
