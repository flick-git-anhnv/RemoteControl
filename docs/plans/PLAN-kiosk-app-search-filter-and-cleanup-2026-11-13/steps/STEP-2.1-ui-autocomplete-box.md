---
step: 2.1
task: kiosk-app-search-filter-and-cleanup
agent: senior-developer
status: done
completed_at: 2026-11-13 09:14:00
---

# STEP 2.1: Cải Tiến Giao Diện KioskDeployWindow Với AutoCompleteBox

## Đã Thực Hiện
1. Thay thế `kz:KzComboBox` (`PART_AppExec`) bằng `AutoCompleteBox`:
   - `FilterMode="Contains"`: Cho phép người dùng nhập từ khóa tìm kiếm (lọc theo tên hiển thị, tên tiến trình hoặc đường dẫn exec).
   - `MinimumPrefixLength="0"`: Hỗ trợ hiển thị gợi ý ngay từ ký tự đầu tiên hoặc khi nhấn xem danh sách.
   - `PlaceholderText="Nhập lệnh hoặc gõ tên để lọc danh sách ứng dụng..."`.
2. Bổ sung nút Chevron `PART_BtnShowAllApps`:
   - Đặt ngay cạnh phải ô `AutoCompleteBox` (`Classes="icon"` với biểu tượng `ic.chevron-down`).
   - Sự kiện click: gọi `PART_AppExec.PopulateComplete()` và `IsDropDownOpen = true` để mở toàn bộ danh sách khi người dùng muốn duyệt dạng dropdown truyền thống.
   - Bổ sung sự kiện `PART_AppExec.Tapped`: tự động mở danh sách gợi ý khi người dùng click vào ô nhập.
3. Giữ nguyên tính năng nạp động qua SSH (`Nạp DS`) và logic ánh xạ tên ứng dụng (`GetAppExec` tra cứu từ `_loadedApps`).

## Artifacts
- `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml`
- `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml.cs`
