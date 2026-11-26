---
step: 1.1
task: fix-windows-system-key-interception
agent: senior-developer
status: done
completed_at: 2026-11-18 10:35:00
---

# STEP 1.1: Phân Tích & Xác Định Nguyên Nhân Gốc (Root Cause Analysis)

## 1. Hiện Tượng Báo Cáo
- Bấm phím `Windows` khi đang điều khiển máy từ xa: Start Menu mở trên cả 2 máy (CCU và ZCU).
- Bấm `Windows + R`: Không hoạt động trên máy đích.

## 2. Kết Quả Rà Soát Codebase

### A. Vấn đề 1: Phím Windows mở trên cả 2 máy (CCU + ZCU)
- **Vị trí code:** `IPGS.RemoteControl.CcuUI/Views/RemoteScreenControl.axaml.cs` dòng 110-113:
  ```csharp
  private void UpdateSystemKeyCapture()
  {
      ...
      if (_systemKeyHook is null) return;
      bool winActive = _hostWindow?.IsActive ?? false;
      _systemKeyHook.IsCapturing = IsFocused && winActive && isStreaming;
  }
  ```
- **Cơ chế lỗi:**
  1. `_systemKeyHook.IsCapturing` bị phụ thuộc cứng vào `this.IsFocused` (thuộc tính của `UserControl` `RemoteScreenControl`).
  2. Trong Avalonia UI: Khi cửa sổ `RemoteScreenWindow` vừa mở, hoặc khi người dùng chuyển cửa sổ qua Alt-Tab / click thanh tiêu đề / click nút trên thanh TopBar, `RemoteScreenControl.IsFocused` luôn bằng `FALSE` (chưa có phần tử nào nhận focus bàn phím, hoặc focus nằm ở cấp Window / TopBar / nút).
  3. Khi `IsFocused == false` $\rightarrow$ `IsCapturing = false` $\rightarrow$ Hook bàn phím cấp thấp (`WH_KEYBOARD_LL`) bị **VÔ HIỆU HÓA HOÀN TOÀN**.
  4. Lúc này, người dùng bấm phím `Windows`:
     - Windows OS cục bộ nhận được phím `VK_LWIN` bình thường $\rightarrow$ Mở Start Menu của máy CCU.
     - Đồng thời, sự kiện `KeyDown` của Avalonia vẫn lan truyền qua cơ chế Tunnel (`RoutingStrategies.Tunnel`) vào `OnKeyDown` của `RemoteScreenControl` $\rightarrow$ Gửi mã keysym `0xFFEB` (`XK_Super_L`) sang máy ZCU.
     - Máy ZCU nhận được lệnh $\rightarrow$ Mở Activities / Start Menu trên ZCU.
     $\Rightarrow$ **Hệ quả:** Start Menu mở đồng thời trên cả 2 máy!

### B. Vấn đề 2: Tổ hợp phím `Windows + R` (và các phím tắt `Win + ...`) không hoạt động
- **Vị trí code:** `IPGS.RemoteControl.CcuUI/Input/WindowsSystemKeyHook.cs` dòng 79-102:
  ```csharp
  if (info.vkCode == VK_LWIN) { ... return (IntPtr)1; }
  if (info.vkCode == VK_RWIN) { ... return (IntPtr)1; }
  if (info.vkCode == VK_TAB && altDown) { ... return (IntPtr)1; }
  if (info.vkCode == VK_ESCAPE && (altDown || ctrlDown)) { ... return (IntPtr)1; }
  return CallNextHookEx(_hookId, nCode, wParam, lParam);
  ```
- **Cơ chế lỗi:**
  1. Hook `WindowsSystemKeyHook` **CHỈ CHẶN DUY NHẤT 4 MÃ PHÍM**: `VK_LWIN`, `VK_RWIN`, `Alt+Tab`, và `Alt/Ctrl+Esc`.
  2. Khi người dùng giữ phím `Win` và bấm phím `R` (`vkCode = 0x52`):
     - Hook không nhận diện `R` là phím cần chặn $\rightarrow$ Trả về `CallNextHookEx(...)`.
     - Phím `R` trôi xuống hệ điều hành Windows cục bộ.
     - Windows OS kiểm tra trạng thái bàn phím vật lý thông qua `GetAsyncKeyState(VK_LWIN)` $\rightarrow$ Nhận diện `VK_LWIN` đang được giữ + phím `R` được bấm.
     - Windows Shell tự động kích hoạt **Global System Hotkey: Win+R** của Windows!
     - Hệ điều hành nuốt luôn sự kiện phím `R` để phục vụ hotkey hệ thống cục bộ, **KHÔNG BAO GIỜ dispatch `WM_KEYDOWN` của phím `R` cho cửa sổ Avalonia của CCU**.
     - Vì Avalonia không nhận được `KeyDown(Key.R)`, và Hook cũng không chặn `R` để forward $\rightarrow$ **Máy ZCU không bao giờ nhận được phím `R`**.
     - Máy ZCU chỉ nhận được duy nhất phím `Win` (Super_L) mà không nhận được `R`.
  3. Lỗi tương tự xảy ra với toàn bộ các tổ hợp Windows khác: `Win+E` (mở Explorer CCU), `Win+D` (thu nhỏ CCU), `Win+L`, `Win+X`, `Win+S`...
