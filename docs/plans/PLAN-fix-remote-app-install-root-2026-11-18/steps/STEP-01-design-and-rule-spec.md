---
step: 01
plan: ../PLAN-MASTER.md
title: Phân tích Root Cause, Thiết kế Fix RemoteAppInstallService (root & ilocker), Audit Test Cases & Spec Rule R16
agent: tech-lead, task-planner
status: done
started: 2026-11-18
completed_at: 2026-11-18 16:47
deps: []
---

# STEP 01: Phân tích Root Cause, Thiết kế Fix `RemoteAppInstallService` (`root` & `ilocker`), Audit Test Cases & Spec Rule R16

## 1. Mục tiêu
1. Khảo sát mã nguồn hiện tại của `RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`, `ShellQuote.cs`, và toàn bộ test liên quan (`WindowsRemoteProvisioningTests.cs`, `OsScriptTests.cs`, `LogicDefectTests.cs`, `RemoteAppManagementTests.cs`, `ShellQuoteTests.cs`).
2. Chốt thiết kế kỹ thuật chi tiết (ABI/helper/edge-case/bảo mật) cho:
   - Upload SFTP Linux đồng nhất theo `sftp.WorkingDirectory` / `/tmp` + `finally` dọn file tạm đã upload.
   - Tự động nhận diện `id -u == 0` để bỏ `sudo` cho `root` (cả `InstallAsync`, `UninstallAsync`, `LaunchAsync`) và giữ nguyên `sudo -S -p ''` cho user thường Ubuntu/Lubuntu.
   - Hỗ trợ đầy đủ gói `ilocker` (`LinuxListAppsCommand`, cài đặt non-interactive không kẹt conffile `/etc/default/ilocker`, `LaunchAsync` nhận diện & restart systemd `.service` unit ưu tiên unit `enabled` như `ilocker-fb.service`, và `OnLaunchClick` truyền `SudoPassword`).
3. Audit bộ test hiện có, chốt danh sách test case cần kiểm tra và bổ sung (`TC_APP_01`..`TC_APP_07`).
4. Chốt nội dung chính xác cho **Rule R16** đồng bộ trên `RULES.md`, `.gemini/shared/CORE.md`, `GEMINI.md`.

---

## 2. Kết quả Audit Mã nguồn & Test Hiện tại

### 2.1. Các lỗi gốc đã xác định trong code C#
1. **Sai đường dẫn upload & thiếu cleanup Linux (`IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`):**
   - `UploadInstaller` (dòng 562) ghép cứng `remotePath = $"/home/{username}/{fileName}"`. Khi SSH là `root` (home là `/root`, không có `/home/root`) hoặc user có home tùy chỉnh, SFTP ném lỗi không tìm thấy thư mục.
   - `InstallAsync` (dòng 304) đặt `target = useRemoteFile ? remoteFile! : $"$HOME/{fileName}"`, tách rời khỏi logic upload, không tái sử dụng đường dẫn đã upload thực tế, và **thiếu hoàn toàn khối `try/finally` xóa file tạm sau khi cài** (trong khi `InstallOnWindowsTarget` dòng 383–399 đã có `finally` dọn file tạm).
   - Ngoài ra `InstallAsync` (dòng 289–290) chưa cấu hình `sftp.OperationTimeout` / `sftp.KeepAliveInterval` (G042).
2. **Hardcode `sudo -S -p ''` cho mọi user Linux (`RemoteAppInstallService.cs`):**
   - `InstallAsync` (dòng 310, 316), `UninstallAsync` (dòng 469, 477, 484, 492, 497) đều ghép cứng `sudo -S -p ''`.
   - `RunSudoCommand` (dòng 598–619) ghi `sudoPassword + "\n"` vào stdin bất cứ khi nào `!string.IsNullOrEmpty(sudoPassword)`, kể cả khi chạy lệnh không dùng `sudo -S` (`dpkg-query` dòng 459, `LaunchAsync` hoặc khi `root` chạy `.sh`/`.run`).
   - Trên thiết bị nhúng tối giản (ví dụ Debian 13 RV1126B chạy SSH `root`), `sudo` thường không được cài (`command not found`, exit 127) hoặc không cần thiết khi `id -u == 0`.
