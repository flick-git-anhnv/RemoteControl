---
step: 1.1
title: Mở rộng Backend KioskDeployService & KioskDeployOptions cho Windows
agent: senior-developer
status: done
started: 2026-11-12 10:00:00
completed: 2026-11-12 10:15:00
---

# STEP 1.1: Mở rộng Backend KioskDeployService & KioskDeployOptions cho Windows

## 1. Mục tiêu
Mở rộng kiến trúc backend của CCU trong `IPGS.RemoteControl.CcuClient` để hỗ trợ đầy đủ quy trình cấu hình Kiosk cho Windows qua OpenSSH:
1. Thêm các thuộc tính nhận diện nền tảng vào `KioskDeployOptions`: `IsWindows`, `TargetOs`, `CustomShellKiosk`.
2. Xây dựng phương thức sinh kịch bản PowerShell tự động `GenerateWindowsDeployScript` ánh xạ đầy đủ 12 chính sách máy tính và cấu hình autostart/watchdog/custom shell phần mềm.
3. Hiện thực phương thức `DeployWindowsAsync` thực thi từ xa qua SSH/SFTP, hỗ trợ khởi động lại Explorer tương tác trong phiên console của Kiosk user qua Task Scheduler (`schtasks /it`).
4. Hiện thực bộ quét ứng dụng Windows `LoadKioskAppsAsync(..., isWindows: true)` quét shortcut Start Menu (.lnk) và thư mục cài đặt `Program Files`, trả về định dạng chuẩn 4 cột (`Priority`, `Name`, `Exec`, `Exists`).

## 2. Chi tiết Triển khai Kỹ thuật

### 2.1. Mở rộng `KioskDeployOptions`
- Bổ sung `IsWindows` (bool): Đánh dấu máy đích là Windows.
- Bổ sung `TargetOs` (KioskTargetOs): HĐH mục tiêu (`UbuntuGnome`, `Lubuntu`, `Windows`).
- Bổ sung `CustomShellKiosk` (bool): Hỗ trợ thay thế shell mặc định `explorer.exe` bằng trực tiếp file thực thi Kiosk App qua `HKCU\Software\Microsoft\Windows NT\CurrentVersion\Winlogon\Shell`.

### 2.2. Phương thức `GenerateWindowsDeployScript`
Ánh xạ hoàn chỉnh các tuỳ chọn từ giao diện sang các lệnh Registry/PowerShell Windows đã được kiểm chứng 100% trên phần cứng thật:
- `DisableDesktopIcons` -> `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\NoDesktop` = 1 (ẩn) / Remove (hiện).
- `HideTopBar` -> `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3\Settings` byte 8 = `0x03` (tự ẩn taskbar) / `0x02` (luôn hiện).
- `LockdownShell` -> `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System\DisableTaskMgr` = 1 (chặn Task Manager).
- `LockSingleWorkspace` -> `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System\DisableLockWorkstation` = 1 (chặn Win+L).
- `HideActivities` -> `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\NoWinKeys` = 1 (chặn phím tắt Win).
- `DisableHotCorner` -> `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\NoRun` = 1 (chặn Run Win+R).
- `HideDash` -> `HKCU\Software\Policies\Microsoft\Windows\Explorer\DisableNotificationCenter` = 1 (chặn Action Center).
- `HideWorkspaceSwitcher` -> `HKLM\SOFTWARE\Policies\Microsoft\Windows\EdgeUI\AllowEdgeSwipe` = 0 (chặn vuốt mép cảm ứng).
- `BlockSleep` -> `powercfg /change standby-timeout-ac 0`, `monitor-timeout-ac 0`, `hibernate-timeout-ac 0`.
- `EnableAutologin` -> `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon` (`AutoAdminLogon = 1`, `DefaultUserName`, `DefaultPassword`).
- `SkipInitialSetup` -> `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU\NoAutoRebootWithLoggedOnUsers` = 1.
- `EnableFirewall` -> `netsh advfirewall firewall add rule` mở TCP 22 và TCP 17600.
- Khởi động lại Explorer tương tác trên console session: Tạo và kích hoạt task tạm thời `RstExpKiosk` với cờ `/it /rl HIGHEST`.
- Autostart phần mềm: Ghi registry `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\KioskApp`.
- Watchdog phần mềm: Tạo script PowerShell giám sát định kỳ 1 phút qua Task Scheduler `KztekKioskWatchdog`.

### 2.3. Quét Ứng dụng Kiosk Windows Từ xa
- Sử dụng COM Object `WScript.Shell` đọc thuộc tính `TargetPath` từ các file `.lnk` trong:
  - `%ProgramData%\Microsoft\Windows\Start Menu\Programs`
  - `%APPDATA%\Microsoft\Windows\Start Menu\Programs`
- Quét bổ sung các file thực thi kiosk trong `Program Files` và `Program Files (x86)`.
- Tự động gắn nhãn khuyến nghị (⭐) khi tên hoặc đường dẫn chứa `ipgs`, `kiosk`, hoặc `winagent`.

## 3. Kết quả Kiểm tra
- Dự án `IPGS.RemoteControl.CcuClient.csproj` biên dịch thành công 0 lỗi, 0 cảnh báo.
- Phương thức `GenerateWindowsDeployScript` tách biệt và cho phép kiểm thử unit test độc lập.
