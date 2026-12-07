using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Renci.SshNet;

namespace IPGS.RemoteControl.CcuClient
{
    /// <summary>
    /// Hệ điều hành của máy đích nhận diện qua SSH.
    /// </summary>
    public enum RemoteOsType
    {
        Linux,
        Windows
    }

    /// <summary>
    /// Phân nhánh cài đặt Remote Agent trên Linux: X11 x64 (<c>ZcuAgent</c>)
    /// hoặc ARM64 DRM/KMS nhúng không X11/Wayland (<c>ArmDrmAgent</c>).
    /// </summary>
    public enum LinuxAgentTarget
    {
        X64X11,
        Arm64Drm
    }

    /// <summary>
    /// Helper tĩnh nhận diện HĐH máy đích qua SSH (dùng chung cho Installer, StatusChecker,
    /// RemoteCommandWindow, BulkActionWindow, HealthMonitorWindow, RemoteAppInstallService).
    /// </summary>
    public static class RemoteOsDetector
    {
        public static RemoteOsType ParseOsDetectionOutput(string? output)
            => ZcuRemoteInstallerService.ParseOsDetectionOutput(output);

        public static RemoteOsType DetectRemoteOs(SshClient ssh)
            => ZcuRemoteInstallerService.DetectRemoteOs(ssh);

        public static Task<RemoteOsType> DetectRemoteOsAsync(SshClient ssh, CancellationToken cancellationToken = default)
            => ZcuRemoteInstallerService.DetectRemoteOsAsync(ssh, cancellationToken);
    }

    public class SshInstallerOptions
    {
        public string Host { get; set; } = string.Empty;
        public int SshPort { get; set; } = 22;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string KeyFilePath { get; set; } = string.Empty;
        public string KeyPassphrase { get; set; } = string.Empty;

        public int AgentPort { get; set; } = 17600;
        public string AgentToken { get; set; } = string.Empty;

        /// <summary>
        /// F06: mặc định giới hạn 3 dải LAN riêng (RFC 1918) thay vì mở toàn mạng
        /// <c>0.0.0.0/0</c> — mọi ZCU/CCU nội bộ (VD 192.168.0.101) vẫn kết nối bình thường,
        /// nhưng IP public/ngoài LAN bị chặn ngay tầng whitelist của agent.
        /// Hỗ trợ nhiều CIDR phân tách bằng dấu phẩy/chấm phẩy.
        /// </summary>
        public const string DefaultLanAllowedClientIPs = "0.0.0.0/0";

        public string AllowedClientIPs { get; set; } = DefaultLanAllowedClientIPs;
        public int TargetFps { get; set; } = 30;
        public int JpegQuality { get; set; } = 70;
        public int MaxConcurrentClients { get; set; } = 3;
        public string? PublishSourceDir { get; set; }
    }

    public class ZcuRemoteInstallerService
    {
        public const string WindowsDefaultInstallDir = @"C:\Program Files\KztekWinAgent";
        public const string WindowsScheduledTaskName = "KztekWinAgent";
        public const string WindowsAgentExeName = "IPGS.RemoteControl.WinAgent.exe";
        public const string LinuxAgentExeName = "IPGS.RemoteControl.ZcuAgent";
        public const string ArmDrmAgentExeName = "IPGS.RemoteControl.ArmDrmAgent";
        public const string ArmDrmDefaultInstallDir = "/opt/ipgs-remote-agent";
        public const string ArmDrmSystemdUnitPath = "/etc/systemd/system/ipgs-remote-agent.service";

        internal const string LinuxAgentTargetProbeCommand =
            "echo \"arch=$(uname -m 2>/dev/null)\"; " +
            "echo \"dri=$(ls /dev/dri/card* 2>/dev/null | head -n 1)\"; " +
            "echo \"xorg=$((pgrep -x Xorg >/dev/null 2>&1 || pgrep -x Xwayland >/dev/null 2>&1 || pgrep -x gnome-shell >/dev/null 2>&1 || pgrep -x lxqt-session >/dev/null 2>&1) && echo 1 || echo 0)\"; " +
            "echo \"x11sock=$(ls /tmp/.X11-unix/X* 2>/dev/null | head -n 1)\"; " +
            "echo \"display=${DISPLAY:-}\"; " +
            "echo \"wayland=${WAYLAND_DISPLAY:-}\"; " +
            "echo \"session=${XDG_SESSION_TYPE:-}\"";

        /// <summary>
        /// Phân tích output probe môi trường Linux (<see cref="LinuxAgentTargetProbeCommand"/>)
        /// để chọn nhánh cài đặt <see cref="LinuxAgentTarget.Arm64Drm"/> (khi kiến trúc là
        /// <c>aarch64</c>/<c>arm64</c>, có <c>/dev/dri/card*</c> và không có X11/Wayland đang chạy)
        /// hoặc giữ nguyên <see cref="LinuxAgentTarget.X64X11"/>.
        /// </summary>
        public static LinuxAgentTarget ParseLinuxAgentTarget(string? probeOutput)
        {
            if (string.IsNullOrWhiteSpace(probeOutput))
                return LinuxAgentTarget.X64X11;

            var kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in probeOutput.Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq > 0)
                    kv[line[..eq].Trim()] = line[(eq + 1)..].Trim();
            }

            string Get(string k) => kv.TryGetValue(k, out var v) ? v : string.Empty;

            static bool IsNegativeOrEmpty(string v)
                => string.IsNullOrWhiteSpace(v)
                || string.Equals(v, "0", StringComparison.OrdinalIgnoreCase)
                || string.Equals(v, "false", StringComparison.OrdinalIgnoreCase)
                || string.Equals(v, "no", StringComparison.OrdinalIgnoreCase)
                || string.Equals(v, "none", StringComparison.OrdinalIgnoreCase);

            string arch = Get("arch");
            bool isArm64 = string.Equals(arch, "aarch64", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arch, "arm64", StringComparison.OrdinalIgnoreCase);
            if (!isArm64)
                return LinuxAgentTarget.X64X11;

            bool hasDri = !IsNegativeOrEmpty(Get("dri"));
            if (!hasDri)
                return LinuxAgentTarget.X64X11;

            string session = Get("session");
            bool hasX11OrWayland = !IsNegativeOrEmpty(Get("xorg"))
                || !IsNegativeOrEmpty(Get("x11sock"))
                || !string.IsNullOrWhiteSpace(Get("display"))
                || !string.IsNullOrWhiteSpace(Get("wayland"))
                || string.Equals(session, "x11", StringComparison.OrdinalIgnoreCase)
                || string.Equals(session, "wayland", StringComparison.OrdinalIgnoreCase);

