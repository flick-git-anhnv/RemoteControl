# Rà soát code — 2026-11-30

**Phạm vi đã đọc kỹ:** cài remote (`ZcuRemoteInstallerService` Linux x64 / ARM64 / Windows, `ZcuSetupWizardWindow`, `BulkActionWindow` cài hàng loạt, `install-win-agent.ps1` / `bootstrap-windows-ssh.ps1` phần autologon), cấu hình thiết bị (`RemoteNetworkConfigService`, `KioskDeployService` phần sudo/reboot), copy/paste & truyền file (`RemoteScreenWindow`, `RemoteScreenControl`, `MultiRemoteWindow`, `RemoteControlClient`, `ClientSession`, `FileTransferHandler`, `LinuxClipboardService`, `Win32ClipboardService`), xác thực agent (`AuthManager`).
**Bỏ qua:** các defect đã ghi trong `docs/testing/TEST-CATALOG.md` §3 (`Status=KnownDefect`: D-STR-01..05, D-SEC-01..02, D-FT-01..02, D-UBU-01, D-LNX-01).
**Trạng thái:** CHỈ BÁO CÁO — chưa sửa dòng nào. Chọn mã lỗi cần sửa rồi sẽ sửa + thêm test.

| Mã | Mức | Khu vực | Tóm tắt |
|---|---|---|---|
| R-01 | **Cao** | Cài remote Linux | `sudo` chỉ áp cho lệnh ĐẦU của chuỗi `;` / `\|\|` / `for` → cài xclip bằng apt, cài X11 offline, mở khoá phiên âm thầm thất bại |
| R-02 | **Cao** | Cài remote Windows | Lệnh PowerShell gửi dạng `-Command "…"` trong khi DefaultShell = PowerShell → `$…` bị thay trước → dò .NET luôn hỏng; mật khẩu có `$` `` ` `` `"` làm autologon sai |
| R-03 | **Cao** | Copy/paste | Remote nhiều máy không nhận clipboard từ máy đích (chữ + file), không hiện tiến độ dán file |
| R-04 | Trung bình | Cài remote Linux | Kiểm tra .NET sai: có dotnet hệ thống bất kỳ phiên bản là bỏ qua cài .NET 8 vào `~/.dotnet`, nhưng service lại trỏ `DOTNET_ROOT=~/.dotnet` |
| R-05 | Trung bình | Cài remote / Kiosk | Mật khẩu sudo nằm trên dòng lệnh (`echo 'pw' \| sudo -S`) → user khác trên máy đích thấy bằng `ps` |
| R-06 | Trung bình | Copy/paste | Copy file Linux có `: * ? " < > \|` trong tên về Windows → huỷ cả lần copy |
| R-07 | Trung bình | Copy/paste | 1 phiên remote đóng → xoá file đang nằm trên clipboard máy đích của MỌI phiên |
| R-08 | Trung bình (cần kiểm chứng) | Cài app | `RunSudoCommand`: vòng kiểm tra Huỷ/timeout không chạy trong lúc lệnh đang chạy |
| R-09 | Trung bình | Cấu hình mạng | Không chặn IP là địa chỉ mạng/broadcast; không nhập gateway thì không có bước tự hoàn tác |
| R-10 | Thấp | Cài remote Linux | Cảnh báo Wayland không bao giờ hiện (`$XDG_SESSION_TYPE` qua SSH luôn là tty/rỗng) |
| R-11 | Thấp | Cài remote Linux | `appsettings.json` (chứa token) quyền 644 — user khác đọc được token |
| R-12 | Thấp | Copy/paste | Banner trạng thái bị xoá theo hẹn giờ của lần trước, kể cả khi đang có thao tác mới |
| R-13 | Trước phát hành | Windows | Autologon lưu mật khẩu admin dạng chữ thường ở `Winlogon\DefaultPassword` — user thường đọc được |

---

