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
                string envCmd = $"env DISPLAY=:0 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/$(id -u)/bus KIOSK_SUDO_PASS={ShellQuote.Quote(options.SudoPassword)} DEPLOY_SCOPE={scopeStr} GEXT_OFFLINE_DIR=$HOME/gnome-ext-offline KIOSK_DEB_OFFLINE_DIR=$HOME/kiosk-deb-offline";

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
    }
}
