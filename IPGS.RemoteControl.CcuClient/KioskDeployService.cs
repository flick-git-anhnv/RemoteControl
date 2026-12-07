using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Renci.SshNet;

namespace IPGS.RemoteControl.CcuClient
{
    /// <summary>Một ứng dụng có thể dùng làm kiosk app — kết quả quét từ máy ZCU.</summary>
    public record KioskAppEntry(
        string Name,           // Tên thân thiện (từ .desktop Name=) — có thể rỗng
        string ExecCommand,    // Lệnh thực thi (Exec= đã loại %placeholder)
        bool IsRecommended,    // true nếu tên/lệnh chứa "ipgs" hoặc "kiosk"
        bool ExistsOnSystem    // true nếu binary tìm thấy trên PATH hoặc đường dẫn tuyệt đối
    );

    public enum DeployScope
    {
        All,
        MachineOnly,
        SoftwareOnly
    }

    public enum DisplayRotation
    {
        Normal,
        Right,
        Left,
        Inverted
    }

    public sealed record DisplayOutputProbeItem(
        string Name,
        bool IsPrimary,
        string? CurrentRotation);

    public sealed record DisplayProbeResult(
        IReadOnlyList<DisplayOutputProbeItem> Outputs,
        string? ConfiguredOutput,
        string? ConfiguredRotation,
        bool HasTouchCalibration,
        DisplayRotation? ProbedTouchRotation = null);

    public sealed class DisplayConfigOptions
    {
        public string Host { get; set; } = string.Empty;
        public int SshPort { get; set; } = 22;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string SudoPassword { get; set; } = string.Empty;
        public string OutputName { get; set; } = string.Empty;
        public DisplayRotation Rotation { get; set; } = DisplayRotation.Normal;
        public DisplayRotation? TouchRotation { get; set; }
        public bool PersistXorgMonitor { get; set; } = true;
        public bool RotateTouchscreen { get; set; } = true;
        public bool ApplyRuntimeXrandr { get; set; } = true;
        public bool ResetToDefault { get; set; } = false;
        public KioskTargetOs TargetOs { get; set; } = KioskTargetOs.Unknown;
    }

    /// <summary>
    /// Trạng thái thực tế của các tùy chọn Kiosk trên máy đích (null = không đọc được / không áp dụng).
    /// </summary>
    public sealed class KioskMachineProbeResult
    {
        public bool? HideTopBar { get; set; }
        public bool? DisableDesktopIcons { get; set; }
        public bool? InstallUnclutter { get; set; }
        public bool? BlockSleep { get; set; }
        public bool? EnableAutologin { get; set; }
        public bool? LockSingleWorkspace { get; set; }
        public bool? LockdownShell { get; set; }
        public bool? EnableFirewall { get; set; }

        // GNOME / Windows specific
        public bool? HideActivities { get; set; }
        public bool? HideWorkspaceSwitcher { get; set; }
        public bool? HideDash { get; set; }
        public bool? DisableUbuntuDock { get; set; }
        public bool? HideVirtualKeyboard { get; set; }
        public bool? DisableHotCorner { get; set; }
        public bool? SkipInitialSetup { get; set; }
    }

    public class KioskDeployOptions
    {
        public DeployScope Scope { get; set; } = DeployScope.All;
        public string Host { get; set; } = string.Empty;
        public int SshPort { get; set; } = 22;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string SudoPassword { get; set; } = string.Empty;

        /// <summary>
        /// F28: false (mặc định) = máy đích Ubuntu Desktop/GNOME Shell, dùng
        /// scripts/linux-kiosk/*.sh. true = máy đích Lubuntu (LXQt/Openbox/SDDM),
        /// dùng scripts/lubuntu-kiosk/*.sh — tham số script + cơ chế lockdown khác
        /// hẳn GNOME (không có gsettings/gnome-extensions), xem KioskDeployService.
        /// DeployAsync để biết cách map từng checkbox sang tham số của bản OS tương ứng.
        /// </summary>
        public bool IsLubuntu { get; set; } = false;

        /// <summary>Máy đích là Windows (OpenSSH for Windows) → chạy kịch bản PowerShell.</summary>
        public bool IsWindows { get; set; } = false;

        /// <summary>Hệ điều hành mục tiêu cụ thể.</summary>
        public KioskTargetOs TargetOs { get; set; } = KioskTargetOs.Unknown;

        /// <summary>Chế độ Custom Shell (Winlogon\Shell = AppExec) thay vì Explorer.</summary>
        public bool CustomShellKiosk { get; set; } = false;

        public string KioskUser { get; set; } = string.Empty;
        /// <summary>
        /// Lệnh autostart app kiosk. KHÔNG có giá trị mặc định — phải nạp danh sách
        /// thật từ máy ZCU (LoadKioskAppsAsync) hoặc user nhập tay. Default hardcoded
        /// cũ ("ipgskioskavalonia") gây deploy autostart trỏ tới binary không tồn tại (F12).
        /// </summary>
        public string AppExec { get; set; } = string.Empty;

        // ── Tab "Config máy tính" — mọi thứ liên quan đến máy/OS/UI (KHÔNG phải
        // update hay autostart phần mềm). Nửa đầu chạy qua 1-install-software.sh,
        // nửa sau qua 2-configure-system.sh — nhưng cùng nằm 1 tab vì đều là cấu
        // hình máy tính, không phải phần mềm.
        public bool HideTopBar { get; set; } = true;
        public bool HideActivities { get; set; } = true;
        public bool HideWorkspaceSwitcher { get; set; } = true;
        public bool HideDash { get; set; } = true;
        public bool InstallUnclutter { get; set; } = true;
        public bool HideVirtualKeyboard { get; set; } = true;
        public bool DisableHotCorner { get; set; } = true;

        /// <summary>
        /// Khóa còn 1 workspace tĩnh (dynamic-workspaces=false, num-workspaces=1) — chặn
        /// triệt để lỗi cử chỉ 2/3 ngón trên màn cảm ứng bị Mutter hiểu thành gesture
        /// chuyển workspace, làm app fullscreen "biến mất" sang workspace khác.
        /// </summary>
        public bool LockSingleWorkspace { get; set; } = true;

        /// <summary>
        /// F09: Khoá lối thoát kiosk bằng dconf system-wide + lock (/etc/dconf/db/local.d/).
        /// Vô hiệu phím Super (Activities overview), Alt+F2, Ctrl+Alt+T, Alt+Tab, Alt+F4,
        /// log out/user switching — user KHÔNG tự đổi lại được (key bị dconf lock).
        /// false = gỡ khoá (chế độ bảo trì cho quản trị viên).
        /// </summary>
        public bool LockdownShell { get; set; } = true;
        /// <summary>Tắt extension ubuntu-dock@ubuntu.com (thanh dock bên cạnh màn hình Ubuntu). Mặc định: true.</summary>
        public bool DisableUbuntuDock { get; set; } = true;

        /// <summary>
        /// Tắt extension ding@rastersoft.com (Desktop Icons NG — icon trên màn hình nền).
        /// false (mặc định) = GIỮ icon desktop — cần để click shortcut app mở được (F14).
        /// </summary>
        public bool DisableDesktopIcons { get; set; } = false;
        public bool BlockSleep { get; set; } = true;
        public bool SkipInitialSetup { get; set; } = true;
        public bool EnableAutologin { get; set; } = true;

        /// <summary>
        /// F21: trước đây LUÔN true (hardcoded) — giờ settable để UI có thể tách 2 nút Deploy
        /// độc lập theo tab. Nút "Deploy Config máy tính" set true (chạy 1-install-software.sh);
        /// nút "Deploy Config phần mềm" set false (bỏ qua — script này không đụng tới
        /// autostart/watchdog nên không cần chạy lại, tránh mất thời gian tải/cài extension
        /// GNOME không liên quan khi chỉ muốn đổi app autostart).
        /// </summary>
        public bool RunInstallSoftware { get; set; } = true;

        // ── Tab "Config phần mềm" — CHỈ update phần mềm + autostart phần mềm ──
        public bool DisableSoftwareUpdate { get; set; } = true;
        public bool EnableAutostart { get; set; } = true;

        /// <summary>
        /// F10: Cài systemd USER service tự khởi động lại app kiosk khi app bị đóng/crash
        /// (Restart=always + StartLimit chống vòng lặp vô hạn khi binary chưa tồn tại).
        /// Khi bật, app do service quản lý — autostart .desktop của app bị bỏ để tránh
        /// chạy 2 instance. false = gỡ service (app quay về autostart .desktop nếu bật).
        /// </summary>
        public bool EnableWatchdog { get; set; } = true;

        /// <summary>
        /// F27: Bật tường lửa ufw (cài nếu chưa có, luôn allow OpenSSH trước khi enable
        /// để không tự khoá mất SSH). false = ufw disable (giữ nguyên rule để bật lại
        /// nhanh, không xoá rule đã cấu hình).
        /// </summary>
        public bool EnableFirewall { get; set; } = true;

        /// <summary>F21: settable — cả 2 nút Deploy (Config máy tính / Config phần mềm) đều
        /// cần script này (2-configure-system.sh xử lý chung machine + software settings),
        /// nên mặc định luôn true cho cả 2 nút.</summary>
        public bool RunConfigureSystem { get; set; } = true;

        // Diff-only Deploy: bỏ qua từng mục không đổi so với trạng thái probe hiện tại
        public bool SkipPanel { get; set; } = false;
        public bool SkipDesktopIcons { get; set; } = false;
        public bool SkipUnclutter { get; set; } = false;
        public bool SkipSleep { get; set; } = false;
        public bool SkipLockDesktop { get; set; } = false;
        public bool SkipAutologin { get; set; } = false;
        public bool SkipLockdown { get; set; } = false;
        public bool SkipFirewall { get; set; } = false;

        public string? ScriptsSourceDir { get; set; }

    }

    /// <summary>
    /// Deploy kiosk setup (ẩn Top Bar/Dock + cấu hình autologin/autostart) TỪ XA qua SSH,
    /// port từ scripts/windows-tools/KioskDeployTool.ps1 (dùng plink/pscp) sang SSH.NET
    /// để chạy trực tiếp trong CcuUI, không cần cài PuTTY.
    /// </summary>
    public class KioskDeployService
    {
        private readonly ILogger<KioskDeployService>? _logger;

        public KioskDeployService(ILogger<KioskDeployService>? logger = null)
        {
            _logger = logger;
        }

        public Task<bool> TestSshConnectionAsync(KioskDeployOptions options, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                try
                {
                    using var client = SshClientFactory.CreateSsh(options.Host, options.SshPort, options.Username, options.Password);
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

        internal static string BuildWindowsRebootCommand() => "shutdown /r /t 1 /f";

        internal static string BuildLinuxRebootCommand(string? sudoPass)
        {
            const string innerReboot = "nohup sh -c 'sleep 1; PATH=\"$PATH:/sbin:/usr/sbin\" reboot' >/dev/null 2>&1 </dev/null &";
            return string.IsNullOrEmpty(sudoPass)
                ? $"if [ \"$(id -u)\" -eq 0 ]; then {innerReboot} else sudo -n sh -c 'nohup sh -c \"sleep 1; PATH=\\\"$PATH:/sbin:/usr/sbin\\\" reboot\" >/dev/null 2>&1 </dev/null &'; fi"
                : $"if [ \"$(id -u)\" -eq 0 ]; then {innerReboot} else printf '%s\\n' {ShellQuote.Quote(sudoPass)} | sudo -S -p '' sh -c 'nohup sh -c \"sleep 1; PATH=\\\"$PATH:/sbin:/usr/sbin\\\" reboot\" >/dev/null 2>&1 </dev/null &'; fi";
        }

        public Task RebootTargetAsync(KioskDeployOptions options, Action<string>? onLog = null, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                var log = onLog ?? (_ => { });
                log($"→ Đang gửi lệnh khởi động lại tới {options.Host}...");
                using var ssh = SshClientFactory.CreateSsh(options.Host, options.SshPort, options.Username, options.Password);
                ssh.Connect();
                try
                {
                    if (options.IsWindows || options.TargetOs == KioskTargetOs.Windows)
                    {
                        RunCommand(ssh, BuildWindowsRebootCommand(), log, silent: false, throwOnError: true,
                            errorContext: "Khởi động lại Windows");
                    }
                    else
                    {
                        string sudoPass = string.IsNullOrEmpty(options.SudoPassword) ? options.Password : options.SudoPassword;
                        RunCommand(ssh, BuildLinuxRebootCommand(sudoPass), log, silent: false, throwOnError: true,
                            errorContext: "Khởi động lại thiết bị Linux");
                    }

                    log("✓ Đã gửi lệnh khởi động lại thiết bị.");
                }
                finally
                {
                    if (ssh.IsConnected)
                        ssh.Disconnect();
                }
            }, cancellationToken);
        }

