# PLAN-MASTER — Nhận diện cấu hình Kiosk hiện có (Diff-only Deploy), sửa Panel & Focus phím Win

**Ngày tạo:** 2026-11-26  
**Workflow:** WF-FEATURE / WF-BUGFIX  
**Trạng thái:** ✅ Hoàn thành

---

## Mục tiêu
1. **Nhận diện chính xác cấu hình đã có trên máy đích & chỉ deploy phần thay đổi (Diff-only Deploy):**
   - Probe trạng thái thật của các tùy chọn Kiosk (Lubuntu / Ubuntu GNOME / Windows) ngay khi mở `KioskDeployWindow` và tự động tick/bỏ tick đúng thực tế.
   - Lưu snapshot trạng thái ban đầu; khi bấm Deploy chỉ chạy những mục có thay đổi (truyền skip-mask hoặc chỉ gọi script cần thiết), bỏ qua toàn bộ nếu không có gì thay đổi, và chỉ hỏi **Reboot ngay / Để sau** khi có thay đổi cần reboot.
2. **Đảm bảo thanh ngang dưới cùng (`lxqt-panel`) hoạt động chính xác 2 chiều:**
   - Kiểm tra & củng cố `1-install-software.sh` (ẩn ngay khi tick, bật lại chắc chắn trong `systemd-run --user --scope` khi bỏ tick, tôn trọng `Hidden=true` trong `ZcuAgent`).
3. **Sửa lỗi phím `Win` lọt sang CCU khi `Alt+Tab` vào `MultiRemoteWindow`:**
   - `MultiRemoteWindow` tự động `Focus()` vào `RemoteScreenControl` đang chọn khi `Activated` (VD `Alt+Tab` quay lại cửa sổ), khi đổi tab, và khi `FocusSession(...)` (nếu không đang gõ `TextBox`), để `WindowsSystemKeyHook.IsCapturing` luôn hoạt động ngay.

---

## Danh sách bước
| Bước | Tên bước | Agent | Trạng thái | File |
|---|---|---|---|---|
| 1.1 | Implement Probe State + Diff-only Deploy + MultiRemote Focus + Panel polish | Senior Developer | ✅ Hoàn thành | [STEP-1.1-diff-deploy-and-focus.md](steps/STEP-1.1-diff-deploy-and-focus.md) |
| 1.2 | Tech Lead Review, Unit Tests (R16) & Build/Publish (`build-all.bat -Release`) | Tech Lead | ✅ Hoàn thành | [STEP-1.2-review-test-and-publish.md](steps/STEP-1.2-review-test-and-publish.md) |