## R-01 — `sudo` chỉ áp cho lệnh đầu tiên (Cao)

- **File:** `IPGS.RemoteControl.CcuClient/ZcuRemoteInstallerService.cs` — `ExecuteSudoCommand` (≈ dòng 1057) ghép `echo 'pw' | sudo -S {commandText}`; gọi ở dòng 491, 495, 523, 680.
- **Lỗi:** shell hiểu `echo pw | sudo -S A || B` là `(echo pw | sudo -S A) || B` → `B` chạy KHÔNG có quyền root:
  - dòng 523: `apt-get update -qq; apt-get install -y -qq xclip` → `apt-get install` chạy bằng user thường → luôn lỗi, bị nuốt bởi `2>/dev/null || true`.
  - dòng 491/495: thiếu libx11/libxext/libxtst thì `dpkg -i …` / `apt-get install …` chạy bằng user thường → không cài được.
  - dòng 680: `sudo -S for sid in …` → `sudo: for: command not found` → không bao giờ mở khoá phiên.
- **Tình huống:** Ubuntu/Lubuntu khác 22.04 (VD 24.04, không có gói xclip offline vì chỉ nhúng bản `jammy amd64`) → xclip không được cài → **copy/paste chữ và file giữa máy remote và máy đích không chạy**, chỉ có 1 dòng cảnh báo trong log cài.
- **Hướng sửa:** bọc `sh -c {ShellQuote.Quote(cmd)}` như nhánh ARM64 (`ExecutePrivilegedCommandDetailed` đã làm đúng), gộp chung với R-05.

## R-02 — PowerShell lồng nhau bị thay `$…` (Cao, kiểm chứng bằng log cài Windows)

- **File:** `ZcuRemoteInstallerService.cs` — `InstallWindowsAgentCore` (dòng ≈ 816-823 probe, 940-960 chạy `install-win-agent.ps1`, 971 verify), `ReadAgentConfigAsync` (348), `RestartAgentAsync` (391). `scripts/windows-agent/bootstrap-windows-ssh.ps1:174` đặt `DefaultShell = powershell.exe`.
- **Lỗi:** lệnh SSH có dạng `powershell.exe -Command "…"`. Với DefaultShell = PowerShell, PowerShell NGOÀI phân tích chuỗi `"…"` trước và thay `$cap`, `$123`… bằng giá trị rỗng. `ComputerStatusChecker` đã ghi rõ vấn đề này và dùng `-EncodedCommand`; luồng cài Windows thì chưa.
- **Tình huống:**
  1. Script dò có `$cap` → hỏng cú pháp → luôn báo "Chưa có .NET 8" → luôn đẩy gói self-contained (nặng hơn nhiều) dù máy đã có .NET 8. Log cài luôn hiện `(.NET 8 Runtime: Chưa có — dùng gói self-contained)` là dấu hiệu.
  2. Mật khẩu SSH có `$` (VD `Kztek$2024`), `` ` `` hoặc `"` → `-AutoLogonPassword` nhận sai giá trị → autologon lưu sai mật khẩu → **khởi động lại máy đích không tự đăng nhập, remote không vào được desktop**.
- **Hướng sửa:** dùng `SshClientFactory.EncodePowerShellCommand` (đã có, đang dùng cho bước dọn `%TEMP%`) cho mọi lệnh PowerShell trong luồng cài/đọc token/restart.

## R-03 — Remote nhiều máy không đồng bộ clipboard về máy remote (Cao)

- **File:** `IPGS.RemoteControl.CcuUI/Views/MultiRemoteWindow.axaml.cs` — không đăng ký `Client.ClipboardDataReceived`, `Client.ClipboardFileListReceived`, `RemoteScreenControl.PasteStatus` (chỉ `RemoteScreenWindow` đăng ký, dòng 71-75).
- **Tình huống:** trong "Remote nhiều máy": Ctrl+C chữ hoặc file trên máy đích → Ctrl+V trên máy remote không có gì (agent có gửi, CCU bỏ qua). Ctrl+V file lớn từ máy remote sang máy đích vẫn chạy nhưng không có thông báo tiến độ / lỗi.
- **Hướng sửa:** tách phần xử lý clipboard của `RemoteScreenWindow` (`OnClipboardDataReceived`, `HandleClipboardFileListAsync`) ra helper dùng chung, gắn cho từng ô; trạng thái hiện trên tiêu đề ô.

