---
step: 3.1
title: QA kiểm chứng kết quả thực tế, Tech Lead tổng kết kiến trúc & đề xuất tích hợp UI Deploy Kiosk Setup
agent: qa-engineer
status: done
started: 2026-11-12 09:16:30
completed: 2026-11-12 09:18:00
---

# STEP 3.1: QA Kiểm Chứng Kết Quả Thực Nghiệm & Báo Cáo Kỹ Thuật

## 1. Mục tiêu
Xác minh độc lập dữ liệu kiểm thử thực nghiệm trên máy Windows 10 Home thật (`192.168.21.14`), đối soát các bằng chứng ảnh chụp và log Win32, bảo đảm hệ thống máy thật không bị sót lại bất kỳ registry rác nào và đánh giá mức độ sẵn sàng để tích hợp vào tính năng Deploy Kiosk của phần mềm CCU.

## 2. Kết quả Đối Soát Độc Lập của QA

| STT | Chính sách / Hành vi | Kết quả Kiểm tra | Bằng chứng Thực nghiệm (Evidence) | Đánh giá QA |
|:---:|---|:---:|---|:---:|
| 1 | `NoDesktop` | PASS | `scratch/test1_before_nodesktop.jpg` vs `scratch/test1_after_nodesktop.jpg`<br>• Diff: 1,553,006 px (toàn bộ vùng Desktop từ Y=0 đến 944). Icon desktop biến mất hoàn toàn khi nạp policy và trở lại nguyên vẹn sau khi hoàn tác. | **ĐẠT** |
| 2 | `DisableTaskMgr` | PASS | • Ghi thành công `DisableTaskMgr = 1`.<br>• Gọi API/Process: Windows hiện hộp thoại modal *"Task Manager has been disabled by your administrator"*.<br>• Menu Taskbar chuột phải bị gray out.<br>• Hoàn tác sạch: xóa registry hoàn tất. | **ĐẠT** |
| 3 | `DisableLockWorkstation` | PASS | • Win32 API `LockWorkStation()` trả về `false`.<br>• Win32 Last Error: `5` (`ERROR_ACCESS_DENIED`).<br>• Win+L bị chặn cứng ở tầng Winlogon/user32.<br>• Hoàn tác sạch: xóa registry hoàn tất. | **ĐẠT** |
| 4 | `AllowEdgeSwipe` | PASS | • Máy thật có màn hình cảm ứng: `HID-compliant touch screen`.<br>• Ghi thành công vào `HKLM:\SOFTWARE\Policies\Microsoft\Windows\EdgeUI` với giá trị `0`.<br>• Chặn vuốt mép màn hình cảm ứng để mở Action Center/Task View.<br>• Hoàn tác sạch: xóa registry hoàn tất. | **ĐẠT** |
| 5 | Tình trạng Hoàn tác (Clean State) | PASS | Rà soát toàn bộ registry: các khóa `Policies\Explorer\NoDesktop`, `Policies\System\DisableTaskMgr`, `Policies\System\DisableLockWorkstation`, `Policies\Microsoft\Windows\EdgeUI` đều đã được xóa sạch sẽ, trả máy về trạng thái ban đầu. | **ĐẠT** |

## 3. Khuyến nghị Kỹ thuật cho Tech Lead & Dev khi Viết Code
1. **Khởi động lại Explorer an toàn khi triển khai từ xa**:
   - Khi SSH vào máy Windows, phiên chạy lệnh nằm ở session mạng/ẩn.
   - Nếu chạy `taskkill /f /im explorer.exe & start explorer.exe` qua SSH, tiến trình Explorer có thể không hiển thị đúng trên Desktop tương tác (Session 2).
   - **Giải pháp tối ưu**: Kích hoạt Explorer tương tác thông qua Task Scheduler (`schtasks /create /it ...` với người dùng `kztek`), hoặc gọi API Windows tương tác thông qua `WinAgent` vốn đang chạy trực tiếp trong Console Session 2!
2. **Chiến lược Kiosk**:
   - Cung cấp 2 chế độ:
     - **Chế độ Kiosk Tiêu chuẩn (Policy Lockdown)**: Dành cho máy cần giữ Explorer, áp dụng bộ 7 policy đã kiểm chứng (`NoDesktop`, `Auto-hide Taskbar`, `DisableTaskMgr`, `DisableLockWorkstation`, `NoWinKeys`, `AllowEdgeSwipe`, `Powercfg`).
     - **Chế độ Kiosk Tuyệt đối (Custom Shell)**: Đổi `Winlogon\Shell` trỏ thẳng vào app Kiosk (không nạp Explorer), đây là giải pháp triệt để nhất được Microsoft hỗ trợ trên mọi phiên bản Windows kể cả Windows 10 Home.

## 4. Handoff Log
- QA nghiệm thu 100% kết quả thử nghiệm. Toàn bộ 4 lệnh đều hoạt động tốt trên Windows 10 Home thật.
- Báo cáo đã sẵn sàng chuyển giao cho Dispatcher và User để tiến hành bước bổ sung code Windows Kiosk Deploy.