3. **Thiếu hỗ trợ `ilocker` & conffile & systemd service (`RemoteAppInstallService.cs` + `RemoteAppInstallWindow.axaml.cs`):**
   - `LinuxListAppsCommand` (dòng 219–223) chỉ lọc `grep -iE 'kztek|ipgs|kiosk'`, nên gói `ilocker` không có `.desktop` không xuất hiện trong dropdown Gỡ/Khởi động.
   - `dpkg -i` (dòng 310) thiếu cờ `--force-confdef --force-confold` và biến `DEBIAN_FRONTEND=noninteractive`, khiến gói như `ilocker` có conffile `/etc/default/ilocker` đã chỉnh sửa trên board bị kẹt hoặc lỗi prompt tương tác.
   - `LaunchAsync` (dòng 536–547) chỉ tìm `.desktop` trong `/usr/share/applications/` rồi fallback sang binary trong `/usr/bin|/usr/games|/opt`. Với `ilocker` (chạy qua systemd `ilocker-fb.service`), cơ chế cũ bỏ qua `.service`, chạy nhầm binary trần ngoài systemd (thiếu biến môi trường/DRM/X11 hoặc đụng instance đang chạy) hoặc báo `exit 4`. Ngoài ra dòng 547 luôn truyền `string.Empty` cho `sudoPassword`.
   - `RemoteAppInstallWindow.OnLaunchClick` (`IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`, dòng 224–231) không lấy `PART_SudoPassword.Text` (fallback `_sshPassword`) gán vào `RemoteAppInstallOptions.SudoPassword` như `OnDeployClick` (dòng 256) và `OnUninstallClick` (dòng 323).

### 2.2. Kết quả Audit Bộ Test Hiện có (`IPGS.RemoteControl.Tests/`)
- **`WindowsRemoteProvisioningTests.cs` (dòng 317–381, mục 7):** Có 5 test cho `RemoteAppInstallService` (`ValidateInstallerPackagePath_MatchingOsAndExtension_Succeeds`, `ValidateInstallerPackagePath_CrossOsMismatch_ThrowsInvalidOperationException`, `ValidateInstallerPackagePath_UnsupportedExtension_ThrowsArgumentException`, `BuildWindowsInstallCommand_MsiAndExe_GeneratesSilentCommands`, `BuildWindowsUninstallAndLaunch_EscapeAppName_AndUseEncodedCommand`). Các test này chỉ cover validation đa nền tảng và các hàm `BuildWindows*`.
- **`OsScriptTests.cs`:** Không chạm `RemoteAppInstallService` hoặc `LinuxListAppsCommand` (chỉ kiểm tra `install-win-agent.ps1`, `setup-zcu-agent.sh`, `linux-kiosk/*.sh`, `lubuntu-kiosk/*.sh`, `LinuxVirtualDisplayCleaner`, `KeyboardMapper`, encoding/CRLF).
- **`LogicDefectTests.cs`:** Không chạm `RemoteAppInstallService` hoặc `LinuxListAppsCommand` (chỉ kiểm tra `TcpServer`, `ScreenCaptureBroadcaster`, `AgentOptions`, `ClientSession`, `RemoteControlClient`).
- **`RemoteAppManagementTests.cs`:** Thuộc `[Trait("Cluster", "C06-ProvisioningInstall")]`, hiện mới test `RemoteAppUpdateService` và `RemoteMountService`, **chưa có bất kỳ test nào cho nhánh Linux của `RemoteAppInstallService`**.
- **`ShellQuoteTests.cs`:** Kiểm tra `ShellQuote.Quote`, `ValidateFileName`, `ValidateRemotePath`, `ValidateUsername` (chú ý `ValidateRemotePath` chặn khoảng trắng `/home/kztek/a b.deb` → giữ nguyên regex của `ShellQuote`).
- **`ArmDrmInstallerTests.cs`:** Kiểm tra nhánh cài `ArmDrmAgent` trong `ZcuRemoteInstallerService`, không chạm `RemoteAppInstallService`.

### 2.3. Kết quả Kiểm tra Rules hiện tại
- `.gemini/shared/CORE.md` §6 có bảng Rules cứng `R1`..`R15` (dòng 118–134).
- `RULES.md` §5 có `5.1` (UX-UI Reflection) và `5.2` (Document Quality Gate), **chưa có quy tắc cứng riêng về đồng bộ/cập nhật test case tự động khi sửa code**.
- `GEMINI.md` §15 mới tập trung vào tài liệu (`15.1`–`15.5`, bảng `15.1` và checklist `15.3` chỉ nhắc `docs/test-cases/TC-*.md` khi sửa lỗi ảnh hưởng AC). Chưa có Rule R16 ở cả 3 file.

---

## 3. Thiết kế Kỹ thuật Chi tiết (Yêu cầu 1)

### 3.1. Helper nhận diện `root` & thực thi lệnh có điều kiện `sudo` (`RemoteAppInstallService.cs`)

1. **`internal static bool DetectIsRoot(SshClient ssh)`:**
   - Chạy lệnh `id -u` (timeout 15s, `Encoding.UTF8`), trả về `(cmd.Execute() ?? string.Empty).Trim() == "0"`.
   - Khớp pattern đã dùng ổn định tại `ZcuRemoteInstallerService.cs:1533` và `RemoteAppUpdateService.cs:175`.
2. **`internal static string ResolveEffectiveSudoPassword(string? sudoPassword, string? sshPassword, bool isRoot)`:**
   - Nếu `isRoot == true` → trả về `string.Empty` (tuyệt đối không gửi mật khẩu vào stdin).
   - Nếu `isRoot == false` → ưu tiên `!string.IsNullOrEmpty(sudoPassword) ? sudoPassword : (sshPassword ?? string.Empty)`.