        /// <summary>
        /// F22: Reset màu màn hình ZCU — tắt Night Light, đưa gamma/brightness mọi output
        /// đang connected về mặc định (1.0:1.0:1.0 / 1.0). Dùng khi màn hình bị ám màu
        /// (VD xanh/tím) sau khi đổi session X11↔Wayland hoặc bật nhầm accessibility filter.
        /// Không đụng tới colord profile — verify thực tế (ZCU 192.168.0.102) cho thấy
        /// night-light/gamma là nguyên nhân phổ biến nhất, không phải colord.
        /// </summary>
        public Task<string> ResetDisplayColorAsync(string host, int port, string username, string password,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                using var ssh = SshClientFactory.CreateSsh(host, port, username, password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    throw new Exception("Không thể kết nối SSH tới máy để reset màu màn hình.");

                using var cmd = ssh.CreateCommand(
                    "gsettings set org.gnome.settings-daemon.plugins.color night-light-enabled false 2>&1; " +
                    "for out in $(DISPLAY=:0 xrandr --query 2>/dev/null | grep ' connected' | cut -d' ' -f1); do " +
                    "  DISPLAY=:0 xrandr --output \"$out\" --gamma 1.0:1.0:1.0 --brightness 1.0 2>&1; " +
                    "  echo \"reset gamma/brightness: $out\"; " +
                    "done",
                    Encoding.UTF8);
                cmd.Execute();
                ssh.Disconnect();

                string result = (cmd.Result ?? string.Empty).Trim();
                string error = (cmd.Error ?? string.Empty).Trim();
                return string.IsNullOrEmpty(result) ? error : result;
            }, cancellationToken);
        }

        public Task DeployAsync(KioskDeployOptions options, Action<string>? onLog = null, CancellationToken cancellationToken = default)
        {
            if (options.IsWindows || options.TargetOs == KioskTargetOs.Windows)
            {
                return DeployWindowsAsync(options, onLog, cancellationToken);
            }

            return Task.Run(() =>
            {
                void Log(string msg) => onLog?.Invoke(msg);

                if (!options.RunInstallSoftware && !options.RunConfigureSystem)
                {
                    Log("→ Không có thay đổi nào cần deploy — bỏ qua.");
                    return;
                }

                // F28: ScriptsSourceDir do caller truyền tay (VD test) LUÔN ưu tiên, bất kể
                // OS — chỉ tự resolve theo IsLubuntu khi không có override.
                string kioskSubDir = options.IsLubuntu ? "lubuntu-kiosk" : "linux-kiosk";
                string? scriptsDir = options.ScriptsSourceDir;
                if (string.IsNullOrEmpty(scriptsDir) || !Directory.Exists(scriptsDir))
                {
                    scriptsDir = ResolveKioskScriptsDir(kioskSubDir);
                }

                if (string.IsNullOrEmpty(scriptsDir))
                {
                    throw new DirectoryNotFoundException(
                        $"Không tìm thấy thư mục scripts/{kioskSubDir} (1-install-software.sh / 2-configure-system.sh).");
                }

                string script1 = Path.Combine(scriptsDir, "1-install-software.sh");
                string script2 = Path.Combine(scriptsDir, "2-configure-system.sh");

                Log($"=== Bắt đầu deploy tới {options.Username}@{options.Host} ===");
                Log($"📁 Bộ script: {scriptsDir}");

                using var ssh = SshClientFactory.CreateSsh(options.Host, options.SshPort, options.Username, options.Password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    throw new Exception("Không thể mở kết nối SSH tới máy kiosk.");

                // ── Bước 1: Upload scripts ────────────────────────────────────────
                Log("--- [1/2] Tải script lên máy kiosk qua SFTP ---");
                using (var sftp = SshClientFactory.CreateSftp(options.Host, options.SshPort, options.Username, options.Password))
                {
                    sftp.Connect();
                    if (options.RunInstallSoftware) UploadScript(sftp, script1, options.Username, Log);
                    if (options.RunConfigureSystem) UploadScript(sftp, script2, options.Username, Log);

                    // F16: upload sẵn 2 zip extension GNOME Shell (Just Perfection,
                    // Block Caribou 36) đã nhúng trong CcuUI/Resources/gnome-extensions —
                    // để 1-install-software.sh cài OFFLINE, không cần curl extensions.gnome.org.
                    // Không tìm thấy resource (build CcuUI cũ) → bỏ qua, script tự fallback
                    // về tải mạng như trước.
                    // F28: gnome-extensions (Just Perfection/Block Caribou) CHỈ dùng trên
                    // GNOME Shell — Lubuntu/LXQt không có gnome-extensions, bỏ qua upload.
                    if (options.RunInstallSoftware && !options.IsLubuntu)
                    {
                        string? extDir = ResolveResourceDir("gnome-extensions");
                        if (!string.IsNullOrEmpty(extDir))
                        {
                            const string remoteExtDir = "gnome-ext-offline";
                            string remoteExtDirFull = $"/home/{options.Username}/{remoteExtDir}";
                            if (!sftp.Exists(remoteExtDirFull)) sftp.CreateDirectory(remoteExtDirFull);
                            foreach (var zipFile in Directory.GetFiles(extDir, "*.zip"))
                            {
                                using var fs = File.OpenRead(zipFile);
                                sftp.UploadFile(fs, $"{remoteExtDirFull}/{Path.GetFileName(zipFile)}", true);
                            }
                            Log($"📤 Đã tải {Directory.GetFiles(extDir, "*.zip").Length} zip extension GNOME Shell (offline) lên {remoteExtDirFull}");
                        }
                    }

                    // F17: gói .deb curl/unzip/unclutter (Ubuntu 22.04 amd64) nhúng sẵn — dùng
                    // được cho CẢ Ubuntu lẫn Lubuntu (cùng base Ubuntu, cùng kiến trúc amd64).
                    // 1-install-software.sh (cả 2 bản OS) cài bằng dpkg -i thay vì apt ra mạng.
                    if (options.RunInstallSoftware)
                    {
                        string? debDir = ResolveResourceDir("kiosk-deb");
                        if (!string.IsNullOrEmpty(debDir))
                        {
                            const string remoteDebDir = "kiosk-deb-offline";
                            string remoteDebDirFull = $"/home/{options.Username}/{remoteDebDir}";
                            if (!sftp.Exists(remoteDebDirFull)) sftp.CreateDirectory(remoteDebDirFull);
                            foreach (var debFile in Directory.GetFiles(debDir, "*.deb"))
                            {
                                using var fs = File.OpenRead(debFile);
                                sftp.UploadFile(fs, $"{remoteDebDirFull}/{Path.GetFileName(debFile)}", true);
                            }
                            Log($"📤 Đã tải {Directory.GetFiles(debDir, "*.deb").Length} gói .deb (curl/unzip/unclutter offline) lên {remoteDebDirFull}");
                        }
                    }

                    sftp.Disconnect();
                }

                // ── Bước 2: Chạy scripts ─────────────────────────────────────────
                Log("--- [2/2] Chạy setup trên máy kiosk (có thể mất vài phút) ---");

                RunCommand(ssh, "chmod +x ~/1-install-software.sh ~/2-configure-system.sh 2>/dev/null; true", Log);

                // ── Truyền sudo password qua biến môi trường KIOSK_SUDO_PASS ──────
                //
                // VẤN ĐỀ GỐC: SSH.NET exec channel gọi execve() trực tiếp, KHÔNG qua shell.
                // Vì vậy dấu ';' và 'export' trong command string bị ignore hoàn toàn.
                // Ví dụ: "export KIOSK_SUDO_PASS='pw'; bash ~/script.sh" — exec channel
                // nhận chuỗi này như 1 file/program tên "export KIOSK_SUDO_PASS=..." → fail.
                //
                // FIX: Dùng lệnh `env VAR=val bash ~/script.sh` vì:
                //   - `env` là binary (/usr/bin/env), exec trực tiếp được, không cần shell.
                //   - `env` thiết lập biến môi trường RỒI exec bash — bash con kế thừa biến.
                //   - Script bash con chạy `bash ~/script.sh` cũng kế thừa từ bash cha.
                //   - Hàm _sudo() trong script dùng: echo "$KIOSK_SUDO_PASS" | sudo -S cmd
                //     → sudo đọc password từ stdin, không cần TTY.
                //
                // Escape password để an toàn trong env VAR='...' syntax — dùng helper
                // ShellQuote chung (Q12): single-quote bao quanh, ' bên trong → '\''.
                //
                // env command syntax: env VAR1=val1 VAR2=val2 command [args...]
                // Không cần shell để parse — env exec trực tiếp.
                // F16: GEXT_OFFLINE_DIR trỏ 1-install-software.sh tới thư mục zip extension
                // offline vừa upload ở trên (nếu có) — script tự bỏ qua nếu thư mục rỗng/không tồn tại.
                string scopeStr = options.Scope switch
                {
                    DeployScope.MachineOnly => "machine",
                    DeployScope.SoftwareOnly => "software",
                    _ => "all"
                };
                string skipEnv = BuildSkipEnvVars(options);
                string envCmd = $"env DISPLAY=:0 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/$(id -u)/bus KIOSK_SUDO_PASS={ShellQuote.Quote(options.SudoPassword)} DEPLOY_SCOPE={scopeStr} GEXT_OFFLINE_DIR=$HOME/gnome-ext-offline KIOSK_DEB_OFFLINE_DIR=$HOME/kiosk-deb-offline{(string.IsNullOrEmpty(skipEnv) ? "" : " " + skipEnv)}";

                if (options.RunInstallSoftware)
                {
                    Log("🔄 Đang chạy 1-install-software.sh (Config máy tính — phần extension/unclutter/bàn phím ảo)...");
                    // F28: Lubuntu (LXQt) chỉ có 3 tham số — không có khái niệm Activities/
                    // Workspace/Dash/bàn phím ảo GNOME. Ánh xạ HideTopBar→hide_panel (cùng
                    // ý nghĩa "ẩn thanh trên/panel"), DisableDesktopIcons→hide_desktop_icons
                    // (tái dùng checkbox có sẵn, không cần thêm UI riêng).
                    string args1 = BuildInstallSoftwareArgs(options);
                    RunCommand(ssh, $"{envCmd} bash ~/1-install-software.sh {args1}", Log,
                        throwOnError: true, errorContext: "1-install-software.sh");
                }

                if (options.RunConfigureSystem)
                {
                    Log($"🔄 Đang chạy 2-configure-system.sh (Scope: {scopeStr})...");
                    string kioskUser = string.IsNullOrEmpty(options.KioskUser) ? options.Username : options.KioskUser;

                    // Không còn default hardcoded: AppExec rỗng → 2-configure-system.sh sẽ
                    // rơi về "${2:-ipgskioskavalonia}" và đăng ký autostart trỏ tới binary
                    // có thể không tồn tại (F12). Chặn ngay tại đây thay vì deploy sai.
                    //
                    // F24: chỉ chặn khi THẬT SỰ cần AppExec — tức Autostart hoặc Watchdog
                    // đang bật. Trước đây chặn VÔ ĐIỀU KIỆN bất cứ khi nào RunConfigureSystem
                    // = true, kể cả khi deploy chỉ để áp dụng cấu hình máy (hot corner/dock/
                    // autologin/...) và cả Autostart lẫn Watchdog đều đã tắt — verify thật:
                    // nút "Deploy Config máy tính" (F21, không bắt buộc App exec ở tầng UI)
                    // vẫn bị chặn ở đây vì check này độc lập, không biết Autostart/Watchdog
                    // có bật hay không.
                    if (options.Scope != DeployScope.MachineOnly && string.IsNullOrWhiteSpace(options.AppExec) && (options.EnableAutostart || options.EnableWatchdog))
                        throw new Exception(
                            "Chưa chọn lệnh autostart app (App exec) — cần thiết vì Autostart hoặc Watchdog đang bật. " +
                            "Bấm '🔄 Nạp DS' để nạp danh sách ứng dụng thật từ máy đích rồi chọn, hoặc nhập tay lệnh.");

                    // F28: 2 bản OS có SỐ THAM SỐ VÀ Ý NGHĨA KHÁC NHAU — không dùng chung
                    // args2 được. Lubuntu (scripts/lubuntu-kiosk/2-configure-system.sh) chỉ
                    // có 8 tham số kể từ $3 (không có hotcorner/ubuntu-dock/desktop-icons/
                    // initial-setup riêng — LXQt không có các khái niệm này):
                    //   $3=block_sleep $4=enable_autologin $5=disable_sw_update
                    //   $6=enable_autostart $7=lock_single_desktop $8=lockdown_shell
                    //   $9=enable_watchdog $10=enable_firewall
                    // Ubuntu/GNOME (scripts/linux-kiosk/2-configure-system.sh) có 12 tham số
                    // kể từ $3:
                    //   $3=disable_hotcorner $4=disable_ubuntu_dock $5=disable_desktop_icons
                    //   $6=block_sleep $7=skip_initial_setup $8=enable_autologin
                    //   $9=disable_sw_update $10=enable_autostart $11=lock_single_workspace
                    //   $12=lockdown_shell $13=enable_watchdog $14=enable_firewall (F27)
                    string args2 = BuildConfigureSystemArgs(options);
                    // S1: quote đúng chuẩn POSIX — bản cũ '{kioskUser}' không escape '
                    // bên trong nên giá trị chứa ' có thể break-out khỏi quote.
                    // F08: throwOnError — trước đây exit code của script bị bỏ qua hoàn toàn,
                    // script fail (VD autologin không ghi được do sudo sai mật khẩu) vẫn
                    // hiện "HOÀN THÀNH" → user tưởng autologin đã cài mà thực tế chưa.
                    RunCommand(ssh, $"{envCmd} bash ~/2-configure-system.sh {ShellQuote.Quote(kioskUser)} {ShellQuote.Quote(options.AppExec)} {args2}", Log,
                        throwOnError: true, errorContext: "2-configure-system.sh (autologin/cấu hình hệ thống)");
                }

                ssh.Disconnect();
                Log("=== HOÀN THÀNH — nhớ RESTART máy kiosk để áp dụng autologin + autostart. ===");
            }, cancellationToken);
        }

        /// <summary>
        /// Deploy kiosk setup cho máy đích Windows qua PowerShell/SSH.
        /// Áp dụng các chính sách Registry và cấu hình hệ thống đã được kiểm chứng trên Windows 10/11 Home/Pro:
        /// NoDesktop, AutoHideTaskbar (StuckRects3), DisableTaskMgr, DisableLockWorkstation, NoWinKeys,
        /// NoRun, DisableNotificationCenter, AllowEdgeSwipe, Powercfg (Standby/Monitor 0), AutoAdminLogon,
        /// NoAutoRebootWithLoggedOnUsers, Firewall, và tương tác khởi động lại Explorer trong session người dùng.
        /// </summary>
        public Task DeployWindowsAsync(KioskDeployOptions options, Action<string>? onLog = null, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                void Log(string msg) => onLog?.Invoke(msg);

                Log($"=== Bắt đầu deploy Kiosk tới máy Windows {options.Username}@{options.Host}:{options.SshPort} ===");

                using var ssh = SshClientFactory.CreateSsh(options.Host, options.SshPort, options.Username, options.Password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    throw new Exception("Không thể mở kết nối SSH tới máy Windows.");

                string scriptContent = GenerateWindowsDeployScript(options);

                string tempFileName = $"deploy_kiosk_{Environment.TickCount64 & 0xFFFF}.ps1";
                string sftpPath = $"AppData/Local/Temp/{tempFileName}";
                string psExecPath = $"$env:USERPROFILE/AppData/Local/Temp/{tempFileName}";

                Log("📤 Đang tải kịch bản deploy PowerShell lên máy Windows...");
                using (var sftp = SshClientFactory.CreateSftp(options.Host, options.SshPort, options.Username, options.Password))
                {
                    sftp.Connect();
                    // G033: PowerShell 5.1 trên Windows bắt buộc UTF-8 CÓ BOM, nếu không sẽ đọc theo ANSI CP1252 làm vỡ chuỗi tiếng Việt và hỏng dấu nháy/ampersand.
                    byte[] scriptBytes = Utf8WithBom(scriptContent);
                    using var ms = new MemoryStream(scriptBytes);
                    sftp.UploadFile(ms, sftpPath, true);
                    sftp.Disconnect();
                }

                Log("🔄 Đang thực thi kịch bản Windows Kiosk Setup qua PowerShell...");
                RunCommand(ssh, $"powershell.exe -ExecutionPolicy Bypass -File \"{psExecPath}\"", Log, throwOnError: true, errorContext: "deploy_kiosk.ps1");

                RunCommand(ssh, $"powershell.exe -Command \"Remove-Item '{psExecPath}' -Force -ErrorAction SilentlyContinue\"", Log, silent: true);

                ssh.Disconnect();
                Log("=== HOÀN THÀNH — Đã áp dụng toàn bộ cấu hình Kiosk cho máy Windows. ===");
            }, cancellationToken);
        }

