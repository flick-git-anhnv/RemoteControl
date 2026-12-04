# PLAN-MASTER — Fix dứt điểm Hook phím Win khi click ra ngoài quay lại & Ghi chú Panel LXQt

**Ngày tạo:** 2026-11-26  
**Workflow:** WF-BUGFIX  
**Trạng thái:** ✅ Hoàn thành

---

## Mục tiêu
1. **`WindowsSystemKeyHook` & `RemoteScreenControl`:**
   - Truyền `IntPtr hostHwnd` (`_hostWindow?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero`) vào `WindowsSystemKeyHook`. Trong `HookCallback`, đối chiếu trực tiếp `GetForegroundWindow() == _hostHwnd` (khi `_hostHwnd != IntPtr.Zero`) kết hợp với `IsCapturing`, loại bỏ hoàn toàn lỗi mất đồng bộ `Activated`/`Deactivated` khi click ra ngoài cửa sổ remote rồi quay lại.
   - Gọi `UpdateSystemKeyCapture()` ngay trong `OnPointerPressed` sau `Focus()` để dù trước đó focus đang ở `TextBox` (`PART_ChatInput` / `PART_SidebarSearch`) thì click vào màn hình remote là bắt phím `Win` lại ngay.
   - Đảm bảo ở `MultiRemoteWindow` chỉ đúng ô active/focused mới capture.
2. **`KioskDeployWindow.axaml.cs`:**
   - Cập nhật nhãn/chú thích khi ở chế độ Lubuntu: nêu rõ `Ẩn thanh panel LXQt` đồng thời tắt thanh chứa Start Menu (phím Windows không mở được menu khi panel đang ẩn).
3. **Kiểm thử & Build đóng gói:**
   - Bổ sung unit test (R16), chạy `dotnet test`, `.\build.bat`, và `.\build-all.bat -Release`.

---

## Danh sách bước
| Bước | Tên bước | Agent | Trạng thái | File |
|---|---|---|---|---|
| 1.1 | Sửa `WindowsSystemKeyHook`, `RemoteScreenControl`, `KioskDeployWindow` + Tests | Senior Developer | ✅ Hoàn thành | [STEP-1.1-fix-foreground-hook.md](steps/STEP-1.1-fix-foreground-hook.md) |
| 1.2 | Tech Lead Review, Regression Tests & `build-all.bat -Release` | Tech Lead | ✅ Hoàn thành | [STEP-1.2-review-and-publish.md](steps/STEP-1.2-review-and-publish.md) |