3. **Cập nhật `RunSudoCommand`:**
   - Thêm tham số tùy chọn `bool isRoot = false`:
     `internal static int RunSudoCommand(SshClient ssh, string commandText, string sudoPassword, Action<string>? log, bool silent = false, bool isRoot = false)`
   - Điều kiện ghi stdin: `if (!isRoot && !string.IsNullOrEmpty(sudoPassword))` → mới mở `CreateInputStream()` và ghi `sudoPassword + "\n"`.
   - Khi `isRoot == true`, tuyệt đối không ghi password vào stdin để tránh làm nhiễu script `.sh`/`.run` nếu script đọc stdin.

### 3.2. Đường dẫn Upload SFTP đồng nhất (`sftp.WorkingDirectory` / `/tmp`) & Cleanup `finally` trên Linux

1. **Helper thuần có thể unit-test: `internal static string ResolveLinuxUploadPath(string? sftpWorkingDirectory, string fileName)`:**
   - Validate `fileName` qua `ShellQuote.ValidateFileName(fileName, nameof(fileName))`.
   - Kiểm tra `sftpWorkingDirectory`:
     - Trim; điều kiện chấp nhận làm `baseDir`: `!string.IsNullOrWhiteSpace(trimmed)`, `trimmed.StartsWith('/')` (loại `"."` hoặc relative path trước khi normalize), chuẩn hóa qua `ShellQuote.NormalizeSftpPath(trimmed)` cho `norm != "/"`, `!norm.Contains("..")`, `!ShellQuote.IsWindowsSftpPath(norm)`.
     - Ghép `candidate = ShellQuote.CombineSftpPath(norm, safeFileName)` và kiểm thử hợp lệ theo chuẩn đường dẫn an toàn (`ShellQuote.ValidateRemotePath`); nếu bất kỳ bước kiểm tra nào không đạt (ví dụ `WorkingDirectory` chứa dấu cách/ký tự đặc biệt, rỗng, hoặc `/`) → fallback `baseDir = "/tmp"`, trả về `"/tmp/" + safeFileName`.