        /// <summary>
        /// Sinh kịch bản PowerShell cấu hình Kiosk cho máy Windows dựa trên KioskDeployOptions.
        /// </summary>
        internal static string GenerateWindowsDeployScript(KioskDeployOptions options)
        {
            string kioskUser = string.IsNullOrWhiteSpace(options.KioskUser) ? options.Username : options.KioskUser;
            string kioskPass = string.IsNullOrWhiteSpace(options.Password) ? "" : options.Password;

            var sb = new StringBuilder();
            sb.AppendLine("# Windows Kiosk Deployment Script generated by CCU");
            sb.AppendLine("$ErrorActionPreference = 'Continue'");
            // Xuất UTF-8 (không BOM): sshd chạy powershell với stdout theo code page OEM (437/850) → tiếng Việt
            // bị mất dấu thành '?' hoặc ký tự lỗi khi CCU giải mã UTF-8. Phải đặt TRƯỚC mọi Write-Output.
            sb.AppendLine("try { & chcp.com 65001 | Out-Null } catch { }");
            sb.AppendLine("try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false) } catch { }");
            sb.AppendLine("$OutputEncoding = New-Object System.Text.UTF8Encoding($false)");
            sb.AppendLine("Write-Output '--- [Windows Kiosk Setup] Bắt đầu thiết lập cấu hình ---'");

            bool isMachineScope = options.Scope == DeployScope.MachineOnly || options.Scope == DeployScope.All;
            bool isSoftwareScope = options.Scope == DeployScope.SoftwareOnly || options.Scope == DeployScope.All;

            if (isMachineScope)
            {
                sb.AppendLine("Write-Output '>>> Cấu hình Registry & Policies máy tính...'");

                // 1. NoDesktop (Ẩn icon Desktop)
                if (options.DisableDesktopIcons)
                {
                    sb.AppendLine("if (-not (Test-Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer')) { New-Item -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies' -Name 'Explorer' -Force -ErrorAction SilentlyContinue | Out-Null }");
                    sb.AppendLine("Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoDesktop' -Value 1 -Type DWord -Force");
                    sb.AppendLine("Write-Output '  [+] Đã bật: Ẩn toàn bộ icon trên Desktop (NoDesktop)'");
                }
                else
                {
                    sb.AppendLine("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoDesktop' -Force -ErrorAction SilentlyContinue");
                    sb.AppendLine("Write-Output '  [-] Đã tắt: Hiện lại icon trên Desktop'");
                }

                // 2. AutoHideTaskbar (StuckRects3 byte 8)
                byte taskbarByte = options.HideTopBar ? (byte)0x03 : (byte)0x02;
                sb.AppendLine("$stuckPath = 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StuckRects3'");
                sb.AppendLine("if (Test-Path $stuckPath) {");
                sb.AppendLine("    $val = (Get-ItemProperty -Path $stuckPath).Settings;");
                sb.AppendLine("    if ($val -and $val.Length -ge 9) {");
                sb.AppendLine($"        $val[8] = {taskbarByte};");
                sb.AppendLine("        Set-ItemProperty -Path $stuckPath -Name 'Settings' -Value $val;");
                sb.AppendLine($"        Write-Output '  [+] Đã cập nhật: Tự động ẩn thanh Taskbar (StuckRects3 byte 8 = 0x{taskbarByte:X2})'");
                sb.AppendLine("    }");
                sb.AppendLine("}");

                // 3. DisableTaskMgr (Chặn Task Manager)
                if (options.LockdownShell)
                {
                    sb.AppendLine("if (-not (Test-Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System')) { New-Item -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies' -Name 'System' -Force -ErrorAction SilentlyContinue | Out-Null }");
                    sb.AppendLine("Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System' -Name 'DisableTaskMgr' -Value 1 -Type DWord -Force");
                    sb.AppendLine("Write-Output '  [+] Đã bật: Chặn Task Manager (DisableTaskMgr / Ctrl+Shift+Esc)'");
                }
                else
                {
                    sb.AppendLine("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System' -Name 'DisableTaskMgr' -Force -ErrorAction SilentlyContinue");
                    sb.AppendLine("Write-Output '  [-] Đã tắt: Cho phép mở Task Manager'");
                }

                // 4. DisableLockWorkstation (Chặn Win+L)
                if (options.LockSingleWorkspace)
                {
                    sb.AppendLine("if (-not (Test-Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System')) { New-Item -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies' -Name 'System' -Force -ErrorAction SilentlyContinue | Out-Null }");
                    sb.AppendLine("Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System' -Name 'DisableLockWorkstation' -Value 1 -Type DWord -Force");
                    sb.AppendLine("Write-Output '  [+] Đã bật: Chặn khóa máy Win+L (DisableLockWorkstation)'");
                }
                else
                {
                    sb.AppendLine("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System' -Name 'DisableLockWorkstation' -Force -ErrorAction SilentlyContinue");
                    sb.AppendLine("Write-Output '  [-] Đã tắt: Cho phép khóa máy Win+L'");
                }

                // 5. NoWinKeys (Chặn toàn bộ phím tắt Windows Key)
                if (options.HideActivities)
                {
                    sb.AppendLine("if (-not (Test-Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer')) { New-Item -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies' -Name 'Explorer' -Force -ErrorAction SilentlyContinue | Out-Null }");
                    sb.AppendLine("Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoWinKeys' -Value 1 -Type DWord -Force");
                    sb.AppendLine("Write-Output '  [+] Đã bật: Chặn toàn bộ phím tắt Windows Key (NoWinKeys: Win+R, Win+E, Win+X...)'");
                }
                else
                {
                    sb.AppendLine("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoWinKeys' -Force -ErrorAction SilentlyContinue");
                    sb.AppendLine("Write-Output '  [-] Đã tắt: Cho phép dùng phím tắt Windows Key'");
                }

                // 6. NoRun (Chặn hộp thoại Run Win+R)
                if (options.DisableUbuntuDock)
                {
                    sb.AppendLine("if (-not (Test-Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer')) { New-Item -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies' -Name 'Explorer' -Force -ErrorAction SilentlyContinue | Out-Null }");
                    sb.AppendLine("Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoRun' -Value 1 -Type DWord -Force");
                    sb.AppendLine("Write-Output '  [+] Đã bật: Chặn hộp thoại Run (NoRun)'");
                }
                else
                {
                    sb.AppendLine("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoRun' -Force -ErrorAction SilentlyContinue");
                    sb.AppendLine("Write-Output '  [-] Đã tắt: Cho phép mở hộp thoại Run'");
                }

                // 7. DisableNotificationCenter (Chặn Action Center / Notifications)
                if (options.HideDash)
                {
                    sb.AppendLine("if (-not (Test-Path 'HKCU:\\Software\\Policies\\Microsoft\\Windows\\Explorer')) { New-Item -Path 'HKCU:\\Software\\Policies\\Microsoft\\Windows' -Name 'Explorer' -Force -ErrorAction SilentlyContinue | Out-Null }");
                    sb.AppendLine("Set-ItemProperty -Path 'HKCU:\\Software\\Policies\\Microsoft\\Windows\\Explorer' -Name 'DisableNotificationCenter' -Value 1 -Type DWord -Force");
                    sb.AppendLine("Write-Output '  [+] Đã bật: Chặn Action Center & thông báo (DisableNotificationCenter)'");
                }
                else
                {
                    sb.AppendLine("Remove-ItemProperty -Path 'HKCU:\\Software\\Policies\\Microsoft\\Windows\\Explorer' -Name 'DisableNotificationCenter' -Force -ErrorAction SilentlyContinue");
                    sb.AppendLine("Write-Output '  [-] Đã tắt: Bật lại Action Center'");
                }

                // 8. AllowEdgeSwipe (Chặn vuốt mép màn hình cảm ứng)
                if (options.HideWorkspaceSwitcher)
                {
                    sb.AppendLine("if (-not (Test-Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\EdgeUI')) { New-Item -Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows' -Name 'EdgeUI' -Force -ErrorAction SilentlyContinue | Out-Null }");
                    sb.AppendLine("Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\EdgeUI' -Name 'AllowEdgeSwipe' -Value 0 -Type DWord -Force");
                    sb.AppendLine("Write-Output '  [+] Đã bật: Chặn vuốt mép màn hình cảm ứng (AllowEdgeSwipe = 0)'");
                }
                else
                {
                    sb.AppendLine("Remove-ItemProperty -Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\EdgeUI' -Name 'AllowEdgeSwipe' -Force -ErrorAction SilentlyContinue");
                    sb.AppendLine("Write-Output '  [-] Đã tắt: Cho phép vuốt mép màn hình cảm ứng'");
                }

                // 9. BlockSleep (powercfg)
                if (options.BlockSleep)
                {
                    sb.AppendLine("powercfg /change standby-timeout-ac 0");
                    sb.AppendLine("powercfg /change monitor-timeout-ac 0");
                    sb.AppendLine("powercfg /change hibernate-timeout-ac 0");
                    sb.AppendLine("Write-Output '  [+] Đã bật: Chặn Sleep & tắt màn hình khi cắm điện (Powercfg)'");
                }

                // 10. EnableAutologin
                if (options.EnableAutologin && !string.IsNullOrWhiteSpace(kioskUser))
                {
                    sb.AppendLine($"Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon' -Name 'AutoAdminLogon' -Value '1' -Type String -Force");
                    sb.AppendLine($"Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon' -Name 'DefaultUserName' -Value '{kioskUser}' -Type String -Force");
                    if (!string.IsNullOrEmpty(kioskPass))
                    {
                        sb.AppendLine($"Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon' -Name 'DefaultPassword' -Value '{kioskPass}' -Type String -Force");
                    }
                    sb.AppendLine($"Write-Output '  [+] Đã cấu hình: Tự động đăng nhập Windows (AutoAdminLogon cho user {kioskUser})'");
                }

                // 11. DisableWindowsUpdateReboot
                if (options.SkipInitialSetup)
                {
                    sb.AppendLine("if (-not (Test-Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU')) { New-Item -Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate' -Name 'AU' -Force -ErrorAction SilentlyContinue | Out-Null }");
                    sb.AppendLine("Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU' -Name 'NoAutoRebootWithLoggedOnUsers' -Value 1 -Type DWord -Force");
                    sb.AppendLine("Write-Output '  [+] Đã bật: Chặn Windows Update tự động Reboot'");
                }

                // 12. Firewall
                if (options.EnableFirewall)
                {
                    sb.AppendLine("netsh advfirewall set allprofiles state on");
                    sb.AppendLine("netsh advfirewall firewall add rule name='Kztek-WinAgent' dir=in action=allow protocol=TCP localport=17600 2>$null");
                    sb.AppendLine("netsh advfirewall firewall add rule name='Kztek-SSH' dir=in action=allow protocol=TCP localport=22 2>$null");
                    sb.AppendLine("Write-Output '  [+] Đã bật: Tường lửa Windows (Mở port 22 SSH + 17600 WinAgent)'");
                }

                // Khởi động lại Explorer tương tác trên Session người dùng để áp dụng ngay
                sb.AppendLine("Write-Output '>>> Khởi động lại Explorer trong phiên màn hình để áp dụng...'");
                sb.AppendLine("taskkill /f /im explorer.exe 2>$null");
                sb.AppendLine($"schtasks /create /tn 'RstExpKiosk' /tr 'C:\\Windows\\explorer.exe' /sc ONCE /st 00:00 /ru '{kioskUser}' /rp '{kioskPass}' /rl HIGHEST /it /f 2>$null");
                sb.AppendLine("schtasks /run /tn 'RstExpKiosk' 2>$null");
                sb.AppendLine("Start-Sleep -Seconds 2");
                sb.AppendLine("schtasks /delete /tn 'RstExpKiosk' /f 2>$null");
            }

            if (isSoftwareScope)
            {
                sb.AppendLine("Write-Output '>>> Cấu hình Autostart & Watchdog phần mềm...'");
                if (options.CustomShellKiosk && !string.IsNullOrWhiteSpace(options.AppExec))
                {
                    sb.AppendLine($"Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon' -Name 'Shell' -Value '{options.AppExec}' -Type String -Force");
                    sb.AppendLine($"Write-Output '  [+] Đã đặt: Chế độ Custom Shell (Winlogon\\Shell = {options.AppExec})'");
                }
                else
                {
                    sb.AppendLine("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon' -Name 'Shell' -Force -ErrorAction SilentlyContinue");
                }

                if (options.EnableAutostart && !string.IsNullOrWhiteSpace(options.AppExec))
                {
                    sb.AppendLine($"Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Run' -Name 'KioskApp' -Value '{options.AppExec}' -Type String -Force");
                    sb.AppendLine($"Write-Output '  [+] Đã đăng ký: Autostart khởi động cùng Windows ({options.AppExec})'");
                }
                else
                {
                    sb.AppendLine("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Run' -Name 'KioskApp' -Force -ErrorAction SilentlyContinue");
                    sb.AppendLine("Write-Output '  [-] Đã tắt: Autostart khởi động cùng Windows'");
                }

                if (options.EnableWatchdog && !string.IsNullOrWhiteSpace(options.AppExec))
                {
                    string appExeName = Path.GetFileNameWithoutExtension(options.AppExec);
                    sb.AppendLine("$watchdogScript = @\"");
                    sb.AppendLine($"if (-not (Get-Process -Name '{appExeName}' -ErrorAction SilentlyContinue)) {{");
                    sb.AppendLine($"    Start-Process '{options.AppExec}'");
                    sb.AppendLine("}");
                    sb.AppendLine("\"@");
                    sb.AppendLine("$watchdogPath = \"$env:LOCALAPPDATA\\Kztek\\kiosk_watchdog.ps1\"");
                    sb.AppendLine("New-Item -ItemType Directory -Path (Split-Path $watchdogPath) -Force -ErrorAction SilentlyContinue | Out-Null");
                    sb.AppendLine("Set-Content -Path $watchdogPath -Value $watchdogScript -Force");
                    sb.AppendLine($"schtasks /create /tn 'KztekKioskWatchdog' /tr \"powershell.exe -WindowStyle Hidden -ExecutionPolicy Bypass -File `\"$watchdogPath`\"\" /sc MINUTE /mo 1 /ru '{kioskUser}' /rp '{kioskPass}' /rl HIGHEST /it /f 2>$null");
                    sb.AppendLine("Write-Output '  [+] Đã cài: Watchdog tự động giám sát và bật lại app kiosk nếu bị đóng'");
                }
                else
                {
                    sb.AppendLine("schtasks /delete /tn 'KztekKioskWatchdog' /f 2>$null");
                    sb.AppendLine("Remove-Item -Path \"$env:LOCALAPPDATA\\Kztek\\kiosk_watchdog.ps1\" -Force -ErrorAction SilentlyContinue | Out-Null");
                    sb.AppendLine("Write-Output '  [-] Đã tắt: Watchdog giám sát'");
                }
            }

            sb.AppendLine("Write-Output '--- [Windows Kiosk Setup] Hoàn thành cấu hình Kiosk ---'");
            return sb.ToString();
        }

