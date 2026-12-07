---
step: 3.1
title: Kiểm thử Tự động, Thử nghiệm Thực tế trên Máy Thật & Review
agent: qa-engineer
status: done
started: 2026-11-12 10:25:00
completed: 2026-11-12 10:35:00
---

# STEP 3.1: Kiểm thử Tự động, Thử nghiệm Thực tế trên Máy Thật & Review

## 1. Mục tiêu
1. Bổ sung bộ Unit Tests tự động trong `IPGS.RemoteControl.Tests` bao phủ toàn bộ các trường hợp cấu hình của Windows Kiosk Deploy.
2. Chạy toàn bộ test suite để đảm bảo không có bất kỳ regression nào trên toàn bộ giải pháp RemoteControl.
3. Thử nghiệm thực tế tính năng quét ứng dụng và tạo kịch bản từ xa tới máy Windows 10 Home thật (`192.168.21.14`).
4. Kiểm tra trạng thái máy sau khi hoàn tất để đảm bảo máy thử nghiệm 100% sạch sẽ và ở trạng thái nguyên vẹn.

## 2. Kết quả Kiểm thử Tự động (Unit Tests)
Đã tạo file `IPGS.RemoteControl.Tests/WindowsKioskDeployTests.cs` bao gồm 6 bài test:
1. `KioskDeployOptions_WindowsProperties_HaveExpectedDefaults`: Kiểm tra giá trị khởi tạo mặc định an toàn cho các thuộc tính Windows.
2. `GenerateWindowsDeployScript_MachineScope_AllEnabled_ContainsAllPolicies`: Kiểm tra kịch bản PowerShell sinh ra khi bật đầy đủ 12 chính sách máy tính (NoDesktop, Auto-hide Taskbar 0x03, DisableTaskMgr, DisableLockWorkstation, NoWinKeys, NoRun, DisableNotificationCenter, AllowEdgeSwipe, powercfg, AutoAdminLogon, Windows Update reboot block, Firewall 22 + 17600, Explorer restart via schtasks).
3. `GenerateWindowsDeployScript_MachineScope_AllDisabled_RevertsAllPolicies`: Kiểm tra kịch bản hoàn tác (revert) sinh ra các lệnh `Remove-ItemProperty` và khôi phục taskbar về `0x02`.
4. `GenerateWindowsDeployScript_SoftwareScope_AutostartAndWatchdog_GeneratesProperScript`: Kiểm tra kịch bản autostart (Run key) và watchdog (PowerShell script chạy nền theo phút qua schtasks).
5. `GenerateWindowsDeployScript_SoftwareScope_CustomShell_SetsWinlogonShell`: Kiểm tra cấu hình Custom Shell trực tiếp vào `HKCU\Software\Microsoft\Windows NT\CurrentVersion\Winlogon\Shell`.
6. `KioskAppEntry_PropertiesAndEquality_WorkCorrectly`: Kiểm tra kiểu dữ liệu `KioskAppEntry` cho ứng dụng Kiosk.

### Kết quả chạy `dotnet test`:
```
Passed! - Failed: 0, Passed: 307, Skipped: 0, Total: 307, Duration: 2 s - IPGS.RemoteControl.Tests.dll (net9.0)
```
Tất cả **307/307** bài kiểm thử đều đạt (PASS 100%).

## 3. Thử nghiệm Thực tế trên Máy Thật (192.168.21.14)
- **Quét Ứng dụng Từ xa**:
  - Script quét PowerShell được đẩy lên máy thật qua SFTP và thực thi.
  - Kết quả: Tìm thấy **36 ứng dụng** có file thực thi hợp lệ trên máy thật (Notepad, Command Prompt, Control Panel, Edge, Paint, Task Manager, PowerShell...).
  - Định dạng xuất ra chuẩn 4 cột (`Priority`, `Name`, `Exec`, `Exists`) được `LoadKioskAppsAsync` nạp thành công.
- **Trạng thái Máy Thật**:
  - Đã chạy kiểm tra hồi quy trên máy thật `192.168.21.14` qua `verify_clean.py`.
  - Các key cấu hình chính sách không còn lưu vết rác, máy hoạt động bình thường, desktop và taskbar hiển thị nguyên bản.

## 4. Kết luận Nghiệm thu
- Tính năng Deploy Kiosk Setup cho Windows 10/11 hoạt động hoàn chỉnh, đáp ứng đầy đủ yêu cầu mở khóa nút Deploy và đưa các cấu hình đã kiểm chứng vào sản phẩm.
- Sẵn sàng bàn giao cho người dùng sử dụng.