2. **Logic upload trong `InstallAsync` (nhánh Linux, khi `!useRemoteFile`):**
   - Bật `sftp.OperationTimeout = TimeSpan.FromMinutes(3)` và `sftp.KeepAliveInterval = TimeSpan.FromSeconds(15)` trước `sftp.Connect()` (G042).
   - Tính `string candidatePath = ResolveLinuxUploadPath(sftp.WorkingDirectory, fileName);`
   - Kiểm tra thư mục cha trên SFTP bằng `ShellQuote.GetParentSftpPath(candidatePath)` (tuyệt đối KHÔNG dùng `Path.GetDirectoryName` vì Windows đổi `/` thành `\`):
     - Nếu `parentDir != "/tmp"` và `!sftp.Exists(parentDir)` → chuyển `candidatePath = ResolveLinuxUploadPath("/tmp", fileName)`.
   - Gán `uploadedRemotePath = candidatePath;` **trước** khi gọi `UploadInstallerToPath` để nếu upload lỗi giữa chừng vẫn được `finally` dọn file dở.
   - Nếu `UploadInstallerToPath` vào `candidatePath` khác `/tmp/...` ném `SftpPermissionDeniedException` hoặc `SftpPathNotFoundException` → log cảnh báo fallback sang `/tmp`, cập nhật `uploadedRemotePath = ResolveLinuxUploadPath("/tmp", fileName)` và upload lại vào `/tmp/{fileName}`.
3. **Dọn file tạm trong `finally` (`BuildLinuxCleanupUploadedFileCommand`):**
   - Helper thuần:
     ```csharp
     internal static string? BuildLinuxCleanupUploadedFileCommand(string? uploadedRemotePath, bool useRemoteFile)
     ```
     - Nếu `useRemoteFile || string.IsNullOrWhiteSpace(uploadedRemotePath)` → trả về `null` (TUYỆT ĐỐI không bao giờ xóa file có sẵn trên máy đích khi user chọn "Từ máy đích…").
     - Ngược lại validate `ShellQuote.ValidateRemotePath` (hoặc quote an toàn) và trả về:
       `$"rm -f {ShellQuote.Quote(uploadedRemotePath)} 2>/dev/null || true"`
   - Trong `InstallAsync` nhánh Linux, bọc toàn bộ bước upload (phần sau khi mở `ssh`) + chạy lệnh cài đặt trong `try { ... } finally { ... }`:
     - Trong `finally`: gọi `BuildLinuxCleanupUploadedFileCommand(uploadedRemotePath, useRemoteFile)`; nếu khác `null` và `ssh.IsConnected` → chạy `ssh.CreateCommand(cleanupCmdText, Encoding.UTF8)` với timeout 15s trong `try/catch` best-effort (giống `InstallOnWindowsTarget` dòng 386–399).
     - Gọi `ssh.Disconnect()` sau khối `try/finally` (không disconnect trước cleanup!).

### 3.3. Lệnh Cài đặt `.deb` / `.sh` / `.run` Non-Interactive & Hỗ trợ `root` / non-`root`

1. **Helper thuần: `internal static string BuildLinuxInstallCommand(string targetPath, string extension, bool isRoot)`:**
   - Validate `targetPath = ShellQuote.ValidateRemotePath(targetPath, nameof(targetPath))`.
   - `string ext = (extension ?? string.Empty).Trim().ToLowerInvariant();`
   - `string sudoPrefix = isRoot ? string.Empty : "sudo -S -p '' ";`
   - **Với `.deb`:**
     ```csharp
     $"{sudoPrefix}env DEBIAN_FRONTEND=noninteractive dpkg --force-confdef --force-confold -i \"{targetPath}\""
     ```
     - *Lưu ý kỹ thuật quan trọng:* Bắt buộc đặt `DEBIAN_FRONTEND=noninteractive` **sau** `env` bên trong `sudo -S -p ''` (khi `!isRoot`), vì `sudoers` mặc định bật `env_reset` sẽ xóa biến môi trường đặt trước `sudo` và `sudo DEBIAN_FRONTEND=...` thường bị từ chối nếu không có `SETENV`. Dùng `sudo -S -p '' env DEBIAN_FRONTEND=noninteractive dpkg ...` hoạt động 100% trên mọi distro Ubuntu/Lubuntu/Debian.
     - `--force-confdef --force-confold` đảm bảo `dpkg` tự giữ file cấu hình đã chỉnh sửa trên máy (như `/etc/default/ilocker`) mà không mở prompt tương tác gây treo/thất bại.
   - **Với `.sh` / `.run`:**
     ```csharp
     $"chmod +x \"{targetPath}\" && {sudoPrefix}env DEBIAN_FRONTEND=noninteractive \"{targetPath}\""
     ```
   - Trong `InstallAsync`, dùng `target = useRemoteFile ? remoteFile! : uploadedRemotePath!`, gọi `BuildLinuxInstallCommand(target, ext, isRoot)` và thực thi bằng `RunSudoCommand(ssh, installCmd, sudoPass, Log, silent: false, isRoot: isRoot)`.

### 3.4. `UninstallAsync` cho `root` (`id -u == 0`) & non-`root`

1. Sau `DetectRemoteOs(ssh) != RemoteOsType.Windows`, gọi `bool isRoot = DetectIsRoot(ssh);` và `string sudoPass = ResolveEffectiveSudoPassword(options.SudoPassword, options.Password, isRoot);`.
2. **Helper thuần:**
   - `internal static string BuildLinuxPackageInstalledCheckCommand(string packageName)`:
     `$"dpkg-query -W -f='${{db:Status-Abbrev}}\\n' {packageName} 2>/dev/null | grep -qE '^(ii|rc|hi|iU|iF)'"` (chạy với `isRoot: true` để không dùng `sudo` và không ghi stdin).
   - `internal static string BuildLinuxUninstallPurgeCommand(string packageName, bool isRoot)`:
     - `isRoot == true`: `env DEBIAN_FRONTEND=noninteractive dpkg -P {packageName}`
     - `isRoot == false`: `sudo -S -p '' env DEBIAN_FRONTEND=noninteractive dpkg -P {packageName}`
   - `internal static string BuildPrivilegedShellCommand(string command, bool isRoot)`:
     - Trả về `isRoot ? command : $"sudo -S -p '' {command}"` — dùng cho các lệnh dọn `.desktop` system, `rm -rf /opt/kztek/...` (giữ nguyên guard `!StartsWith('.')`), và `update-desktop-database /usr/share/applications`.
   - Riêng `update-desktop-database ~/.local/share/applications 2>/dev/null || true` chạy với `isRoot: true` (không cần `sudo`, không ghi stdin).

### 3.5. Hỗ trợ `ilocker` trong `LinuxListAppsCommand`, `LaunchAsync` và `RemoteAppInstallWindow.OnLaunchClick`

1. **`LinuxListAppsCommand` (`RemoteAppInstallService.cs:219-223`):**
   - Cập nhật regex `grep -iE`:
     `'kztek|ipgs|kiosk|ilocker'`
2. **`RemoteAppInstallWindow.axaml.cs` (`OnLaunchClick` + helper dùng chung):**
   - Thêm helper:
     ```csharp
     internal static string ResolveSudoPassword(string? sudoPasswordInput, string? sshPassword)
         => string.IsNullOrEmpty(sudoPasswordInput) ? (sshPassword ?? string.Empty) : sudoPasswordInput;
     ```
   - Dùng `ResolveSudoPassword(PART_SudoPassword.Text, _sshPassword)` thống nhất trong `OnLaunchClick`, `OnDeployClick`, `OnUninstallClick`, và truyền `SudoPassword = sudoPass` vào `RemoteAppInstallOptions` trong `OnLaunchClick`.
3. **`LaunchAsync` nhận diện & khởi động/restart systemd `.service` unit (ưu tiên `enabled` như `ilocker-fb.service`):**
   - Tách thành **2 bước sạch** để (a) không truyền nhầm mật khẩu `sudo` vào lệnh probe hay `gtk-launch`/`exec`, và (b) dễ unit-test 100% logic sinh lệnh & parse kết quả:
   - **Kiểu kết quả probe:**
     `internal enum LinuxLaunchKind { Service, Desktop, Executable }`
     `internal readonly record struct LinuxLaunchTarget(LinuxLaunchKind Kind, string Target);`
   - **Helper validate unit systemd:**
     `internal static string ValidateSystemdUnitName(string unitName, string paramName)`
     - Whitelist `^[A-Za-z0-9][A-Za-z0-9._@-]*\.service$`, chặn `..` và khoảng trắng/ký tự shell injection.
   - **Bước 1 — Probe (`BuildLinuxLaunchProbeCommand(string packageName)`):**
     - `packageName` đã qua `ShellQuote.ValidatePackageName`.
     - Kiểm tra gói đã cài (`dpkg -L {pkg} >/dev/null 2>&1`) **và** gom danh sách candidate `.service` unit (kết hợp cả 2 nguồn):
       1. File `.service` trong gói (`dpkg -L {pkg} 2>/dev/null | grep -E '^/(etc|lib|usr/lib)/systemd/system/[^/]+\.service$'`), trích `basename` bằng vòng `while IFS= read -r` (không dùng `xargs -r` để tương thích cả BusyBox lẫn GNU).
       2. Các unit trên hệ thống có tên khớp package (`systemctl list-unit-files --type=service --no-legend --plain 2>/dev/null | awk '{print $1}'` lọc bằng `case "$u" in {pkg}.service|{pkg}[-_.]*.service)`), loại bỏ template unit `*@.service`.
       - Nếu `pkg_installed == 0` và danh sách `.service` rỗng → `exit 3` (package chưa cài).
     - Duyệt từng candidate `$u` (đã `sort -u`), bỏ qua `masked`, xếp hạng ưu tiên:
       1. `enabled` hoặc `enabled-runtime` **và** đang `active` (`svc_enabled_active`)
       2. `enabled` hoặc `enabled-runtime` (`svc_enabled`) — ví dụ `ilocker-fb.service` khi đang dừng hoặc chạy, ưu tiên cao hơn `ilocker.service` bị `disabled`
       3. Đang `active` (`svc_active`)
       4. Unit non-masked đầu tiên (`svc_fallback`)
     - Tìm thêm `.desktop` (`^/usr/(local/)?share/applications/.*\.desktop$`) và executable (`^(/usr/bin|/usr/games|/opt)/`) nếu `pkg_installed == 1`.
     - **Thứ tự chọn cuối cùng:**
       1. `svc_priority = svc_enabled_active` → `svc_enabled` → `svc_active` → `KIND=service`, `TARGET=$svc_priority`
       2. Nếu có `.desktop` (`$d`) → `KIND=desktop`, `TARGET=$d`
       3. Nếu có `svc_fallback` (unit `disabled`/`static`, non-masked) → `KIND=service`, `TARGET=$svc_fallback`
       4. Nếu có executable (`$e`) → `KIND=exec`, `TARGET=$e`
       5. Ngược lại → `exit 4`
     - *Lý do ưu tiên (1) trước (2) & (4):* Nếu gói (như `ilocker`) có `ilocker-fb.service` đang `enabled` và đồng thời có binary trong `/opt/ilocker/`, bắt buộc restart qua `systemctl restart ilocker-fb.service` thay vì chạy binary trần ngoài systemd (sẽ thiếu env vars và xung đột `/dev/dri/card0` với service hiện hữu).
   - **Bước 2 — Parse & Thực thi (`ParseLinuxLaunchProbeResult(string? stdOut)` + command builders):**
     - `ParseLinuxLaunchProbeResult` đọc các dòng `KIND=...` và `TARGET=...` từ stdout của probe.
     - **`LinuxLaunchKind.Service`:**
       - `ValidateSystemdUnitName(target, ...)`
       - `BuildLinuxServiceRestartCommand(string unitName, bool isRoot)`:
         - `isRoot == true`: `$"systemctl restart {ShellQuote.Quote(unitName)}"` (không dùng `sudo`)
         - `isRoot == false`: `$"sudo -S -p '' systemctl restart {ShellQuote.Quote(unitName)}"`
       - Chạy qua `RunSudoCommand(ssh, cmd, sudoPass, Log, silent: false, isRoot: isRoot)`.
     - **`LinuxLaunchKind.Desktop`:**
       - `BuildLinuxDesktopLaunchCommand(string desktopPath)`: giữ `export XAUTHORITY=...` (bổ sung fallback `/tmp/xauth_*` theo G041) và `setsid nohup gtk-launch "$(basename <quoted> .desktop)" >/dev/null 2>&1 </dev/null & exit 0`, chạy với `isRoot: true` (không gửi `sudoPassword` vào stdin).
     - **`LinuxLaunchKind.Executable`:**
       - `BuildLinuxExecLaunchCommand(string execPath)`: giữ `export XAUTHORITY=...` (kèm `/tmp/xauth_*`) và `setsid nohup <quoted> >/dev/null 2>&1 </dev/null & exit 0`, chạy với `isRoot: true`.

---

## 4. Danh sách Test Case liên quan cần Check & Bổ sung (Step 2 & Step 3)

### 4.1. Test Cases hiện có phải chạy kiểm tra & bảo toàn (Regression)
1. `IPGS.RemoteControl.Tests/WindowsRemoteProvisioningTests.cs` (dòng 319–381):
   - `ValidateInstallerPackagePath_MatchingOsAndExtension_Succeeds`
   - `ValidateInstallerPackagePath_CrossOsMismatch_ThrowsInvalidOperationException`
   - `ValidateInstallerPackagePath_UnsupportedExtension_ThrowsArgumentException`
   - `BuildWindowsInstallCommand_MsiAndExe_GeneratesSilentCommands`
   - `BuildWindowsUninstallAndLaunch_EscapeAppName_AndUseEncodedCommand`
2. `IPGS.RemoteControl.Tests/ShellQuoteTests.cs`: toàn bộ test `Quote_*`, `ValidateFileName_*`, `ValidateRemotePath_*`, `ValidateUsername_*`.
3. `IPGS.RemoteControl.Tests/ArmDrmInstallerTests.cs`: `TC_INST_01`..`TC_INST_07`.
4. Toàn bộ suite offline: `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --filter "Status!=KnownDefect"`.

### 4.2. Unit Tests mới bắt buộc bổ sung (`IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs`, `[Trait("Cluster", "C06-ProvisioningInstall")]`)
- **`TC_APP_01_LinuxListAppsCommand_IncludesIlockerAlongsideKztekIpgsKiosk`:**
  - Kiểm chứng `RemoteAppInstallService.LinuxListAppsCommand` chứa `ilocker` cùng với `kztek`, `ipgs`, `kiosk`, có cả nhánh `.desktop` và `sort -u`.
- **`TC_APP_02_ResolveLinuxUploadPath_UsesWorkingDirOrFallsBackToTmp`:**
  - `"/root"` + `"ilocker_1.0_arm64.deb"` → `"/root/ilocker_1.0_arm64.deb"`.
  - `"/home/kztek/"` + `"setup.sh"` → `"/home/kztek/setup.sh"`.
  - `null`, `""`, `"/"`, `"."`, `"relative/path"`, `"/home/has space"` → fallback `"/tmp/<fileName>"`.
  - Tên file nguy hiểm (`"a;id.deb"`, `"../x.deb"`) → ném `ArgumentException`.
- **`TC_APP_03_BuildLinuxInstallCommand_RootVsNonRoot_NonInteractiveConffileSafe`:**
  - `.deb`, `isRoot = true`: chứa `DEBIAN_FRONTEND=noninteractive`, `--force-confdef`, `--force-confold`, `dpkg`, `-i`, đường dẫn đích; **không** chứa `sudo`.
  - `.deb`, `isRoot = false`: chứa `sudo -S -p '' env DEBIAN_FRONTEND=noninteractive dpkg --force-confdef --force-confold -i`.
  - `.sh` và `.run`, `isRoot = true` vs `isRoot = false`: có `chmod +x`, bỏ `sudo` khi `isRoot = true`, giữ `sudo -S -p ''` khi `isRoot = false`.
- **`TC_APP_04_BuildLinuxCleanupUploadedFileCommand_OnlyDeletesWhenUploaded`:**
  - `useRemoteFile = false` + `"/root/ilocker.deb"` → chứa `rm -f` và `'/root/ilocker.deb'`.
  - `useRemoteFile = true` + `"/opt/installers/ilocker.deb"` → trả về `null` (không bao giờ xóa file có sẵn trên máy đích).
  - Đường dẫn rỗng/`null` → trả về `null`.
- **`TC_APP_05_BuildLinuxUninstallCommands_RootVsNonRoot`:**
  - `BuildLinuxUninstallPurgeCommand("ilocker", isRoot: true)` → chứa `DEBIAN_FRONTEND=noninteractive` và `dpkg -P ilocker`, **không** chứa `sudo`.
  - `BuildLinuxUninstallPurgeCommand("ilocker", isRoot: false)` → chứa `sudo -S -p ''` và `DEBIAN_FRONTEND=noninteractive dpkg -P ilocker`.
  - `BuildPrivilegedShellCommand("find ...", isRoot: true/false)` và `BuildLinuxPackageInstalledCheckCommand("ilocker")` đúng quy tắc `sudo`.
- **`TC_APP_06_LinuxLaunchProbeAndServiceRestart_PrioritizesEnabledUnitAndHandlesRoot`:**
  - `BuildLinuxLaunchProbeCommand("ilocker")`: kiểm tra `dpkg -L`, quét `.service` từ `/(etc|lib|usr/lib)/systemd/system/` và `systemctl list-unit-files`, lọc `enabled` / `enabled-runtime` ưu tiên trước `active` / `disabled`, bỏ qua `*@.service` và `masked`, vẫn giữ fallback `.desktop` (`/usr/share/applications/` + `/usr/local/share/applications/`) và executable (`/usr/bin|/usr/games|/opt`), giữ mã thoát `3` và `4`.
  - `ParseLinuxLaunchProbeResult`: parse chuẩn `KIND=service` + `TARGET=ilocker-fb.service`, `KIND=desktop`, `KIND=exec`, và trả `null` khi output rỗng/sai định dạng.
  - `BuildLinuxServiceRestartCommand("ilocker-fb.service", isRoot: true)` → `"systemctl restart 'ilocker-fb.service'"` (không chứa `sudo`).
  - `BuildLinuxServiceRestartCommand("ilocker-fb.service", isRoot: false)` → `"sudo -S -p '' systemctl restart 'ilocker-fb.service'"`.
  - `ValidateSystemdUnitName` chặn unit injection (`"ilocker.service; rm -rf /"`, `"bad@.service"` hoặc tên không kết thúc bằng `.service`).
- **`TC_APP_07_RemoteAppInstallWindow_ResolveSudoPassword_MatchesDeployUninstallAndLaunch`:**
  - `ResolveSudoPassword("", "sshPass123")` → `"sshPass123"`.
  - `ResolveSudoPassword(null, "sshPass123")` → `"sshPass123"`.
  - `ResolveSudoPassword("customSudo", "sshPass123")` → `"customSudo"`.
  - Xác nhận trong `RemoteAppInstallWindow.axaml.cs`, `OnLaunchClick` dùng helper này và gán `SudoPassword` vào `RemoteAppInstallOptions`.

---

## 5. Đặc tả chính xác cho Rule R16 (Yêu cầu 2)

> Trong Step 2, cập nhật đồng bộ 3 file dưới đây và chạy `python scripts/md_to_docx_kztek.py RULES.md .gemini/shared/CORE.md GEMINI.md --no-pdf --no-open` (hoặc xuất đủ `.docx` theo R1).

### 5.1. Bổ sung vào `.gemini/shared/CORE.md` (bảng `## 6. Rules cứng (không ngoại lệ)`, ngay sau dòng `R15`)

