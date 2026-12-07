---
step: 3.1
task: kiosk-app-search-filter-and-cleanup
agent: tech-lead
status: done
completed_at: 2026-11-13 09:15:00
---

# STEP 3.1: Review Kỹ Thuật, Thẩm Định UX-UI & Kiểm Thử QA

## 1. Tech Lead Review
- **Backend Fix (`KioskDeployService.cs`)**:
  - Gỡ bỏ điều kiện bao bọc `!string.IsNullOrWhiteSpace(options.AppExec)` ở cấp khối logic Software scope.
  - Xử lý phân nhánh độc lập:
    - `options.EnableAutostart == false`: phát sinh `Remove-ItemProperty -Path HKCU:\Software\Microsoft\Windows\CurrentVersion\Run -Name 'KioskApp'`
    - `options.EnableWatchdog == false`: phát sinh `schtasks /delete /tn 'KztekKioskWatchdog' /f` và xóa file `kiosk_watchdog.ps1`
  - Kết quả: Khi người dùng bỏ tích cả hai ô kể trên và để trống `AppExec`, deploy script vẫn xóa sạch các tiến trình autostart & watchdog tồn dư. Đạt chuẩn.
- **Frontend UI (`KioskDeployWindow.axaml` + `.cs`)**:
  - `AutoCompleteBox` thay thế `KzComboBox`: `FilterMode="Contains"`, `MinimumPrefixLength="0"`.
  - Nút chevron `PART_BtnShowAllApps` hỗ trợ mở danh sách dropdown khi người dùng muốn duyệt toàn bộ.
  - Phù hợp chuẩn Avalonia và hệ thống control của solution. Đạt chuẩn.

## 2. UX-UI Reflection
- **Khảo sát phản biện UI**:
  - Trước đây: `KzComboBox` chỉ hỗ trợ cuộn và chọn từ danh sách, gây khó khăn khi danh sách ứng dụng quét được có hàng chục phần tử hoặc đường dẫn dài.
  - Sau cải tiến: Vừa có thể gõ từ khóa lọc theo tên ứng dụng ngay lập tức (Contains filtering), vừa có nút dropdown xem toàn bộ danh sách, vừa có thể nhập lệnh tùy chỉnh nếu ứng dụng không nằm trong danh sách quét.
  - Bố cục: Nút chevron nằm gọn trong `Grid ColumnDefinitions="*,Auto,8,Auto"`, cân đối với nút `Nạp DS`, canh giữa chiều dọc (`VerticalAlignment="Center"`), đúng chuẩn R14.

## 3. QA Engineer Test Report
- **Unit Test Execution**:
  - Chạy `dotnet test IPGS.RemoteControl.sln`.
  - Kết quả: 310/310 tests PASSED (100%), 0 failed, 0 skipped.
  - Test mới `GenerateWindowsDeployScript_SoftwareScope_EmptyAppExec_DeletesWatchdogAndAutostart` xác nhận script xóa watchdog và registry run ngay cả khi `AppExec` rỗng.
- **Thực nghiệm máy đích .14**:
  - Kiểm tra qua SSH: Scheduled Task `KztekKioskWatchdog` đã bị xóa, file `kiosk_watchdog.ps1` đã xóa, khóa registry `KioskApp` đã xóa.
  - Tiến trình `msedge.exe` không còn bị watchdog tự động kích hoạt lại.
