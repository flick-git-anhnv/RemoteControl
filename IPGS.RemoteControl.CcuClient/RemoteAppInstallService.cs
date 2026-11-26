using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace IPGS.RemoteControl.CcuClient
{
    public class RemoteAppInstallOptions
    {
        public string Host { get; set; } = string.Empty;
        public int SshPort { get; set; } = 22;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string SudoPassword { get; set; } = string.Empty;
        public string AppInstallerFile { get; set; } = string.Empty;
        /// <summary>Đường dẫn tuyệt đối tới file cài đặt ĐÃ CÓ SẴN trên máy đích. Nếu có → bỏ bước upload.</summary>
        public string RemoteInstallerPath { get; set; } = string.Empty;
        public string PackageName { get; set; } = string.Empty;
    }

    /// <summary>Tiến độ cài đặt. Percent 0-100; &lt; 0 = không xác định (indeterminate).</summary>
    public readonly record struct InstallProgress(int Percent, string Text);

    public class RemoteAppInstallService
    {
        private readonly ILogger<RemoteAppInstallService>? _logger;

        public RemoteAppInstallService(ILogger<RemoteAppInstallService>? logger = null)
        {
            _logger = logger;
        }

        /// <summary>
        /// Kiểm tra tính hợp lệ của đường dẫn file cài đặt (.deb, .sh, .run cho Linux; .msi, .exe cho Windows).
        /// Nếu biết trước <paramref name="targetOs"/>, từ chối ngay khi người dùng chọn nhầm gói cài đặt khác hệ điều hành.
        /// </summary>
        public static string ValidateInstallerPackagePath(string? path, RemoteOsType? targetOs = null)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Đường dẫn file cài đặt không được để trống.", nameof(path));

            string trimmed = path.Trim();
            string fileName = Path.GetFileName(trimmed.Replace('\\', '/'));
            string ext = Path.GetExtension(fileName).ToLowerInvariant();

            if (ext is not (".deb" or ".sh" or ".run" or ".msi" or ".exe"))
            {
                throw new ArgumentException(
                    $"Định dạng file '{fileName}' ({ext}) không được hỗ trợ. Chỉ hỗ trợ .deb, .sh, .run (Linux) và .msi, .exe (Windows).",
                    nameof(path));
            }

            if (targetOs == RemoteOsType.Windows && ext is not (".msi" or ".exe"))
            {
                throw new InvalidOperationException(
                    $"Máy đích đang chạy Windows — không thể cài đặt gói '{fileName}' ({ext}) của Linux. Vui lòng chọn bộ cài '.msi' hoặc '.exe'.");
            }

            if (targetOs == RemoteOsType.Linux && ext is (".msi" or ".exe"))
            {
                throw new InvalidOperationException(
                    $"Máy đích đang chạy Linux — không thể cài đặt gói '{fileName}' ({ext}) của Windows. Vui lòng chọn bộ cài '.deb', '.sh' hoặc '.run'.");
            }

            return trimmed;
        }

        /// <summary>Alias tương thích ngược cho <see cref="ValidateInstallerPackagePath"/>.</summary>
        public static string ValidateDebPackagePath(string? path, RemoteOsType? targetOs = null)
            => ValidateInstallerPackagePath(path, targetOs);

        /// <summary>
        /// Xây dựng câu lệnh cài đặt silent trên máy đích Windows cho gói <c>.msi</c> hoặc <c>.exe</c>.
        /// - Với <c>.msi</c>: chạy <c>msiexec.exe /i "&lt;winPath&gt;" /qn /norestart</c>
        /// - Với <c>.exe</c>: chạy <c>&amp; "&lt;winPath&gt;" /S</c>
        /// </summary>
        public static string BuildWindowsInstallCommand(string windowsLocalPath)
        {
            if (string.IsNullOrWhiteSpace(windowsLocalPath))
                throw new ArgumentException("Đường dẫn file cài đặt Windows không được để trống.", nameof(windowsLocalPath));

            string ext = Path.GetExtension(windowsLocalPath).ToLowerInvariant();
            string quotedPath = ShellQuote.QuotePowerShell(windowsLocalPath);

            // Mã thoát lấy từ Start-Process -PassThru bên trong script đã mã hoá Base64: shell mặc định của
            // OpenSSH trên Windows là PowerShell nên "exit $LASTEXITCODE" viết trong -Command "..." bị shell ngoài
            // nội suy thành rỗng (luôn báo thành công dù cài lỗi).
            string run;
            if (ext == ".msi")
                run = "$p = Start-Process -FilePath msiexec.exe -ArgumentList '/i', ('\"' + " + quotedPath + " + '\"'), '/qn', '/norestart' -Wait -PassThru; ";
            else if (ext == ".exe")
                run = "$p = Start-Process -FilePath " + quotedPath + " -ArgumentList '/S' -Wait -PassThru; ";
            else
                throw new ArgumentException($"Định dạng '{ext}' không phải bộ cài Windows (.msi hoặc .exe).", nameof(windowsLocalPath));

            return EncodePowerShell(WindowsScriptPrelude + "try { " + run + "exit $p.ExitCode } catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }");
        }

        private const string WindowsScriptPrelude =
            "$ProgressPreference = 'SilentlyContinue'; $ErrorActionPreference = 'Stop'; " +
            "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; $OutputEncoding = [System.Text.Encoding]::UTF8; ";

        /// <summary>Gói script PowerShell thành lệnh <c>-EncodedCommand</c> (Base64 UTF-16LE) để shell ngoài không nội suy <c>$</c>.</summary>
        internal static string EncodePowerShell(string script) =>
            "powershell.exe -NoProfile -NonInteractive -EncodedCommand " +
            Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

        private const string WindowsUninstallKeys =
            "$keys = 'HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\*', " +
            "'HKLM:\\SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\*', " +
            "'HKCU:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\*'; " +
            "$apps = @(Get-ItemProperty -Path $keys -ErrorAction SilentlyContinue | " +
            "Where-Object { $_.DisplayName -and -not $_.SystemComponent -and -not $_.ParentKeyName }); ";

        /// <summary>Liệt kê app đã cài trên Windows (Programs and Features): mỗi dòng một DisplayName.</summary>
        public static string BuildWindowsListAppsCommand() =>
            EncodePowerShell(WindowsScriptPrelude.Replace("'Stop'", "'SilentlyContinue'") + WindowsUninstallKeys +
                             "$apps | ForEach-Object { $_.DisplayName.Trim() } | Sort-Object -Unique");

        /// <summary>Tên app Windows nội suy vào script: chỉ cần chặn ký tự điều khiển/độ dài (đã QuotePowerShell trong script mã hoá).</summary>
        private static string ValidateWindowsAppName(string name)
        {
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0 || name.Length > 200 || name.Any(char.IsControl))
                throw new ArgumentException("Tên ứng dụng không hợp lệ.");
            return name;
        }

        /// <summary>
        /// Gỡ app Windows theo DisplayName: MSI (có GUID) → <c>msiexec /x {GUID} /qn</c>; có QuietUninstallString → chạy nó;
        /// còn lại chạy UninstallString kèm cờ silent phổ biến (Inno: /VERYSILENT; khác: /S). Mã thoát 44 = không tìm thấy app.
        /// </summary>
        public static string BuildWindowsUninstallCommand(string appName)
        {
            string q = ShellQuote.QuotePowerShell(ValidateWindowsAppName(appName));
            string script = WindowsScriptPrelude + WindowsUninstallKeys +
                "$name = " + q + "; " +
                "$e = @($apps | Where-Object { $_.DisplayName.Trim() -ieq $name }) | Select-Object -First 1; " +
                "if (-not $e) { $e = @($apps | Where-Object { $_.DisplayName -like ('*' + $name + '*') }) | Select-Object -First 1 }; " +
                "if (-not $e) { [Console]::Error.WriteLine('Không tìm thấy ứng dụng: ' + $name); exit 44 }; " +
                "Write-Output ('Gỡ: ' + $e.DisplayName); " +
                "try { " +
                "$us = [string]$e.UninstallString; $qs = [string]$e.QuietUninstallString; " +
                "if ($us -match '\\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\\}' -and $us -match 'msiexec') { " +
                "$p = Start-Process -FilePath msiexec.exe -ArgumentList ('/x ' + $Matches[0] + ' /qn /norestart') -Wait -PassThru } " +
                "elseif ($qs) { $p = Start-Process -FilePath cmd.exe -ArgumentList ('/c \"' + $qs + '\"') -Wait -PassThru } " +
                "elseif ($us) { $flag = if ($us -match 'unins\\d*\\.exe') { '/VERYSILENT /NORESTART' } else { '/S' }; " +
                "$p = Start-Process -FilePath cmd.exe -ArgumentList ('/c \"' + $us + ' ' + $flag + '\"') -Wait -PassThru } " +
                "else { [Console]::Error.WriteLine('Ứng dụng không có lệnh gỡ cài đặt.'); exit 45 }; " +
                "exit $p.ExitCode } catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";
            return EncodePowerShell(script);
        }

        /// <summary>
        /// Mở app Windows trong phiên desktop của user đang đăng nhập (tác vụ Scheduled Task tạm, LogonType Interactive):
        /// SSH chạy ở session 0 nên Start-Process trực tiếp sẽ không hiện cửa sổ. Mã thoát 46 = không tìm thấy gì để chạy.
        /// </summary>
        public static string BuildWindowsLaunchCommand(string appName)
        {
            string q = ShellQuote.QuotePowerShell(ValidateWindowsAppName(appName));
            string script = WindowsScriptPrelude + WindowsUninstallKeys +
                "$name = " + q + "; $exe = $null; $arg = $null; " +
                "$dirs = @($env:ProgramData + '\\Microsoft\\Windows\\Start Menu\\Programs'); " +
                "Get-ChildItem 'C:\\Users' -Directory -ErrorAction SilentlyContinue | ForEach-Object { $dirs += ($_.FullName + '\\AppData\\Roaming\\Microsoft\\Windows\\Start Menu\\Programs') }; " +
                "$lnk = Get-ChildItem -Path $dirs -Filter '*.lnk' -Recurse -ErrorAction SilentlyContinue | " +
                "Where-Object { $_.BaseName -ieq $name -or $_.BaseName -like ('*' + $name + '*') } | Select-Object -First 1; " +
                "if ($lnk) { $exe = 'explorer.exe'; $arg = '\"' + $lnk.FullName + '\"' } else { " +
                "$e = @($apps | Where-Object { $_.DisplayName.Trim() -ieq $name -or $_.DisplayName -like ('*' + $name + '*') }) | Select-Object -First 1; " +
                "if ($e -and $e.InstallLocation -and (Test-Path -LiteralPath $e.InstallLocation)) { " +
                "$f = Get-ChildItem -LiteralPath $e.InstallLocation -Filter '*.exe' -ErrorAction SilentlyContinue | " +
                "Where-Object { $_.Name -notmatch '^(unins|uninstall|setup|vc_redist)' } | Select-Object -First 1; if ($f) { $exe = $f.FullName } } }; " +
                "if (-not $exe) { [Console]::Error.WriteLine('Không tìm thấy shortcut hoặc file chạy của: ' + $name); exit 46 }; " +
                "try { " +
                "$user = (Get-CimInstance Win32_ComputerSystem).UserName; if (-not $user) { $user = $env:USERDOMAIN + '\\' + $env:USERNAME }; " +
                "$t = 'KztekLaunchTmp'; " +
                "if ($arg) { $act = New-ScheduledTaskAction -Execute $exe -Argument $arg } else { $act = New-ScheduledTaskAction -Execute $exe }; " +
                "$pr = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited; " +
                "Register-ScheduledTask -TaskName $t -Action $act -Principal $pr -Force | Out-Null; " +
                "Start-ScheduledTask -TaskName $t; Start-Sleep -Seconds 3; " +
                "Unregister-ScheduledTask -TaskName $t -Confirm:$false -ErrorAction SilentlyContinue; " +
                "Write-Output ('Đã gửi lệnh mở: ' + $exe + ' (user: ' + $user + ')'); exit 0 } " +
                "catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";
            return EncodePowerShell(script);
        }

        /// <summary>
        /// Lấy danh sách app trên máy đích (Linux: gói có shortcut .desktop + gói kztek/ipgs/kiosk/ilocker;
        /// Windows: Programs and Features). Trả về HĐH đã nhận diện để UI đổi gợi ý.
        /// </summary>
        public Task<(RemoteOsType Os, string[] Apps)> ListInstalledAppsAsync(RemoteAppInstallOptions options, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                using var ssh = SshClientFactory.CreateSsh(options.Host, options.SshPort, options.Username, options.Password);
                ssh.Connect();
                var os = RemoteOsDetector.DetectRemoteOs(ssh);
                string text;
                if (os == RemoteOsType.Windows)
                {
                    using var cmd = ssh.CreateCommand(BuildWindowsListAppsCommand(), Encoding.UTF8);
                    cmd.CommandTimeout = TimeSpan.FromSeconds(30);
                    text = cmd.Execute();
                }
                else
                {
                    text = ssh.CreateCommand(LinuxListAppsCommand).Execute();
                }
                var apps = text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim()).Where(l => l.Length > 0).Distinct().ToArray();
                return (os, apps);
            }, cancellationToken);
        }

        // App = gói có shortcut .desktop (app giao diện) + gói kztek/ipgs/kiosk/ilocker (app riêng có thể không có shortcut).
        public const string LinuxListAppsCommand =
            "{ dpkg -S /usr/share/applications/*.desktop /usr/local/share/applications/*.desktop 2>/dev/null " +
            "| grep -v '^diversion' | cut -d: -f1 | tr ',' '\\n'; " +
            "dpkg-query -W -f='${binary:Package}\\n' | grep -iE 'kztek|ipgs|kiosk|ilocker'; } " +
            "| sed 's/^ *//; s/ *$//; s/:.*$//' | grep -v '^$' | sort -u";

        internal enum LinuxLaunchKind { Service, Desktop, Executable }

        internal readonly record struct LinuxLaunchTarget(LinuxLaunchKind Kind, string Target);

        private static readonly Regex SystemdUnitNameRegex = new(@"^[A-Za-z0-9][A-Za-z0-9._@-]*\.service$", RegexOptions.Compiled);

        internal static bool DetectIsRoot(SshClient ssh)
        {
            using var cmd = ssh.CreateCommand("id -u", Encoding.UTF8);
            cmd.CommandTimeout = TimeSpan.FromSeconds(15);
            return (cmd.Execute() ?? string.Empty).Trim() == "0";
        }

        internal static string ResolveEffectiveSudoPassword(string? sudoPassword, string? sshPassword, bool isRoot)
        {
            if (isRoot) return string.Empty;
            return !string.IsNullOrEmpty(sudoPassword) ? sudoPassword : (sshPassword ?? string.Empty);
        }

        internal static string ResolveLinuxUploadDirectory(SshClient? ssh)
        {
            if (ssh is null || !ssh.IsConnected)
                return "/tmp";

            try
            {
                using var cmd = ssh.CreateCommand(
                    "d=\"${HOME:-}\"; if [ -n \"$d\" ] && [ -d \"$d\" ] && [ -w \"$d\" ]; then printf '%s' \"$d\"; else printf '/tmp'; fi",
                    Encoding.UTF8);
                cmd.CommandTimeout = TimeSpan.FromSeconds(10);
                string dir = (cmd.Execute() ?? string.Empty).Trim();
                return !string.IsNullOrWhiteSpace(dir) && dir.StartsWith('/') ? dir : "/tmp";
            }
            catch
            {
                return "/tmp";
            }
        }

        internal static string ResolveLinuxUploadPath(string? sftpWorkingDirectory, string fileName)
        {
            string safeFileName = ShellQuote.ValidateFileName(fileName, nameof(fileName));
            string trimmed = (sftpWorkingDirectory ?? string.Empty).Trim();

            if (!string.IsNullOrWhiteSpace(trimmed)
                && trimmed.StartsWith('/')
                && !trimmed.Contains("..", StringComparison.Ordinal)
                && !ShellQuote.IsWindowsSftpPath(trimmed))
            {
                string norm = ShellQuote.NormalizeSftpPath(trimmed);
                if (norm != "/"
                    && !norm.Contains("..", StringComparison.Ordinal)
                    && !ShellQuote.IsWindowsSftpPath(norm))
                {
                    string candidate = ShellQuote.CombineSftpPath(norm, safeFileName);
                    try
                    {
                        return ShellQuote.ValidateRemotePath(candidate, nameof(sftpWorkingDirectory));
                    }
                    catch (ArgumentException)
                    {
                        // WorkingDirectory chứa khoảng trắng hoặc ký tự đặc biệt → fallback /tmp
                    }
                }
            }

            return ShellQuote.ValidateRemotePath($"/tmp/{safeFileName}", nameof(fileName));
        }

        internal static string? BuildLinuxCleanupUploadedFileCommand(string? uploadedRemotePath, bool useRemoteFile)
        {
            if (useRemoteFile || string.IsNullOrWhiteSpace(uploadedRemotePath))
                return null;

            string safePath = ShellQuote.ValidateRemotePath(uploadedRemotePath.Trim(), nameof(uploadedRemotePath));
            return $"rm -f {ShellQuote.Quote(safePath)} 2>/dev/null || true";
        }

        internal static string BuildLinuxInstallCommand(string targetPath, string extension, bool isRoot)
        {
            string safeTarget = ShellQuote.ValidateRemotePath(targetPath, nameof(targetPath));
            string ext = (extension ?? string.Empty).Trim().ToLowerInvariant();
            string sudoPrefix = isRoot ? string.Empty : "sudo -S -p '' ";

            if (ext == ".deb")
                return $"{sudoPrefix}env DEBIAN_FRONTEND=noninteractive dpkg --force-confdef --force-confold -i \"{safeTarget}\"";

            if (ext is ".sh" or ".run")
                return $"chmod +x \"{safeTarget}\" && {sudoPrefix}env DEBIAN_FRONTEND=noninteractive \"{safeTarget}\"";

            throw new ArgumentException($"Định dạng '{ext}' không được hỗ trợ cho cài đặt Linux.", nameof(extension));
        }

        internal static string BuildLinuxPackageInstalledCheckCommand(string packageName)
        {
            string safePkg = ShellQuote.ValidatePackageName(packageName, nameof(packageName));
            return $"dpkg-query -W -f='${{db:Status-Abbrev}}\\n' {safePkg} 2>/dev/null | grep -qE '^(ii|rc|hi|iU|iF)'";
        }

        internal static string BuildLinuxUninstallPurgeCommand(string packageName, bool isRoot)
        {
            string safePkg = ShellQuote.ValidatePackageName(packageName, nameof(packageName));
            string sudoPrefix = isRoot ? string.Empty : "sudo -S -p '' ";
            return $"{sudoPrefix}env DEBIAN_FRONTEND=noninteractive dpkg -P {safePkg}";
        }

        internal static string BuildPrivilegedShellCommand(string command, bool isRoot)
            => isRoot ? command : $"sudo -S -p '' {command}";

        /// <summary>
        /// Câu lệnh shell idempotent hạ MTU của interface mạng route mặc định xuống <c>1400</c>
        /// (nếu đang <c>&gt; 1400</c>) trước khi mở phiên SFTP tải bộ cài lớn.
        /// Khi MTU = <c>1400</c>, kernel Linux quảng bá TCP MSS = <c>1360</c> ngay trong gói <c>SYN-ACK</c>
        /// của kết nối SFTP kế tiếp, buộc Windows TCP stack giới hạn mọi gói IP ở mức tối đa <c>1400</c> bytes
        /// (đi lọt 100% qua cầu Wi-Fi↔Ethernet có PMTUD Black Hole ở ngưỡng 1466 bytes — tránh lỗi Winsock 10054).
        /// </summary>
        internal static string BuildLinuxPmtudMtuClampCommand()
            => "iface=$(ip -4 route show default 2>/dev/null | awk '{for(i=1;i<=NF;i++) if($i==\"dev\") {print $(i+1); exit}}'); " +
               "if [ -z \"$iface\" ]; then iface=$(ip -4 -o addr show scope global 2>/dev/null | awk 'NR==1{print $2}'); fi; " +
               "if [ -n \"$iface\" ]; then " +
               "cur=$(cat \"/sys/class/net/$iface/mtu\" 2>/dev/null || echo 1500); " +
               "if [ \"$cur\" -gt 1400 ] 2>/dev/null; then ip link set dev \"$iface\" mtu 1400 2>/dev/null || true; fi; " +
               "fi";

        /// <summary>
        /// Chạy best-effort <see cref="BuildLinuxPmtudMtuClampCommand"/> trên phiên SSH điều khiển đã mở sẵn
        /// trước khi mở phiên SFTP tải bộ cài. Bọc trong <c>try/catch</c> để không bao giờ làm gián đoạn luồng cài đặt.
        /// </summary>
        internal static void TryClampLinuxMtuForLargeTransfer(
            SshClient ssh,
            bool isRoot,
            string sudoPassword,
            Action<string>? log = null)
        {
            if (ssh is null || !ssh.IsConnected)
                return;

            try
            {
                string cmd = BuildPrivilegedShellCommand(BuildLinuxPmtudMtuClampCommand(), isRoot);
                RunSudoCommand(
                    ssh,
                    cmd,
                    sudoPassword,
                    log: null,
                    silent: true,
                    isRoot: isRoot,
                    commandTimeout: TimeSpan.FromSeconds(10));
            }
            catch (Exception ex)
            {
                log?.Invoke($"ℹ️ Bỏ qua bước tối ưu MTU trước khi tải SFTP: {ex.Message}");
            }
        }

        /// <summary>
        /// Dừng nhẹ nhàng các systemd service thuộc package (hoặc khớp tiền tố package như <c>ilocker-fb.service</c>)
        /// kèm <c>sync</c> trước khi chạy <c>dpkg -P</c> (hoặc nâng cấp <c>dpkg -i</c>), ngăn ứng dụng đang chạy
        /// truy cập camera/DRM/VPU/NPU hoặc các file trong <c>/opt/ilocker</c> đang bị xóa/ghi đè dưới chân.
        /// </summary>
        internal static string BuildLinuxPreUninstallStopServicesCommand(string packageName)
        {
            string safePkg = ShellQuote.ValidatePackageName(packageName, nameof(packageName));
            return
                "svcs=$( { " +
                $"dpkg -L {safePkg} 2>/dev/null | grep -E '^/(etc|lib|usr/lib)/systemd/system/[^/[:space:]]+\\.service$' | while IFS= read -r f; do basename \"$f\"; done; " +
                "systemctl list-units --type=service --state=running --no-legend --plain 2>/dev/null | awk '{print $1}' | while IFS= read -r u; do " +
                $"case \"$u\" in {safePkg}.service|{safePkg}[-_.]*.service) echo \"$u\" ;; esac; " +
                "done; " +
                "} | grep -v '@\\.service$' | grep -v '^$' | sort -u ); " +
                "for u in $svcs; do systemctl stop \"$u\" 2>/dev/null || true; done; " +
                "sync 2>/dev/null || true";
        }

        /// <summary>
        /// Gộp toàn bộ bước dọn dẹp hậu <c>dpkg -P</c> (xóa shortcut <c>.desktop</c>, xóa thư mục <c>/opt/kztek/...</c>,
        /// <c>/opt/ilocker</c> khi gỡ <c>ilocker</c>, và <c>update-desktop-database</c>) vào 1 lệnh shell duy nhất
        /// để thực thi best-effort trong 1 round-trip ngắn, tránh 5 lệnh rời rạc gây treo timeout 10060.
        /// </summary>
        internal static string BuildLinuxPostUninstallCleanupCommand(string packageName)
        {
            string safePkg = ShellQuote.ValidatePackageName(packageName, nameof(packageName));
            string baseName = safePkg.Replace("kztek-", "", StringComparison.Ordinal).Trim('-');
            var sb = new StringBuilder();
            sb.Append($"find /usr/share/applications /etc/xdg/autostart ~/.local/share/applications ~/Desktop -iname \"*{safePkg}*.desktop\" -delete 2>/dev/null || true");
            if (!string.IsNullOrEmpty(baseName) && baseName != safePkg)
            {
                sb.Append($"; find /usr/share/applications /etc/xdg/autostart ~/.local/share/applications ~/Desktop -iname \"*{baseName}*.desktop\" -delete 2>/dev/null || true");
            }
            if (!string.IsNullOrEmpty(baseName) && !baseName.StartsWith('.') && !safePkg.StartsWith('.'))
            {
                sb.Append($"; rm -rf /opt/kztek/{baseName} /opt/kztek/{safePkg} 2>/dev/null || true");
            }
            if (string.Equals(safePkg, "ilocker", StringComparison.Ordinal))
            {
                sb.Append("; rm -rf /opt/ilocker 2>/dev/null || true");
            }
            sb.Append("; update-desktop-database ~/.local/share/applications 2>/dev/null || true");
            sb.Append("; update-desktop-database /usr/share/applications 2>/dev/null || true");
            return sb.ToString();
        }

        /// <summary>
        /// Nhận diện lỗi kết nối mạng / socket / phiên SSH/SFTP tạm thời (như Winsock <c>10054 WSAECONNRESET</c>
        /// <c>"An existing connection was forcibly closed by the remote host."</c> hoặc <c>10060 WSAETIMEDOUT</c>
        /// <c>"A connection attempt failed because the connected party did not properly respond after a period of time, or established connection failed because connected host has failed to respond."</c>).
        /// Không bao giờ coi lỗi quyền truy cập (<see cref="SftpPermissionDeniedException"/>), sai đường dẫn
        /// (<see cref="SftpPathNotFoundException"/>, <see cref="FileNotFoundException"/>), lỗi validation
        /// (<see cref="ArgumentException"/>) hoặc hủy tác vụ (<see cref="OperationCanceledException"/>) là lỗi mạng tạm thời.
        /// </summary>
        internal static bool IsTransientSshOrNetworkException(Exception? ex)
        {
            if (ex is null)
                return false;

            if (ex is OperationCanceledException
                or ArgumentException
                or FileNotFoundException
                or DirectoryNotFoundException
                or UnauthorizedAccessException
                or SftpPermissionDeniedException
                or SftpPathNotFoundException
                or SshAuthenticationException)
            {
                return false;
            }

            for (Exception? cur = ex; cur is not null; cur = cur.InnerException)
            {
                if (cur is OperationCanceledException
                    or ArgumentException
                    or SftpPermissionDeniedException
                    or SftpPathNotFoundException
                    or SshAuthenticationException)
                {
                    return false;
                }

                if (cur is SocketException or SshConnectionException or SshOperationTimeoutException)
                    return true;
            }

            string msg = ex.Message ?? string.Empty;
            return msg.Contains("forcibly closed", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("did not properly respond", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("failed to respond", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Connection reset", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Client not connected", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Session operation has timed out", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Command execution timed out", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("An established connection was aborted", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Điều phối tải file SFTP có thử lại tối đa <paramref name="maxAttempts"/> lần khi gặp lỗi mạng/kết nối tạm thời
        /// (như Winsock 10054 do PMTUD Black Hole). Ở lần thử đầu tiên dùng <see cref="SshClientFactory.DefaultSftpBufferSize"/>
        /// (<c>32768u</c>); từ lần thử thứ 2 trở đi tự động hạ kích thước buffer xuống <see cref="SshClientFactory.PmtudSafeSftpBufferSize"/>
        /// (<c>1024u</c>) và gọi callback <paramref name="beforeRetryAction"/> (ví dụ clamp MTU trên phiên SSH điều khiển).
        /// </summary>
        internal static void ExecuteUploadWithRetry(
            Action<uint, int> uploadAttempt,
            Action<int, Exception>? beforeRetryAction,
            Action<string>? log = null,
            int maxAttempts = 3,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(uploadAttempt);
            if (maxAttempts < 1)
                throw new ArgumentOutOfRangeException(nameof(maxAttempts));

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                uint bufferSize = attempt == 1
                    ? SshClientFactory.DefaultSftpBufferSize
                    : SshClientFactory.PmtudSafeSftpBufferSize;

                try
                {
                    uploadAttempt(bufferSize, attempt);
                    return;
                }
                catch (Exception ex) when (attempt < maxAttempts
                                           && !cancellationToken.IsCancellationRequested
                                           && IsTransientSshOrNetworkException(ex))
                {
                    log?.Invoke(
                        $"⚠️ Kết nối SFTP bị gián đoạn khi đang tải ({ex.Message}) — đang thử lại lần {attempt + 1}/{maxAttempts} với chế độ gói nhỏ ({SshClientFactory.PmtudSafeSftpBufferSize} B) chống nghẽn MTU...");
                    try
                    {
                        beforeRetryAction?.Invoke(attempt + 1, ex);
                    }
                    catch
                    {
                        // Best-effort preparation before retry
                    }
                }
            }
        }

        /// <summary>
        /// Điều phối tải file cài đặt lên Linux: ưu tiên <c>SCP</c> (<c>64 KB</c> buffer, không overhead hàng đợi SFTP);
        /// nếu <c>SCP</c> thất bại (không phải lỗi xác thực/hủy/tham số) thì tự động kết nối lại kênh điều khiển,
        /// clamp lại MTU <c>1400</c> qua <paramref name="beforeRetryAction"/> và chuyển sang kênh dự phòng <c>SFTP</c>
        /// (<c>32 KB</c> → <c>1 KB</c> khi retry).
        /// </summary>
        internal static string ExecuteLinuxUploadWithFallback(
            Func<string> resolveRemotePath,
            Action<string> scpUpload,
            Action<string, uint> sftpUpload,
            Action<int, Exception>? beforeRetryAction = null,
            Action<string>? log = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resolveRemotePath);
            ArgumentNullException.ThrowIfNull(scpUpload);
            ArgumentNullException.ThrowIfNull(sftpUpload);

            cancellationToken.ThrowIfCancellationRequested();
            string remotePath = resolveRemotePath();

            try
            {
                scpUpload(remotePath);
                return remotePath;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }
            catch (Exception ex) when (ex is SshAuthenticationException
                                       or ArgumentException
                                       or FileNotFoundException
                                       or DirectoryNotFoundException
                                       or UnauthorizedAccessException)
            {
                throw;
            }
            catch (Exception ex)
            {
                log?.Invoke($"⚠️ Upload SCP thất bại ({ex.Message}) — chuyển sang kênh dự phòng SFTP ({SshClientFactory.DefaultSftpBufferSize / 1024} KB → {SshClientFactory.PmtudSafeSftpBufferSize / 1024} KB)...");
                try
                {
                    beforeRetryAction?.Invoke(0, ex);
                }
                catch
                {
                    // Best-effort preparation before SFTP fallback
                }

                ExecuteUploadWithRetry(
                    uploadAttempt: (bufferSize, _) => sftpUpload(remotePath, bufferSize),
                    beforeRetryAction: beforeRetryAction,
                    log: log,
                    maxAttempts: 2,
                    cancellationToken: cancellationToken);

                return remotePath;
            }
        }

        /// <summary>
        /// Luồng lõi gỡ cài đặt package trên Linux (đã tách delegate để kiểm thử Fault-Injection cho kịch bản
        /// rớt mạng 10060/10054 ở bước dọn shortcut hậu <c>dpkg -P</c> hoặc ở giây cuối của <c>dpkg -P</c>):
        /// <list type="number">
        /// <item><description>Kiểm tra package đã cài chưa (<c>dpkg-query</c>); nếu chưa cài → ném <see cref="InvalidOperationException"/>.</description></item>
        /// <item><description>Dừng best-effort các systemd service của package (như <c>ilocker-fb.service</c>) trước khi chạy <c>dpkg -P</c> để tránh crash board khi file đang chạy bị xóa.</description></item>
        /// <item><description>Chạy <c>dpkg -P</c>; nếu ném lỗi kết nối tạm thời (10060/10054) ngay ở cuối lệnh, gọi <paramref name="verifyPurgedAfterDrop"/> để kiểm tra lại — nếu package đã được gỡ sạch trên máy đích thì vẫn công nhận thành công.</description></item>
        /// <item><description>Sau khi <c>dpkg -P</c> thành công, chạy gộp lệnh dọn shortcut <c>.desktop</c> + thư mục rác trong <c>try/catch</c> best-effort: nếu bước phụ này bị timeout 10060 hoặc rớt mạng, chỉ ghi log cảnh báo và vẫn hoàn tất gỡ cài đặt thành công.</description></item>
        /// </list>
        /// </summary>
        internal static bool ExecuteLinuxUninstallCore(
            string packageName,
            bool isRoot,
            Func<string, bool, bool, TimeSpan?, int> runCommand,
            Func<string, bool>? verifyPurgedAfterDrop,
            Action<string>? log = null)
        {
            ArgumentNullException.ThrowIfNull(runCommand);
            string safePkg = ShellQuote.ValidatePackageName(packageName, nameof(packageName));

            int installedRc = runCommand(
                BuildLinuxPackageInstalledCheckCommand(safePkg),
                true,
                true,
                TimeSpan.FromSeconds(15));
            if (installedRc != 0)
            {
                throw new InvalidOperationException($"Package '{safePkg}' chưa được cài trên máy đích — không có gì để gỡ.");
            }

            // Bước tiền-xử-lý: dừng nhẹ nhàng systemd service của package (vd ilocker-fb.service) trước khi dpkg -P xóa file
            try
            {
                string preStopCmd = BuildPrivilegedShellCommand(BuildLinuxPreUninstallStopServicesCommand(safePkg), isRoot);
                runCommand(preStopCmd, true, isRoot, TimeSpan.FromSeconds(20));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log?.Invoke($"ℹ️ Bỏ qua bước dừng service trước khi gỡ '{safePkg}': {ex.Message}");
            }

            log?.Invoke($"🔄 Đang chạy lệnh gỡ cài đặt (Purge) dpkg -P {safePkg} ({(isRoot ? "root" : "sudo")})...");
            bool purgeVerifiedAfterDrop = false;
            try
            {
                int purgeRc = runCommand(
                    BuildLinuxUninstallPurgeCommand(safePkg, isRoot),
                    false,
                    isRoot,
                    TimeSpan.FromMinutes(3));
                if (purgeRc != 0)
                {
                    throw new InvalidOperationException($"Gỡ thất bại: dpkg -P trả mã lỗi {purgeRc} (xem nhật ký phía trên).");
                }
            }
            catch (Exception ex) when (IsTransientSshOrNetworkException(ex))
            {
                log?.Invoke($"⚠️ Kết nối SSH bị gián đoạn khi đang chạy dpkg -P {safePkg} ({ex.Message}) — đang kiểm tra lại trạng thái package trên máy đích...");
                if (verifyPurgedAfterDrop?.Invoke(safePkg) == true)
                {
                    purgeVerifiedAfterDrop = true;
                    log?.Invoke($"✅ Kết nối SSH bị gián đoạn ở cuối lệnh dpkg -P nhưng đã xác nhận package '{safePkg}' được gỡ sạch trên máy đích.");
                }
                else
                {
                    throw;
                }
            }

            if (!purgeVerifiedAfterDrop)
            {
                log?.Invoke("🧹 Đang dọn dẹp các shortcut (.desktop) còn sót lại...");
                try
                {
                    string batchedCleanupCmd = BuildPrivilegedShellCommand(
                        BuildLinuxPostUninstallCleanupCommand(safePkg),
                        isRoot);
                    runCommand(batchedCleanupCmd, true, isRoot, TimeSpan.FromSeconds(20));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log?.Invoke(
                        $"⚠️ Đã gỡ xong package '{safePkg}' (dpkg -P thành công), bỏ qua bước dọn shortcut phụ do kết nối SSH đóng sớm: {ex.Message}");
                }
            }

            log?.Invoke("=== HOÀN THÀNH GỠ CÀI ĐẶT ===");
            return true;
        }

        private static bool TryVerifyPackagePurgedAfterDrop(
            RemoteAppInstallOptions options,
            string safePackageName,
            Action<string>? log)
        {
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                try
                {
                    if (attempt > 1)
                        Thread.Sleep(1500);

                    using var verifySsh = SshClientFactory.CreateSsh(options.Host, options.SshPort, options.Username, options.Password);
                    verifySsh.ConnectionInfo.Timeout = TimeSpan.FromSeconds(10);
                    verifySsh.Connect();
                    if (!verifySsh.IsConnected)
                        continue;

                    int installedRc = RunSudoCommand(
                        verifySsh,
                        BuildLinuxPackageInstalledCheckCommand(safePackageName),
                        string.Empty,
                        log: null,
                        silent: true,
                        isRoot: true,
                        commandTimeout: TimeSpan.FromSeconds(10));
                    verifySsh.Disconnect();
                    if (installedRc != 0)
                        return true;
                }
                catch (Exception ex)
                {
                    log?.Invoke($"ℹ️ Thử kết nối lại lần {attempt}/2 để kiểm tra trạng thái '{safePackageName}' chưa thành công: {ex.Message}");
                }
            }

            return false;
        }

        internal static string ValidateSystemdUnitName(string unitName, string paramName)
        {
            if (string.IsNullOrWhiteSpace(unitName)
                || !SystemdUnitNameRegex.IsMatch(unitName)
                || unitName.Contains("..", StringComparison.Ordinal)
                || unitName.Contains("@.", StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"Tên systemd unit '{unitName}' không hợp lệ — từ chối để tránh command injection.",
                    paramName);
            }
            return unitName;
        }

        internal static string BuildLinuxLaunchProbeCommand(string packageName)
        {
            string safePkg = ShellQuote.ValidatePackageName(packageName, nameof(packageName));
            return
                $"pkg_installed=0; if dpkg -L {safePkg} >/dev/null 2>&1; then pkg_installed=1; fi; " +
                "svc_candidates=$( { " +
                "if [ \"$pkg_installed\" = \"1\" ]; then " +
                $"dpkg -L {safePkg} 2>/dev/null | grep -E '^/(etc|lib|usr/lib)/systemd/system/[^/[:space:]]+\\.service$' | while IFS= read -r f; do basename \"$f\"; done; " +
                "fi; " +
                "systemctl list-unit-files --type=service --no-legend --plain 2>/dev/null | awk '{print $1}' | while IFS= read -r u; do " +
                $"case \"$u\" in {safePkg}.service|{safePkg}[-_.]*.service) echo \"$u\" ;; esac; " +
                "done; " +
                "} | grep -v '@\\.service$' | grep -v '^$' | sort -u ); " +
                "if [ \"$pkg_installed\" = \"0\" ] && [ -z \"$svc_candidates\" ]; then exit 3; fi; " +
                "svc_enabled_active=''; svc_enabled=''; svc_active=''; svc_fallback=''; " +
                "for u in $svc_candidates; do " +
                "st=$(systemctl is-enabled \"$u\" 2>/dev/null | head -n 1); " +
                "case \"$st\" in masked*) continue ;; esac; " +
                "act=0; if systemctl is-active --quiet \"$u\" 2>/dev/null; then act=1; fi; " +
                "is_en=0; case \"$st\" in enabled|enabled-runtime) is_en=1 ;; esac; " +
                "if [ \"$is_en\" = \"1\" ] && [ \"$act\" = \"1\" ] && [ -z \"$svc_enabled_active\" ]; then svc_enabled_active=\"$u\"; fi; " +
                "if [ \"$is_en\" = \"1\" ] && [ -z \"$svc_enabled\" ]; then svc_enabled=\"$u\"; fi; " +
                "if [ \"$act\" = \"1\" ] && [ -z \"$svc_active\" ]; then svc_active=\"$u\"; fi; " +
                "if [ -z \"$svc_fallback\" ]; then svc_fallback=\"$u\"; fi; " +
                "done; " +
                "svc_priority=\"$svc_enabled_active\"; " +
                "[ -n \"$svc_priority\" ] || svc_priority=\"$svc_enabled\"; " +
                "[ -n \"$svc_priority\" ] || svc_priority=\"$svc_active\"; " +
                "if [ -n \"$svc_priority\" ]; then echo \"KIND=service\"; echo \"TARGET=$svc_priority\"; exit 0; fi; " +
                "if [ \"$pkg_installed\" = \"1\" ]; then " +
                $"d=$(dpkg -L {safePkg} 2>/dev/null | grep -E -m1 '^/usr/(local/)?share/applications/.*\\.desktop$'); " +
                "if [ -n \"$d\" ]; then echo \"KIND=desktop\"; echo \"TARGET=$d\"; exit 0; fi; " +
                "fi; " +
                "if [ -n \"$svc_fallback\" ]; then echo \"KIND=service\"; echo \"TARGET=$svc_fallback\"; exit 0; fi; " +
                "if [ \"$pkg_installed\" = \"1\" ]; then " +
                $"e=$(dpkg -L {safePkg} 2>/dev/null | grep -E '^(/usr/bin|/usr/games|/opt)/' | while IFS= read -r f; do if [ -f \"$f\" ] && [ -x \"$f\" ]; then echo \"$f\"; break; fi; done); " +
                "if [ -n \"$e\" ]; then echo \"KIND=exec\"; echo \"TARGET=$e\"; exit 0; fi; " +
                "fi; " +
                "exit 4";
        }

        internal static LinuxLaunchTarget? ParseLinuxLaunchProbeResult(string? stdOut)
        {
            if (string.IsNullOrWhiteSpace(stdOut))
                return null;

            string? kindStr = null;
            string? target = null;
            foreach (string rawLine in stdOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                if (line.StartsWith("KIND=", StringComparison.Ordinal))
                    kindStr = line["KIND=".Length..].Trim();
                else if (line.StartsWith("TARGET=", StringComparison.Ordinal))
                    target = line["TARGET=".Length..].Trim();
            }

            if (string.IsNullOrWhiteSpace(kindStr) || string.IsNullOrWhiteSpace(target))
                return null;

            return kindStr switch
            {
                "service" => new LinuxLaunchTarget(LinuxLaunchKind.Service, target),
                "desktop" => new LinuxLaunchTarget(LinuxLaunchKind.Desktop, target),
                "exec" => new LinuxLaunchTarget(LinuxLaunchKind.Executable, target),
                _ => null
            };
        }

        internal static string BuildLinuxServiceRestartCommand(string unitName, bool isRoot)
        {
            string safeUnit = ValidateSystemdUnitName(unitName, nameof(unitName));
            string sudoPrefix = isRoot ? string.Empty : "sudo -S -p '' ";
            return $"{sudoPrefix}systemctl restart {ShellQuote.Quote(safeUnit)}";
        }

        private static string BuildXAuthorityExportSnippet()
            => "xauth_file=\"\"; " +
               "if [ -f \"$HOME/.Xauthority\" ]; then xauth_file=\"$HOME/.Xauthority\"; " +
               "elif [ -f \"/run/user/$(id -u)/gdm/Xauthority\" ]; then xauth_file=\"/run/user/$(id -u)/gdm/Xauthority\"; " +
               "else xauth_file=$(ls -1t /tmp/xauth_* 2>/dev/null | head -n 1); fi; " +
               "if [ -n \"$xauth_file\" ]; then export XAUTHORITY=\"$xauth_file\"; fi; ";

        internal static string BuildLinuxDesktopLaunchCommand(string desktopPath)
        {
            string safePath = ShellQuote.ValidateRemotePath(desktopPath, nameof(desktopPath));
            string quotedPath = ShellQuote.Quote(safePath);
            return BuildXAuthorityExportSnippet() +
                   $"echo \"Dùng launcher: {safePath}\"; " +
                   $"setsid nohup gtk-launch \"$(basename {quotedPath} .desktop)\" >/dev/null 2>&1 </dev/null & exit 0";
        }

        internal static string BuildLinuxExecLaunchCommand(string execPath)
        {
            string safePath = ShellQuote.ValidateRemotePath(execPath, nameof(execPath));
            string quotedPath = ShellQuote.Quote(safePath);
            return BuildXAuthorityExportSnippet() +
                   $"echo \"Chạy file: {safePath}\"; " +
                   $"setsid nohup {quotedPath} >/dev/null 2>&1 </dev/null & exit 0";
        }

        private static int RunWindowsScript(SshClient ssh, string command, TimeSpan timeout, Action<string> log, out string stdErr)
        {
            using var cmd = ssh.CreateCommand(command, Encoding.UTF8);
            cmd.CommandTimeout = timeout;
            cmd.Execute();
            string o = (cmd.Result ?? string.Empty).Trim();
            stdErr = (cmd.Error ?? string.Empty).Trim();
            if (o.Length > 0) log(o);
            if (stdErr.Length > 0) log(stdErr);
            return cmd.ExitStatus ?? -1;
        }

        public Task InstallDebPackageAsync(
            RemoteAppInstallOptions options,
            Action<string>? onLog = null,
            CancellationToken cancellationToken = default,
            Action<InstallProgress>? onProgress = null)
            => InstallAsync(options, onLog, cancellationToken, onProgress);

        public Task InstallAsync(RemoteAppInstallOptions options, Action<string>? onLog = null, CancellationToken cancellationToken = default, Action<InstallProgress>? onProgress = null)
        {
            return Task.Run(() =>
            {
                void Log(string msg) => onLog?.Invoke(msg);

                bool useRemoteFile = !string.IsNullOrEmpty(options.RemoteInstallerPath);
                if (!useRemoteFile && (string.IsNullOrEmpty(options.AppInstallerFile) || !File.Exists(options.AppInstallerFile)))
                {
                    throw new FileNotFoundException($"Không tìm thấy file cài đặt: {options.AppInstallerFile}");
                }

                string rawSourcePath = useRemoteFile ? options.RemoteInstallerPath : options.AppInstallerFile;
                ValidateInstallerPackagePath(rawSourcePath);

                Log($"=== Bắt đầu cài đặt ứng dụng tới {options.Username}@{options.Host} ===");

                using var ssh = SshClientFactory.CreateSsh(options.Host, options.SshPort, options.Username, options.Password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    throw new Exception("Không thể mở kết nối SSH tới máy đích.");

                RemoteOsType osType = RemoteOsDetector.DetectRemoteOs(ssh);
                ValidateInstallerPackagePath(rawSourcePath, osType);

                if (osType == RemoteOsType.Windows)
                {
                    InstallOnWindowsTarget(ssh, options, useRemoteFile, Log, onProgress);
                    ssh.Disconnect();
                    Log("=== HOÀN THÀNH CÀI ĐẶT ỨNG DỤNG (WINDOWS) ===");
                    return;
                }

                string? remoteFile = useRemoteFile
                    ? ShellQuote.ValidateRemotePath(options.RemoteInstallerPath, nameof(options.RemoteInstallerPath))
                    : null;

                bool isRoot = DetectIsRoot(ssh);
                string sudoPass = ResolveEffectiveSudoPassword(options.SudoPassword, options.Password, isRoot);

                string fileName = useRemoteFile
                    ? Path.GetFileName(remoteFile!)
                    : ShellQuote.ValidateFileName(Path.GetFileName(options.AppInstallerFile), nameof(options.AppInstallerFile));

                string? uploadedRemotePath = null;
                try
                {
                    // ── Bước 1: Upload App (bỏ qua nếu file đã nằm sẵn trên máy đích) ──
                    if (useRemoteFile)
                    {
                        Log($"--- [1/2] Dùng file có sẵn trên máy đích: {remoteFile} (bỏ qua upload) ---");
                    }
                    else
                    {
                        Log("--- [1/2] Tải ứng dụng lên máy đích qua SCP/SFTP ---");
                        TryClampLinuxMtuForLargeTransfer(ssh, isRoot, sudoPass, Log);
                        uploadedRemotePath = UploadLinuxInstallerWithRetry(
                            ssh,
                            options,
                            fileName,
                            isRoot,
                            sudoPass,
                            Log,
                            onProgress,
                            cancellationToken);
                    }

                    // Nếu kết nối SSH điều khiển bị đóng trong thời gian upload SFTP kéo dài → tự động kết nối lại trước khi cài đặt
                    if (!ssh.IsConnected)
                    {
                        ssh.Connect();
                    }

                    // ── Bước 2: Cài đặt App ────────────────────────────────────────
                    Log("--- [2/2] Chạy cài đặt trên máy đích ---");
                    // dpkg/sh không báo % → thanh chạy không xác định (Percent < 0).
                    onProgress?.Invoke(new InstallProgress(-1, "Đang cài đặt trên máy đích (không xác định thời gian)..."));

                    string target = useRemoteFile ? remoteFile! : uploadedRemotePath!;
                    string ext = Path.GetExtension(fileName).ToLowerInvariant();
                    Log($"🔄 Đang chạy lệnh cài đặt cho: {fileName} ({(isRoot ? "root" : "sudo")})...");

                    if (ext is ".deb" or ".sh" or ".run")
                    {
                        if (ext == ".deb" && fileName.Contains("ilocker", StringComparison.OrdinalIgnoreCase))
                        {
                            try
                            {
                                string preStopCmd = BuildPrivilegedShellCommand(BuildLinuxPreUninstallStopServicesCommand("ilocker"), isRoot);
                                RunSudoCommand(ssh, preStopCmd, sudoPass, log: null, silent: true, isRoot: isRoot, commandTimeout: TimeSpan.FromSeconds(20), cancellationToken: cancellationToken);
                            }
                            catch
                            {
                                // Best-effort pre-stop before upgrading running ilocker package
                            }
                        }

                        string installCmd = BuildLinuxInstallCommand(target, ext, isRoot);
                        int rc = RunSudoCommand(ssh, installCmd, sudoPass, Log, silent: false, isRoot: isRoot, commandTimeout: TimeSpan.FromMinutes(10), cancellationToken: cancellationToken);
                        if (rc != 0)
                        {
                            string kind = ext == ".deb" ? "dpkg -i" : "script";
                            throw new InvalidOperationException($"Cài đặt thất bại: {kind} trả mã lỗi {rc} (xem nhật ký phía trên).");
                        }
                    }
                    else
                    {
                        Log($"⚠️ Không rõ cách cài đặt tự động cho định dạng {ext}. File nằm tại {target}");
                    }
                }
                finally
                {
                    string? cleanupCmdText = BuildLinuxCleanupUploadedFileCommand(uploadedRemotePath, useRemoteFile);
                    if (!string.IsNullOrEmpty(cleanupCmdText))
                    {
                        try
                        {
                            if (!ssh.IsConnected)
                            {
                                ssh.Connect();
                            }
                            using var cleanupCmd = ssh.CreateCommand(cleanupCmdText, Encoding.UTF8);
                            cleanupCmd.CommandTimeout = TimeSpan.FromSeconds(15);
                            cleanupCmd.Execute();
                        }
                        catch
                        {
                            // Bỏ qua lỗi xóa file tạm
                        }
                    }
                }

                ssh.Disconnect();
                Log("=== HOÀN THÀNH CÀI ĐẶT ỨNG DỤNG ===");
            }, cancellationToken);
        }

        private static void InstallOnWindowsTarget(
            SshClient ssh,
            RemoteAppInstallOptions options,
            bool useRemoteFile,
            Action<string> log,
            Action<InstallProgress>? onProgress)
        {
            string fileName;
            string winLocalPath;
            string? uploadedSftpPath = null;

            if (useRemoteFile)
            {
                fileName = Path.GetFileName(options.RemoteInstallerPath.Replace('\\', '/'));
                winLocalPath = ShellQuote.ToWindowsLocalPath(options.RemoteInstallerPath);
                log($"--- [1/2] Dùng bộ cài có sẵn trên máy Windows: {winLocalPath} (bỏ qua upload) ---");
            }
            else
            {
                fileName = ShellQuote.ValidateFileName(Path.GetFileName(options.AppInstallerFile), nameof(options.AppInstallerFile));
                log("--- [1/2] Tải bộ cài lên máy Windows qua SFTP ---");
                using var sftp = SshClientFactory.CreateSftp(options.Host, options.SshPort, options.Username, options.Password);
                sftp.Connect();
                string workDir = ShellQuote.NormalizeSftpPath(sftp.WorkingDirectory);
                if (!ShellQuote.IsWindowsSftpPath(workDir))
                {
                    workDir = "/C:/Users/Public";
                }

                uploadedSftpPath = ShellQuote.CombineSftpPath(workDir, fileName);
                winLocalPath = ShellQuote.ToWindowsLocalPath(uploadedSftpPath);
                UploadInstallerToPath(sftp, options.AppInstallerFile, uploadedSftpPath, log, onProgress);
                sftp.Disconnect();
            }

            log("--- [2/2] Chạy cài đặt silent trên máy Windows ---");
            onProgress?.Invoke(new InstallProgress(-1, "Đang cài đặt trên máy Windows (không xác định thời gian)..."));

            string installCmdText = BuildWindowsInstallCommand(winLocalPath);
            log($"🔄 Đang chạy lệnh cài đặt cho {fileName} ({winLocalPath})...");

            int exitCode;
            string stdOut;
            string stdErr;
            try
            {
                using var cmd = ssh.CreateCommand(installCmdText, Encoding.UTF8);
                cmd.CommandTimeout = TimeSpan.FromMinutes(15);
                cmd.Execute();
                exitCode = cmd.ExitStatus ?? -1;
                stdOut = (cmd.Result ?? string.Empty).Trim();
                stdErr = (cmd.Error ?? string.Empty).Trim();
            }
            finally
            {
                // Xóa file tạm đã tải lên sau khi cài xong
                if (!useRemoteFile && !string.IsNullOrEmpty(winLocalPath))
                {
                    try
                    {
                        using var cleanupCmd = ssh.CreateCommand(
                            $"powershell.exe -NoProfile -NonInteractive -Command \"Remove-Item -LiteralPath {ShellQuote.QuotePowerShell(winLocalPath)} -Force -ErrorAction SilentlyContinue\"");
                        cleanupCmd.Execute();
                    }
                    catch
                    {
                        // Bỏ qua lỗi xóa file tạm
                    }
                }
            }

            if (!string.IsNullOrEmpty(stdOut)) log(stdOut);
            if (!string.IsNullOrEmpty(stdErr)) log(stdErr);

            // Exit code 0 = thành công, 3010 = thành công (cần khởi động lại Windows sau)
            if (exitCode != 0 && exitCode != 3010)
            {
                throw new InvalidOperationException(
                    $"Cài đặt '{fileName}' trên Windows thất bại (mã thoát {exitCode}). {(string.IsNullOrEmpty(stdErr) ? "" : stdErr)}".Trim());
            }

            if (exitCode == 3010)
            {
                log($"✅ Cài đặt '{fileName}' thành công (mã 3010: Windows yêu cầu khởi động lại để hoàn tất).");
            }
            else
            {
                log($"✅ Đã cài đặt thành công '{fileName}' trên máy Windows.");
            }
        }

        public Task UninstallAsync(RemoteAppInstallOptions options, Action<string>? onLog = null, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                void Log(string msg) => onLog?.Invoke(msg);

                if (string.IsNullOrWhiteSpace(options.PackageName))
                {
                    throw new ArgumentException("Thiếu tên package để gỡ cài đặt.");
                }

                string packageName = options.PackageName.Trim();

                Log($"=== Bắt đầu gỡ cài đặt '{packageName}' trên {options.Username}@{options.Host} ===");

                using var ssh = SshClientFactory.CreateSsh(options.Host, options.SshPort, options.Username, options.Password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    throw new Exception("Không thể mở kết nối SSH tới máy đích.");

                if (RemoteOsDetector.DetectRemoteOs(ssh) == RemoteOsType.Windows)
                {
                    Log("🔄 Máy đích là Windows — gỡ theo danh sách Programs and Features...");
                    int wrc = RunWindowsScript(ssh, BuildWindowsUninstallCommand(packageName), TimeSpan.FromMinutes(15), Log, out string wErr);
                    ssh.Disconnect();
                    if (wrc == 44) throw new InvalidOperationException($"Không tìm thấy ứng dụng '{packageName}' trên máy Windows (chọn tên trong danh sách ▼).");
                    if (wrc != 0 && wrc != 3010)
                        throw new InvalidOperationException($"Gỡ '{packageName}' trên Windows thất bại (mã thoát {wrc}). {wErr}".Trim());
                    Log(wrc == 3010 ? "✅ Đã gỡ (mã 3010: cần khởi động lại Windows để hoàn tất)." : "✅ Đã gỡ cài đặt trên máy Windows.");
                    Log("=== HOÀN THÀNH GỠ CÀI ĐẶT (WINDOWS) ===");
                    return;
                }

                // S1: PackageName nội suy vào dpkg -P / find -iname / rm -rf bên trong
                // bash -c '...' → validate whitelist, chặn 'foo';rm -rf ~;' và tương tự.
                packageName = ShellQuote.ValidatePackageName(packageName, nameof(options.PackageName));

                bool isRoot = DetectIsRoot(ssh);
                string sudoPass = ResolveEffectiveSudoPassword(options.SudoPassword, options.Password, isRoot);

                try
                {
                    ExecuteLinuxUninstallCore(
                        packageName,
                        isRoot,
                        runCommand: (cmdText, silent, runAsRoot, cmdTimeout) =>
                            RunSudoCommand(
                                ssh,
                                cmdText,
                                runAsRoot ? string.Empty : sudoPass,
                                silent ? null : Log,
                                silent: silent,
                                isRoot: runAsRoot,
                                commandTimeout: cmdTimeout,
                                cancellationToken: cancellationToken),
                        verifyPurgedAfterDrop: pkg => TryVerifyPackagePurgedAfterDrop(options, pkg, Log),
                        log: Log);
                }
                finally
                {
                    try
                    {
                        if (ssh.IsConnected)
                            ssh.Disconnect();
                    }
                    catch
                    {
                        // Bỏ qua lỗi đóng phiên khi máy đích đã đóng kết nối
                    }
                }
            }, cancellationToken);
        }

        /// <summary>
        /// Khởi động app đã cài theo tên package: ưu tiên systemd <c>.service</c> unit (<c>enabled</c>/<c>active</c>,
        /// như <c>ilocker-fb.service</c>), sau đó mới tới <c>.desktop</c> (<c>gtk-launch</c>), service dự phòng,
        /// hoặc file thực thi đầu tiên trong <c>/usr/bin</c>, <c>/usr/games</c>, <c>/opt</c>.
        /// </summary>
        public Task LaunchAsync(RemoteAppInstallOptions options, Action<string>? onLog = null, CancellationToken cancellationToken = default)
        {
            return Task.Run(() =>
            {
                void Log(string msg) => onLog?.Invoke(msg);

                string pkg = (options.PackageName ?? string.Empty).Trim();
                Log($"=== Khởi động '{pkg}' trên {options.Username}@{options.Host} ===");

                using var ssh = SshClientFactory.CreateSsh(options.Host, options.SshPort, options.Username, options.Password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    throw new Exception("Không thể mở kết nối SSH tới máy đích.");

                if (RemoteOsDetector.DetectRemoteOs(ssh) == RemoteOsType.Windows)
                {
                    int wrc = RunWindowsScript(ssh, BuildWindowsLaunchCommand(pkg), TimeSpan.FromSeconds(60), Log, out string wErr);
                    ssh.Disconnect();
                    if (wrc == 46) throw new InvalidOperationException($"Không tìm thấy shortcut/file chạy của '{pkg}' trên máy Windows.");
                    if (wrc != 0) throw new InvalidOperationException($"Khởi động thất bại (mã lỗi {wrc}). {wErr}".Trim());
                    Log("=== ĐÃ GỬI LỆNH KHỞI ĐỘNG (WINDOWS) ===");
                    return;
                }

                pkg = ShellQuote.ValidatePackageName(pkg, nameof(options.PackageName));

                // Bước 1: Probe không dùng sudo, không ghi stdin.
                string probeCmd = BuildLinuxLaunchProbeCommand(pkg);
                using var probe = ssh.CreateCommand($"bash -c {ShellQuote.Quote(probeCmd)}", Encoding.UTF8);
                probe.CommandTimeout = TimeSpan.FromSeconds(30);
                string probeOut = probe.Execute() ?? string.Empty;
                int probeRc = probe.ExitStatus ?? -1;
                if (probeRc == 3)
                {
                    ssh.Disconnect();
                    throw new InvalidOperationException($"Package '{pkg}' chưa được cài trên máy đích.");
                }
                if (probeRc == 4)
                {
                    ssh.Disconnect();
                    throw new InvalidOperationException($"Package '{pkg}' không có service, file .desktop hoặc file thực thi để khởi động.");
                }
                if (probeRc != 0)
                {
                    ssh.Disconnect();
                    string err = (probe.Error ?? string.Empty).Trim();
                    throw new InvalidOperationException(
                        string.IsNullOrEmpty(err) ? $"Kiểm tra khởi động thất bại (mã lỗi {probeRc})." : $"Kiểm tra khởi động thất bại (mã lỗi {probeRc}): {err}");
                }

                var launchTarget = ParseLinuxLaunchProbeResult(probeOut);
                if (launchTarget is null)
                {
                    ssh.Disconnect();
                    throw new InvalidOperationException($"Không đọc được thông tin khởi động cho '{pkg}'.");
                }

                // Bước 2: Thực thi theo loại target (chỉ dùng sudo nếu Service và !isRoot).
                int rc;
                switch (launchTarget.Value.Kind)
                {
                    case LinuxLaunchKind.Service:
                        bool isRoot = DetectIsRoot(ssh);
                        string sudoPass = ResolveEffectiveSudoPassword(options.SudoPassword, options.Password, isRoot);
                        string unitName = ValidateSystemdUnitName(launchTarget.Value.Target, nameof(launchTarget));
                        Log($"🔄 Khởi động lại service systemd: {unitName} ({(isRoot ? "root" : "sudo")})...");
                        rc = RunSudoCommand(ssh, BuildLinuxServiceRestartCommand(unitName, isRoot), sudoPass, Log, silent: false, isRoot: isRoot);
                        break;

                    case LinuxLaunchKind.Desktop:
                        rc = RunSudoCommand(ssh, BuildLinuxDesktopLaunchCommand(launchTarget.Value.Target), string.Empty, Log, silent: false, isRoot: true);
                        break;

                    case LinuxLaunchKind.Executable:
                        rc = RunSudoCommand(ssh, BuildLinuxExecLaunchCommand(launchTarget.Value.Target), string.Empty, Log, silent: false, isRoot: true);
                        break;

                    default:
                        ssh.Disconnect();
                        throw new InvalidOperationException($"Loại khởi động '{launchTarget.Value.Kind}' không được hỗ trợ.");
                }

                ssh.Disconnect();
                if (rc != 0)
                    throw new InvalidOperationException($"Khởi động thất bại (mã lỗi {rc}).");
                Log("=== ĐÃ GỬI LỆNH KHỞI ĐỘNG ===");
            }, cancellationToken);
        }

        private static string UploadLinuxInstallerWithRetry(
            SshClient ssh,
            RemoteAppInstallOptions options,
            string fileName,
            bool isRoot,
            string sudoPass,
            Action<string> log,
            Action<InstallProgress>? onProgress,
            CancellationToken cancellationToken)
        {
            string? resolvedPath = null;
            string tmpPath = ResolveLinuxUploadPath("/tmp", fileName);

            string fallbackOrResolvedPath = ExecuteLinuxUploadWithFallback(
                resolveRemotePath: () =>
                {
                    string uploadDir = ResolveLinuxUploadDirectory(ssh);
                    resolvedPath = ResolveLinuxUploadPath(uploadDir, fileName);
                    return resolvedPath;
                },
                scpUpload: remotePath => UploadInstallerViaScp(options, remotePath, log, onProgress, cancellationToken),
                sftpUpload: (remotePath, bufferSize) =>
                {
                    using var sftp = SshClientFactory.CreateSftp(options.Host, options.SshPort, options.Username, options.Password);
                    sftp.BufferSize = bufferSize;
                    sftp.OperationTimeout = SshClientFactory.DefaultSftpOperationTimeout;
                    sftp.KeepAliveInterval = SshClientFactory.DefaultKeepAliveInterval;
                    sftp.Connect();

                    try
                    {
                        string candidatePath = resolvedPath ?? ResolveLinuxUploadPath(sftp.WorkingDirectory, fileName);
                        string parentDir = ShellQuote.GetParentSftpPath(candidatePath);
                        if (parentDir != "/tmp" && !sftp.Exists(parentDir))
                        {
                            log($"⚠️ Thư mục '{parentDir}' không tồn tại trên SFTP — chuyển sang /tmp.");
                            candidatePath = tmpPath;
                        }

                        resolvedPath = candidatePath;
                        try
                        {
                            UploadInstallerToPath(sftp, options.AppInstallerFile, candidatePath, log, onProgress);
                        }
                        catch (Exception ex) when (candidatePath != tmpPath
                                                   && (ex is SftpPermissionDeniedException || ex is SftpPathNotFoundException))
                        {
                            log($"⚠️ Không upload được vào '{candidatePath}' ({ex.Message}) — fallback sang /tmp.");
                            candidatePath = tmpPath;
                            resolvedPath = candidatePath;
                            UploadInstallerToPath(sftp, options.AppInstallerFile, candidatePath, log, onProgress);
                        }
                    }
                    finally
                    {
                        try
                        {
                            if (sftp.IsConnected)
                                sftp.Disconnect();
                        }
                        catch
                        {
                            // Bỏ qua lỗi đóng phiên SFTP
                        }
                    }
                },
                beforeRetryAction: (_, _) =>
                {
                    try
                    {
                        if (!ssh.IsConnected)
                            ssh.Connect();
                        TryClampLinuxMtuForLargeTransfer(ssh, isRoot, sudoPass, log);
                    }
                    catch
                    {
                        // Best-effort MTU clamp before fallback/retry
                    }
                    Thread.Sleep(500);
                },
                log: log,
                cancellationToken: cancellationToken);

            return resolvedPath ?? fallbackOrResolvedPath;
        }

        private static void UploadInstallerViaScp(
            RemoteAppInstallOptions options,
            string remotePath,
            Action<string> log,
            Action<InstallProgress>? onProgress,
            CancellationToken cancellationToken = default)
        {
            var fileInfo = new FileInfo(options.AppInstallerFile);
            string fileName = fileInfo.Name;
            long total = fileInfo.Length;
            long sizeMb = total / 1024 / 1024;
            log($"📤 Đang tải {fileName} lên {remotePath} qua SCP ({(sizeMb > 0 ? sizeMb : "<1")} MB)...");

            using var scp = SshClientFactory.CreateScp(options.Host, options.SshPort, options.Username, options.Password);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int lastPct = -1, lastLogPct = 0;

            scp.Uploading += (_, e) =>
            {
                long eTotal = e.Size > 0 ? e.Size : total;
                int pct = eTotal == 0 ? 100 : (int)Math.Clamp(e.Uploaded * 100L / eTotal, 0L, 100L);
                if (pct == lastPct) return;
                lastPct = pct;
                double mbSent = e.Uploaded / 1048576.0;
                double totalMb = eTotal / 1048576.0;
                double speed = sw.Elapsed.TotalSeconds > 0 ? mbSent / sw.Elapsed.TotalSeconds : 0;
                onProgress?.Invoke(new InstallProgress(pct, $"Đang tải lên (SCP): {pct}% ({mbSent:F0}/{totalMb:F0} MB, {speed:F1} MB/s)"));
                if (pct >= lastLogPct + 25) { lastLogPct = pct; log($"   … {pct}%"); }
            };

            using var cancelReg = cancellationToken.Register(() =>
            {
                try { if (scp.IsConnected) scp.Disconnect(); } catch { }
            });

            cancellationToken.ThrowIfCancellationRequested();
            scp.Connect();
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                scp.Upload(fileInfo, remotePath);
                cancellationToken.ThrowIfCancellationRequested();
            }
            finally
            {
                try
                {
                    if (scp.IsConnected)
                        scp.Disconnect();
                }
                catch
                {
                    // Bỏ qua lỗi đóng phiên SCP
                }
            }

            log($"✅ Đã tải xong {fileName} qua SCP ({sw.Elapsed.TotalSeconds:F1}s).");
        }

        private static void UploadInstallerToPath(SftpClient sftp, string localPath, string remotePath, Action<string> log, Action<InstallProgress>? onProgress)
        {
            string fileName = Path.GetFileName(localPath);

            using var fs = new FileStream(localPath, FileMode.Open, FileAccess.Read);
            long total = fs.Length;
            long sizeMb = total / 1024 / 1024;
            log($"📤 Đang tải {fileName} lên {remotePath} ({(sizeMb > 0 ? sizeMb : "<1")} MB)...");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            int lastPct = -1, lastLogPct = 0;
            sftp.UploadFile(fs, remotePath, true, sent =>
            {
                int pct = total == 0 ? 100 : (int)(sent * 100UL / (ulong)total);
                if (pct == lastPct) return;
                lastPct = pct;
                double mbSent = sent / 1048576.0;
                double speed = sw.Elapsed.TotalSeconds > 0 ? mbSent / sw.Elapsed.TotalSeconds : 0;
                onProgress?.Invoke(new InstallProgress(pct, $"Đang tải lên: {pct}% ({mbSent:F0}/{total / 1048576.0:F0} MB, {speed:F1} MB/s)"));
                if (pct >= lastLogPct + 25) { lastLogPct = pct; log($"   … {pct}%"); }
            });
            log($"✅ Đã tải xong {fileName}.");
        }

        internal static int RunSudoCommand(
            SshClient ssh,
            string commandText,
            string sudoPassword,
            Action<string>? log,
            bool silent = false,
            bool isRoot = false,
            TimeSpan? commandTimeout = null,
            CancellationToken cancellationToken = default)
        {
            // S2: Bảo mật sudo — không truyền password qua env hay cmdline. Mật khẩu được ghi vào STDIN channel.
            string envPrefix = "env DISPLAY=:0 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/$(id -u)/bus";
            string wrapped = $"{envPrefix} bash -c {ShellQuote.Quote(commandText)}";
            using var cmd = ssh.CreateCommand(wrapped, Encoding.UTF8);
            if (commandTimeout.HasValue && commandTimeout.Value > TimeSpan.Zero)
            {
                cmd.CommandTimeout = commandTimeout.Value;
            }
            var async = cmd.BeginExecute();

            if (!isRoot && !string.IsNullOrEmpty(sudoPassword))
            {
                try
                {
                    Stream? input = null;
                    for (int i = 0; i < 20; i++)
                    {
                        try { input = cmd.CreateInputStream(); break; }
                        catch { Thread.Sleep(50); }
                    }
                    if (input != null)
                    {
                        using (input)
                        {
                            var passBytes = Encoding.UTF8.GetBytes(sudoPassword + "\n");
                            input.Write(passBytes, 0, passBytes.Length);
                            input.Flush();
                        }
                    }
                }
                catch { /* best-effort stdin write */ }
            }

            using var stdout = new StreamReader(cmd.OutputStream, Encoding.UTF8);
            using var stderr = new StreamReader(cmd.ExtendedOutputStream, Encoding.UTF8);

            void Drain()
            {
                string? line;
                while ((line = stdout.ReadLine()) != null) { if (!silent && !string.IsNullOrWhiteSpace(line)) log?.Invoke(line.TrimEnd()); }
                while ((line = stderr.ReadLine()) != null) { if (!silent && !string.IsNullOrWhiteSpace(line)) log?.Invoke(line.TrimEnd()); }
            }

            var sw = commandTimeout.HasValue && commandTimeout.Value > TimeSpan.Zero
                ? System.Diagnostics.Stopwatch.StartNew()
                : null;

            while (!async.IsCompleted)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    try { cmd.CancelAsync(); } catch { }
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (sw is not null && sw.Elapsed > commandTimeout!.Value)
                {
                    try { cmd.CancelAsync(); } catch { }
                    throw new SshOperationTimeoutException(
                        $"Command execution timed out after {commandTimeout.Value.TotalSeconds:F0}s.");
                }

                Drain();
                Thread.Sleep(150);
            }
            cmd.EndExecute(async);
            Drain();
            return cmd.ExitStatus ?? -1;
        }
    }
}