```markdown
| R16 | Khi sửa code (feature, bugfix, hotfix, refactor, fast-track) → BẮT BUỘC kiểm tra toàn bộ test case liên quan đến phần vừa sửa (unit/integration/E2E), cập nhật test bị lỗi thời và bổ sung test cho behavior/edge case mới trong cùng session; chạy các test liên quan + regression PASS trước khi gửi review/merge. Chi tiết §5.3 RULES.md & §15.6 GEMINI.md |
```

### 5.2. Bổ sung vào `RULES.md` (dưới `## 5. QUY TẮC KIỂM TRA & PHÊ DUYỆT`, ngay sau `### 5.2.`)

```markdown
### 5.3. QUY TẮC ĐỒNG BỘ & CẬP NHẬT TEST CASE KHI SỬA CODE (Rule R16)

1. **Bắt buộc rà soát test hiện có:** Trước và ngay sau khi sửa mã nguồn (trong `WF-FEATURE`, `WF-BUGFIX`, `WF-HOTFIX`, `WF-REFACTOR`, `WF-FASTTRACK`), Developer PHẢI tìm toàn bộ test case (unit, integration, E2E) liên quan đến class/method/luồng vừa chạm tới.
2. **Cập nhật test lỗi thời & Bổ sung test mới:**
   - Nếu hành vi thay đổi có chủ đích làm test cũ lỗi thời → cập nhật test cũ khớp hành vi mới (cấm xóa/skip test chỉ để cho qua build).
   - Nếu vá bug hoặc thêm nhánh xử lý/edge case mới mà chưa có test bao phủ → PHẢI bổ sung test case mới tái hiện và khóa chặt hành vi đúng ngay trong cùng session.
3. **Bằng chứng thực thi & Quyền chặn (Two-Eyes Gate):** Developer PHẢI chạy toàn bộ test liên quan + regression (`Status!=KnownDefect`) đạt 100% PASS sau chỉnh sửa cuối và đính kèm kết quả vào PR / VERIFICATION REPORT (`/verify-pr`). Tech Lead và QA Lead PHẢI từ chối review/merge/sign-off nếu phát hiện sửa code mà bỏ sót kiểm tra hoặc chưa cập nhật/bổ sung test case tương ứng.
```

