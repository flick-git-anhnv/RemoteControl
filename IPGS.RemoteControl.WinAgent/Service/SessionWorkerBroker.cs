using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using static IPGS.RemoteControl.WinAgent.Native.NativeMethods;

namespace IPGS.RemoteControl.WinAgent.Service;

internal enum WorkerAction
{
    None,
    Start,
    RespawnCrashed,
    SwitchSession
}

/// <summary>
/// Windows Service Broker (chạy dưới quyền <c>LocalSystem</c> ở Session 0):
/// theo dõi Console Session đang hiển thị trên màn hình thật (<c>WTSGetActiveConsoleSessionId</c>)
/// và tự động khởi chạy worker <c>IPGS.RemoteControl.WinAgent.exe</c> vào đúng Session đó với
/// token <c>SYSTEM</c>. Nhờ vậy worker vừa chụp/điều khiển được cả Lock Screen, UAC Secure Desktop
/// (<c>Winlogon</c>), vừa không bị UIPI chặn khi nhấn Yes/No trên hộp thoại UAC.
/// </summary>
internal sealed class SessionWorkerBroker : BackgroundService
{
    public const uint InvalidSessionId = 0xFFFFFFFF;
    private const int PollIntervalMs = 500;
    private const int RespawnDelayMs = 1_000;

    private readonly ILogger<SessionWorkerBroker> _logger;
    private readonly string? _workerLogPath;
    private Process? _worker;
    private uint _workerSessionId = InvalidSessionId;

    public SessionWorkerBroker(ILogger<SessionWorkerBroker> logger, string? workerLogPath)
    {
        _logger = logger;
        _workerLogPath = workerLogPath;
    }

    internal static WorkerAction DecideAction(
        bool hasWorker,
        bool workerExited,
        uint workerSessionId,
        uint activeConsoleSessionId)
    {
        if (activeConsoleSessionId == InvalidSessionId)
            return WorkerAction.None;

        if (!hasWorker)
            return WorkerAction.Start;

        if (workerExited)
            return WorkerAction.RespawnCrashed;

        if (workerSessionId != activeConsoleSessionId)
            return WorkerAction.SwitchSession;

        return WorkerAction.None;
    }

