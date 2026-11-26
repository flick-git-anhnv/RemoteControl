# PLAN-MASTER — Thiết kế lại & nâng cấp giao diện Remote nhiều máy (MultiRemoteWindow)

**Ngày tạo:** 2026-11-19  
**Workflow:** WF-FEATURE (UI/UX Redesign + Behavior Upgrade)  
**Trạng thái:** ✅ Hoàn thành  
**Đã duyệt thiết kế:** User đã duyệt bản vẽ tương tác `multi-remote-redesign-preview.html` ("oke, tiến hành đi").

---

## Mục tiêu
1. **Bắt buộc chọn thiết bị** khi bấm **Remote nhiều máy** trong `ConnectionEntryWindow` — nếu không tick máy nào thì **không mở** `MultiRemoteWindow` và hiển thị thông báo yêu cầu chọn ít nhất 1 thiết bị.
2. **Mở toàn màn hình (`WindowState="Maximized"`)** khi mở `MultiRemoteWindow`, kèm nút + phím tắt **`F11`** bật/tắt Fullscreen không viền.
3. **Auto-Layout & Cân đối kích thước ô/tab**:
   - Thêm chế độ **Tự động** (`1→1×1`, `2→1×2`, `3–4→2×2`, `5–6→2×3`, `7–9→3×3`), giữ tỷ lệ chuẩn căn giữa, không bị dạt 1 góc.
   - Nâng cấp **Thẻ Tab** (chấm trạng thái live, nút đóng `✕` trên từng tab) và **Cell Header** (FPS/Ping HUD, nút `⛶ Phóng to sang Tab`, nút `↻ Thử lại`, viền sáng ô đang focus).
4. **Sidebar Danh sách máy bên phải (có thể ẩn/hiện):**
   - Hiển thị toàn bộ máy trong `ComputerProfileStore` với 4 trạng thái rõ ràng: **Đang remote**, **Đang kết nối**, **Mất kết nối**, **Chưa remote**.
   - Hỗ trợ tìm kiếm tên/IP, lọc trạng thái (`Tất cả | Đang remote | Chưa remote`), và thao tác 1 click (`▶ Remote`, `■ Ngắt`, `↻ Thử lại`, click card để focus).

---

## Danh sách bước (Steps)

| Bước | Tên bước | Agent | Trạng thái | File chi tiết |
|---|---|---|---|---|
| 1.1 | Code nâng cấp `ConnectionEntryWindow` & `MultiRemoteWindow` | Senior Developer | ✅ Hoàn thành | [STEP-1.1-implement-multi-remote-ui.md](steps/STEP-1.1-implement-multi-remote-ui.md) |
| 1.2 | Code Review, kiểm tra R16 & Build/Test verification | Tech Lead | ✅ Hoàn thành | [STEP-1.2-review-and-tests.md](steps/STEP-1.2-review-and-tests.md) |
| 1.3 | UX-UI Reflection + QA Verify + Cập nhật CODE-GRAPH | UX-UI Reflection / QA Engineer | ✅ Hoàn thành | [STEP-1.3-ux-qa-and-docs.md](steps/STEP-1.3-ux-qa-and-docs.md) |