## R-04 — Kiểm tra .NET không đúng chỗ (Trung bình)

- **File:** `ZcuRemoteInstallerService.cs:563-564` kiểm tra `dotnet --list-runtimes … ` chứa `"Microsoft.NETCore.App"`; unit dòng 641 đặt `DOTNET_ROOT=/home/<user>/.dotnet`; gói `Resources/zcu-agent/linux-x64` là framework-dependent (không có `libcoreclr.so`).
- **Tình huống:** máy đích có dotnet hệ thống (VD `apt install dotnet-runtime-6.0`, hoặc .NET 8 ở `/usr/lib/dotnet`) → bỏ qua cài vào `~/.dotnet` → agent báo thiếu .NET, không chạy.
- **Hướng sửa:** kiểm tra `$HOME/.dotnet/dotnet --list-runtimes | grep -q 'Microsoft.NETCore.App 8\.'`.

## R-05 — Mật khẩu sudo nằm trên dòng lệnh (Trung bình)

- **File:** `ZcuRemoteInstallerService.cs` `ExecuteSudoCommand` / `ExecuteSudoCommandDetailed` (1066, 1074), `BuildRestartCommand` (309); `KioskDeployService.cs:212` (`printf '<pw>' | sudo`), `:411` (`env KIOSK_SUDO_PASS='<pw>' …`).
- **Tình huống:** trong lúc lệnh chạy (dpkg/apt hàng chục giây), tiến trình `bash -c "echo '<pw>' | sudo …"` hiện nguyên mật khẩu trong `ps aux` cho mọi user trên máy đích. `RemoteAppInstallService` / `RemoteCommandWindow` đã sửa kiểu này (ghi qua STDIN, mục S2/S3), luồng cài agent và kiosk thì chưa.
- **Hướng sửa:** dùng chung `RemoteAppInstallService.RunSudoCommand` (ghi STDIN) hoặc helper tương đương.

## R-06 — Tên file Linux hợp lệ nhưng cấm trên Windows (Trung bình)

- **File:** `RemoteScreenWindow.axaml.cs:377` — gặp ký tự trong `Path.GetInvalidFileNameChars()` là ném lỗi, huỷ cả lần copy.
- **Tình huống:** Copy thư mục `Báo cáo` có file `ca 10:30.txt` trên máy đích Ubuntu → "Không lấy được file từ máy đích: Tên mục không hợp lệ".
- **Hướng sửa:** thay ký tự cấm bằng `_` (vẫn chặn `.` / `..` / đường dẫn tuyệt đối).

## R-07 — Đóng 1 phiên làm mất file trên clipboard máy đích (Trung bình)

- **File:** `FileTransferHandler.Dispose()` gọi `_clipboard.ReleaseFiles()`; `IClipboardService` là singleton (`ZcuAgent/Program.cs:65`, `WinAgent/Program.cs:105`).
- **Tình huống:** 2 máy remote cùng mở 1 máy đích. Máy A dán file (Ctrl+V) → file nằm trên clipboard máy đích. Máy B đóng cửa sổ → clipboard file trên máy đích bị xoá → dán lần 2 trên máy đích không ra gì.
- **Hướng sửa:** chỉ phiên đã đặt file mới được nhả (lưu "chủ" của clipboard theo session).

## R-08 — Huỷ / timeout không có tác dụng khi lệnh sudo đang chạy (Trung bình, cần kiểm chứng)