### 5.3. Bổ sung vào `GEMINI.md`

1. **Thêm mục `### 15.6 BẮT BUỘC: Rà soát & Cập nhật Test Case liên quan khi sửa code (Rule R16)`** (ngay sau `### 15.5`, trước `## 16.`):
   ```markdown
   ### 15.6 BẮT BUỘC: Rà soát & Cập nhật Test Case liên quan khi sửa code (Rule R16)

   > **Quy tắc cứng (R16):** Mọi lần sửa code (thêm tính năng, fix bug, hotfix, refactor, fast-track) BẮT BUỘC phải đi kèm bước kiểm tra lại toàn bộ test case hiện có liên quan đến phần code bị chạm và cập nhật/bổ sung test case mới trong cùng một session. **Cấm nộp review/merge khi chưa xác minh và đồng bộ test suite liên quan.**

   #### Quy trình bắt buộc
   1. **Truy vết test liên quan:** Tìm kiếm trong project test (VD: `*.Tests`) toàn bộ test gọi trực tiếp hoặc gián tiếp tới class/method/luồng chuẩn bị sửa.
   2. **Đối chiếu & Cập nhật:**
      - Nếu thay đổi behavior làm assertion cũ không còn phù hợp → cập nhật assertion của test cũ đúng theo spec mới (cấm comment/skip test để né lỗi).
      - Nếu sửa bug hoặc thêm nhánh xử lý mới (root/non-root, platform branch, edge case) → viết bổ sung test case tái hiện lỗi cũ và khẳng định hành vi mới.
   3. **Xác minh sau edit cuối:** Chạy test cụm liên quan và regression suite; đính kèm danh sách test đã check/cập nhật/bổ sung kèm output thật vào PR / `VERIFICATION REPORT` (`/verify-pr`).
   4. **Trách nhiệm review:** Tech Lead kiểm tra tính đầy đủ của test case trong bước code review; phát hiện thiếu test hoặc test lạc hậu → `REQUEST CHANGES` ngay.
   ```
