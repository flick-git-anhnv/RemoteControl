---
step: 3.1
task: fix-windows-system-key-interception
agent: senior-developer
status: done
completed_at: 2026-11-18 10:40:00
---

# STEP 3.1: Sửa Lỗi Hook Phím Windows & Focus Trong RemoteScreenControl

## Đã Thực Hiện
1. **`IPGS.RemoteControl.CcuUI/Input/WindowsSystemKeyHook.cs`:**
   - Nạp `hMod = GetModuleHandle(curModule.ModuleName)` khi gọi `SetWindowsHookEx(WH_KEYBOARD_LL, ...)`.
   - Theo dõi trạng thái `_lWinDown` / `_rWinDown` và `_interceptedComboVks`.
   - Khi đang giữ phím `Win` (trái hoặc phải), mọi phím bấm tiếp theo (`Win+R`, `Win+E`, `Win+D`, `Win+Tab`...) đều được chặn tại hook (`return (IntPtr)1`), ánh xạ sang Avalonia `(Key, PhysicalKey)` qua `TryMapVirtualKey(...)`, và chuyển tiếp sang máy đích.
   - Đảm bảo phím nhả của tổ hợp vừa bị chặn vẫn được chặn khớp cặp ngay cả khi người dùng nhả `Win` trước khi nhả phím chữ.
   - Tự động xóa trạng thái giữ phím khi `IsCapturing = false`.
2. **`IPGS.RemoteControl.CcuUI/Views/RemoteScreenControl.axaml.cs`:**
   - Thay điều kiện `IsFocused && winActive && isStreaming` bằng `ShouldCaptureSystemKeys(isStreaming, winActive, IsTextInputFocused())`: chỉ tắt hook khi cửa sổ mất active hoặc người dùng đang focus vào ô nhập text (`PART_ChatInput` / `TextBox`).
   - Lắng nghe `GotFocus`/`LostFocus` trên `_hostWindow` để cập nhật `IsCapturing` tức thì khi chuyển qua lại giữa màn hình remote và ô chat.
   - Tự động `Focus()` vào `RemoteScreenControl` khi bắt đầu streaming hoặc khi cửa sổ remote được kích hoạt (trừ khi đang gõ chat).
   - Chuyển `OnInterceptedSystemKey` sang `Dispatcher.UIThread.Post(...)` để callback Win32 luôn trả về tức thì (<0.01ms), tránh Windows timeout gỡ hook.
3. **`IPGS.RemoteControl.Tests/RemoteScreenInteractionTests.cs`:**
   - Thêm test cho `ShouldCaptureSystemKeys` (4 ca) và `WindowsSystemKeyHook.ProcessKeyEvent` (`Win+R`, `Win+E`, nhả phím ngược thứ tự, reset trạng thái khi tắt capture).