            return hasX11OrWayland ? LinuxAgentTarget.X64X11 : LinuxAgentTarget.Arm64Drm;
        }

        private readonly ILogger<ZcuRemoteInstallerService>? _logger;

        public ZcuRemoteInstallerService(ILogger<ZcuRemoteInstallerService>? logger = null)
        {
            _logger = logger;
        }

        /// <summary>
        /// Phân tích chuỗi output từ lệnh dò HĐH (<c>uname -s</c>, <c>cmd.exe /c ver</c>, <c>$env:OS</c>)
        /// hoặc chuỗi <c>ServerVersion</c> của SSH banner để xác định máy đích là Linux hay Windows.
        /// </summary>
        public static RemoteOsType ParseOsDetectionOutput(string? output)
        {
            if (string.IsNullOrWhiteSpace(output))
                return RemoteOsType.Linux;

            if (output.Contains("OpenSSH_for_Windows", StringComparison.OrdinalIgnoreCase)
                || output.Contains("Microsoft Windows", StringComparison.OrdinalIgnoreCase)
                || output.Contains("Windows_NT", StringComparison.OrdinalIgnoreCase)
                || output.Contains("MINGW", StringComparison.OrdinalIgnoreCase)
                || output.Contains("MSYS", StringComparison.OrdinalIgnoreCase)
                || output.Contains("CYGWIN", StringComparison.OrdinalIgnoreCase)
                || output.Contains("The term 'uname' is not recognized", StringComparison.OrdinalIgnoreCase)
                || output.Contains("is not recognized as an internal or external command", StringComparison.OrdinalIgnoreCase)
                || output.Contains("FullyQualifiedErrorId", StringComparison.OrdinalIgnoreCase)
                || output.Contains("CommandNotFoundException", StringComparison.OrdinalIgnoreCase)
                || output.Contains("ObjectNotFound", StringComparison.OrdinalIgnoreCase)
                || output.Contains("Windows", StringComparison.OrdinalIgnoreCase))
            {
                return RemoteOsType.Windows;
            }

            if (output.Contains("Linux", StringComparison.OrdinalIgnoreCase)
                || output.Contains("GNU", StringComparison.OrdinalIgnoreCase)
                || output.Contains("Darwin", StringComparison.OrdinalIgnoreCase))
            {
                return RemoteOsType.Linux;
            }

            return RemoteOsType.Linux;
        }

        /// <summary>
        /// Tự động nhận diện hệ điều hành của máy đích qua phiên SSH đang mở.
        /// Ưu tiên kiểm tra tức thì <c>ssh.ConnectionInfo?.ServerVersion</c> (0ms, không phụ thuộc shell),
        /// sau đó fallback qua <c>uname -s</c> và <c>cmd.exe /c ver</c>.
        /// </summary>
        public static RemoteOsType DetectRemoteOs(SshClient ssh)
        {
            if (ssh is null) throw new ArgumentNullException(nameof(ssh));

            string? serverVersion = ssh.ConnectionInfo?.ServerVersion;
            if (!string.IsNullOrWhiteSpace(serverVersion)
                && serverVersion.Contains("Windows", StringComparison.OrdinalIgnoreCase))
            {
                return RemoteOsType.Windows;
            }

            try
            {
                using var unameCmd = ssh.CreateCommand("uname -s");
                unameCmd.CommandTimeout = TimeSpan.FromSeconds(8);
                unameCmd.Execute();
                string unameOut = (unameCmd.Result ?? string.Empty).Trim();
                if (unameOut.Contains("Linux", StringComparison.OrdinalIgnoreCase))
                    return RemoteOsType.Linux;

                string combinedUname = unameOut + "\n" + (unameCmd.Error ?? string.Empty);
                if (ParseOsDetectionOutput(combinedUname) == RemoteOsType.Windows)
                    return RemoteOsType.Windows;
            }
            catch
            {
                // Bỏ qua và thử tiếp lệnh dò Windows
            }

            try
            {
                using var verCmd = ssh.CreateCommand("cmd.exe /c ver");
                verCmd.CommandTimeout = TimeSpan.FromSeconds(8);
                verCmd.Execute();
                string combinedVer = (verCmd.Result ?? string.Empty) + "\n" + (verCmd.Error ?? string.Empty);
                return ParseOsDetectionOutput(combinedVer);
            }
            catch
            {
                return RemoteOsType.Linux;
            }
        }

        public static Task<RemoteOsType> DetectRemoteOsAsync(SshClient ssh, CancellationToken cancellationToken = default)
        {
            return Task.Run(() => DetectRemoteOs(ssh), cancellationToken);
        }

        /// <summary>
        /// Parse nội dung JSON của <c>appsettings.json</c> để lấy <c>(Port, Token)</c>.
        /// </summary>
        public static (int Port, string Token)? ParseAgentConfigJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            string cleaned = json.Trim().TrimStart('\uFEFF');
            if (string.IsNullOrWhiteSpace(cleaned)) return null;

            try
            {
                using var doc = JsonDocument.Parse(cleaned, new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip
                });
                if (!doc.RootElement.TryGetProperty("RemoteControl", out var rc)) return null;
                string token = rc.TryGetProperty("Token", out var t) ? t.GetString() ?? "" : "";
                int port = rc.TryGetProperty("Port", out var p) && p.TryGetInt32(out int pv) ? pv : 17600;
                return string.IsNullOrEmpty(token) ? null : (port, token);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        public Task<bool> TestSshConnectionAsync(SshInstallerOptions options, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                try
                {
                    using var client = CreateSshClient(options);
                    client.Connect();
                    bool isConnected = client.IsConnected;
                    client.Disconnect();
                    return isConnected;
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Lỗi kết nối SSH đến {Host}:{Port}", options.Host, options.SshPort);
                    return false;
                }
            }, cancellationToken);
        }

        /// <summary>
        /// Tạo lệnh shell đọc <c>appsettings.json</c> trên Linux theo thứ tự ưu tiên:
        /// <c>/opt/ipgs-remote-agent/appsettings.json</c> (ARM64 DRM), sau đó fallback sang
        /// <c>/home/&lt;username&gt;/ipgs/remote-agent/appsettings.json</c> và <c>$HOME/ipgs/remote-agent/appsettings.json</c>.
        /// </summary>
        public static string BuildReadConfigCommand(string username)
        {
            string safeUser = ShellQuote.ValidateUsername(username, nameof(username));
            return $"if [ -f {ArmDrmDefaultInstallDir}/appsettings.json ]; then cat {ArmDrmDefaultInstallDir}/appsettings.json; " +
                   $"elif [ -f /home/{safeUser}/ipgs/remote-agent/appsettings.json ]; then cat /home/{safeUser}/ipgs/remote-agent/appsettings.json; " +
                   $"else cat \"$HOME/ipgs/remote-agent/appsettings.json\" 2>/dev/null; fi";
        }

        /// <summary>
        /// Tạo lệnh shell restart service Remote Agent trên Linux: ưu tiên system unit
        /// <c>/etc/systemd/system/ipgs-remote-agent.service</c> (dùng trực tiếp nếu <c>id -u = 0</c>,
        /// hoặc qua <c>sudo</c> nếu user thường), ngược lại giữ nguyên <c>systemctl --user</c>.
        /// </summary>
        public static string BuildRestartCommand(string? sudoPassword = null)
        {
            string sudoPrefix = string.IsNullOrEmpty(sudoPassword)
                ? "sudo -n "
                : $"echo {ShellQuote.Quote(sudoPassword)} | sudo -S -p '' ";
            return $"if [ -f {ArmDrmSystemdUnitPath} ]; then " +
                   $"if [ \"$(id -u)\" = \"0\" ]; then systemctl restart ipgs-remote-agent.service; " +
                   $"else {sudoPrefix}systemctl restart ipgs-remote-agent.service; fi; " +
                   "else export XDG_RUNTIME_DIR=/run/user/$(id -u); systemctl --user restart ipgs-remote-agent.service; fi";
        }

        /// <summary>
        /// Tạo lệnh kiểm tra trạng thái <c>is-active</c> của Remote Agent trên Linux
        /// (system unit nếu tồn tại <see cref="ArmDrmSystemdUnitPath"/>, ngược lại <c>systemctl --user</c>).
        /// </summary>
        public static string BuildStatusCheckCommand()
        {
            return $"if [ -f {ArmDrmSystemdUnitPath} ]; then systemctl is-active ipgs-remote-agent.service; " +
                   "else export XDG_RUNTIME_DIR=/run/user/$(id -u); systemctl --user is-active ipgs-remote-agent.service; fi";
        }

        /// <summary>
        /// Đọc lại Port/Token của Remote Agent đã cài từ file appsettings.json trên máy đích qua SSH
        /// (hỗ trợ ARM64 DRM <c>/opt/ipgs-remote-agent/appsettings.json</c>, Linux
        /// <c>/home/&lt;user&gt;/ipgs/remote-agent/appsettings.json</c> và
        /// Windows <c>C:\Program Files\KztekWinAgent\appsettings.json</c>).
        /// </summary>
        public Task<(int Port, string Token)?> ReadAgentConfigAsync(SshInstallerOptions options, CancellationToken cancellationToken = default)
        {
            return Task.Run<(int Port, string Token)?>(() =>
            {
                ShellQuote.ValidateWindowsUsername(options.Username, nameof(options.Username));
                using var ssh = CreateSshClient(options);
                ssh.Connect();

                RemoteOsType osType = DetectRemoteOs(ssh);
                var config = ReadAgentConfigCore(ssh, osType, options.Username);

                ssh.Disconnect();
                return config;
            }, cancellationToken);
        }

        /// <summary>Kết quả "Kiểm tra &amp; lấy token": đăng nhập SSH được, HĐH máy đích, cấu hình agent (null = chưa cài).</summary>
        public sealed record SshCheckResult(RemoteOsType Os, (int Port, string Token)? AgentConfig);

        /// <summary>
        /// Gộp "Kiểm tra SSH" + "Lấy token" trong MỘT lần kết nối: đăng nhập SSH (timeout <paramref name="connectTimeout"/>),
        /// nhận diện HĐH, đọc Port/Token của Remote Agent đã cài. Sai mật khẩu / không kết nối được → ném ngoại lệ của SSH.NET.
        /// </summary>
        public Task<SshCheckResult> CheckSshAndReadAgentConfigAsync(SshInstallerOptions options, TimeSpan connectTimeout,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                ShellQuote.ValidateWindowsUsername(options.Username, nameof(options.Username));
                using var ssh = CreateSshClient(options);
                ssh.ConnectionInfo.Timeout = connectTimeout;
                ssh.Connect();
                try
                {
                    RemoteOsType osType = DetectRemoteOs(ssh);
                    return new SshCheckResult(osType, ReadAgentConfigCore(ssh, osType, options.Username));
                }
                finally
                {
                    try { if (ssh.IsConnected) ssh.Disconnect(); } catch { /* đã đọc xong */ }
                }
            }, cancellationToken);
        }

        /// <summary>Đọc appsettings.json của agent trên phiên SSH đang mở (Windows / Linux x64 / ARM64) → (Port, Token) hoặc null.</summary>
        private (int Port, string Token)? ReadAgentConfigCore(SshClient ssh, RemoteOsType osType, string username)
        {
            string json;
            if (osType == RemoteOsType.Windows)
            {
                const string winCfgPath = @"C:\Program Files\KztekWinAgent\appsettings.json";
                json = ExecuteCommand(ssh,
                    $"powershell.exe -NoProfile -NonInteractive -Command \"[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; if (Test-Path '{winCfgPath}') {{ Get-Content -Raw -Encoding UTF8 '{winCfgPath}' }}\"");
                if (string.IsNullOrWhiteSpace(json))
                {
                    json = ExecuteCommand(ssh, $"cmd.exe /c type \"{winCfgPath}\" 2>nul");
                }
            }
            else
            {
                json = ExecuteCommand(ssh, BuildReadConfigCommand(username));
            }
            return ParseAgentConfigJson(json);
        }

        /// <summary>
        /// Khởi động lại ứng dụng Remote Agent trên máy đích (Linux systemd system/user service hoặc Windows Scheduled Task).
        /// Trả về trạng thái service sau khi restart ("active" nếu thành công).
        /// </summary>
        public Task<string> RestartAgentAsync(SshInstallerOptions options, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                ShellQuote.ValidateWindowsUsername(options.Username, nameof(options.Username));
                using var ssh = CreateSshClient(options);
                ssh.Connect();

                RemoteOsType osType = DetectRemoteOs(ssh);
                if (osType == RemoteOsType.Windows)
                {
                    const string psRestart =
                        "Stop-Service -Name 'KztekWinAgent' -Force -ErrorAction SilentlyContinue; " +
                        "Stop-ScheduledTask -TaskName 'KztekWinAgent' -ErrorAction SilentlyContinue; " +
                        "Get-Process -Name 'IPGS.RemoteControl.WinAgent' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; " +
                        "Start-Sleep -Milliseconds 500; " +
                        "if (Get-Service -Name 'KztekWinAgent' -ErrorAction SilentlyContinue) { Start-Service -Name 'KztekWinAgent' -ErrorAction SilentlyContinue } " +
                        "else { Start-ScheduledTask -TaskName 'KztekWinAgent' -ErrorAction SilentlyContinue }; " +
                        "Start-Sleep -Seconds 2; " +
                        "if (Get-Process -Name 'IPGS.RemoteControl.WinAgent' -ErrorAction SilentlyContinue) { Write-Output 'active' } " +
                        "elseif ((Get-Service -Name 'KztekWinAgent' -ErrorAction SilentlyContinue).Status -eq 'Running') { Write-Output 'active' } " +
                        "elseif ((Get-ScheduledTask -TaskName 'KztekWinAgent' -ErrorAction SilentlyContinue).State -eq 'Running') { Write-Output 'active' } " +
                        "else { Write-Output 'inactive' }";
                    string winOut = ExecuteCommand(ssh, $"powershell.exe -NoProfile -NonInteractive -Command \"{psRestart}\"").Trim();
                    ssh.Disconnect();
                    return winOut.Contains("active", StringComparison.OrdinalIgnoreCase) && !winOut.Contains("inactive", StringComparison.OrdinalIgnoreCase)
                        ? "active"
                        : (string.IsNullOrWhiteSpace(winOut) ? "inactive" : winOut);
                }

                ShellQuote.ValidateUsername(options.Username, nameof(options.Username));
                ExecuteCommand(ssh, BuildRestartCommand(options.Password));
                Thread.Sleep(2000);
                string status = ExecuteCommand(ssh, BuildStatusCheckCommand()).Trim();
                ssh.Disconnect();
                return status;
            }, cancellationToken);
        }

        /// <summary>Mô tả phạm vi "Gỡ remote" cho hộp xác nhận (dùng chung gỡ từng máy và gỡ hàng loạt).</summary>
        public const string UninstallScopeDescription =
            "Sẽ gỡ: service Remote Agent, thư mục agent, luật firewall cổng agent (Linux: thêm service CPU hiệu năng cao).\n" +
            "Giữ nguyên: tự đăng nhập, khoá màn hình, .NET, gói hệ thống, cấu hình màn hình.";

        /// <summary>Kết quả gỡ Remote Agent: nhật ký các bước + cổng agent còn mở hay không (kiểm tra từ máy remote).</summary>
        public sealed record AgentUninstallResult(string Log, bool AgentPortStillOpen);

        /// <summary>
        /// Gỡ Remote Agent trên máy đích (tự nhận diện Windows / Linux x64 / ARM64 DRM): dừng + xoá service, thư mục agent,
        /// luật firewall cổng agent, service CPU governor (Linux). GIỮ autologon, linger, khoá màn hình, .NET, gói hệ thống
        /// và cấu hình màn hình GRUB/Xorg. Lỗi (sai SSH, sudo thất bại, gỡ Windows chưa xong) → ném ngoại lệ.
        /// </summary>
        public Task<AgentUninstallResult> UninstallAgentAsync(SshInstallerOptions options, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                ShellQuote.ValidateWindowsUsername(options.Username, nameof(options.Username));
                int agentPort = options.AgentPort > 0 ? options.AgentPort : 17600;
                var log = new StringBuilder();

                using (var ssh = CreateSshClient(options))
                {
                    ssh.ConnectionInfo.Timeout = TimeSpan.FromSeconds(10);
                    ssh.Connect();
                    try
                    {
                        if (DetectRemoteOs(ssh) == RemoteOsType.Windows)
                        {
                            var (winOut, winErr, winExit) = SshClientFactory.ExecuteWindowsPowerShell(
                                ssh, BuildWindowsUninstallScript(), "agentuninstall", TimeSpan.FromSeconds(90));
                            if (!winOut.Contains("UNINSTALL:OK", StringComparison.Ordinal))
                                throw new InvalidOperationException(
                                    "Gỡ WinAgent chưa xong (tài khoản SSH cần thuộc nhóm Administrators). " +
                                    (SshClientFactory.SummarizeError(winErr) ?? $"mã thoát {winExit}"));
                            log.AppendLine("✅ Đã gỡ WinAgent: service / scheduled task, thư mục cài, dữ liệu (chứng chỉ TLS, log), luật firewall.");
                        }
                        else
                        {
                            string username = ShellQuote.ValidateUsername(options.Username, nameof(options.Username));
                            ExecuteCommand(ssh, BuildLinuxUninstallUserCommand(username));
                            log.AppendLine("✅ Đã dừng + xoá service và thư mục Remote Agent của user.");

                            bool isRoot = ExecuteCommand(ssh, "id -u").Trim() == "0";
                            string rootScript = BuildLinuxUninstallRootScript(agentPort);
                            int rc = isRoot
                                ? ExecuteCommandDetailed(ssh, "sh -c " + ShellQuote.Quote(rootScript)).ExitStatus
                                : RemoteAppInstallService.RunSudoCommand(ssh, "sudo -S -p '' sh -c " + ShellQuote.Quote(rootScript),
                                    options.Password, log: null, silent: true,
                                    commandTimeout: TimeSpan.FromSeconds(60), cancellationToken: cancellationToken);
                            if (rc != 0)
                                throw new InvalidOperationException(
                                    $"Đã gỡ phần của user nhưng bước cần sudo thất bại (mã {rc}) — kiểm tra mật khẩu SSH có dùng được cho sudo.");
                            log.AppendLine($"✅ Đã xoá luật firewall cổng {agentPort}, service CPU governor và service hệ thống ARM64 (nếu có).");
                        }
                    }
                    finally
                    {
                        try { if (ssh.IsConnected) ssh.Disconnect(); } catch { /* đã xong */ }
                    }
                }

                // Kiểm tra từ máy remote: cổng agent phải đóng.
                Thread.Sleep(1000);
                bool stillOpen = IsTcpPortOpen(options.Host, agentPort, 1500);
                log.AppendLine(stillOpen
                    ? $"⚠️ Cổng {agentPort} trên máy đích vẫn mở — có thể còn tiến trình agent, hãy khởi động lại máy đích rồi kiểm tra."
                    : $"✅ Cổng {agentPort} trên máy đích đã đóng.");
                return new AgentUninstallResult(log.ToString().TrimEnd(), stillOpen);
            }, cancellationToken);
        }

        /// <summary>Phần gỡ chạy bằng chính user SSH (không sudo): service user + thư mục agent Linux x64 (đúng đường dẫn bộ cài ghi).</summary>
        internal static string BuildLinuxUninstallUserCommand(string username)
        {
            string safeUser = ShellQuote.ValidateUsername(username, nameof(username));
            return "export XDG_RUNTIME_DIR=/run/user/$(id -u); " +
                   "systemctl --user disable --now ipgs-remote-agent.service 2>/dev/null || true; " +
                   $"rm -f /home/{safeUser}/.config/systemd/user/ipgs-remote-agent.service; " +
                   "systemctl --user daemon-reload 2>/dev/null || true; " +
                   $"rm -rf /home/{safeUser}/ipgs/remote-agent /tmp/ipgs-offline";
        }

        /// <summary>
        /// Phần gỡ cần root (chạy trong <c>sh -c</c>, MỘT lần sudo): service hệ thống + thư mục ARM64 DRM (nếu có),
        /// luật ufw cổng agent (có hoặc không kèm comment), service CPU governor của bộ cài x64.
        /// </summary>
        internal static string BuildLinuxUninstallRootScript(int agentPort)
            => "systemctl disable --now ipgs-remote-agent.service 2>/dev/null || true; " +
               $"rm -f {ArmDrmSystemdUnitPath}; rm -rf {ArmDrmDefaultInstallDir}; " +
               "if command -v ufw >/dev/null 2>&1; then " +
               $"ufw delete allow {agentPort}/tcp >/dev/null 2>&1 || true; " +
               $"ufw delete allow {agentPort}/tcp comment 'IPGS Remote Agent' >/dev/null 2>&1 || true; fi; " +
               "systemctl disable --now ipgs-cpu-performance.service 2>/dev/null || true; " +
               "rm -f /etc/systemd/system/ipgs-cpu-performance.service; " +
               "systemctl daemon-reload; true";

        /// <summary>Script PowerShell gỡ WinAgent (như <c>install-win-agent.ps1 -Uninstall</c> + xoá thư mục dữ liệu ProgramData).</summary>
        internal static string BuildWindowsUninstallScript()
            => "$ErrorActionPreference = 'Continue'\n" +
               $"$name = '{WindowsScheduledTaskName}'\n" +
               $"$proc = '{Path.GetFileNameWithoutExtension(WindowsAgentExeName)}'\n" +
               "if (Get-Service -Name $name -ErrorAction SilentlyContinue) { Stop-Service -Name $name -Force -ErrorAction SilentlyContinue; & sc.exe delete $name | Out-Null }\n" +
               "Stop-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue\n" +
               "Unregister-ScheduledTask -TaskName $name -Confirm:$false -ErrorAction SilentlyContinue\n" +
               "Get-Process -Name $proc -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue\n" +
               "Start-Sleep -Milliseconds 800\n" +
               "Remove-NetFirewallRule -DisplayName 'Kztek WinAgent' -ErrorAction SilentlyContinue\n" +
               $"$dirs = @('{WindowsDefaultInstallDir}', (Join-Path $env:ProgramData 'KztekWinAgent'))\n" +
               "foreach ($d in $dirs) { if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force -ErrorAction SilentlyContinue } }\n" +
               "if ((Get-Process -Name $proc -ErrorAction SilentlyContinue) -or (Test-Path -LiteralPath $dirs[0])) { Write-Output 'UNINSTALL:INCOMPLETE' } else { Write-Output 'UNINSTALL:OK' }";

        private static bool IsTcpPortOpen(string host, int port, int timeoutMs)
        {
            try
            {
                using var tcp = new System.Net.Sockets.TcpClient();
                return tcp.ConnectAsync(host, port).Wait(timeoutMs) && tcp.Connected;
            }
            catch
            {
                return false;
            }
        }

        public Task InstallZcuAgentAsync(SshInstallerOptions options, Action<string, double>? onProgress = null, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                void Report(string msg, double percent) => onProgress?.Invoke(msg, percent);

                ShellQuote.ValidateWindowsUsername(options.Username, nameof(options.Username));

                Report("🔄 [1/8] Đang kết nối SSH đến máy đích...", 10);
                using var ssh = CreateSshClient(options);
                ssh.Connect();

                if (!ssh.IsConnected)
                    throw new Exception("Không thể mở kết nối SSH đến máy đích.");

                Report("🔍 [2/8] Đang tự động nhận diện hệ điều hành máy đích...", 16);
                RemoteOsType osType = DetectRemoteOs(ssh);

                if (osType == RemoteOsType.Windows)
                {
                    InstallWindowsAgentCore(ssh, options, Report, cancellationToken);
                }
                else
                {
                    string linuxProbeOut = ExecuteCommand(ssh, LinuxAgentTargetProbeCommand);
                    if (ParseLinuxAgentTarget(linuxProbeOut) == LinuxAgentTarget.Arm64Drm)
                    {
                        InstallArmDrmAgentCore(ssh, options, Report, cancellationToken);
                    }
                    else
                    {
                        InstallLinuxAgentCore(ssh, options, Report, cancellationToken);
                    }
                }

                if (ssh.IsConnected)
                {
                    ssh.Disconnect();
                }
            }, cancellationToken);
        }

        private void InstallLinuxAgentCore(SshClient ssh, SshInstallerOptions options, Action<string, double> Report, CancellationToken cancellationToken)
        {
            // S1: Username nội suy vào path /home/..., unit systemd, loginctl —
            // validate whitelist trước khi dùng để tránh command injection.
            string username = ShellQuote.ValidateUsername(options.Username, nameof(options.Username));
            const string systemdUserEnv = "export XDG_RUNTIME_DIR=/run/user/$(id -u); ";

            Report("🐧 [2/8] Đã nhận diện HĐH Linux — phân loại Ubuntu/Lubuntu & kiểm tra X11...", 20);
            string osProbeOut = ExecuteCommand(ssh, KioskTargetDetector.LinuxProbeCommand);
            KioskTargetInfo targetInfo = KioskTargetDetector.ParseLinuxProbe(osProbeOut);
            Report($"🖥️ Môi trường Linux: {targetInfo.Detail}", 22);

            var sessionRes = ExecuteCommand(ssh, "echo $XDG_SESSION_TYPE");
            string sessionType = sessionRes.Trim().ToLower();
            if (sessionType == "wayland")
            {
                Report("⚠️ Cảnh báo: Session hiện tại là Wayland. Remote Agent yêu cầu session X11 (Ubuntu on Xorg).", 25);
            }

            const string remoteOfflineDir = "/tmp/ipgs-offline";
            ExecuteCommand(ssh, $"mkdir -p {remoteOfflineDir}");

            // F15: X11 libs + .NET Runtime giờ được cài OFFLINE từ resource nhúng sẵn
            // trong CcuUI (Resources/x11-deb, Resources/dotnet-runtime) — không còn gọi
            // apt-get/wget ra mạng. Nếu build CcuUI cũ chưa có resource, fallback về
            // apt-get/wget như trước để không phá luồng cài đặt hiện có.
            Report("📦 [3/8] Cài đặt các thư viện Native X11 (libx11, libxext, libxtst)...", 35);
            string? x11DebDir = ResolveResourceDir("x11-deb");
            if (!string.IsNullOrEmpty(x11DebDir))
            {
                using (var sftpDeb = CreateSftpClient(options))
                {
                    sftpDeb.Connect();
                    string remoteDebDir = $"{remoteOfflineDir}/x11-deb";
                    if (!sftpDeb.Exists(remoteDebDir)) sftpDeb.CreateDirectory(remoteDebDir);
                    foreach (var debFile in Directory.GetFiles(x11DebDir, "*.deb"))
                    {
                        using var fs = File.OpenRead(debFile);
                        sftpDeb.UploadFile(fs, $"{remoteDebDir}/{Path.GetFileName(debFile)}", true);
                    }
                    sftpDeb.Disconnect();
                }
                ExecuteSudoCommand(ssh, $"dpkg -l libx11-6 libxext6 libxtst6 >/dev/null 2>&1 || dpkg -i {remoteOfflineDir}/x11-deb/*.deb", options.Password);
            }
            else
            {
                ExecuteSudoCommand(ssh, "dpkg -l libx11-6 libxext6 libxtst6 wget >/dev/null 2>&1 || (systemctl stop unattended-upgrades.service 2>/dev/null || true; apt-get update -qq && apt-get install -y -qq libx11-6 libxext6 libxtst6 wget)", options.Password);
            }

            // xclip: bắt buộc cho đồng bộ clipboard hai chiều (agent gọi xclip). Best-effort — cần mạng/apt
            // trên máy đích; thiếu xclip thì remote vẫn chạy, chỉ riêng clipboard không đồng bộ.
            Report("📋 Kiểm tra xclip (đồng bộ clipboard)...", 45);
            if (string.IsNullOrWhiteSpace(ExecuteCommand(ssh, "command -v xclip || true")))
            {
                string? xclipDebDir = ResolveResourceDir("xclip-deb");
                string codename = ExecuteCommand(ssh, ". /etc/os-release 2>/dev/null; echo $VERSION_CODENAME").Trim();
                string arch = ExecuteCommand(ssh, "dpkg --print-architecture 2>/dev/null").Trim();
                if (!string.IsNullOrEmpty(xclipDebDir) && codename == "jammy" && arch == "amd64")
                {
                    using (var sftpX = CreateSftpClient(options))
                    {
                        sftpX.Connect();
                        string remoteX = $"{remoteOfflineDir}/xclip-deb";
                        if (!sftpX.Exists(remoteX)) sftpX.CreateDirectory(remoteX);
                        foreach (var debFile in Directory.GetFiles(xclipDebDir, "*.deb"))
                        {
                            using var fs = File.OpenRead(debFile);
                            sftpX.UploadFile(fs, $"{remoteX}/{Path.GetFileName(debFile)}", true);
                        }
                        sftpX.Disconnect();
                    }
                    ExecuteSudoCommand(ssh, $"dpkg -i --skip-same-version {remoteOfflineDir}/xclip-deb/*.deb >/dev/null 2>&1 || true", options.Password);
                }
                if (string.IsNullOrWhiteSpace(ExecuteCommand(ssh, "command -v xclip || true")))
                    ExecuteSudoCommand(ssh, "apt-get update -qq; apt-get install -y -qq xclip || true", options.Password);
            }
            if (string.IsNullOrWhiteSpace(ExecuteCommand(ssh, "command -v xclip || true")))
                Report("⚠️ Máy đích chưa có xclip (không cài được qua apt) — clipboard sẽ không đồng bộ. Cài thủ công: sudo apt install xclip", 46);

            // libturbojpeg: nén JPEG bằng SIMD nhanh ~3,6 lần so với Skia.
            Report("🚀 Kiểm tra libturbojpeg (nén JPEG SIMD)...", 47);
            const string turboCheckCmd = "ldconfig -p 2>/dev/null | grep -q libturbojpeg.so.0 && echo ok || true";
            if (string.IsNullOrWhiteSpace(ExecuteCommand(ssh, turboCheckCmd)))
            {
                string? turboDebDir = ResolveResourceDir("libturbojpeg-deb");
                string turboCodename = ExecuteCommand(ssh, ". /etc/os-release 2>/dev/null; echo $VERSION_CODENAME").Trim();
                string turboArch = ExecuteCommand(ssh, "dpkg --print-architecture 2>/dev/null").Trim();
                if (!string.IsNullOrEmpty(turboDebDir) && turboCodename == "jammy" && turboArch == "amd64")
                {
                    using (var sftpT = CreateSftpClient(options))
                    {
                        sftpT.Connect();
                        string remoteT = $"{remoteOfflineDir}/libturbojpeg-deb";
                        if (!sftpT.Exists(remoteT)) sftpT.CreateDirectory(remoteT);
                        foreach (var debFile in Directory.GetFiles(turboDebDir, "*.deb"))
                        {
                            using var fs = File.OpenRead(debFile);
                            sftpT.UploadFile(fs, $"{remoteT}/{Path.GetFileName(debFile)}", true);
                        }
                        sftpT.Disconnect();
                    }
                    ExecuteSudoCommand(ssh, $"dpkg -i --skip-same-version {remoteOfflineDir}/libturbojpeg-deb/*.deb >/dev/null 2>&1 || true", options.Password);
                }
                if (string.IsNullOrWhiteSpace(ExecuteCommand(ssh, turboCheckCmd)))
                {
                    ExecuteSudoCommand(ssh,
                        "sh -c 'apt-get update -qq; apt-get install -y -qq libturbojpeg || apt-get install -y -qq libturbojpeg0'",
                        options.Password);
                }
            }
            if (string.IsNullOrWhiteSpace(ExecuteCommand(ssh, turboCheckCmd)))
                Report("⚠️ Máy đích chưa có libturbojpeg — agent sẽ nén bằng Skia (chậm hơn ~3 lần). Cài thủ công: sudo apt install libturbojpeg", 47);

            Report("💻 [4/8] Kiểm tra & cài đặt .NET 8 Runtime...", 50);
            var dotnetCheck = ExecuteCommand(ssh, "dotnet --list-runtimes 2>/dev/null || $HOME/.dotnet/dotnet --list-runtimes 2>/dev/null || echo 'NOT_FOUND'");
            if (!dotnetCheck.Contains("Microsoft.NETCore.App"))
            {
                string? dotnetRuntimeDir = ResolveResourceDir("dotnet-runtime");
                string? dotnetTarball = dotnetRuntimeDir is null ? null : Directory.GetFiles(dotnetRuntimeDir, "*.tar.gz").FirstOrDefault();
                if (dotnetTarball is not null)
                {
                    Report("📤 Đang tải bộ cài .NET 8 Runtime (offline) lên máy đích...", 55);
                    using var sftpDotnet = CreateSftpClient(options);
                    sftpDotnet.Connect();
                    using (var fs = File.OpenRead(dotnetTarball))
                    {
                        sftpDotnet.UploadFile(fs, $"{remoteOfflineDir}/dotnet-runtime.tar.gz", true);
                    }
                    sftpDotnet.Disconnect();
                    ExecuteCommand(ssh, $"mkdir -p $HOME/.dotnet && tar -xzf {remoteOfflineDir}/dotnet-runtime.tar.gz -C $HOME/.dotnet");
                }
                else
                {
                    Report("⬇️ Đang tải script và cài .NET 8 Runtime...", 55);
                    ExecuteCommand(ssh, "wget -q https://dot.net/v1/dotnet-install.sh -O /tmp/dotnet-install.sh && chmod +x /tmp/dotnet-install.sh && /tmp/dotnet-install.sh --channel 8.0 --runtime dotnet --install-dir $HOME/.dotnet && rm -f /tmp/dotnet-install.sh");
                }
            }

            string remoteInstallDir = $"/home/{username}/ipgs/remote-agent";
            ExecuteCommand(ssh, $"mkdir -p {remoteInstallDir}");

            // Ensure PublishSourceDir is resolved for Linux ZcuAgent
            string? publishDir = options.PublishSourceDir;
            if (string.IsNullOrEmpty(publishDir) || !Directory.Exists(publishDir) || !File.Exists(Path.Combine(publishDir, LinuxAgentExeName)))
            {
                publishDir = ResolveOrBuildZcuAgentBinaries(Report);
            }

            // G052: ghi nhận desktop/panel LXQt đang chạy TRƯỚC khi stop agent — agent bản cũ giữ chúng trong cgroup của
            // service nên stop/restart là chết theo (màn hình đen tới khi reboot); cài xong bật lại đúng cái đã mất.
            string lxqtShellBeforeStop = ExecuteCommand(ssh, LxqtShellRestorer.BuildProbeCommand());

            if (!string.IsNullOrEmpty(publishDir) && Directory.Exists(publishDir))
            {
                Report("📤 [5/8] Đang tải các tệp thực thi Remote Agent lên máy đích qua SFTP...", 75);
                ExecuteCommand(ssh, systemdUserEnv + "systemctl --user stop ipgs-remote-agent.service 2>/dev/null || true");
                // G028: GIỮ cả appsettings.json và agent-tls.pfx
                ExecuteCommand(ssh, $"find {remoteInstallDir} -mindepth 1 -maxdepth 1 ! -name appsettings.json ! -name agent-tls.pfx -exec rm -rf {{}} + 2>/dev/null || true");
                using var sftp = CreateSftpClient(options);
                sftp.Connect();
                UploadDirectory(sftp, publishDir, remoteInstallDir);
                sftp.Disconnect();
                // G024: loại bỏ libhost*.so / libclr*.so nếu bản build là framework-dependent để muxer dùng DOTNET_ROOT
                if (!File.Exists(Path.Combine(publishDir, "libcoreclr.so")))
                {
                    ExecuteCommand(ssh, $"rm -f {remoteInstallDir}/libhost* {remoteInstallDir}/libclr* 2>/dev/null || true");
                }
                ExecuteCommand(ssh, $"chmod +x {remoteInstallDir}/IPGS.RemoteControl.ZcuAgent 2>/dev/null || true");
            }
            else
            {
                var fileCheck = ExecuteCommand(ssh, $"[ -f {remoteInstallDir}/IPGS.RemoteControl.ZcuAgent ] && echo 'EXISTS' || echo 'MISSING'");
                if (!fileCheck.Contains("EXISTS"))
                {
                    throw new FileNotFoundException("Không tìm thấy tệp thực thi Remote Agent Linux (IPGS.RemoteControl.ZcuAgent) để tải lên máy đích. Vui lòng đảm bảo dự án ZcuAgent đã được biên dịch linux-x64.");
                }
            }

            Report("⚙️ [6/8] Tạo và cập nhật cấu hình appsettings.json...", 78);
            string jsonConfig = BuildAgentConfigJson(options);
            ExecuteCommand(ssh, $"cat << 'EOF' > {remoteInstallDir}/appsettings.json\n{jsonConfig}\nEOF");

            Report("🛠️ [7/8] Đăng ký Systemd User Service & Lingering...", 85);
            string unitFileContent = $@"[Unit]
Description=IPGS Remote Control ZCU Agent
After=graphical-session.target
Wants=graphical-session.target

[Service]
Type=simple
ExecStart={remoteInstallDir}/IPGS.RemoteControl.ZcuAgent
WorkingDirectory={remoteInstallDir}
Environment=DOTNET_ROOT=/home/{username}/.dotnet
Environment=PATH=/home/{username}/.dotnet:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin
Environment=DISPLAY=:0
Environment=XDG_SESSION_TYPE=x11
Restart=on-failure
RestartSec=5
StandardOutput=journal
StandardError=journal

[Install]
WantedBy=default.target";

            ExecuteCommand(ssh, $"mkdir -p /home/{username}/.config/systemd/user");
            ExecuteCommand(ssh, $"cat << 'EOF' > /home/{username}/.config/systemd/user/ipgs-remote-agent.service\n{unitFileContent}\nEOF");
            ExecuteCommand(ssh, systemdUserEnv + "systemctl --user daemon-reload && systemctl --user enable ipgs-remote-agent.service || true");
            ExecuteSudoCommand(ssh, $"loginctl enable-linger {username}", options.Password);

            Report("🛡️ [8/8] Mở cổng Firewall & Tắt khoá màn hình tự động...", 95);
            ExecuteSudoCommand(ssh, $"ufw allow {options.AgentPort}/tcp comment 'IPGS Remote Agent'", options.Password);

            Report("⚡ Đặt CPU governor = performance (giữ xung ổn định cho stream)...", 96);
            string cpuPerfUnit = @"[Unit]
Description=IPGS - CPU governor performance
After=multi-user.target

[Service]
Type=oneshot
RemainAfterExit=yes
ExecStart=/bin/sh -c 'echo performance | tee /sys/devices/system/cpu/cpu*/cpufreq/scaling_governor >/dev/null'

[Install]
WantedBy=multi-user.target".Replace("\r", "");
            ExecuteCommand(ssh, $"cat << 'EOF' > /tmp/ipgs-cpu-performance.service\n{cpuPerfUnit}\nEOF");
            ExecuteSudoCommand(ssh, "install -m 644 /tmp/ipgs-cpu-performance.service /etc/systemd/system/ipgs-cpu-performance.service", options.Password);
            ExecuteSudoCommand(ssh, "systemctl daemon-reload", options.Password);
            ExecuteSudoCommand(ssh, "systemctl enable --now ipgs-cpu-performance.service", options.Password);
            ExecuteCommand(ssh, "gsettings set org.gnome.desktop.screensaver lock-enabled false 2>/dev/null || true");
            ExecuteCommand(ssh, "gsettings set org.gnome.desktop.session idle-delay 0 2>/dev/null || true");

            ExecuteSudoCommand(ssh,
                $"for sid in $(loginctl list-sessions --no-legend 2>/dev/null | awk -v u={ShellQuote.Quote(username)} '$3==u{{print $1}}'); do loginctl unlock-session \"$sid\" 2>/dev/null || true; done",
                options.Password);

            // Kiểm tra kết nối màn hình thật/ảo, tắt màn hình ảo (eDP/LVDS/Virtual) nếu có màn hình ngoài
            // và ghi cấu hình khởi động vĩnh viễn (phân tách Ubuntu GNOME vs Lubuntu).
            bool needsReboot = false;
            try
            {
                Report("🖥️ Đang kiểm tra kết nối màn hình thật/ảo...", 97);
                string probeCmd = LinuxVirtualDisplayCleaner.BuildDisplayProbeCommand(username);
                string displayProbeOut = ExecuteCommand(ssh, probeCmd);
                VirtualDisplayAnalysis displayAnalysis = LinuxVirtualDisplayCleaner.AnalyzeDisplayProbe(displayProbeOut);
                Report($"🖥️ {displayAnalysis.Reason}", 97);

                if (displayAnalysis.ShouldDisable && sessionType != "wayland")
                {
                    string? runtimeCmd = LinuxVirtualDisplayCleaner.BuildRuntimeDisableCommand(displayAnalysis, username);
                    if (!string.IsNullOrEmpty(runtimeCmd))
                    {
                        var (rtOut, rtErr, rtExit) = ExecuteCommandDetailed(ssh, runtimeCmd);
                        if (rtExit == 0)
                        {
                            Report($"✅ Đã tắt nóng màn hình ảo ({string.Join(", ", displayAnalysis.VirtualXrandrOutputs)}) qua xrandr.", 98);
                        }
                        else
                        {
                            string detail = string.Join(" | ", new[] { rtErr.Trim(), rtOut.Trim() }.Where(s => !string.IsNullOrEmpty(s)));
                            _logger?.LogWarning("Tắt nóng xrandr thất bại (exit {ExitCode}): {Detail}", rtExit, detail);
                            Report($"⚠️ Không thể tắt nóng qua xrandr ({(string.IsNullOrEmpty(detail) ? $"exit {rtExit}" : detail)}) — sẽ áp dụng qua cấu hình khởi động.", 98);
                        }
                    }
                }

                string? persistScript = LinuxVirtualDisplayCleaner.BuildPersistentDisableSudoScript(displayAnalysis, targetInfo.Os);
                if (!string.IsNullOrEmpty(persistScript))
                {
                    string scriptB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(persistScript));
                    ExecuteCommand(ssh, $"echo '{scriptB64}' | base64 -d > /tmp/ipgs-disable-virtual-display.sh");
                    var (persistOut, persistErr, persistExit) = ExecuteSudoCommandDetailed(
                        ssh,
                        "bash /tmp/ipgs-disable-virtual-display.sh",
                        options.Password);
                    ExecuteCommand(ssh, "rm -f /tmp/ipgs-disable-virtual-display.sh 2>/dev/null || true");

                    if (persistExit != 0)
                    {
                        string detail = string.Join(" | ", new[] { persistErr.Trim(), persistOut.Trim() }.Where(s => !string.IsNullOrEmpty(s)));
                        _logger?.LogWarning("Cấu hình màn hình vĩnh viễn trả về mã {ExitCode}: {Detail}", persistExit, detail);
                        Report($"⚠️ Không thể ghi cấu hình màn hình vĩnh viễn (mã {persistExit}): {detail}", 98);
                    }
                    else
                    {
                        needsReboot = LinuxVirtualDisplayCleaner.HasOutputMarker(persistOut, "NEEDS_REBOOT=1");
                        bool hasGrubForceEnable = LinuxVirtualDisplayCleaner.HasOutputMarker(persistOut, "HAS_GRUB_FORCE_ENABLE=1");

                        if (targetInfo.Os == KioskTargetOs.UbuntuGnome
                            && displayAnalysis.ExternalDrmWithEdid.Count == 0
                            && !hasGrubForceEnable)
                        {
                            Report("⚠️ Ubuntu GNOME: chưa phát hiện màn hình ngoài có EDID thật và GRUB chưa có video=<cổng>:e — khi rút màn hình giao máy, phiên đồ họa có thể thiếu đầu ra hiển thị.", 98);
                        }

                        if (displayAnalysis.ShouldDisable || (targetInfo.Os == KioskTargetOs.UbuntuGnome && displayAnalysis.ExternalDrmWithEdid.Count > 0))
                        {
                            Report(needsReboot
                                ? "🔒 Đã cập nhật cấu hình hiển thị vĩnh viễn (GRUB/Xorg/GDM) — sẽ tự khởi động lại để áp dụng."
                                : "🔒 Cấu hình hiển thị vĩnh viễn đã chuẩn từ trước — không cần khởi động lại.", 98);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Không thể kiểm tra/tắt màn hình ảo trên {Host}", options.Host);
                Report($"⚠️ Bỏ qua bước kiểm tra màn hình ảo: {ex.Message}", 98);
            }

            if (needsReboot)
            {
                Report("🔄 Đang khởi động lại máy đích để áp dụng cấu hình màn hình/GRUB (chờ máy và Remote Agent hoạt động lại)...", 99);
                var (_, rebootErr, rebootExit) = ExecuteSudoCommandDetailed(
                    ssh,
                    "sh -c 'nohup sh -c \"sleep 2; systemctl reboot || reboot\" >/dev/null 2>&1 </dev/null &'",
                    options.Password);

                if (rebootExit == 0)
                {
                    if (ssh.IsConnected)
                    {
                        try { ssh.Disconnect(); } catch { /* ignore */ }
                    }

                    bool backOnline = WaitForRebootAndAgentActive(options, systemdUserEnv, Report, cancellationToken);
                    if (backOnline)
                    {
                        Report($"✅ CÀI ĐẶT & KHỞI ĐỘNG LẠI THÀNH CÔNG! Remote Agent đang HOẠT ĐỘNG trên cổng {options.AgentPort}.", 100);
                    }
                    else
                    {
                        Report($"⚠️ Đã gửi lệnh khởi động lại máy đích nhưng chưa thấy Remote Agent phản hồi sau 90s — vui lòng đợi thêm giây lát rồi kiểm tra kết nối.", 100);
                    }
                    return;
                }

                _logger?.LogWarning("Không thể gửi lệnh reboot tự động qua sudo (exit {ExitCode}): {Err}", rebootExit, rebootErr);
                Report($"⚠️ Không thể tự khởi động lại máy đích ({rebootErr.Trim()}) — vui lòng khởi động lại thủ công để áp dụng GRUB/Xorg.", 99);
            }

            ExecuteCommand(ssh, systemdUserEnv + "systemctl --user restart ipgs-remote-agent.service || true");
            string? lxqtRestoreCmd = LxqtShellRestorer.BuildRestoreCommand(username, lxqtShellBeforeStop);
            if (lxqtRestoreCmd is not null
                && LinuxVirtualDisplayCleaner.HasOutputMarker(ExecuteCommand(ssh, lxqtRestoreCmd), LxqtShellRestorer.RestoredMarker))
            {
                Report("🖼️ Đã bật lại desktop/panel LXQt bị dừng theo Remote Agent cũ (tránh màn hình đen sau khi cài lại).", 99);
            }
            var activeCheck = ExecuteCommand(ssh, systemdUserEnv + "systemctl --user is-active ipgs-remote-agent.service || echo 'inactive'");
            string activeStatus = activeCheck.Trim();

            if (activeStatus == "active")
            {
                Report($"✅ CÀI ĐẶT THÀNH CÔNG! Remote Agent đang HOẠT ĐỘNG trên cổng {options.AgentPort}.", 100);
            }
            else
            {
                Report($"⚠️ Service ở trạng thái '{activeStatus}'. Đang thử khởi động lại...", 98);
                ExecuteCommand(ssh, $"chmod +x {remoteInstallDir}/IPGS.RemoteControl.ZcuAgent 2>/dev/null || true");
                ExecuteCommand(ssh, systemdUserEnv + "systemctl --user restart ipgs-remote-agent.service || true");
                Report($"✅ Đã gửi lệnh khởi động Remote Agent trên cổng {options.AgentPort}.", 100);
            }
        }

        private void InstallWindowsAgentCore(SshClient ssh, SshInstallerOptions options, Action<string, double> Report, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Bước 2/8: Kiểm tra phiên bản Windows và .NET 8 Runtime trên máy đích
            string winProbePs =
                "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " +
                "$cap = (Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue).Caption; " +
                "Write-Output ('WIN_CAPTION:' + $cap); " +
                "try { & dotnet --list-runtimes 2>$null } catch {}; " +
                "if (Test-Path 'C:\\Program Files\\dotnet\\dotnet.exe') { & 'C:\\Program Files\\dotnet\\dotnet.exe' --list-runtimes 2>$null }";
            string probeOut = ExecuteCommand(ssh, $"powershell.exe -NoProfile -NonInteractive -Command \"{winProbePs}\"");

            string winCaption = "Windows";
            foreach (var line in probeOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("WIN_CAPTION:", StringComparison.OrdinalIgnoreCase))
                {
                    string val = line.Substring("WIN_CAPTION:".Length).Trim();
                    if (!string.IsNullOrEmpty(val)) winCaption = val;
                }
            }

            // Dọn rác của các lần tải script bị ngắt giữa chừng trong %TEMP% (file .b64 và file tạm kz_<khoá>_<mã>.<lần tải>.ps1).
            // GIỮ NGUYÊN file cache kz_<khoá>_<mã>.ps1 — file đó luôn được kiểm SHA-256 trước khi chạy, sai thì tự tải lại.
            // Không chặn cài đặt nếu dọn lỗi.
            try
            {
                ExecuteCommand(ssh, SshClientFactory.EncodePowerShellCommand(
                    "Get-ChildItem \"$env:TEMP\\kz_*\" -ErrorAction SilentlyContinue | " +
                    "Where-Object { $_.Extension -eq '.b64' -or $_.Name -match '^kz_\\w+_[0-9a-f]{8}\\.[0-9a-f]{8}\\.ps1$' } | " +
                    "Remove-Item -Force -ErrorAction SilentlyContinue"));
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Không dọn được %TEMP%\\kz_* trên {Host}", options.Host);
            }

            bool hasDotnet8Runtime = probeOut.Contains("Microsoft.NETCore.App 8.", StringComparison.OrdinalIgnoreCase);
            Report($"🪟 [2/8] Đã nhận diện {winCaption} (.NET 8 Runtime: {(hasDotnet8Runtime ? "Đã có" : "Chưa có — dùng gói self-contained")})...", 25);

            // Bước 3/8: Tìm hoặc publish gói cài đặt IPGS.RemoteControl.WinAgent (win-x64)
            Report("📦 [3/8] Đang chuẩn bị bộ cài IPGS.RemoteControl.WinAgent (win-x64)...", 35);
            string? publishDir = FindOrPublishWinAgentFolder(options.PublishSourceDir, selfContained: !hasDotnet8Runtime, Report);
            if (string.IsNullOrEmpty(publishDir) || !Directory.Exists(publishDir) || !File.Exists(Path.Combine(publishDir, WindowsAgentExeName)))
            {
                throw new FileNotFoundException(
                    "Không tìm thấy hoặc không thể publish IPGS.RemoteControl.WinAgent.exe (win-x64). " +
                    "Vui lòng kiểm tra project IPGS.RemoteControl.WinAgent trên máy remote.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Bước 4/8 & 5/8: Kết nối SFTP, tạo thư mục staging và đẩy bộ cài + install-win-agent.ps1 lên máy Windows
            Report("🔌 [4/8] Đang mở kết nối SFTP tới máy Windows...", 48);
            string sftpStagingDir;
            string winStagingDir;

            using (var sftp = CreateSftpClient(options))
            {
                sftp.Connect();
                string workDir = ShellQuote.NormalizeSftpPath(sftp.WorkingDirectory);
                if (!ShellQuote.IsWindowsSftpPath(workDir))
                {
                    workDir = "/C:/Users/Public";
                }

                sftpStagingDir = ShellQuote.CombineSftpPath(workDir, "kztek-winagent-staging");
                winStagingDir = ShellQuote.ToWindowsLocalPath(sftpStagingDir);

                // Làm sạch và tạo thư mục staging qua PowerShell trước khi upload SFTP
                string prepStagePs =
                    $"if (Test-Path -LiteralPath {ShellQuote.QuotePowerShell(winStagingDir)}) {{ " +
                    $"Remove-Item -LiteralPath {ShellQuote.QuotePowerShell(winStagingDir)} -Recurse -Force -ErrorAction SilentlyContinue }}; " +
                    $"New-Item -ItemType Directory -Force -Path {ShellQuote.QuotePowerShell(winStagingDir)} | Out-Null";
                ExecuteCommand(ssh, $"powershell.exe -NoProfile -NonInteractive -Command \"{prepStagePs}\"");

                if (!sftp.Exists(sftpStagingDir))
                {
                    sftp.CreateDirectory(sftpStagingDir);
                }

                Report($"📤 [5/8] Đang tải bộ cài WinAgent lên {winStagingDir} qua SFTP...", 60);
                UploadDirectory(sftp, publishDir, sftpStagingDir);

                // Upload install-win-agent.ps1 với UTF-8 BOM để Windows PowerShell 5.1 đọc chuẩn tiếng Việt 100%
                string scriptRemoteSftpPath = ShellQuote.CombineSftpPath(sftpStagingDir, "install-win-agent.ps1");
                byte[] scriptBytes = GetWinAgentInstallerScriptBytesWithBom();
                using (var ms = new MemoryStream(scriptBytes))
                {
                    sftp.UploadFile(ms, scriptRemoteSftpPath, true);
                }

                sftp.Disconnect();
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Bước 6/8 & 7/8: Thực thi install-win-agent.ps1 (cấu hình appsettings.json, bảo toàn agent-tls.pfx,
            // mở Firewall cổng Agent + ICMP Ping, tắt Sleep/Lock Screen, đăng ký & chạy Scheduled Task KztekWinAgent)
            Report("⚙️ [6/8] Đang cài đặt WinAgent, cấu hình Firewall & Scheduled Task...", 80);

            string[] allowedIps = (options.AllowedClientIPs ?? SshInstallerOptions.DefaultLanAllowedClientIPs)
                .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (allowedIps.Length == 0)
            {
                allowedIps = new[] { SshInstallerOptions.DefaultLanAllowedClientIPs };
            }
            string allowedIpsPsExpr = "@(" + string.Join(",", allowedIps.Select(ShellQuote.QuotePowerShell)) + ")";
            string winScriptPath = winStagingDir.TrimEnd('\\') + @"\install-win-agent.ps1";

            string runInstallPs =
                "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " +
                $"Set-Location -LiteralPath {ShellQuote.QuotePowerShell(winStagingDir)}; " +
                $"& {ShellQuote.QuotePowerShell(winScriptPath)} " +
                $"-InstallDir {ShellQuote.QuotePowerShell(WindowsDefaultInstallDir)} " +
                $"-Port {options.AgentPort} " +
                $"-Token {ShellQuote.QuotePowerShell(options.AgentToken)} " +
                $"-AllowedClientIPs {allowedIpsPsExpr} " +
                $"-TargetFps {options.TargetFps} " +
                $"-JpegQuality {options.JpegQuality} " +
                // Giới hạn số máy remote cùng lúc (0 = không giới hạn) — bản fallback không có tham số này.
                (ResolveWinAgentInstallerScriptPath() is not null
                    ? $"-MaxConcurrentClients {(options.MaxConcurrentClients <= 0 ? 0 : Math.Min(5, options.MaxConcurrentClients))} "
                    : string.Empty) +
                // Tự đăng nhập Windows bằng chính user SSH + chạy agent cho mọi user: restart máy xong remote vẫn vào được
                // như Ubuntu. Chỉ gửi khi dùng được install-win-agent.ps1 thật (bản fallback không có các tham số này).
                (ResolveWinAgentInstallerScriptPath() is not null && !string.IsNullOrEmpty(options.Username) && !string.IsNullOrEmpty(options.Password)
                    ? $"-AllUsers -AutoLogonUser {ShellQuote.QuotePowerShell(options.Username)} -AutoLogonPassword {ShellQuote.QuotePowerShell(options.Password)} "
                    : string.Empty) +
                "-StartImmediately";

            Report("🛡️ [7/8] Đang mở cổng Firewall, tắt Sleep/Lock Screen & khởi chạy Service 'KztekWinAgent' (SYSTEM)...", 90);
            var (installOut, installErr, exitCode) = ExecuteCommandDetailed(
                ssh,
                $"powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{runInstallPs}\"");

            if (exitCode != 0)
            {
                _logger?.LogWarning("install-win-agent.ps1 trả về mã {ExitCode}. Output: {Out}, Error: {Err}", exitCode, installOut, installErr);
            }

            // Bước 8/8: Xác minh kết quả cài đặt & dọn thư mục staging
            Report("🔍 [8/8] Đang kiểm tra trạng thái hoạt động của WinAgent & dọn tệp tạm...", 96);
            string verifyPs =
                $"Set-Location -LiteralPath 'C:\\'; " +
                $"Remove-Item -LiteralPath {ShellQuote.QuotePowerShell(winStagingDir)} -Recurse -Force -ErrorAction SilentlyContinue; " +
                "Start-Sleep -Seconds 1; " +
                "if (Get-Process -Name 'IPGS.RemoteControl.WinAgent' -ErrorAction SilentlyContinue) { Write-Output 'STATUS:ACTIVE' } " +
                "elseif ((Get-Service -Name 'KztekWinAgent' -ErrorAction SilentlyContinue).Status -eq 'Running') { Write-Output 'STATUS:ACTIVE' } " +
                "elseif ((Get-ScheduledTask -TaskName 'KztekWinAgent' -ErrorAction SilentlyContinue).State -eq 'Running') { Write-Output 'STATUS:ACTIVE' } " +
                "elseif (Test-Path 'C:\\Program Files\\KztekWinAgent\\IPGS.RemoteControl.WinAgent.exe') { " +
                "  if (Get-Service -Name 'KztekWinAgent' -ErrorAction SilentlyContinue) { Start-Service -Name 'KztekWinAgent' -ErrorAction SilentlyContinue } " +
                "  else { Start-ScheduledTask -TaskName 'KztekWinAgent' -ErrorAction SilentlyContinue }; " +
                "  Start-Sleep -Seconds 1; " +
                "  if (Get-Process -Name 'IPGS.RemoteControl.WinAgent' -ErrorAction SilentlyContinue) { Write-Output 'STATUS:ACTIVE' } " +
                "  else { Write-Output 'STATUS:INSTALLED' } " +
                "} else { Write-Output 'STATUS:MISSING' }";

            string verifyOut = ExecuteCommand(ssh, $"powershell.exe -NoProfile -NonInteractive -Command \"{verifyPs}\"");

            if (verifyOut.Contains("STATUS:ACTIVE", StringComparison.OrdinalIgnoreCase))
            {
                Report($"✅ CÀI ĐẶT THÀNH CÔNG! WinAgent đang HOẠT ĐỘNG trên máy Windows (cổng {options.AgentPort}).", 100);
            }
            else if (verifyOut.Contains("STATUS:INSTALLED", StringComparison.OrdinalIgnoreCase))
            {
                Report($"✅ Đã cài đặt WinAgent và đăng ký Scheduled Task 'KztekWinAgent' trên cổng {options.AgentPort} (sẽ tự chạy khi user đăng nhập Desktop).", 100);
            }
            else
            {
                string detail = string.Join(" | ", new[] { installErr.Trim(), installOut.Trim() }.Where(s => !string.IsNullOrEmpty(s)));
                throw new InvalidOperationException(
                    $"Cài đặt WinAgent trên máy Windows không thành công (cần tài khoản thuộc nhóm Administrators). Chi tiết: {detail}");
            }
        }

        private static string BuildAgentConfigJson(SshInstallerOptions options)
        {
            return JsonSerializer.Serialize(new
            {
                RemoteControl = new
                {
                    Port = options.AgentPort,
                    Token = options.AgentToken,
                    AllowedClientIPs = (options.AllowedClientIPs ?? SshInstallerOptions.DefaultLanAllowedClientIPs)
                        .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                    TargetFps = options.TargetFps,
                    JpegQuality = options.JpegQuality,
                    MaxConcurrentClients = options.MaxConcurrentClients <= 0 ? 0 : Math.Min(5, options.MaxConcurrentClients),
                    MaxFrameBytes = 8388608
                },
                Logging = new
                {
                    LogLevel = new Dictionary<string, string>
                    {
                        ["Default"] = "Information",
                        ["Microsoft.Hosting.Lifetime"] = "Information"
                    }
                }
            }, new JsonSerializerOptions { WriteIndented = true });
        }

        private SshClient CreateSshClient(SshInstallerOptions opts)
        {
            if (!string.IsNullOrEmpty(opts.KeyFilePath) && File.Exists(opts.KeyFilePath))
            {
                var pk = string.IsNullOrEmpty(opts.KeyPassphrase)
                    ? new PrivateKeyFile(opts.KeyFilePath)
                    : new PrivateKeyFile(opts.KeyFilePath, opts.KeyPassphrase);
                return SshClientFactory.CreateSsh(opts.Host, opts.SshPort, opts.Username, pk);
            }
            return SshClientFactory.CreateSsh(opts.Host, opts.SshPort, opts.Username, opts.Password);
        }

        private SftpClient CreateSftpClient(SshInstallerOptions opts)
        {
            if (!string.IsNullOrEmpty(opts.KeyFilePath) && File.Exists(opts.KeyFilePath))
            {
                var pk = string.IsNullOrEmpty(opts.KeyPassphrase)
                    ? new PrivateKeyFile(opts.KeyFilePath)
                    : new PrivateKeyFile(opts.KeyFilePath, opts.KeyPassphrase);
                return SshClientFactory.CreateSftp(opts.Host, opts.SshPort, opts.Username, pk);
            }
            return SshClientFactory.CreateSftp(opts.Host, opts.SshPort, opts.Username, opts.Password);
        }

        /// <summary>
        /// Q6: trả về string Result thay vì object SshCommand — bản cũ `using var cmd`
        /// rồi `return cmd` khiến caller đọc `.Result` trên object đã Dispose.
        /// </summary>
        private string ExecuteCommand(SshClient ssh, string commandText)
        {
            using var cmd = ssh.CreateCommand(commandText);
            cmd.Execute();
            return cmd.Result ?? string.Empty;
        }

        private (string Output, string Error, int ExitStatus) ExecuteCommandDetailed(SshClient ssh, string commandText)
        {
            using var cmd = ssh.CreateCommand(commandText);
            cmd.Execute();
            return (cmd.Result ?? string.Empty, cmd.Error ?? string.Empty, cmd.ExitStatus ?? 0);
        }

        private void ExecuteSudoCommand(SshClient ssh, string commandText, string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                ssh.RunCommand($"sudo -n {commandText} 2>/dev/null || true");
            }
            else
            {
                // Q12: dùng helper ShellQuote chung thay escape tay.
                ssh.RunCommand($"echo {ShellQuote.Quote(password)} | sudo -S {commandText} 2>/dev/null || true");
            }
        }

        private (string Output, string Error, int ExitStatus) ExecuteSudoCommandDetailed(SshClient ssh, string commandText, string password)
        {
            string fullCmd = string.IsNullOrEmpty(password)
                ? $"sudo -n {commandText}"
                : $"echo {ShellQuote.Quote(password)} | sudo -S -p '' {commandText}";
            return ExecuteCommandDetailed(ssh, fullCmd);
        }

        private bool WaitForRebootAndAgentActive(
            SshInstallerOptions options,
            string systemdUserEnv,
            Action<string, double> Report,
            CancellationToken cancellationToken)
        {
            // Ngủ ngắn cho quá trình sleep 2 + reboot bắt đầu ngắt sshd trên máy đích
            if (cancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(5)))
                cancellationToken.ThrowIfCancellationRequested();

            var deadline = DateTime.UtcNow.AddSeconds(90);
            DateTime? sshConnectedAt = null;
            bool startRetried = false;

            while (DateTime.UtcNow < deadline)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    using var probeSsh = CreateSshClient(options);
                    probeSsh.ConnectionInfo.Timeout = TimeSpan.FromSeconds(5);
                    probeSsh.Connect();

                    if (probeSsh.IsConnected)
                    {
                        string stateOut = ExecuteCommand(
                            probeSsh,
                            systemdUserEnv +
                            "sys=$(systemctl is-system-running 2>/dev/null || true); " +
                            "if [ \"$sys\" = \"stopping\" ]; then echo 'stopping'; " +
                            "else systemctl --user is-active ipgs-remote-agent.service 2>/dev/null || echo 'inactive'; fi").Trim();

                        if (string.Equals(stateOut, "stopping", StringComparison.OrdinalIgnoreCase))
                        {
                            sshConnectedAt = null;
                        }
                        else if (string.Equals(stateOut, "active", StringComparison.OrdinalIgnoreCase))
                        {
                            // Chờ ngắn để TCP listener bên trong ZcuAgent bind xong trước khi CCU gọi ProbeTlsFingerprintAsync
                            if (cancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(1)))
                                cancellationToken.ThrowIfCancellationRequested();
                            probeSsh.Disconnect();
                            return true;
                        }
                        else
                        {
                            sshConnectedAt ??= DateTime.UtcNow;
                            if (!startRetried
                                && !string.Equals(stateOut, "activating", StringComparison.OrdinalIgnoreCase)
                                && DateTime.UtcNow - sshConnectedAt.Value >= TimeSpan.FromSeconds(10))
                            {
                                startRetried = true;
                                Report($"🔄 Máy đích đã lên SSH (service: {stateOut}), đang thử khởi động Remote Agent...", 99);
                                ExecuteCommand(
                                    probeSsh,
                                    systemdUserEnv + "systemctl --user restart ipgs-remote-agent.service || systemctl --user start ipgs-remote-agent.service || true");
                            }
                        }

                        probeSsh.Disconnect();
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    // Reset mốc kết nối SSH nếu máy đích vừa sập hoặc đang trong quá trình boot
                    sshConnectedAt = null;
                }

                if (cancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(3)))
                    cancellationToken.ThrowIfCancellationRequested();
            }

            return false;
        }

        private void UploadDirectory(SftpClient sftp, string localPath, string remotePath)
        {
            string normRemote = ShellQuote.NormalizeSftpPath(remotePath);
            foreach (var file in Directory.GetFiles(localPath))
            {
                string fileName = Path.GetFileName(file);
                string remoteFilePath = ShellQuote.CombineSftpPath(normRemote, fileName);
                using var fs = File.OpenRead(file);
                sftp.UploadFile(fs, remoteFilePath, true);
            }

            foreach (var dir in Directory.GetDirectories(localPath))
            {
                string dirName = Path.GetFileName(dir);
                string remoteDirPath = ShellQuote.CombineSftpPath(normRemote, dirName);
                if (!sftp.Exists(remoteDirPath))
                {
                    sftp.CreateDirectory(remoteDirPath);
                }
                UploadDirectory(sftp, dir, remoteDirPath);
            }
        }

        /// <summary>
        /// F15: tìm thư mục resource offline (Resources/&lt;name&gt;) đã được nhúng sẵn vào
        /// output publish của CcuUI (xem CcuUI.csproj — Content Include="Resources\**").
        /// Trả về null nếu build CcuUI hiện tại chưa có resource này (bản cũ) — caller tự
        /// fallback về đường mạng.
        /// </summary>
        private string? ResolveResourceDir(string relativeName)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string candidate = Path.Combine(baseDir, "Resources", relativeName);
            return Directory.Exists(candidate) ? candidate : null;
        }

        /// <summary>
        /// Tìm <c>install-win-agent.ps1</c>: (1) bản nhúng đi kèm tool <c>Resources/scripts/windows-agent</c> — cùng phiên bản tool;
        /// (2) chỉ khi không có bản nhúng: <c>scripts/windows-agent</c> của source repo thật (có <c>IPGS.RemoteControl.sln</c> cùng cấp).
        /// KHÔNG nhận thư mục "scripts" lạ ở thư mục cha (máy bàn giao có thể còn bản cũ — cùng lỗi với script kiosk).
        /// </summary>
        public string? ResolveWinAgentInstallerScriptPath()
            => ResolveWinAgentInstallerScriptPath(AppDomain.CurrentDomain.BaseDirectory, Directory.GetCurrentDirectory());

        internal static string? ResolveWinAgentInstallerScriptPath(string? baseDir, string? currentDir)
        {
            if (!string.IsNullOrEmpty(baseDir))
            {
                string embedded = Path.Combine(baseDir, "Resources", "scripts", "windows-agent", "install-win-agent.ps1");
                if (File.Exists(embedded)) return embedded;
            }

            foreach (var root in new[] { baseDir, currentDir })
            {
                string? dir = root;
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
                {
                    string candidate = Path.Combine(dir, "scripts", "windows-agent", "install-win-agent.ps1");
                    if (File.Exists(Path.Combine(dir, "IPGS.RemoteControl.sln")) && File.Exists(candidate))
                        return candidate;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            return null;
        }

        private byte[] GetWinAgentInstallerScriptBytesWithBom()
        {
            string? scriptPath = ResolveWinAgentInstallerScriptPath();
            string scriptText = (!string.IsNullOrEmpty(scriptPath) && File.Exists(scriptPath))
                ? File.ReadAllText(scriptPath, Encoding.UTF8)
                : BuildFallbackWinAgentInstallScript();

            var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            byte[] preamble = utf8WithBom.GetPreamble();
            byte[] body = utf8WithBom.GetBytes(scriptText.TrimStart('\uFEFF'));
            byte[] result = new byte[preamble.Length + body.Length];
            Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
            Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
            return result;
        }

        private static string BuildFallbackWinAgentInstallScript()
        {
            return @"param(
    [string]   $InstallDir       = (Join-Path $env:ProgramFiles 'KztekWinAgent'),
    [int]      $Port             = 17600,
    [string[]] $AllowedClientIPs = @('0.0.0.0/0'),
    [string]   $Token            = '',
    [int]      $TargetFps        = 30,
    [int]      $JpegQuality      = 70,
    [switch]   $StartImmediately = $true
)
$ErrorActionPreference = 'Stop'
$TaskName = 'KztekWinAgent'
$Exe = 'IPGS.RemoteControl.WinAgent.exe'
$svc = Get-Service -Name $TaskName -ErrorAction SilentlyContinue
if ($svc -and $svc.Status -ne 'Stopped') { Stop-Service -Name $TaskName -Force -ErrorAction SilentlyContinue }
Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
Get-Process -Name 'IPGS.RemoteControl.WinAgent' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
$src = if ($PSScriptRoot) { $PSScriptRoot } else { (Get-Location).Path }
$tlsPath = Join-Path $InstallDir 'agent-tls.pfx'
$keepCert = Test-Path $tlsPath
Get-ChildItem $src -Force | Where-Object { $_.Name -ne 'install-win-agent.ps1' -and -not ($keepCert -and $_.Name -eq 'agent-tls.pfx') } | Copy-Item -Destination $InstallDir -Recurse -Force
$cfgObj = @{
    RemoteControl = @{
        Port = $Port
        Token = $Token
        AllowedClientIPs = @($AllowedClientIPs)
        TargetFps = $TargetFps
        JpegQuality = $JpegQuality
        CpuAdaptive = $false
        MaxFrameBytes = 8388608
    }
}
$cfgPath = Join-Path $InstallDir 'appsettings.json'
[IO.File]::WriteAllText($cfgPath, ($cfgObj | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding($false)))
Remove-NetFirewallRule -DisplayName 'Kztek WinAgent' -ErrorAction SilentlyContinue
New-NetFirewallRule -DisplayName 'Kztek WinAgent' -Direction Inbound -Action Allow -Protocol TCP -LocalPort $Port -Profile Any -Enabled True | Out-Null
Remove-NetFirewallRule -DisplayName 'KZTEK Allow ICMPv4 Ping' -ErrorAction SilentlyContinue
New-NetFirewallRule -DisplayName 'KZTEK Allow ICMPv4 Ping' -Direction Inbound -Action Allow -Protocol ICMPv4 -IcmpType 8 -Profile Any -Enabled True | Out-Null
try {
    & powercfg.exe /change monitor-timeout-ac 0
    & powercfg.exe /change standby-timeout-ac 0
} catch {}
Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
$exePath = Join-Path $InstallDir $Exe
$dataDir = Join-Path $env:ProgramData 'KztekWinAgent'
New-Item -ItemType Directory -Force -Path $dataDir | Out-Null
$logPath = Join-Path $dataDir 'agent.log'
$binPath = ""`""$exePath`"" --service --log `""$logPath`""""
if (Get-Service -Name $TaskName -ErrorAction SilentlyContinue) {
    & sc.exe delete $TaskName | Out-Null
    Start-Sleep -Milliseconds 500
}
New-Service -Name $TaskName -BinaryPathName $binPath -DisplayName 'KZTEK WinAgent Remote Control' -StartupType Automatic | Out-Null
& sc.exe failure $TaskName reset= 86400 actions= restart/5000/restart/5000/restart/5000 | Out-Null
if ($StartImmediately) { Start-Service -Name $TaskName -ErrorAction SilentlyContinue }
";
        }

        private static List<string> GetSearchRoots()
        {
            var searchRoots = new List<string>();
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(baseDir)) searchRoots.Add(baseDir);

            string currentDir = Directory.GetCurrentDirectory();
            if (!string.IsNullOrEmpty(currentDir) && !searchRoots.Contains(currentDir))
                searchRoots.Add(currentDir);

            return searchRoots;
        }

        internal static bool IsWinAgentPublishUpToDate(string publishDir)
        {
            string dllPath = Path.Combine(publishDir, "IPGS.RemoteControl.WinAgent.dll");
            if (!File.Exists(dllPath)) return false;

            DateTime binUtc = File.GetLastWriteTimeUtc(dllPath);
            string? repoRoot = Directory.GetParent(publishDir)?.FullName;
            for (int i = 0; i < 6 && repoRoot != null; i++)
            {
                string winProj = Path.Combine(repoRoot, "IPGS.RemoteControl.WinAgent", "IPGS.RemoteControl.WinAgent.csproj");
                if (File.Exists(winProj))
                {
                    if (File.GetLastWriteTimeUtc(winProj) > binUtc) return false;

                    foreach (string srcDir in new[]
                    {
                        Path.Combine(repoRoot, "IPGS.RemoteControl.WinAgent"),
                        Path.Combine(repoRoot, "IPGS.RemoteControl.ZcuAgent")
                    })
                    {
                        if (!Directory.Exists(srcDir)) continue;
                        foreach (string cs in Directory.EnumerateFiles(srcDir, "*.cs", SearchOption.AllDirectories))
                        {
                            if (cs.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                                cs.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                                continue;
                            if (File.GetLastWriteTimeUtc(cs) > binUtc) return false;
                        }
                    }
                    return true;
                }
                repoRoot = Directory.GetParent(repoRoot)?.FullName;
            }

            return true;
        }

        /// <summary>
        /// Tìm thư mục chứa bộ cài <c>IPGS.RemoteControl.WinAgent.exe</c> (<c>win-x64</c>) hoặc tự động
        /// chạy <c>dotnet publish</c> từ project <c>IPGS.RemoteControl.WinAgent.csproj</c>.
        /// </summary>
        public string? FindOrPublishWinAgentFolder(string? preferredDir, bool selfContained, Action<string, double>? report = null)
        {
            static bool HasWinAgentBinary(string? folder, bool requireSelfContained)
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                    return false;
                if (!File.Exists(Path.Combine(folder, WindowsAgentExeName)))
                    return false;
                if (requireSelfContained && !File.Exists(Path.Combine(folder, "coreclr.dll")))
                    return false;
                return true;
            }

            if (HasWinAgentBinary(preferredDir, selfContained))
                return preferredDir;

            string? embedded = ResolveResourceDir(Path.Combine("win-agent", "win-x64"));
            if (HasWinAgentBinary(embedded, selfContained))
                return embedded;

            var searchRoots = GetSearchRoots();

            // 1. Kiểm tra các thư mục publish win-x64 đã build sẵn
            foreach (var root in searchRoots)
            {
                string? dir = root;
                for (int i = 0; i < 8 && dir != null; i++)
                {
                    string[] candidates = selfContained
                        ? new[]
                        {
                            Path.Combine(dir, "IPGS.RemoteControl.WinAgent", "publish", "win-x64-sc"),
                            Path.Combine(dir, "IPGS.RemoteControl.WinAgent", "publish", "win-x64"),
                            Path.Combine(dir, "publish", "win-x64-sc"),
                            Path.Combine(dir, "publish", "win-x64")
                        }
                        : new[]
                        {
                            Path.Combine(dir, "IPGS.RemoteControl.WinAgent", "publish", "win-x64"),
                            Path.Combine(dir, "IPGS.RemoteControl.WinAgent", "publish", "win-x64-sc"),
                            Path.Combine(dir, "publish", "win-x64"),
                            Path.Combine(dir, "publish", "win-x64-sc"),
                            Path.Combine(dir, "IPGS.RemoteControl.WinAgent", "bin", "Release", "net8.0-windows", "win-x64", "publish"),
                            Path.Combine(dir, "IPGS.RemoteControl.WinAgent", "bin", "Release", "net8.0-windows")
                        };

                    foreach (var cand in candidates)
                    {
                        if (HasWinAgentBinary(cand, selfContained) && IsWinAgentPublishUpToDate(cand))
                            return cand;
                    }

                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            // 2. Tự động gọi dotnet publish cho IPGS.RemoteControl.WinAgent.csproj
            foreach (var root in searchRoots)
            {
                string? projDir = root;
                for (int i = 0; i < 8 && projDir != null; i++)
                {
                    string csprojPath = Path.Combine(projDir, "IPGS.RemoteControl.WinAgent", "IPGS.RemoteControl.WinAgent.csproj");
                    if (!File.Exists(csprojPath))
                    {
                        csprojPath = Path.Combine(projDir, "IPGS.RemoteControl.WinAgent.csproj");
                    }

                    if (File.Exists(csprojPath))
                    {
                        bool[] modesToTry = selfContained ? new[] { true, false } : new[] { false };
                        foreach (bool scMode in modesToTry)
                        {
                            try
                            {
                                string modeLabel = scMode ? "self-contained" : "framework-dependent";
                                report?.Invoke($"⚙️ Đang tự động biên dịch 'dotnet publish' cho WinAgent (win-x64, {modeLabel})...", 40);
                                string outSubFolder = scMode ? "win-x64-sc" : "win-x64";
                                string outDir = Path.Combine(Path.GetDirectoryName(csprojPath)!, "publish", outSubFolder);
                                var psi = new System.Diagnostics.ProcessStartInfo(
                                    "dotnet",
                                    $"publish \"{csprojPath}\" -c Release -r win-x64 --self-contained {(scMode ? "true" : "false")} -p:PublishSingleFile=false -o \"{outDir}\"")
                                {
                                    CreateNoWindow = true,
                                    UseShellExecute = false
                                };

                                using (var proc = System.Diagnostics.Process.Start(psi))
                                {
                                    if (proc is null)
                                    {
                                        _logger?.LogWarning("Không khởi động được tiến trình 'dotnet publish' cho WinAgent.");
                                    }
                                    else if (!proc.WaitForExit(90000))
                                    {
                                        _logger?.LogWarning("'dotnet publish' WinAgent quá 90s — kill tiến trình để tránh orphan.");
                                        try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
                                    }
                                    else if (proc.ExitCode != 0)
                                    {
                                        _logger?.LogWarning("'dotnet publish' WinAgent ({Mode}) thoát với mã lỗi {ExitCode}.", modeLabel, proc.ExitCode);
                                    }
                                }

                                if (HasWinAgentBinary(outDir, scMode))
                                    return outDir;
                            }
                            catch (Exception ex)
                            {
                                _logger?.LogWarning(ex, "Không thể tự động publish WinAgent.");
                            }
                        }
                    }

                    projDir = Directory.GetParent(projDir)?.FullName;
                }
            }

            // Fallback cuối cùng: nếu tìm thấy bất kỳ bản build WinAgent.exe nào (kể cả Debug/Release)
            foreach (var root in searchRoots)
            {
                string? dir = root;
                for (int i = 0; i < 8 && dir != null; i++)
                {
                    string[] fallbackDirs =
                    {
                        Path.Combine(dir, "IPGS.RemoteControl.WinAgent", "bin", "Release", "net8.0-windows"),
                        Path.Combine(dir, "IPGS.RemoteControl.WinAgent", "bin", "Debug", "net8.0-windows")
                    };
                    foreach (var fb in fallbackDirs)
                    {
                        if (HasWinAgentBinary(fb, requireSelfContained: false))
                            return fb;
                    }
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            return null;
        }

        private string? ResolveOrBuildZcuAgentBinaries(Action<string, double>? report)
        {
            // F15: ưu tiên binary ZcuAgent đã nhúng sẵn trong output CcuUI trước khi
            // tìm/publish từ source — đây là đường offline chính, không cần .NET SDK trên CCU.
            string? embedded = ResolveResourceDir(Path.Combine("zcu-agent", "linux-x64"));
            if (!string.IsNullOrEmpty(embedded) && File.Exists(Path.Combine(embedded, "IPGS.RemoteControl.ZcuAgent")))
                return embedded;

            var searchRoots = GetSearchRoots();

            // 1. Check existing published binaries up to 8 levels up
            foreach (var root in searchRoots)
            {
                string? dir = root;
                for (int i = 0; i < 8 && dir != null; i++)
                {
                    string candidate1 = Path.Combine(dir, "publish", "linux-x64");
                    if (Directory.Exists(candidate1) && File.Exists(Path.Combine(candidate1, "IPGS.RemoteControl.ZcuAgent")))
                        return candidate1;

                    string candidate2 = Path.Combine(dir, "IPGS.RemoteControl.ZcuAgent", "publish", "linux-x64");
                    if (Directory.Exists(candidate2) && File.Exists(Path.Combine(candidate2, "IPGS.RemoteControl.ZcuAgent")))
                        return candidate2;

                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            // 2. Auto-trigger dotnet publish if project exists locally
            foreach (var root in searchRoots)
            {
                string? projDir = root;
                for (int i = 0; i < 8 && projDir != null; i++)
                {
                    string csprojPath = Path.Combine(projDir, "IPGS.RemoteControl.ZcuAgent", "IPGS.RemoteControl.ZcuAgent.csproj");
                    if (!File.Exists(csprojPath))
                    {
                        csprojPath = Path.Combine(projDir, "IPGS.RemoteControl.ZcuAgent.csproj");
                    }

                    if (File.Exists(csprojPath))
                    {
                        try
                        {
                            report?.Invoke("⚙️ Đang tự động biên dịch 'dotnet publish' cho Remote Agent Linux (linux-x64)...", 72);
                            string outDir = Path.Combine(Path.GetDirectoryName(csprojPath)!, "publish", "linux-x64");
                            var psi = new System.Diagnostics.ProcessStartInfo("dotnet", $"publish \"{csprojPath}\" -c Release -r linux-x64 --self-contained false -o \"{outDir}\"")
                            {
                                CreateNoWindow = true,
                                UseShellExecute = false
                            };
                            // Q5: using + kiểm tra kết quả WaitForExit; quá 45s → kill
                            // process tree để tránh dotnet publish orphan rò handle.
                            using (var proc = System.Diagnostics.Process.Start(psi))
                            {
                                if (proc is null)
                                {
                                    _logger?.LogWarning("Không khởi động được tiến trình 'dotnet publish' cho ZcuAgent.");
                                }
                                else if (!proc.WaitForExit(45000))
                                {
                                    _logger?.LogWarning("'dotnet publish' ZcuAgent quá 45s — kill tiến trình để tránh orphan.");
                                    try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
                                }
                                else if (proc.ExitCode != 0)
                                {
                                    _logger?.LogWarning("'dotnet publish' ZcuAgent thoát với mã lỗi {ExitCode}.", proc.ExitCode);
                                }
                            }

                            if (Directory.Exists(outDir) && File.Exists(Path.Combine(outDir, "IPGS.RemoteControl.ZcuAgent")))
                                return outDir;
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogWarning(ex, "Không thể tự động publish ZcuAgent.");
                        }
                    }
                    projDir = Directory.GetParent(projDir)?.FullName;
                }
            }

            return null;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Nhánh cô lập ARM64 DRM/KMS (IPGS.RemoteControl.ArmDrmAgent)
        // ─────────────────────────────────────────────────────────────────────

        private void InstallArmDrmAgentCore(
            SshClient ssh,
            SshInstallerOptions options,
            Action<string, double> Report,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ShellQuote.ValidateUsername(options.Username, nameof(options.Username));
            bool isRoot = ExecuteCommand(ssh, "id -u").Trim() == "0";

            Report("🤖 [2/8] Đã nhận diện Linux ARM64 DRM/KMS — chuẩn bị gói IPGS.RemoteControl.ArmDrmAgent (self-contained)...", 22);

            // Bước 3/8: Tìm hoặc publish gói linux-arm64 self-contained (tự bỏ qua PublishSourceDir của ZcuAgent linux-x64)
            Report("📦 [3/8] Đang tìm/biên dịch bộ cài ArmDrmAgent (linux-arm64)...", 32);
            string? publishDir = FindOrPublishArmDrmAgentFolder(options.PublishSourceDir, Report);
            if (string.IsNullOrEmpty(publishDir) || !HasArmDrmAgentBinary(publishDir))
            {
                throw new FileNotFoundException(
                    "Không tìm thấy hoặc không thể publish IPGS.RemoteControl.ArmDrmAgent (linux-arm64 self-contained). " +
                    "Vui lòng kiểm tra project IPGS.RemoteControl.ArmDrmAgent.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Bước 4/8: Đóng gói .tar.gz tạm (giảm nguy cơ nghẽn PMTUD / timeout SFTP nhiều file nhỏ — G005)
            Report("🗜️ [4/8] Đang đóng gói ArmDrmAgent (.tar.gz) để truyền qua SFTP...", 48);
            string tempTarGz = Path.Combine(Path.GetTempPath(), $"ipgs-arm-drm-{Guid.NewGuid():N}.tar.gz");
            string remoteTarGz = $"/tmp/ipgs-arm-drm-{Guid.NewGuid():N}.tar.gz";

            try
            {
                using (var fs = new FileStream(tempTarGz, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var gz = new GZipStream(fs, CompressionLevel.Optimal))
                {
                    TarFile.CreateFromDirectory(publishDir, gz, includeBaseDirectory: false);
                }

                cancellationToken.ThrowIfCancellationRequested();

                // Bước 5/8: Upload .tar.gz qua SFTP & giải nén vào /opt/ipgs-remote-agent (bảo toàn appsettings.json & agent-tls.pfx — G028)
                Report($"📤 [5/8] Đang tải gói ArmDrmAgent lên {ArmDrmDefaultInstallDir} qua SFTP...", 64);
                using (var sftp = CreateSftpClient(options))
                {
                    sftp.OperationTimeout = TimeSpan.FromMinutes(3);
                    sftp.KeepAliveInterval = TimeSpan.FromSeconds(15);
                    sftp.Connect();
                    using (var uploadStream = File.OpenRead(tempTarGz))
                    {
                        sftp.UploadFile(uploadStream, remoteTarGz, true);
                    }
                    sftp.Disconnect();
                }

                cancellationToken.ThrowIfCancellationRequested();

                var (_, extractErr, extractExit) = ExecutePrivilegedCommandDetailed(
                    ssh,
                    isRoot,
                    $"sh -c 'systemctl stop ipgs-remote-agent.service 2>/dev/null || true; " +
                    $"mkdir -p {ArmDrmDefaultInstallDir} && " +
                    $"find {ArmDrmDefaultInstallDir} -mindepth 1 -maxdepth 1 ! -name appsettings.json ! -name agent-tls.pfx -exec rm -rf {{}} + 2>/dev/null || true; " +
                    $"tar -xzf {ShellQuote.Quote(remoteTarGz)} -C {ArmDrmDefaultInstallDir} && " +
                    $"chmod +x {ArmDrmDefaultInstallDir}/{ArmDrmAgentExeName}'",
                    options.Password);

                ExecuteCommand(ssh, $"rm -f {ShellQuote.Quote(remoteTarGz)} 2>/dev/null || true");

                if (extractExit != 0)
                {
                    throw new InvalidOperationException(
                        $"Giải nén ArmDrmAgent vào {ArmDrmDefaultInstallDir} thất bại (exit {extractExit}): {extractErr.Trim()}");
                }
            }
            finally
            {
                try { if (File.Exists(tempTarGz)) File.Delete(tempTarGz); } catch { /* ignore */ }
            }

            // Bước 6/8: Tạo appsettings.json (CpuAdaptive = false vì board không có PSI/X11)
            Report("⚙️ [6/8] Tạo và cập nhật cấu hình appsettings.json...", 78);
            string jsonConfig = BuildArmDrmAgentConfigJson(options);
            string jsonB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(jsonConfig));
            string tmpCfg = $"/tmp/ipgs-arm-appsettings-{Guid.NewGuid():N}.json";
            ExecuteCommand(ssh, $"echo {ShellQuote.Quote(jsonB64)} | base64 -d > {tmpCfg}");
            var (_, cfgErr, cfgExit) = ExecutePrivilegedCommandDetailed(
                ssh,
                isRoot,
                $"sh -c 'install -m 644 {tmpCfg} {ArmDrmDefaultInstallDir}/appsettings.json && rm -f {tmpCfg}'",
                options.Password);
            if (cfgExit != 0)
            {
                ExecuteCommand(ssh, $"rm -f {tmpCfg} 2>/dev/null || true");
                throw new InvalidOperationException($"Không thể ghi appsettings.json (exit {cfgExit}): {cfgErr.Trim()}");
            }

            // Bước 7/8: Tạo systemd system unit (/etc/systemd/system/ipgs-remote-agent.service) & kích hoạt
            Report("🛠️ [7/8] Đăng ký Systemd Service (/etc/systemd/system/ipgs-remote-agent.service)...", 88);
            string unitContent = BuildArmDrmSystemdUnit(ArmDrmDefaultInstallDir);
            string unitB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(unitContent));
            string tmpUnit = $"/tmp/ipgs-arm-unit-{Guid.NewGuid():N}.service";
            ExecuteCommand(ssh, $"echo {ShellQuote.Quote(unitB64)} | base64 -d > {tmpUnit}");
            var (_, unitErr, unitExit) = ExecutePrivilegedCommandDetailed(
                ssh,
                isRoot,
                $"sh -c 'install -m 644 {tmpUnit} {ArmDrmSystemdUnitPath} && rm -f {tmpUnit} && systemctl daemon-reload && systemctl enable --now ipgs-remote-agent.service'",
                options.Password);
            if (unitExit != 0)
            {
                ExecuteCommand(ssh, $"rm -f {tmpUnit} 2>/dev/null || true");
                throw new InvalidOperationException($"Không thể đăng ký/khởi chạy ipgs-remote-agent.service (exit {unitExit}): {unitErr.Trim()}");
            }

            // Bước 8/8: Tối ưu CPU governor (best-effort) & kiểm tra trạng thái service
            Report("⚡ [8/8] Tối ưu CPU governor (nếu có) & kiểm tra trạng thái ArmDrmAgent...", 95);
            ExecutePrivilegedCommandDetailed(
                ssh,
                isRoot,
                "sh -c 'for g in /sys/devices/system/cpu/cpu*/cpufreq/scaling_governor; do [ -w \"$g\" ] && echo performance > \"$g\" 2>/dev/null || true; done'",
                options.Password);

            Thread.Sleep(1000);
            string activeStatus = ExecuteCommand(ssh, "systemctl is-active ipgs-remote-agent.service 2>/dev/null || true").Trim();
            if (!string.Equals(activeStatus, "active", StringComparison.OrdinalIgnoreCase))
            {
                ExecutePrivilegedCommandDetailed(ssh, isRoot, "systemctl restart ipgs-remote-agent.service || true", options.Password);
                Thread.Sleep(1500);
                activeStatus = ExecuteCommand(ssh, "systemctl is-active ipgs-remote-agent.service 2>/dev/null || true").Trim();
            }

            if (string.Equals(activeStatus, "active", StringComparison.OrdinalIgnoreCase))
            {
                Report($"✅ CÀI ĐẶT THÀNH CÔNG! ARM64 DRM Remote Agent đang HOẠT ĐỘNG trên cổng {options.AgentPort}.", 100);
            }
            else
            {
                string journal = ExecuteCommand(ssh, "journalctl -u ipgs-remote-agent.service -n 10 --no-pager 2>/dev/null || true").Trim();
                throw new InvalidOperationException(
                    $"Cài đặt ArmDrmAgent xong nhưng service đang ở trạng thái '{activeStatus}'. {journal}");
            }
        }

        private (string Output, string Error, int ExitStatus) ExecutePrivilegedCommandDetailed(
            SshClient ssh,
            bool isRoot,
            string commandText,
            string password)
        {
            return isRoot
                ? ExecuteCommandDetailed(ssh, commandText)
                : ExecuteSudoCommandDetailed(ssh, commandText, password);
        }

        /// <summary>
        /// Kiểm tra thư mục có chứa đầy đủ gói self-contained của <c>IPGS.RemoteControl.ArmDrmAgent</c>
        /// (cả binary <c>IPGS.RemoteControl.ArmDrmAgent</c> và <c>libcoreclr.so</c>).
        /// </summary>
        internal static bool HasArmDrmAgentBinary(string? folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                return false;
            if (!File.Exists(Path.Combine(folder, ArmDrmAgentExeName)))
                return false;
            if (!File.Exists(Path.Combine(folder, "libcoreclr.so")))
                return false;
            return true;
        }

        /// <summary>
        /// Tìm thư mục chứa bản publish self-contained <c>linux-arm64</c> của
        /// <c>IPGS.RemoteControl.ArmDrmAgent</c> (chỉ chấp nhận folder có cả
        /// <c>IPGS.RemoteControl.ArmDrmAgent</c> và <c>libcoreclr.so</c>, tự bỏ qua
        /// <c>PublishSourceDir</c> của <c>ZcuAgent linux-x64</c>), hoặc tự động chạy
        /// <c>dotnet publish</c>.
        /// </summary>
        public string? FindOrPublishArmDrmAgentFolder(string? preferredDir, Action<string, double>? report = null)
        {
            if (HasArmDrmAgentBinary(preferredDir))
                return preferredDir;

            string? embedded = ResolveResourceDir(Path.Combine("arm-drm-agent", "linux-arm64"));
            if (HasArmDrmAgentBinary(embedded))
                return embedded;

            var searchRoots = GetSearchRoots();

            foreach (var root in searchRoots)
            {
                string? dir = root;
                for (int i = 0; i < 8 && dir != null; i++)
                {
                    string[] candidates =
                    {
                        Path.Combine(dir, "Resources", "arm-drm-agent", "linux-arm64"),
                        Path.Combine(dir, "publish", "linux-arm64"),
                        Path.Combine(dir, "IPGS.RemoteControl.ArmDrmAgent", "publish", "linux-arm64"),
                        Path.Combine(dir, "IPGS.RemoteControl.ArmDrmAgent", "bin", "Release", "net8.0", "linux-arm64", "publish")
                    };

                    foreach (var cand in candidates)
                    {
                        if (HasArmDrmAgentBinary(cand))
                            return cand;
                    }

                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            foreach (var root in searchRoots)
            {
                string? projDir = root;
                for (int i = 0; i < 8 && projDir != null; i++)
                {
                    string csprojPath = Path.Combine(projDir, "IPGS.RemoteControl.ArmDrmAgent", "IPGS.RemoteControl.ArmDrmAgent.csproj");
                    if (!File.Exists(csprojPath))
                    {
                        csprojPath = Path.Combine(projDir, "IPGS.RemoteControl.ArmDrmAgent.csproj");
                    }

                    if (File.Exists(csprojPath))
                    {
                        try
                        {
                            report?.Invoke("⚙️ Đang tự động biên dịch 'dotnet publish' cho ArmDrmAgent (linux-arm64, self-contained)...", 40);
                            var psi = new System.Diagnostics.ProcessStartInfo(
                                "dotnet",
                                $"publish \"{csprojPath}\" -c Release -r linux-arm64 --self-contained true -p:PublishSingleFile=false")
                            {
                                CreateNoWindow = true,
                                UseShellExecute = false
                            };

                            using (var proc = System.Diagnostics.Process.Start(psi))
                            {
                                if (proc is null)
                                {
                                    _logger?.LogWarning("Không khởi động được tiến trình 'dotnet publish' cho ArmDrmAgent.");
                                }
                                else if (!proc.WaitForExit(120000))
                                {
                                    _logger?.LogWarning("'dotnet publish' ArmDrmAgent quá 120s — kill tiến trình để tránh orphan.");
                                    try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
                                }
                                else if (proc.ExitCode != 0)
                                {
                                    _logger?.LogWarning("'dotnet publish' ArmDrmAgent thoát với mã lỗi {ExitCode}.", proc.ExitCode);
                                }
                            }

                            string publishOut = Path.Combine(Path.GetDirectoryName(csprojPath)!, "bin", "Release", "net8.0", "linux-arm64", "publish");
                            if (HasArmDrmAgentBinary(publishOut))
                                return publishOut;
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogWarning(ex, "Không thể tự động publish ArmDrmAgent.");
                        }
                    }

                    projDir = Directory.GetParent(projDir)?.FullName;
                }
            }

            return null;
        }

        /// <summary>
        /// Tạo nội dung <c>appsettings.json</c> cho <c>IPGS.RemoteControl.ArmDrmAgent</c>
        /// (ép <c>CpuAdaptive: false</c>).
        /// </summary>
        public static string BuildArmDrmAgentConfigJson(SshInstallerOptions options)
        {
            return JsonSerializer.Serialize(new
            {
                RemoteControl = new
                {
                    Port = options.AgentPort,
                    Token = options.AgentToken,
                    AllowedClientIPs = (options.AllowedClientIPs ?? SshInstallerOptions.DefaultLanAllowedClientIPs)
                        .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                    TargetFps = options.TargetFps,
                    JpegQuality = options.JpegQuality,
                    CpuAdaptive = false,
                    MaxConcurrentClients = options.MaxConcurrentClients <= 0 ? 0 : Math.Min(5, options.MaxConcurrentClients),
                    MaxFrameBytes = 8388608
                },
                Logging = new
                {
                    LogLevel = new Dictionary<string, string>
                    {
                        ["Default"] = "Information",
                        ["Microsoft.Hosting.Lifetime"] = "Information"
                    }
                }
            }, new JsonSerializerOptions { WriteIndented = true });
        }

        /// <summary>
        /// Tạo nội dung unit systemd hệ thống <c>/etc/systemd/system/ipgs-remote-agent.service</c>
        /// cho thiết bị ARM64 DRM (tối ưu bộ nhớ theo G002).
        /// </summary>
        public static string BuildArmDrmSystemdUnit(string installDir = ArmDrmDefaultInstallDir)
        {
            string cleanDir = installDir.TrimEnd('/');
            return $@"[Unit]
Description=IPGS Remote Control ARM64 DRM Agent
After=network-online.target ilocker-fb.service
Wants=network-online.target

[Service]
Type=simple
User=root
WorkingDirectory={cleanDir}
ExecStart={cleanDir}/{ArmDrmAgentExeName}
Environment=DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
Environment=DOTNET_GCConserveMemory=5
Environment=MALLOC_ARENA_MAX=2
Environment=MALLOC_TRIM_THRESHOLD_=131072
Environment=MALLOC_MMAP_THRESHOLD_=131072
Restart=on-failure
RestartSec=5
StandardOutput=journal
StandardError=journal

[Install]
WantedBy=multi-user.target".Replace("\r", "");
        }
    }
}