        private static string B(bool value) => value ? "1" : "0";

        /// <summary>Tham số vị trí cho 1-install-software.sh — Lubuntu 3 tham số, Ubuntu/GNOME 6 tham số.</summary>
        internal static string BuildInstallSoftwareArgs(KioskDeployOptions options) => options.IsLubuntu
            ? $"{B(options.HideTopBar)} {B(options.DisableDesktopIcons)} {B(options.InstallUnclutter)}"
            : $"{B(options.HideTopBar)} {B(options.HideActivities)} {B(options.HideWorkspaceSwitcher)} {B(options.HideDash)} {B(options.InstallUnclutter)} {B(options.HideVirtualKeyboard)}";

        /// <summary>Tham số từ $3 cho 2-configure-system.sh — Lubuntu 8 tham số ($3..$10), Ubuntu/GNOME 12 tham số ($3..$14).</summary>
        internal static string BuildConfigureSystemArgs(KioskDeployOptions options) => options.IsLubuntu
            ? $"{B(options.BlockSleep)} {B(options.EnableAutologin)} {B(options.DisableSoftwareUpdate)} {B(options.EnableAutostart)} {B(options.LockSingleWorkspace)} {B(options.LockdownShell)} {B(options.EnableWatchdog)} {B(options.EnableFirewall)}"
            : $"{B(options.DisableHotCorner)} {B(options.DisableUbuntuDock)} {B(options.DisableDesktopIcons)} {B(options.BlockSleep)} {B(options.SkipInitialSetup)} {B(options.EnableAutologin)} {B(options.DisableSoftwareUpdate)} {B(options.EnableAutostart)} {B(options.LockSingleWorkspace)} {B(options.LockdownShell)} {B(options.EnableWatchdog)} {B(options.EnableFirewall)}";

        internal static string BuildSkipEnvVars(KioskDeployOptions options)
        {
            var parts = new List<string>(8);
            if (options.SkipPanel) parts.Add("SKIP_PANEL=1");
            if (options.SkipDesktopIcons) parts.Add("SKIP_DESKTOP_ICONS=1");
            if (options.SkipUnclutter) parts.Add("SKIP_UNCLUTTER=1");
            if (options.SkipSleep) parts.Add("SKIP_SLEEP=1");
            if (options.SkipLockDesktop) parts.Add("SKIP_LOCK_DESKTOP=1");
            if (options.SkipAutologin) parts.Add("SKIP_AUTOLOGIN=1");
            if (options.SkipLockdown) parts.Add("SKIP_LOCKDOWN=1");
            if (options.SkipFirewall) parts.Add("SKIP_FIREWALL=1");
            return string.Join(" ", parts);
        }

        // ─────────────────────────────────────────────────────────────────────
        // ProbeMachineStateAsync — đọc cấu hình Kiosk hiện tại trên máy đích
        // ─────────────────────────────────────────────────────────────────────

        private const string LinuxFirewallProbeSnippet =
            "ufw_s=$(sudo -n ufw status 2>/dev/null || true); " +
            "if printf '%s\\n' \"$ufw_s\" | grep -qi 'Status: active'; then echo FIREWALL=1; " +
            "elif printf '%s\\n' \"$ufw_s\" | grep -qi 'Status: inactive'; then echo FIREWALL=0; " +
            "elif grep -qi '^ENABLED=yes' /etc/ufw/ufw.conf 2>/dev/null; then echo FIREWALL=1; " +
            "else echo FIREWALL=0; fi";

        internal static string BuildLubuntuProbeCommand() =>
            "if grep -qi '^Hidden=true' ~/.config/autostart/lxqt-panel.desktop 2>/dev/null || grep -qi '^Hidden=true' ~/.config/autostart/lxqtpanel.desktop 2>/dev/null; then echo HIDE_PANEL=1; else echo HIDE_PANEL=0; fi; " +
            "if grep -qi '^Hidden=true' ~/.config/autostart/lxqt-desktop.desktop 2>/dev/null || grep -qi '^Hidden=true' ~/.config/autostart/pcmanfm-qt-desktop-pref.desktop 2>/dev/null; then echo HIDE_DESKTOP=1; else echo HIDE_DESKTOP=0; fi; " +
            "if dpkg -s unclutter >/dev/null 2>&1 && ([ -f ~/.config/autostart/unclutter.desktop ] || grep -Eq '^START_UNCLUTTER=\"?true\"?' /etc/default/unclutter 2>/dev/null); then echo UNCLUTTER=1; else echo UNCLUTTER=0; fi; " +
            "if [ \"$(systemctl is-enabled sleep.target 2>/dev/null)\" = \"masked\" ]; then echo BLOCK_SLEEP=1; else echo BLOCK_SLEEP=0; fi; " +
            "if [ -f /etc/sddm.conf.d/60-kiosk-autologin.conf ] || [ -f /etc/lightdm/lightdm.conf.d/60-kiosk-autologin.conf ]; then echo AUTOLOGIN=1; else echo AUTOLOGIN=0; fi; " +
            "if [ -f ~/.config/openbox/rc.xml ] && awk '/<desktops>/{f=1} f&&/<number>1<\\/number>/{ok=1} /<\\/desktops>/{f=0} END{exit !ok}' ~/.config/openbox/rc.xml 2>/dev/null; then echo LOCK_DESKTOP=1; else echo LOCK_DESKTOP=0; fi; " +
            "if awk '/^\\[Super_L/{f=1;next} /^\\[/{f=0} f&&/^Enabled[ \\t]*=[ \\t]*false/{ok=1} END{exit !ok}' ~/.config/lxqt/globalkeyshortcuts.conf 2>/dev/null || [ -s ~/.config/openbox/kiosk-removed-keybinds.xml ]; then echo LOCKDOWN_SHELL=1; else echo LOCKDOWN_SHELL=0; fi; " +
            LinuxFirewallProbeSnippet;

