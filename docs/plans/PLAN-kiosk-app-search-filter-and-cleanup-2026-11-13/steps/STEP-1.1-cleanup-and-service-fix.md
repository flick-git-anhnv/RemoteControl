---
step: 1.1
task: kiosk-app-search-filter-and-cleanup
agent: senior-developer
status: done
completed_at: 2026-11-13 09:01:00
---

# STEP 1.1: Dọn Dẹp Máy Đích .14 & Sửa Bug Gating Trong `KioskDeployService`

## Đã Thực Hiện
1. Đã kết nối SSH tới `192.168.21.14` và chạy script dọn dẹp sạch sẽ:
   - Xóa Scheduled Task `KztekKioskWatchdog` (`SUCCESS: The scheduled task "KztekKioskWatchdog" was successfully deleted`).
   - Xóa khóa Registry `KioskApp` (`Remove-ItemProperty`).
   - Xóa file script `C:\Users\kztek\AppData\Local\Kztek\kiosk_watchdog.ps1`.
   - Đóng các tiến trình `msedge.exe`.
2. Đã sửa hàm `GenerateWindowsDeployScript` trong `IPGS.RemoteControl.CcuClient/KioskDeployService.cs`:
   - Gỡ bỏ điều kiện chặn `!string.IsNullOrWhiteSpace(options.AppExec)` ở cấp toàn khối `isSoftwareScope`.
   - Đảm bảo khi `EnableAutostart == false` thì luôn sinh lệnh xóa `KioskApp`.
   - Đảm bảo khi `EnableWatchdog == false` thì luôn sinh lệnh xóa Task `KztekKioskWatchdog` và xóa file `kiosk_watchdog.ps1` ngay cả khi người dùng không chọn hoặc để trống ô `AppExec`.

## Artifacts
- `IPGS.RemoteControl.CcuClient/KioskDeployService.cs`