- **File:** `RemoteAppInstallService.cs:1420-1500` — `Drain()` đọc `stdout.ReadLine()` tới khi trả null; với `PipeStream` của SSH.NET, null chỉ có khi lệnh kết thúc → vòng `while (!async.IsCompleted)` không quay lại để xét `cancellationToken` / `commandTimeout`.
- **Tình huống:** cài app bị treo (khoá apt, dpkg hỏi cấu hình) → bấm Huỷ không dừng được, chờ tới khi SSH.NET tự hết `CommandTimeout`.
- **Hướng sửa:** đọc stdout/stderr bằng task riêng (`ReadLineAsync` + token), vòng chính chỉ kiểm tra huỷ/timeout.

## R-09 — Cấu hình IP thiếu chặn địa chỉ mạng/broadcast (Trung bình)

- **File:** `RemoteNetworkConfigService.cs` `ValidateIp` (dòng 79) và `BuildLinuxApplyScript` / `BuildWindowsApplyScript` (chỉ tự hoàn tác khi có gateway).
- **Tình huống:** nhập `192.168.1.0/24` hoặc `192.168.1.255/24` và bỏ trống gateway → script áp dụng, không có bước kiểm tra nào → máy đích mất kết nối, phải ra tận nơi.
- **Hướng sửa:** chặn IP = địa chỉ mạng / broadcast của prefix (trừ /31, /32); khi không có gateway thì vẫn kiểm tra (VD ping IP máy remote) trước khi giữ cấu hình mới.

## R-10 — Cảnh báo Wayland không bao giờ hiện (Thấp)

- **File:** `ZcuRemoteInstallerService.cs:461-466` — `echo $XDG_SESSION_TYPE` trong phiên SSH luôn là `tty`/rỗng, không phải phiên đồ hoạ. Biến `sessionType` còn được dùng ở dòng 695 (`sessionType != "wayland"` luôn đúng).
- **Hướng sửa:** dò bằng `loginctl show-session` của phiên đồ hoạ (như `LinuxAgentTargetProbeCommand`), hoặc bỏ đoạn này.

## R-11 — Token trong `appsettings.json` quyền 644 (Thấp)

- **File:** `ZcuRemoteInstallerService.cs:629` (`cat << 'EOF' > …/appsettings.json`).
- **Hướng sửa:** `umask 077` trước khi ghi hoặc `chmod 600` sau khi ghi.

## R-12 — Banner trạng thái bị xoá nhầm (Thấp)

- **File:** `RemoteScreenWindow.axaml.cs:429` (8 s), `RemoteScreenControl.axaml.cs:438` (6 s) — hẹn giờ của lần trước xoá luôn thông báo tiến độ của lần copy/dán đang chạy.
- **Hướng sửa:** chỉ xoá nếu chưa có thông báo mới (so mã lần chạy).

## R-13 — Mật khẩu autologon dạng chữ thường (để trước phát hành)

- **File:** `scripts/windows-agent/install-win-agent.ps1:225`, `bootstrap-windows-ssh.ps1:226` — `Winlogon\DefaultPassword` đọc được bởi mọi user đăng nhập máy; đây cũng là mật khẩu SSH dùng chung cho cả lô máy.
- **Hướng sửa:** lưu bằng LSA secret (`LsaStorePrivateData`, cách của Sysinternals Autologon).

---

## Ghi chú về 2 tính năng mới (cùng đợt)

- "Lấy token" với máy đang tắt sẽ chờ tới hết timeout kết nối mặc định của SSH.NET (~30 s) vì `ReadAgentConfigAsync` không đặt timeout. Nút "Lấy token tất cả" đã tự bỏ qua máy mà lúc quét không thấy SSH, để đỡ phải chờ.
- Sửa file: giới hạn 2 MB; Avalonia `TextBox` có thể chậm với file gần 2 MB → nếu thấy giật thì hạ giới hạn trong `RemoteTextCodec.MaxEditableBytes`.