    internal static string BuildWorkerCommandLine(string exePath, string? logPath)
    {
        var cmd = $"\"{exePath}\" --hide-console";
        if (!string.IsNullOrWhiteSpace(logPath))
            cmd += $" --log \"{logPath}\"";
        return cmd;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("KztekWinAgent Service Broker đã khởi động (PID {Pid})", Environment.ProcessId);
        KillOrphanWorkers();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                uint activeSession = WTSGetActiveConsoleSessionId();
                bool hasWorker = _worker is not null;
                bool workerExited = _worker is { HasExited: true };

                switch (DecideAction(hasWorker, workerExited, _workerSessionId, activeSession))
                {
                    case WorkerAction.SwitchSession:
                        _logger.LogInformation(
                            "Console session đổi ({Old} → {New}) — khởi động lại worker trong session mới",
                            _workerSessionId, activeSession);
                        StopCurrentWorker();
                        SpawnWorkerInSession(activeSession);
                        break;

                    case WorkerAction.RespawnCrashed:
                        _logger.LogWarning("Worker ở session {Session} đã thoát (exit {Code}) — khởi động lại sau 1s",
                            _workerSessionId, SafeExitCode(_worker));
                        StopCurrentWorker();
                        await Task.Delay(RespawnDelayMs, stoppingToken);
                        activeSession = WTSGetActiveConsoleSessionId();
                        if (activeSession != InvalidSessionId)
                            SpawnWorkerInSession(activeSession);
                        break;

                    case WorkerAction.Start:
                        SpawnWorkerInSession(activeSession);
                        break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi trong vòng lặp giám sát SessionWorkerBroker");
                await Task.Delay(RespawnDelayMs, stoppingToken);
            }

            try
            {
                await Task.Delay(PollIntervalMs, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        StopCurrentWorker();
        _logger.LogInformation("KztekWinAgent Service Broker đã dừng.");
    }

    private void SpawnWorkerInSession(uint sessionId)
    {
        string exePath = Environment.ProcessPath
            ?? Path.Combine(AppContext.BaseDirectory, "IPGS.RemoteControl.WinAgent.exe");

        IntPtr hToken = IntPtr.Zero;
        IntPtr hDupToken = IntPtr.Zero;

        try
        {
            if (!OpenProcessToken(GetCurrentProcess(),
                    TOKEN_DUPLICATE | TOKEN_QUERY | TOKEN_ASSIGN_PRIMARY | TOKEN_ADJUST_SESSIONID,
                    out hToken))
            {
                throw new InvalidOperationException($"OpenProcessToken thất bại (Win32 {Marshal.GetLastWin32Error()})");
            }

            var sa = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>() };
            if (!DuplicateTokenEx(hToken, MAXIMUM_ALLOWED, ref sa, 2 /* SecurityImpersonation */, 1 /* TokenPrimary */, out hDupToken))
            {
                throw new InvalidOperationException($"DuplicateTokenEx thất bại (Win32 {Marshal.GetLastWin32Error()})");
            }

            uint targetSession = sessionId;
            if (!SetTokenInformation(hDupToken, TokenSessionId, ref targetSession, sizeof(uint)))
            {
                throw new InvalidOperationException($"SetTokenInformation(TokenSessionId={sessionId}) thất bại (Win32 {Marshal.GetLastWin32Error()})");
            }

            var si = new STARTUPINFOW
            {
                cb = Marshal.SizeOf<STARTUPINFOW>(),
                lpDesktop = @"winsta0\default"
            };

            string cmdLine = BuildWorkerCommandLine(exePath, _workerLogPath);
            string? workDir = Path.GetDirectoryName(exePath);

            if (!CreateProcessAsUserW(
                    hDupToken,
                    exePath,
                    cmdLine,
                    ref sa,
                    ref sa,
                    bInheritHandles: false,
                    dwCreationFlags: CREATE_NO_WINDOW,
                    lpEnvironment: IntPtr.Zero,
                    lpCurrentDirectory: workDir,
                    ref si,
                    out var pi))
            {
                throw new InvalidOperationException($"CreateProcessAsUserW(session={sessionId}) thất bại (Win32 {Marshal.GetLastWin32Error()})");
            }

            CloseHandle(pi.hThread);
            CloseHandle(pi.hProcess);

            _worker = Process.GetProcessById((int)pi.dwProcessId);
            _workerSessionId = sessionId;
            _logger.LogInformation("Đã khởi chạy WinAgent worker PID {Pid} trong session {Session} (quyền SYSTEM)",
                pi.dwProcessId, sessionId);
        }
        finally
        {
            if (hDupToken != IntPtr.Zero) CloseHandle(hDupToken);
            if (hToken != IntPtr.Zero) CloseHandle(hToken);
        }
    }

    private void StopCurrentWorker()
    {
        var p = _worker;
        _worker = null;
        _workerSessionId = InvalidSessionId;
        if (p is null) return;

        try
        {
            if (!p.HasExited)
            {
                p.Kill(entireProcessTree: true);
                p.WaitForExit(3000);
            }
        }
        catch { /* ignore */ }
        finally
        {
            p.Dispose();
        }
    }

    private void KillOrphanWorkers()
    {
        int myPid = Environment.ProcessId;
        string myName = Path.GetFileNameWithoutExtension(Environment.ProcessPath) ?? "IPGS.RemoteControl.WinAgent";
        foreach (var proc in Process.GetProcessesByName(myName))
        {
            try
            {
                if (proc.Id != myPid)
                {
                    _logger.LogInformation("Dọn worker cũ PID {Pid} trước khi khởi chạy từ service", proc.Id);
                    proc.Kill(entireProcessTree: true);
                    proc.WaitForExit(2000);
                }
            }
            catch { /* ignore */ }
            finally
            {
                proc.Dispose();
            }
        }
    }

    private static int SafeExitCode(Process? p)
    {
        try { return p?.ExitCode ?? -1; } catch { return -1; }
    }
}
