---
step: 2.1
title: Mở khóa Giao diện KioskDeployWindow & Thích ứng Đa Nền Tảng (Windows 10/11)
agent: senior-developer
status: done
started: 2026-11-12 10:15:00
completed: 2026-11-12 10:25:00
---

# STEP 2.1: Mở khóa Giao diện KioskDeployWindow & Thích ứng Đa Nền Tảng

## 1. Mục tiêu
Nâng cấp giao diện người dùng `KioskDeployWindow` trong `IPGS.RemoteControl.CcuUI`:
1. Bổ sung mục chọn `Windows 10/11 (Desktop / Kiosk)` vào ComboBox hệ điều hành máy đích `PART_CmbOsFamily`.
2. Mở khóa nút Deploy khi kết nối tới máy đích là Windows, loại bỏ thông báo khóa cũ (*"Máy đích là Windows — chưa có kịch bản kiosk cho Windows, nên nút Deploy bị khoá"*).
3. Tự động thích ứng giao diện (`ApplyOsUiAdaptation`): Chuyển đổi linh hoạt tên các checkbox và nhóm cài đặt sang ngữ cảnh Windows khi phát hiện máy Windows (thay vì các thuật ngữ đặc thù Linux như GNOME, Dash, Top Bar, dconf lock...).
4. Cập nhật thông báo trạng thái, nạp ứng dụng và cảnh báo binary chưa cài tương ứng cho Windows.

## 2. Chi tiết Triển khai Kỹ thuật

### 2.1. Cập nhật XAML (`KioskDeployWindow.axaml`)
- Thêm item `Windows 10/11 (Desktop / Kiosk)` vào `PART_CmbOsFamily`.
- Bổ sung định danh `x:Name` cho toàn bộ tiêu đề nhóm và nhãn checkbox:
  - `PART_TxtGroup1Header`, `PART_TxtGroup2Header`
  - `PART_TxtHideTopBar`, `PART_TxtHideActivities`, `PART_TxtHideWorkspace`, `PART_TxtHideDash`, `PART_TxtHideUbuntuDock`, `PART_TxtHideDesktopIcons`
  - `PART_TxtInstallUnclutter`, `PART_TxtHideKeyboard`, `PART_TxtHotCorner`, `PART_TxtBlockSleep`, `PART_TxtInitialSetup`, `PART_TxtAutologin`, `PART_TxtLockWorkspace`, `PART_TxtLockdownShell`, `PART_TxtFirewall`.

### 2.2. Xử lý Logic Giao diện (`KioskDeployWindow.axaml.cs`)
- Sự kiện `PART_CmbOsFamily.SelectionChanged`: Tự động gọi `ApplyOsUiAdaptation(os)`.
- Khi `os == KioskTargetOs.Windows`:
  - Tiêu đề nhóm 1: `"① Ẩn giao diện Windows (Registry Policies):"`
  - `PART_TxtHideTopBar`: `"Tự động ẩn thanh Taskbar (Auto-hide Taskbar)"`
  - `PART_TxtHideActivities`: `"Chặn phím tắt Windows (NoWinKeys: Win+R, Win+E, Win+X...)"`
  - `PART_TxtHideWorkspace`: `"Chặn vuốt mép màn hình cảm ứng (AllowEdgeSwipe)"`
  - `PART_TxtHideDash`: `"Chặn Action Center & thông báo (DisableNotificationCenter)"`
  - `PART_TxtHideUbuntuDock`: `"Chặn hộp thoại Run (NoRun)"`
  - `PART_TxtHideDesktopIcons`: `"Ẩn toàn bộ icon trên Desktop (NoDesktop)"`
  - Tiêu đề nhóm 2: `"② Hành vi máy / nguồn / bảo mật:"`
  - `PART_TxtBlockSleep`: `"Chặn Sleep & tắt màn hình khi cắm điện (Powercfg)"`
  - `PART_TxtInitialSetup`: `"Chặn Windows Update tự khởi động lại máy"`
  - `PART_TxtAutologin`: `"Tự động đăng nhập Windows (AutoAdminLogon)"`
  - `PART_TxtLockWorkspace`: `"Chặn khóa máy (DisableLockWorkstation / Win+L)"`
  - `PART_TxtLockdownShell`: `"Chặn Task Manager (DisableTaskMgr / Ctrl+Shift+Esc)"`
  - `PART_TxtFirewall`: `"Bật tường lửa Windows (Firewall: mở port 22 + 17600)"`
- Cập nhật `DetectTargetOsAsync`: Khi phát hiện máy Windows, chọn index 2, mở khóa cả 2 nút Deploy `PART_BtnDeployMachine` và `PART_BtnDeploySoftware`, hiển thị thông báo sẵn sàng.
- Cập nhật `RunDeployAsync`: Gỡ bỏ hoàn toàn logic chặn máy Windows; chuyển các giá trị `IsWindows = isWindows` và `TargetOs = KioskTargetOs.Windows` vào `KioskDeployOptions`.

## 3. Kết quả Kiểm tra
- Giao diện biên dịch thành công, không phát sinh lỗi XAML hoặc binding.
- Khi chuyển đổi qua lại giữa Ubuntu và Windows, toàn bộ nhãn hiển thị thay đổi mượt mà và chính xác.
