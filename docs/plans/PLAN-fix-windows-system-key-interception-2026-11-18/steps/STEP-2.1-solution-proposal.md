---
step: 2.1
task: fix-windows-system-key-interception
agent: senior-developer
status: done
completed_at: 2026-11-18 10:39:00
---

# STEP 2.1: Đề Xuất Giải Pháp Kỹ Thuật Chi Tiết

## 1. Giải Pháp Khắc Phục

### Giải pháp A: Sửa điều kiện kích hoạt Hook (`IsCapturing`)
- Hiện tại: `IsCapturing = IsFocused && winActive && isStreaming;`
- Sửa lại:
  1. Khi cửa sổ `RemoteScreenWindow` đang active (`_hostWindow?.IsActive == true`) và đang streaming: Luôn kích hoạt hook, **TRỪ KHI** người dùng đang thực sự focus vào ô nhập tin nhắn chat (`PART_ChatInput.IsKeyboardFocusWithin == true`).
  2. Bổ sung tự động kích hoạt `RemoteScreen.Focus()` ngay khi cửa sổ `RemoteScreenWindow` mở (`OnOpened`) và khi nhận sự kiện `Activated`.
  3. Bổ sung `PointerMoved` hoặc `PointerEntered`: khi con trỏ chuột rê vào khu vực màn hình remote, tự động bảo đảm keyboard focus thuộc về `RemoteScreenControl`.

### Giải pháp B: Nâng cấp `WindowsSystemKeyHook` để bắt toàn bộ tổ hợp `Win + <Key>`
- Trong `WindowsSystemKeyHook.cs`:
  1. Thêm biến theo dõi trạng thái `_isWinDown = (vkCode == VK_LWIN || vkCode == VK_RWIN) && isDown`.
  2. Khi `_isWinDown == true`, nếu có bất kỳ phím nào khác được bấm (ví dụ `R`, `E`, `D`, `X`...):
     - Hook sẽ chặn ngay lập tức (`return (IntPtr)1`) để Windows OS cục bộ không kích hoạt System Hotkey và không nuốt phím.
     - Đồng thời chuyển tiếp sự kiện phím đó sang hàm `_onInterceptedKey(key, physicalKey, isDown)` để gửi sang máy đích.
  3. Xử lý chuẩn `hMod` khi gọi `SetWindowsHookEx`: Thay `IntPtr.Zero` bằng `GetModuleHandle(Process.GetCurrentProcess().MainModule?.ModuleName)` để hook hoạt động tin cậy và không bị Windows gỡ bỏ âm thầm.

## 2. Thông tin cần xác nhận với Người dùng
1. Hệ điều hành của máy đích đang điều khiển trong phiên này:
   - Là máy **ZCU (Linux Ubuntu / Lubuntu / X11)** hay máy **Windows Kiosk** (như máy `.14`)?
   *(Ghi chú: Trên Ubuntu GNOME, phím `Win` mở Activities Overview, còn `Win+R` không phải phím tắt mặc định của GNOME — phím chạy lệnh trên GNOME là `Alt+F2`. Tuy nhiên khi gõ `Win+R`, nếu máy đích là Windows thì sẽ mở hộp thoại Run; nếu là Linux thì sẽ nhận đủ cả 2 phím Super_L + r).*
2. Khi fix xong, trên máy CCU (máy bạn đang ngồi):
   - Phím `Windows` và các tổ hợp `Win + phím khác` sẽ chỉ có tác dụng trên máy từ xa trong lúc cửa sổ Remote Control đang được chọn (active).
   - Khi bạn click ra ngoài cửa sổ remote (hoặc click vào thanh chat CCU), phím Windows của máy bạn sẽ hoạt động lại bình thường.