        internal static string BuildUbuntuGnomeProbeCommand() =>
            "export DBUS_SESSION_BUS_ADDRESS=\"${DBUS_SESSION_BUS_ADDRESS:-unix:path=/run/user/$(id -u)/bus}\"; " +
            "v=$(dconf read /org/gnome/shell/extensions/just-perfection/panel 2>/dev/null); if [ \"$v\" = \"false\" ]; then echo HIDE_PANEL=1; elif [ \"$v\" = \"true\" ]; then echo HIDE_PANEL=0; fi; " +
            "v=$(dconf read /org/gnome/shell/extensions/just-perfection/activities-button 2>/dev/null); if [ \"$v\" = \"false\" ]; then echo HIDE_ACTIVITIES=1; elif [ \"$v\" = \"true\" ]; then echo HIDE_ACTIVITIES=0; fi; " +
            "v=$(dconf read /org/gnome/shell/extensions/just-perfection/workspace-switcher-should-show 2>/dev/null); if [ \"$v\" = \"false\" ]; then echo HIDE_WORKSPACE=1; elif [ \"$v\" = \"true\" ]; then echo HIDE_WORKSPACE=0; fi; " +
            "v=$(dconf read /org/gnome/shell/extensions/just-perfection/dash 2>/dev/null); if [ \"$v\" = \"false\" ]; then echo HIDE_DASH=1; elif [ \"$v\" = \"true\" ]; then echo HIDE_DASH=0; fi; " +
            "if dpkg -s unclutter >/dev/null 2>&1 && ([ -f ~/.config/autostart/unclutter.desktop ] || grep -Eq '^START_UNCLUTTER=\"?true\"?' /etc/default/unclutter 2>/dev/null); then echo UNCLUTTER=1; else echo UNCLUTTER=0; fi; " +
            "if gnome-extensions list --enabled 2>/dev/null | grep -qi 'block-caribou'; then echo HIDE_KEYBOARD=1; elif gnome-extensions list 2>/dev/null | grep -qi 'block-caribou'; then echo HIDE_KEYBOARD=0; elif dconf read /org/gnome/shell/enabled-extensions 2>/dev/null | grep -qi 'block-caribou'; then echo HIDE_KEYBOARD=1; elif dconf read /org/gnome/shell/disabled-extensions 2>/dev/null | grep -qi 'block-caribou'; then echo HIDE_KEYBOARD=0; fi; " +
            "v=$(gsettings get org.gnome.desktop.interface enable-hot-corners 2>/dev/null); if [ \"$v\" = \"false\" ]; then echo HOT_CORNER=1; elif [ \"$v\" = \"true\" ]; then echo HOT_CORNER=0; fi; " +
            "if gnome-extensions list --disabled 2>/dev/null | grep -qi 'ubuntu-dock'; then echo DISABLE_UBUNTU_DOCK=1; elif gnome-extensions list --enabled 2>/dev/null | grep -qi 'ubuntu-dock'; then echo DISABLE_UBUNTU_DOCK=0; elif dconf read /org/gnome/shell/disabled-extensions 2>/dev/null | grep -qi 'ubuntu-dock'; then echo DISABLE_UBUNTU_DOCK=1; elif dconf read /org/gnome/shell/enabled-extensions 2>/dev/null | grep -qi 'ubuntu-dock'; then echo DISABLE_UBUNTU_DOCK=0; fi; " +
            "if gnome-extensions list --disabled 2>/dev/null | grep -qi 'ding@rastersoft.com'; then echo HIDE_DESKTOP=1; elif gnome-extensions list --enabled 2>/dev/null | grep -qi 'ding@rastersoft.com'; then echo HIDE_DESKTOP=0; elif dconf read /org/gnome/shell/disabled-extensions 2>/dev/null | grep -qi 'ding@rastersoft.com'; then echo HIDE_DESKTOP=1; elif dconf read /org/gnome/shell/enabled-extensions 2>/dev/null | grep -qi 'ding@rastersoft.com'; then echo HIDE_DESKTOP=0; fi; " +
            "if [ \"$(systemctl is-enabled sleep.target 2>/dev/null)\" = \"masked\" ]; then echo BLOCK_SLEEP=1; else echo BLOCK_SLEEP=0; fi; " +
            "if [ -f ~/.config/gnome-initial-setup-done ]; then echo SKIP_INITIAL_SETUP=1; else echo SKIP_INITIAL_SETUP=0; fi; " +
            "if grep -qiE '^AutomaticLoginEnable[[:space:]]*=[[:space:]]*true' /etc/gdm3/custom.conf /etc/gdm/custom.conf 2>/dev/null; then echo AUTOLOGIN=1; else echo AUTOLOGIN=0; fi; " +
            "dw=$(gsettings get org.gnome.mutter dynamic-workspaces 2>/dev/null); nw=$(gsettings get org.gnome.desktop.wm.preferences num-workspaces 2>/dev/null); if [ \"$dw\" = \"false\" ] && [ \"$nw\" = \"1\" ]; then echo LOCK_DESKTOP=1; elif [ -n \"$dw\" ]; then echo LOCK_DESKTOP=0; fi; " +
            "if [ -f /etc/dconf/db/local.d/locks/00-kiosk-lockdown ] || [ -f /etc/dconf/db/local.d/locks/kiosk-lockdown ]; then echo LOCKDOWN_SHELL=1; else echo LOCKDOWN_SHELL=0; fi; " +
            LinuxFirewallProbeSnippet;

        internal const string WindowsProbeScript =
            "$ProgressPreference='SilentlyContinue'; " +
            "[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; " +
            "$sr=(Get-ItemProperty 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StuckRects3' -ErrorAction SilentlyContinue).Settings; " +
            "if($sr -and $sr.Length -ge 9){if($sr[8] -eq 3){'HIDE_PANEL=1'}else{'HIDE_PANEL=0'}}; " +
            "$exp=Get-ItemProperty 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -ErrorAction SilentlyContinue; " +
            "if($exp -and $exp.NoDesktop -eq 1){'HIDE_DESKTOP=1'}else{'HIDE_DESKTOP=0'}; " +
            "if($exp -and $exp.NoWinKeys -eq 1){'HIDE_ACTIVITIES=1'}else{'HIDE_ACTIVITIES=0'}; " +
            "if($exp -and $exp.NoRun -eq 1){'DISABLE_UBUNTU_DOCK=1'}else{'DISABLE_UBUNTU_DOCK=0'}; " +
            "$polExp=Get-ItemProperty 'HKCU:\\Software\\Policies\\Microsoft\\Windows\\Explorer' -ErrorAction SilentlyContinue; " +
            "if($polExp -and $polExp.DisableNotificationCenter -eq 1){'HIDE_DASH=1'}else{'HIDE_DASH=0'}; " +
            "$sys=Get-ItemProperty 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System' -ErrorAction SilentlyContinue; " +
            "if($sys -and $sys.DisableTaskMgr -eq 1){'LOCKDOWN_SHELL=1'}else{'LOCKDOWN_SHELL=0'}; " +
            "if($sys -and $sys.DisableLockWorkstation -eq 1){'LOCK_DESKTOP=1'}else{'LOCK_DESKTOP=0'}; " +
            "$edge=Get-ItemProperty 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\EdgeUI' -ErrorAction SilentlyContinue; " +
            "if($edge -and $edge.AllowEdgeSwipe -eq 0){'HIDE_WORKSPACE=1'}else{'HIDE_WORKSPACE=0'}; " +
            "$wl=Get-ItemProperty 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon' -ErrorAction SilentlyContinue; " +
            "if($wl -and $wl.AutoAdminLogon -eq '1'){'AUTOLOGIN=1'}else{'AUTOLOGIN=0'}; " +
            "$wu=Get-ItemProperty 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU' -ErrorAction SilentlyContinue; " +
            "if($wu -and $wu.NoAutoRebootWithLoggedOnUsers -eq 1){'SKIP_INITIAL_SETUP=1'}else{'SKIP_INITIAL_SETUP=0'}; " +
            "$fw=netsh advfirewall show allprofiles state 2>$null | Out-String; " +
            "if($fw -match 'State\\s+OFF'){'FIREWALL=0'}elseif($fw -match 'State\\s+ON'){'FIREWALL=1'}; " +
            "$pw=powercfg /q SCHEME_CURRENT SUB_SLEEP STANDBYIDLE 2>$null | Out-String; " +
            "if($pw -match 'Current AC Power Setting Index:\\s*0x00000000'){'BLOCK_SLEEP=1'}elseif($pw -match 'Current AC Power Setting Index:'){'BLOCK_SLEEP=0'}";

        internal static string BuildWindowsProbeCommand() =>
            "powershell.exe -NoProfile -NonInteractive -EncodedCommand " +
            Convert.ToBase64String(Encoding.Unicode.GetBytes(WindowsProbeScript));