2. **Bổ sung nhắc nhở Rule R16 vào §4 (`WF-FEATURE` Bước 10, `WF-BUGFIX` Bước 3, `WF-HOTFIX` Bước 1–2, `WF-REFACTOR` Bước 3–4, `WF-FASTTRACK` Bước 1–2):**
   - Ghi rõ yêu cầu Developer kiểm tra & cập nhật test case liên quan theo **Rule R16 (§15.6)** trước khi nộp `/verify-pr` cho Tech Lead review.

---

## 6. Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: Đã đọc và audit xong `RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`, `ShellQuote.cs`, `WindowsRemoteProvisioningTests.cs` (dòng 317–381), `OsScriptTests.cs`, `LogicDefectTests.cs`, `RemoteAppManagementTests.cs`, `ShellQuoteTests.cs`, `ArmDrmInstallerTests.cs`, cùng `RULES.md`, `.gemini/shared/CORE.md`, `GEMINI.md`. Không cần đọc lại để điều tra root cause hay kiểm tra test nào chạm `RemoteAppInstallService`.
- watch_out: (1) Dùng `sudo -S -p '' env DEBIAN_FRONTEND=noninteractive dpkg --force-confdef --force-confold -i ...` cho non-root vì `sudo` mặc định `env_reset` sẽ nuốt `DEBIAN_FRONTEND` nếu đặt trước `sudo`; (2) Với `LaunchAsync`, phải kiểm tra systemd `.service` unit (`enabled`/`active`, ưu tiên `ilocker-fb.service`) TRƯỚC fallback chạy binary `/opt/...` và KHÔNG ghi `sudoPassword` vào stdin khi `isRoot == true` hay khi chạy lệnh non-sudo (`dpkg-query`, `probe`, `gtk-launch`); (3) Không dùng `System.IO.Path.GetDirectoryName` trên đường dẫn SFTP Linux vì app chạy trên Windows sẽ đổi `/` thành `\` — dùng `ShellQuote.GetParentSftpPath`; (4) Không sửa regex `ShellQuote.ValidateRemotePath` vì `ShellQuoteTests` test chặn khoảng trắng; (5) Nhớ xuất `.docx` cho CẢ `RULES.md`, `.gemini/shared/CORE.md`, `GEMINI.md` và các file plan `.md` đã cập nhật bằng `python scripts/md_to_docx_kztek.py <file> --no-pdf --no-open`.
- next_inputs: Đọc thiết kế chi tiết mục 3, danh sách test `TC_APP_01`..`TC_APP_07` mục 4.2, và nội dung chính xác Rule R16 mục 5 trong `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/steps/STEP-01-design-and-rule-spec.md` để triển khai đầy đủ tại Step 2.