        public Task<KioskMachineProbeResult> ProbeMachineStateAsync(
            KioskTargetOs os, string host, int port, string user, string password,
            CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                if (os == KioskTargetOs.Unknown)
                    return new KioskMachineProbeResult();

                string probeCmd = os switch
                {
                    KioskTargetOs.Lubuntu => BuildLubuntuProbeCommand(),
                    KioskTargetOs.UbuntuGnome => BuildUbuntuGnomeProbeCommand(),
                    KioskTargetOs.Windows => BuildWindowsProbeCommand(),
                    _ => string.Empty
                };
                if (string.IsNullOrEmpty(probeCmd))
                    return new KioskMachineProbeResult();

                using var ssh = SshClientFactory.CreateSsh(host, port, user, password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    return new KioskMachineProbeResult();

                try
                {
                    using var cmd = ssh.CreateCommand(probeCmd, Encoding.UTF8);
                    cmd.CommandTimeout = TimeSpan.FromSeconds(15);
                    cmd.Execute();
                    return ParseMachineStateProbeOutput(os, cmd.Result);
                }
                finally
                {
                    if (ssh.IsConnected)
                        ssh.Disconnect();
                }
            }, ct);
        }

        internal static KioskMachineProbeResult ParseMachineStateProbeOutput(KioskTargetOs os, string? output)
        {
            var result = new KioskMachineProbeResult();
            if (string.IsNullOrWhiteSpace(output))
                return result;

            var kv = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in output.Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line[..eq].Trim();
                string val = line[(eq + 1)..].Trim();
                if (val == "1") kv[key] = true;
                else if (val == "0") kv[key] = false;
            }

            bool? Get(string k) => kv.TryGetValue(k, out bool v) ? v : null;

            result.HideTopBar = Get("HIDE_PANEL");
            result.DisableDesktopIcons = Get("HIDE_DESKTOP");
            result.InstallUnclutter = Get("UNCLUTTER");
            result.BlockSleep = Get("BLOCK_SLEEP");
            result.EnableAutologin = Get("AUTOLOGIN");
            result.LockSingleWorkspace = Get("LOCK_DESKTOP");
            result.LockdownShell = Get("LOCKDOWN_SHELL");
            result.EnableFirewall = Get("FIREWALL");
            result.HideActivities = Get("HIDE_ACTIVITIES");
            result.HideWorkspaceSwitcher = Get("HIDE_WORKSPACE");
            result.HideDash = Get("HIDE_DASH");
            result.DisableUbuntuDock = Get("DISABLE_UBUNTU_DOCK");
            result.HideVirtualKeyboard = Get("HIDE_KEYBOARD");
            result.DisableHotCorner = Get("HOT_CORNER");
            result.SkipInitialSetup = Get("SKIP_INITIAL_SETUP");

            return result;
        }

        /// <summary>
        /// UTF-8 CÓ BOM cho script PowerShell 5.1. Lưu ý: <c>Encoding.GetBytes()</c> KHÔNG bao giờ
        /// chèn BOM (preamble chỉ được ghi bởi StreamWriter/File.WriteAllText) nên phải nối tay —
        /// thiếu BOM thì PS 5.1 đọc file theo ANSI, vỡ tiếng Việt và sinh dấu nháy giả (lỗi
        /// "The string is missing the terminator" / "AmpersandNotAllowed").
        /// </summary>
        internal static byte[] Utf8WithBom(string text)
        {
            byte[] bom = Encoding.UTF8.GetPreamble();
            byte[] body = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text);
            byte[] all = new byte[bom.Length + body.Length];
            Buffer.BlockCopy(bom, 0, all, 0, bom.Length);
            Buffer.BlockCopy(body, 0, all, bom.Length, body.Length);
            return all;
        }

        private static void UploadScript(SftpClient sftp, string localPath, string username, Action<string> log)
        {
            if (!File.Exists(localPath))
                throw new FileNotFoundException($"Không tìm thấy script: {localPath}");

            string fileName = Path.GetFileName(localPath);
            string remotePath = $"/home/{username}/{fileName}";

            // Đọc file — Encoding.UTF8 tự strip BOM khi đọc nếu có.
            string content = File.ReadAllText(localPath, Encoding.UTF8);

            // Strip BOM thủ công phòng trường hợp ReadAllText không xử lý
            // (PowerShell 5 viết UTF-8 with BOM; BOM trước #!/bin/bash khiến bash lỗi
            // "No such file or directory" trên line 1).
            if (content.Length > 0 && content[0] == '\uFEFF')
                content = content.Substring(1);

            bool hadCrlf = content.Contains("\r\n");
            // Normalize CRLF→LF và CR đơn lẻ (tránh "$'\r': command not found")
            content = content.Replace("\r\n", "\n").Replace("\r", "\n");

            // Ghi không BOM (UTF8Encoding(false)) — bắt buộc cho shell script trên Linux.
            byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(content);
            using var ms = new MemoryStream(bytes);
            sftp.UploadFile(ms, remotePath, true);
            string note = hadCrlf ? " (CRLF→LF)" : "";
            log($"📤 Đã tải {fileName} lên {remotePath}{note}");
        }

        /// <summary>
        /// F19: stream stdout/stderr THEO THỜI GIAN THỰC thay vì đợi cmd.Execute() chạy
        /// xong toàn bộ script mới hiện log 1 lần — script kiosk (1-install-software.sh,
        /// 2-configure-system.sh) có thể chạy 1-3 phút, trước đây UI đứng yên suốt lúc đó
        /// khiến người dùng tưởng bị treo. Dùng BeginExecute + đọc OutputStream/
        /// ExtendedOutputStream song song trên 2 thread nền, gọi log() ngay khi có dòng mới.
        /// </summary>
        private static void RunCommand(SshClient ssh, string commandText, Action<string> log,
            bool silent = false, bool throwOnError = false, string? errorContext = null)
        {
            // Dùng UTF-8 để decode output — mặc định SSH.NET là ASCII gây garbled text
            // với ký tự tiếng Việt (UTF-8 bytes bị decode thành Latin-1 → "CÃ i" thay vì "Cài").
            using var cmd = ssh.CreateCommand(commandText, Encoding.UTF8);
            var asyncResult = cmd.BeginExecute();

            var allLines = new List<string>();
            var linesLock = new object();

            void PumpStream(Stream stream)
            {
                using var reader = new StreamReader(stream, Encoding.UTF8);
                while (!asyncResult.IsCompleted || !reader.EndOfStream)
                {
                    string? line = reader.ReadLine();
                    if (line is null) break;
                    lock (linesLock) allLines.Add(line);
                    if (!silent) log(line);
                }
            }

            var stdoutTask = Task.Run(() => PumpStream(cmd.OutputStream));
            var stderrTask = Task.Run(() => PumpStream(cmd.ExtendedOutputStream));
            Task.WaitAll(stdoutTask, stderrTask);
            cmd.EndExecute(asyncResult);

            // F08: KHÔNG nuốt exit code — script setup fail phải nổi lên thành lỗi deploy
            // thật, không được để flow tiếp tục tới "HOÀN THÀNH" (báo thành công giả).
            int exitStatus = cmd.ExitStatus ?? 0;
            if (throwOnError && exitStatus != 0)
            {
                // Chỉ lấy vài dòng cuối cho message — log đầy đủ đã in real-time ở trên.
                string detail = allLines.Count > 5
                    ? string.Join("\n", allLines[^5..])
                    : string.Join("\n", allLines);
                throw new Exception(
                    $"{errorContext ?? "Lệnh trên máy kiosk"} thất bại (exit {exitStatus}). {detail}".TrimEnd());
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // LoadKioskAppsAsync — quét danh sách ứng dụng có thể dùng làm kiosk app
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Script Python chạy trên ZCU để quét ứng dụng. Output: 4 cột tab-separated.
        /// Cột: PRIORITY(1/0) | NAME | EXEC | EXISTS(1/0)
        /// Lọc: bỏ NoDisplay=true, Hidden=true; chuẩn hoá Exec (loại %placeholder).
        /// Kiểm tra binary: đường dẫn tuyệt đối → test -x; tên lệnh → tìm trong PATH.
        /// Ưu tiên 1 = tên/lệnh chứa "ipgs" hoặc "kiosk".
        /// Lệnh ở /usr/bin|/usr/local/bin thực chất là symlink hoặc wrapper `exec` tới
        /// /opt/kztek/&lt;app&gt;/run.sh → quy về đường dẫn /opt thật và gộp tên từ .desktop
        /// vào cùng 1 dòng (tránh 1 app hiện 2 lần với 2 đường dẫn).
        /// </summary>
        private static readonly string _scanScriptContent =
@"import os, re, glob
r = []
def scan_desktop(path):
    try:
        c = open(path, encoding='utf-8', errors='ignore').read()
        if re.search(r'^NoDisplay\s*=\s*true', c, re.M | re.I): return
        if re.search(r'^Hidden\s*=\s*true', c, re.M | re.I): return
        nm = re.search(r'^Name\s*=(.*)', c, re.M)
        ex = re.search(r'^Exec\s*=(.*)', c, re.M)
        if nm and ex:
            name = nm.group(1).strip()
            exec_cmd = re.sub(r'\s*%[uUfFiIcCkK]\s*', '', ex.group(1)).strip()
            if exec_cmd: r.append((name, exec_cmd))
    except: pass
for p in (glob.glob('/usr/share/applications/*.desktop') +
          glob.glob(os.path.expanduser('~/.local/share/applications/*.desktop'))):
    if os.path.isfile(p): scan_desktop(p)
for pattern in ['/opt/kztek/*/run.sh', '/opt/kztek/*/bin/*', '/usr/bin/ipgs*', '/usr/local/bin/ipgs*']:
    for f in glob.glob(pattern):
        try:
            if os.path.isfile(f) and (os.access(f, os.X_OK) or f.endswith('.sh')): r.append(('', f))
        except: pass
def which(cmd):
    for d in os.environ.get('PATH', '/usr/bin:/usr/local/bin').split(':'):
        if d and os.access(os.path.join(d, cmd), os.X_OK): return os.path.join(d, cmd)
    return ''
def canon(exec_cmd):
    parts = exec_cmd.split(None, 1)
    if not parts: return exec_cmd
    b = parts[0]
    if b.startswith('/opt/kztek/'): return exec_cmd
    p = b if os.path.isabs(b) else which(b)
    if not p: return exec_cmd
    t = os.path.realpath(p)
    if not t.startswith('/opt/kztek/'):
        try:
            if os.path.getsize(t) < 4096:
                m = re.search(r'^exec\s+[\x27\x22]?(/opt/kztek/[^\s\x27\x22]+)', open(t, errors='ignore').read(), re.M)
                if m and os.path.isfile(m.group(1)): t = os.path.realpath(m.group(1))
        except: pass
    if not t.startswith('/opt/kztek/'): return exec_cmd
    return t + (' ' + parts[1] if len(parts) > 1 else '')
merged = {}
order = []
for name, exec_cmd in r:
    c = canon(exec_cmd)
    if c not in merged:
        merged[c] = name
        order.append(c)
    elif name and not merged[c]:
        merged[c] = name
for exec_cmd in order:
    name = merged[exec_cmd]
    prio = '1' if any(k in exec_cmd.lower() or k in name.lower() for k in ['ipgs', 'kiosk']) else '0'
    bin_part = exec_cmd.split()[0] if exec_cmd else ''
    if os.path.isabs(bin_part):
        exists = '1' if os.access(bin_part, os.X_OK) else '0'
    else:
        exists = '1' if any(os.access(os.path.join(d, bin_part), os.X_OK) for d in os.environ.get('PATH', '/usr/bin:/usr/local/bin').split(':') if d) else '0'
    print(prio + '\t' + name + '\t' + exec_cmd + '\t' + exists)
";

        private static readonly string _scanWinScriptContent = @"
try { & chcp.com 65001 | Out-Null } catch { }
try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false) } catch { }
$OutputEncoding = New-Object System.Text.UTF8Encoding($false)
$wsh = New-Object -ComObject WScript.Shell
$dirs = @(""$env:ProgramData\Microsoft\Windows\Start Menu\Programs"", ""$env:APPDATA\Microsoft\Windows\Start Menu\Programs"")
$items = @()
foreach ($d in $dirs) {
    if (Test-Path $d) {
        Get-ChildItem -Path $d -Recurse -Filter ""*.lnk"" -ErrorAction SilentlyContinue | ForEach-Object {
            try {
                $sc = $wsh.CreateShortcut($_.FullName)
                $target = $sc.TargetPath
                if ($target -and $target.EndsWith("".exe"", [StringComparison]::OrdinalIgnoreCase)) {
                    $name = $_.BaseName
                    $isRec = if ($name -match 'ipgs|kiosk|winagent' -or $target -match 'ipgs|kiosk|winagent') { 1 } else { 0 }
                    $exists = if (Test-Path $target) { 1 } else { 0 }
                    $items += [PSCustomObject]@{ Priority = $isRec; Name = $name; Exec = $target; Exists = $exists }
                }
            } catch {}
        }
    }
}
$progDirs = @(""$env:ProgramFiles"", ""${env:ProgramFiles(x86)}"")
foreach ($pd in $progDirs) {
    if (Test-Path $pd) {
        Get-ChildItem -Path $pd -Recurse -Filter ""*kiosk*.exe"" -Depth 3 -ErrorAction SilentlyContinue | ForEach-Object {
            $items += [PSCustomObject]@{ Priority = 1; Name = $_.BaseName; Exec = $_.FullName; Exists = 1 }
        }
    }
}
$unique = $items | Sort-Object -Property @{Expression='Priority';Descending=$true}, Name
$seen = @{}
foreach ($item in $unique) {
    if (-not $seen.ContainsKey($item.Exec)) {
        $seen[$item.Exec] = $true
        Write-Output ""$($item.Priority)`t$($item.Name)`t$($item.Exec)`t$($item.Exists)""
    }
}
";

        /// <summary>
        /// Kết nối SSH tới máy đích (Linux hoặc Windows), quét danh sách ứng dụng có thể dùng làm kiosk app.
        /// </summary>
        public Task<List<KioskAppEntry>> LoadKioskAppsAsync(
            string host, int port, string username, string password,
            CancellationToken ct = default, bool isWindows = false)
        {
            return Task.Run(() =>
            {
                var results = new List<KioskAppEntry>();

                using var ssh = SshClientFactory.CreateSsh(host, port, username, password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    throw new Exception("Không thể kết nối SSH tới máy đích để quét ứng dụng.");

                if (isWindows)
                {
                    string scanFileName = $".kz_scan_{Environment.TickCount64 & 0xFFFF}.ps1";
                    string sftpScanPath = $"AppData/Local/Temp/{scanFileName}";
                    string psScanPath = $"$env:USERPROFILE/AppData/Local/Temp/{scanFileName}";

                    using (var sftp = SshClientFactory.CreateSftp(host, port, username, password))
                    {
                        sftp.Connect();
                        // G033: PowerShell 5.1 bắt buộc UTF-8 CÓ BOM
                        byte[] bytes = Utf8WithBom(_scanWinScriptContent);
                        using var ms = new MemoryStream(bytes);
                        sftp.UploadFile(ms, sftpScanPath, true);
                        sftp.Disconnect();
                    }

                    try
                    {
                        using var cmd = ssh.CreateCommand($"powershell.exe -ExecutionPolicy Bypass -File \"{psScanPath}\"", Encoding.UTF8);
                        cmd.Execute();

                        string output = cmd.Result ?? string.Empty;
                        foreach (var line in output.Split('\n',
                            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        {
                            var parts = line.Split('\t');
                            if (parts.Length < 4) continue;
                            bool recommended = parts[0] == "1";
                            string name      = parts[1];
                            string execCmd   = parts[2];
                            bool exists      = parts[3] == "1";
                            if (!string.IsNullOrWhiteSpace(execCmd))
                                results.Add(new KioskAppEntry(name, execCmd, recommended, exists));
                        }
                    }
                    finally
                    {
                        using var delCmd = ssh.CreateCommand($"powershell.exe -Command \"Remove-Item '{psScanPath}' -Force -ErrorAction SilentlyContinue\"", Encoding.UTF8);
                        delCmd.Execute();
                        ssh.Disconnect();
                    }

                    return results;
                }

                // Tên ngẫu nhiên để tránh xung đột khi nhiều deploy chạy song song
                string linuxRemotePath = $"/tmp/.kz_scan_{Environment.TickCount64 & 0xFFFF}.py";

                // Upload script quét — normalize CRLF→LF, không BOM (giống UploadScript)
                using (var sftp = SshClientFactory.CreateSftp(host, port, username, password))
                {
                    sftp.Connect();
                    string normalized = _scanScriptContent
                        .Replace("\r\n", "\n").Replace("\r", "\n");
                    byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
                        .GetBytes(normalized);
                    using var ms = new MemoryStream(bytes);
                    sftp.UploadFile(ms, linuxRemotePath, true);
                    sftp.Disconnect();
                }

                try
                {
                    using var cmd = ssh.CreateCommand($"python3 {linuxRemotePath}", Encoding.UTF8);
                    cmd.Execute();

                    string output = cmd.Result ?? string.Empty;
                    string error  = cmd.Error  ?? string.Empty;

                    if (cmd.ExitStatus != 0 && string.IsNullOrWhiteSpace(output))
                        throw new Exception(
                            $"Không thể chạy python3 trên máy đích. {error.Trim()}".TrimEnd());

                    // Parse: PRIORITY\tNAME\tEXEC\tEXISTS
                    foreach (var line in output.Split('\n',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        var parts = line.Split('\t');
                        if (parts.Length < 4) continue;
                        bool recommended = parts[0] == "1";
                        string name      = parts[1];
                        string execCmd   = parts[2];
                        bool exists      = parts[3] == "1";
                        if (!string.IsNullOrWhiteSpace(execCmd))
                            results.Add(new KioskAppEntry(name, execCmd, recommended, exists));
                    }
                }
                finally
                {
                    // Dọn file tạm — không throw nếu lỗi
                    try
                    {
                        using var clean = ssh.CreateCommand(
                            $"rm -f {linuxRemotePath}", Encoding.UTF8);
                        clean.Execute();
                    }
                    catch { /* best-effort cleanup */ }
                }

                ssh.Disconnect();

                // Sắp xếp: recommended trước (abc), rồi còn lại (abc)
                results.Sort((a, b) =>
                {
                    if (a.IsRecommended != b.IsRecommended)
                        return a.IsRecommended ? -1 : 1;
                    string aKey = !string.IsNullOrEmpty(a.Name) ? a.Name : a.ExecCommand;
                    string bKey = !string.IsNullOrEmpty(b.Name) ? b.Name : b.ExecCommand;
                    return string.Compare(aKey, bKey, StringComparison.OrdinalIgnoreCase);
                });

                return results;
            }, ct);
        }

        /// <summary>
        /// F16: tìm thư mục resource offline (Resources/&lt;name&gt;) đã nhúng sẵn vào output
        /// publish CcuUI (xem CcuUI.csproj — Content Include="Resources\**"). Trả về null
        /// nếu build hiện tại chưa có resource này — caller tự fallback về đường mạng/tìm source.
        /// </summary>
        private string? ResolveResourceDir(string relativeName)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string candidate = Path.Combine(baseDir, "Resources", relativeName);
            return Directory.Exists(candidate) ? candidate : null;
        }

        /// <summary>
        /// F28: subDirName = "linux-kiosk" (Ubuntu/GNOME, mặc định) hoặc "lubuntu-kiosk" (Lubuntu/LXQt).
        /// Thứ tự: (1) bản nhúng đi kèm tool <c>Resources/scripts/&lt;sub&gt;</c> — luôn cùng phiên bản với tool;
        /// (2) chỉ khi không có bản nhúng: thư mục <c>scripts/&lt;sub&gt;</c> của source repo thật
        /// (có <c>IPGS.RemoteControl.sln</c> cùng cấp). KHÔNG nhận thư mục "scripts" lạ ở thư mục cha —
        /// máy bàn giao từng bị lấy nhầm bộ script cũ (gọi sudo trực tiếp → "a terminal is required").
        /// </summary>
        private string? ResolveKioskScriptsDir(string subDirName = "linux-kiosk")
            => ResolveKioskScriptsDir(subDirName, AppDomain.CurrentDomain.BaseDirectory, Directory.GetCurrentDirectory());

        internal static string? ResolveKioskScriptsDir(string subDirName, string? baseDir, string? currentDir)
        {
            static bool HasScripts(string dir) =>
                File.Exists(Path.Combine(dir, "1-install-software.sh")) &&
                File.Exists(Path.Combine(dir, "2-configure-system.sh"));

            // 1. Bản nhúng đi kèm tool (CcuUI.csproj: Content Include="Resources\**").
            if (!string.IsNullOrEmpty(baseDir))
            {
                string embedded = Path.Combine(baseDir, "Resources", "scripts", subDirName);
                if (HasScripts(embedded)) return embedded;
            }

            // 2. Đang chạy từ source repo (VD bin\Debug\net8.0 trong repo) mà chưa có bản nhúng.
            foreach (var root in new[] { baseDir, currentDir })
            {
                string? dir = root;
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
                {
                    string candidate = Path.Combine(dir, "scripts", subDirName);
                    if (File.Exists(Path.Combine(dir, "IPGS.RemoteControl.sln")) && HasScripts(candidate))
                        return candidate;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            return null;
        }

        // ── Display Rotation & Touchscreen Calibration (Linux X11) ─────────

        private const string XorgMonitorConfPath = "/etc/X11/xorg.conf.d/10-monitor.conf";
        private const string XorgTouchConfPath   = "/etc/X11/xorg.conf.d/99-calibration.conf";

        private const string ResolveX11EnvSnippet =
            "uid=$(id -u 2>/dev/null || echo 1000); " +
            "sysenv=$(XDG_RUNTIME_DIR=\"/run/user/$uid\" systemctl --user show-environment 2>/dev/null || true); " +
            "DISP=$(printf '%s\\n' \"$sysenv\" | sed -n 's/^DISPLAY=//p' | head -n1); " +
            "if [ -z \"$DISP\" ]; then for d in /tmp/.X11-unix/X*; do [ -S \"$d\" ] || continue; DISP=\":${d##*/X}\"; break; done; fi; " +
            "[ -n \"$DISP\" ] || DISP=\":0\"; " +
            "XAUTH=$(printf '%s\\n' \"$sysenv\" | sed -n 's/^XAUTHORITY=//p' | head -n1); " +
            "if [ -z \"$XAUTH\" ] || [ ! -r \"$XAUTH\" ]; then " +
            "  XAUTH=\"\"; " +
            "  for cand in \"/run/user/$uid/gdm/Xauthority\" \"$HOME/.Xauthority\" /var/run/lightdm/root/:0 /tmp/xauth_* /run/user/*/gdm/Xauthority /home/*/.Xauthority; do " +
            "    if [ -f \"$cand\" ] && [ -r \"$cand\" ]; then XAUTH=\"$cand\"; break; fi; " +
            "  done; " +
            "fi; " +
            "if [ -z \"$XAUTH\" ] || [ ! -r \"$XAUTH\" ]; then " +
            "  XAUTH=$(ps -eo comm,args 2>/dev/null | awk '$1 ~ /^Xorg/ { for (i=2; i<=NF; i++) if ($i==\"-auth\" && i<NF) { print $(i+1); exit } }'); " +
            "fi; " +
            "export DISPLAY=\"$DISP\"; if [ -n \"$XAUTH\" ] && [ -r \"$XAUTH\" ]; then export XAUTHORITY=\"$XAUTH\"; fi";

        public static string GetXrandrRotateValue(DisplayRotation rotation) => rotation switch
        {
            DisplayRotation.Normal   => "normal",
            DisplayRotation.Right    => "right",
            DisplayRotation.Left     => "left",
            DisplayRotation.Inverted => "inverted",
            _ => throw new ArgumentOutOfRangeException(nameof(rotation), rotation, "Unsupported display rotation.")
        };

        public static string GetTouchTransformationMatrix(DisplayRotation rotation) => rotation switch
        {
            DisplayRotation.Normal   => "1 0 0 0 1 0 0 0 1",
            DisplayRotation.Right    => "0 1 0 -1 0 1 0 0 1",
            DisplayRotation.Left     => "0 -1 1 1 0 0 0 0 1",
            DisplayRotation.Inverted => "-1 0 1 0 -1 1 0 0 1",
            _ => throw new ArgumentOutOfRangeException(nameof(rotation), rotation, "Unsupported display rotation.")
        };

        public static DisplayRotation? ParseTouchTransformationMatrix(string? matrix)
        {
            if (string.IsNullOrWhiteSpace(matrix))
                return null;

            var tokens = matrix.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length != 9)
                return null;

            var normalizedParts = new string[9];
            for (int i = 0; i < 9; i++)
            {
                if (!double.TryParse(tokens[i], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out double val))
                    return null;

                if (val == 0) normalizedParts[i] = "0";
                else if (val == 1) normalizedParts[i] = "1";
                else if (val == -1) normalizedParts[i] = "-1";
                else return null;
            }

            return string.Join(" ", normalizedParts) switch
            {
                "1 0 0 0 1 0 0 0 1"   => DisplayRotation.Normal,
                "0 1 0 -1 0 1 0 0 1"  => DisplayRotation.Right,
                "-1 0 1 0 -1 1 0 0 1" => DisplayRotation.Inverted,
                "0 -1 1 1 0 0 0 0 1"  => DisplayRotation.Left,
                _ => null
            };
        }

        public static string ValidateOutputName(string outputName)
        {
            if (string.IsNullOrWhiteSpace(outputName))
                throw new ArgumentException("Tên cổng màn hình không được để trống.", nameof(outputName));

            string trimmed = outputName.Trim();
            foreach (char ch in trimmed)
            {
                bool ok = (ch >= 'a' && ch <= 'z')
                       || (ch >= 'A' && ch <= 'Z')
                       || (ch >= '0' && ch <= '9')
                       || ch == '-' || ch == '_' || ch == '.';
                if (!ok)
                    throw new ArgumentException($"Tên cổng màn hình không hợp lệ: '{outputName}'. Chỉ cho phép chữ, số, '-', '_', '.'.", nameof(outputName));
            }
            return trimmed;
        }

        public static string BuildXorgMonitorConf(string outputName, DisplayRotation rotation)
        {
            string safeOutput = ValidateOutputName(outputName);
            string rotateVal = GetXrandrRotateValue(rotation);
            return $"Section \"Monitor\"\n    Identifier \"{safeOutput}\"\n    Option \"Rotate\" \"{rotateVal}\"\nEndSection\n";
        }

        public static string BuildXorgTouchCalibrationConf(DisplayRotation rotation)
        {
            string matrix = GetTouchTransformationMatrix(rotation);
            return $"Section \"InputClass\"\n    Identifier \"calibration\"\n    MatchIsTouchscreen \"on\"\n    Option \"TransformationMatrix\" \"{matrix}\"\nEndSection\n";
        }

        private static string? ExtractLastQuotedValue(string line)
        {
            int end = line.LastIndexOf('"');
            if (end <= 0) return null;
            int start = line.LastIndexOf('"', end - 1);
            if (start < 0 || start + 1 >= end) return null;
            return line.Substring(start + 1, end - start - 1);
        }

        internal static DisplayProbeResult ParseDisplayProbeOutput(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return new DisplayProbeResult(Array.Empty<DisplayOutputProbeItem>(), null, null, false, null);

            var outputs = new List<DisplayOutputProbeItem>();
            string? configuredOutput = null;
            string? configuredRotation = null;
            bool hasTouchCalibration = false;
            DisplayRotation? probedTouchRotation = null;

            string section = string.Empty;
            foreach (string rawLine in raw.Replace("\r\n", "\n").Split('\n'))
            {
                string line = rawLine.Trim();
                if (line is "===XRANDR===" or "===MONITOR_CONF===" or "===TOUCH_CONF===")
                {
                    section = line;
                    continue;
                }

                if (string.IsNullOrEmpty(line))
                    continue;

                if (section == "===XRANDR===")
                {
                    int parenIdx = line.IndexOf('(');
                    string beforeParen = (parenIdx >= 0 ? line[..parenIdx] : line).Trim();
                    var tokens = beforeParen.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (tokens.Length >= 2 && string.Equals(tokens[1], "connected", StringComparison.OrdinalIgnoreCase))
                    {
                        string name = tokens[0];
                        bool isPrimary = false;
                        for (int i = 2; i < tokens.Length; i++)
                        {
                            if (string.Equals(tokens[i], "primary", StringComparison.OrdinalIgnoreCase))
                            {
                                isPrimary = true;
                                break;
                            }
                        }

                        string? currentRotation = null;
                        if (tokens.Length >= 3)
                        {
                            string last = tokens[^1].ToLowerInvariant();
                            if (last is "normal" or "right" or "left" or "inverted")
                                currentRotation = last;
                            else if (last.Contains('x') && last.Contains('+'))
                                currentRotation = "normal";
                        }

                        outputs.Add(new DisplayOutputProbeItem(name, isPrimary, currentRotation));
                    }
                }
                else if (section == "===MONITOR_CONF===")
                {
                    if (line.StartsWith("#")) continue;
                    if (line.StartsWith("Identifier", StringComparison.OrdinalIgnoreCase))
                        configuredOutput ??= ExtractLastQuotedValue(line);
                    else if (line.Contains("\"Rotate\"", StringComparison.OrdinalIgnoreCase))
                        configuredRotation = ExtractLastQuotedValue(line)?.ToLowerInvariant();
                }
                else if (section == "===TOUCH_CONF===")
                {
                    if (line.StartsWith("#")) continue;
                    if (line.Equals("EXISTS", StringComparison.OrdinalIgnoreCase))
                    {
                        hasTouchCalibration = true;
                    }
                    else if (line.Contains("TransformationMatrix", StringComparison.OrdinalIgnoreCase))
                    {
                        hasTouchCalibration = true;
                        probedTouchRotation = ParseTouchTransformationMatrix(ExtractLastQuotedValue(line));
                    }
                }
            }

            return new DisplayProbeResult(outputs, configuredOutput, configuredRotation, hasTouchCalibration, probedTouchRotation);
        }

        private static string BuildSudoShellCommand(string? sudoPass, string shellScript)
        {
            string quotedScript = ShellQuote.Quote(shellScript);
            return string.IsNullOrEmpty(sudoPass)
                ? $"if [ \"$(id -u)\" -eq 0 ]; then sh -c {quotedScript}; else sudo -n sh -c {quotedScript}; fi"
                : $"if [ \"$(id -u)\" -eq 0 ]; then sh -c {quotedScript}; else printf '%s\\n' {ShellQuote.Quote(sudoPass)} | sudo -S -p '' sh -c {quotedScript}; fi";
        }

        public Task<DisplayProbeResult> ProbeDisplayConfigAsync(
            string host, int port, string username, string password,
            CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                using var ssh = SshClientFactory.CreateSsh(host, port, username, password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    throw new Exception("Không thể kết nối SSH tới máy đích để kiểm tra màn hình.");

                try
                {
                    string probeScript =
                        ResolveX11EnvSnippet + "; " +
                        "echo '===XRANDR==='; " +
                        "xrandr --query 2>/dev/null || true; " +
                        "echo '===MONITOR_CONF==='; " +
                        $"cat {XorgMonitorConfPath} 2>/dev/null || true; " +
                        "echo '===TOUCH_CONF==='; " +
                        $"if [ -f {XorgTouchConfPath} ]; then echo EXISTS; cat {XorgTouchConfPath} 2>/dev/null || true; fi";

                    using var cmd = ssh.CreateCommand(probeScript, Encoding.UTF8);
                    cmd.CommandTimeout = TimeSpan.FromSeconds(15);
                    cmd.Execute();
                    return ParseDisplayProbeOutput(cmd.Result);
                }
                finally
                {
                    if (ssh.IsConnected)
                        ssh.Disconnect();
                }
            }, ct);
        }

        public Task ApplyDisplayConfigAsync(
            DisplayConfigOptions options,
            Action<string>? log = null,
            CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                var emit = log ?? (_ => { });
                string sudoPass = string.IsNullOrEmpty(options.SudoPassword) ? options.Password : options.SudoPassword;

                using var ssh = SshClientFactory.CreateSsh(options.Host, options.SshPort, options.Username, options.Password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    throw new Exception("Không thể kết nối SSH tới máy đích để cấu hình màn hình.");

                try
                {
                    if (options.ResetToDefault)
                    {
                        emit("=== Khôi phục cấu hình màn hình & cảm ứng về mặc định ===");
                        string rmScript = $"set -e; rm -f {XorgMonitorConfPath} {XorgTouchConfPath}";
                        RunCommand(ssh, BuildSudoShellCommand(sudoPass, rmScript), emit, silent: true, throwOnError: true,
                            errorContext: "Xóa file cấu hình Xorg màn hình");
                        emit($"✓ Đã xóa {XorgMonitorConfPath} và {XorgTouchConfPath}");

                        if (options.ApplyRuntimeXrandr)
                        {
                            ApplyRuntimeX11Rotation(ssh, options.OutputName, DisplayRotation.Normal, DisplayRotation.Normal, applyTouchMatrix: true, isReset: true, emit);
                        }

                        emit("=== Hoàn tất khôi phục mặc định — nên Reboot để GDM/LightDM/SDDM nạp lại ===");
                        return;
                    }

                    string safeOutput = ValidateOutputName(options.OutputName);
                    string rotateVal = GetXrandrRotateValue(options.Rotation);
                    DisplayRotation effectiveTouch = ResolveEffectiveTouchRotation(options);
                    emit($"=== Áp dụng Config màn hình: {safeOutput} -> {rotateVal} ===");

                    if (options.PersistXorgMonitor)
                    {
                        string monitorConf = BuildXorgMonitorConf(safeOutput, options.Rotation);
                        string monitorB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(monitorConf));
                        string writeMonitorScript =
                            $"set -e; mkdir -p /etc/X11/xorg.conf.d && " +
                            $"printf '%s' '{monitorB64}' | base64 -d > {XorgMonitorConfPath} && " +
                            $"chmod 644 {XorgMonitorConfPath}";
                        RunCommand(ssh, BuildSudoShellCommand(sudoPass, writeMonitorScript), emit, silent: true, throwOnError: true,
                            errorContext: $"Ghi {XorgMonitorConfPath}");
                        emit($"✓ Đã ghi {XorgMonitorConfPath} ({safeOutput}: {rotateVal})");
                    }

                    if (options.RotateTouchscreen)
                    {
                        string touchConf = BuildXorgTouchCalibrationConf(effectiveTouch);
                        string touchB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(touchConf));
                        string writeTouchScript =
                            $"set -e; mkdir -p /etc/X11/xorg.conf.d && " +
                            $"printf '%s' '{touchB64}' | base64 -d > {XorgTouchConfPath} && " +
                            $"chmod 644 {XorgTouchConfPath}";
                        RunCommand(ssh, BuildSudoShellCommand(sudoPass, writeTouchScript), emit, silent: true, throwOnError: true,
                            errorContext: $"Ghi {XorgTouchConfPath}");
                        emit($"✓ Đã ghi {XorgTouchConfPath} (Touch: {GetXrandrRotateValue(effectiveTouch)}, Matrix: {GetTouchTransformationMatrix(effectiveTouch)})");
                    }
                    else if (options.PersistXorgMonitor)
                    {
                        string rmTouchScript = $"set -e; rm -f {XorgTouchConfPath}";
                        RunCommand(ssh, BuildSudoShellCommand(sudoPass, rmTouchScript), emit, silent: true, throwOnError: true,
                            errorContext: $"Xóa {XorgTouchConfPath}");
                        emit($"✓ Đã xóa {XorgTouchConfPath} (không xoay cảm ứng)");
                    }

                    if (options.ApplyRuntimeXrandr)
                    {
                        ApplyRuntimeX11Rotation(ssh, safeOutput, options.Rotation, effectiveTouch, options.RotateTouchscreen, isReset: false, emit);
                    }

                    emit("=== Hoàn tất Config màn hình ===");
                }
                finally
                {
                    if (ssh.IsConnected)
                        ssh.Disconnect();
                }
            }, ct);
        }

        internal static DisplayRotation ResolveEffectiveTouchRotation(DisplayConfigOptions options)
            => options.TouchRotation ?? options.Rotation;

        internal static string BuildRuntimeX11RotationCommand(
            string? outputName,
            DisplayRotation rotation,
            DisplayRotation touchRotation,
            bool applyTouchMatrix,
            bool isReset)
        {
            string rotateVal = GetXrandrRotateValue(rotation);
            string matrix = applyTouchMatrix
                ? GetTouchTransformationMatrix(touchRotation)
                : GetTouchTransformationMatrix(DisplayRotation.Normal);

            string? safeOutput = null;
            if (!string.IsNullOrWhiteSpace(outputName))
            {
                if (isReset)
                {
                    try { safeOutput = ValidateOutputName(outputName); }
                    catch (ArgumentException) { safeOutput = null; }
                }
                else
                {
                    safeOutput = ValidateOutputName(outputName);
                }
            }

            var sb = new StringBuilder();
            sb.Append(ResolveX11EnvSnippet).Append("; ");
            if (safeOutput != null)
            {
                sb.Append($"if xrandr --output {ShellQuote.Quote(safeOutput)} --rotate {rotateVal} 2>&1; then ");
                sb.Append($"echo \"XRANDR_OK:{safeOutput}={rotateVal}\"; ");
                sb.Append("else echo \"XRANDR_WARN\"; fi; ");
            }
            else if (isReset)
            {
                sb.Append("for out in $(xrandr --query 2>/dev/null | awk '/ connected/{print $1}'); do ");
                sb.Append("  if xrandr --output \"$out\" --rotate normal 2>&1; then echo \"XRANDR_OK:$out=normal\"; else echo \"XRANDR_WARN\"; fi; ");
                sb.Append("done; ");
            }

            sb.Append("if command -v xinput >/dev/null 2>&1; then ");
            sb.Append("  for tid in $(xinput list --id-only 2>/dev/null); do ");
            sb.Append("    tname=$(xinput list --name-only \"$tid\" 2>/dev/null || true); ");
            sb.Append("    case \"$tname\" in \"Virtual core\"*|*XTEST*|*[Tt][Oo][Uu][Cc][Hh][Pp][Aa][Dd]*|*[Tt][Rr][Aa][Cc][Kk][Pp][Aa][Dd]*) continue ;; esac; ");
            sb.Append("    if xinput list --long \"$tid\" 2>/dev/null | grep -qi 'TouchClass' || xinput list-props \"$tid\" 2>/dev/null | grep -qi 'libinput Calibration Matrix' || printf '%s' \"$tname\" | grep -qiE 'touch|elo|egalax|goodix|ilitek|ft5x|wacom|sis|penmount|eeti|weida|sitronix|zytronic|wingcool|raydium|pixcir|generaltouch'; then ");
            sb.Append("      if xinput list-props \"$tid\" 2>/dev/null | grep -qi 'Coordinate Transformation Matrix'; then ");
            sb.Append($"        xinput set-prop \"$tid\" 'Coordinate Transformation Matrix' {matrix} 2>/dev/null && echo \"XINPUT_OK:$tid:$tname\"; ");
            sb.Append("      fi; ");
            sb.Append("    fi; ");
            sb.Append("  done; ");
            sb.Append("fi");
            return sb.ToString();
        }

        private static void ApplyRuntimeX11Rotation(
            SshClient ssh,
            string? outputName,
            DisplayRotation rotation,
            DisplayRotation touchRotation,
            bool applyTouchMatrix,
            bool isReset,
            Action<string> emit)
        {
            string script = BuildRuntimeX11RotationCommand(outputName, rotation, touchRotation, applyTouchMatrix, isReset);

            using var cmd = ssh.CreateCommand(script, Encoding.UTF8);
            cmd.CommandTimeout = TimeSpan.FromSeconds(15);
            cmd.Execute();
            string res = (cmd.Result ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(res))
            {
                foreach (string line in res.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (line.StartsWith("XRANDR_OK:"))
                        emit($"✓ Đã xoay nóng X11: {line["XRANDR_OK:".Length..]}");
                    else if (line == "XRANDR_WARN")
                        emit("⚠ Không thể xoay nóng qua xrandr lúc này (có thể đang ở màn login hoặc chưa có session X11). Cấu hình Xorg sẽ có hiệu lực sau khi reboot.");
                    else if (line.StartsWith("XINPUT_OK:"))
                        emit($"✓ Đã cập nhật ma trận cảm ứng runtime: {line["XINPUT_OK:".Length..]}");
                    else
                        emit(line);
                }
            }
        }
    }
}
