# STEP 2.1 — Chụp ảnh UI mới & Biên soạn Hướng dẫn sử dụng v2.0 (DOCX)

**Agent:** Documentation Writer (L4)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. Kiểm tra toàn bộ ảnh hiện có trong `docs/user-manuals/screenshots/` và kết xuất (bằng Avalonia Headless test/runner hoặc script PNG) ảnh chụp thực tế cho các giao diện mới/đã thiết kế lại:
   - Màn hình chính (`ConnectionEntryWindow`) giao diện mới
   - Thêm/Sửa máy (`ComputerEditWindow`) + cảnh báo trùng IP
   - Thêm nhiều máy theo dải IP (`BulkAddComputersWindow` — bố cục cột trái không cuộn + 4 bước)
   - Remote nhiều máy (`MultiRemoteWindow` — chế độ Lưới Tự động + Thẻ Tab + Sidebar Danh sách máy bên phải)
   - Thiết lập Kiosk (`KioskDeployWindow` — Ubuntu GNOME, Lubuntu LXQt, Windows 10/11 + thông báo Reboot ngay/Để sau)
   - Quản lý file 2 ngăn (`DualPaneFileWindow`)
   - Sơ đồ kiến trúc tổng quan đa nền tảng (`.png` sắc nét: CCU Windows/Linux ↔ ZCU Ubuntu/Lubuntu, Windows Agent, ARM64 DRM Agent — thay thế mọi sơ đồ ASCII nếu còn sót trong bản cũ!).
2. Nâng cấp `docs/user-manuals/MANUAL-ccu-zcu-remote-control.md` lên **Phiên bản 2.0 (2026-12-02)**:
   - Bao phủ đầy đủ cách cài & chạy **CCU trên Windows x64** VÀ **CCU trên Linux x64** (`./run-ccu.sh`).
   - Bao phủ đầy đủ toàn bộ chức năng mới trên CCU và quy trình triển khai cho cả **3 dòng máy đích** (Linux Ubuntu/Lubuntu + tắt màn ảo `eDP-1`, Windows 10/11 + `KztekWinSetup`, Linux ARM64 DRM).
   - Tuân thủ tuyệt đối Rule R15 (0 khối Mermaid thô, 0 cây ASCII, 0 LaTeX thô, bảng biểu cột mô tả rộng rãi, ảnh kích thước chuẩn).
3. Xuất bản ra `docs/user-manuals/MANUAL-ccu-zcu-remote-control.docx` bằng `python scripts/md_to_docx_kztek.py docs/user-manuals/MANUAL-ccu-zcu-remote-control.md --no-pdf`.

## Handoff Log
- **Ngày hoàn thành:** 2026-12-03
- **Ảnh chụp Avalonia Headless mới kết xuất (`docs/user-manuals/screenshots/`):**
  - `connection-entry-v2.png` (`ConnectionEntryWindow`, 1280×800)
  - `computer-edit-duplicate-ip.png` (`ComputerEditWindow` + cảnh báo trùng IP, 580×580)
  - `bulk-add-computers-v2.png` (`BulkAddComputersWindow` 4 bước + cột trái không cuộn, 1320×820)
  - `multi-remote-v2-grid-sidebar.png` (`MultiRemoteWindow` Tự động + Sidebar Danh sách máy, 1440×860)
  - `multi-remote-v2-tab-sidebar.png` (`MultiRemoteWindow` Thẻ Tab + Sidebar, 1440×860)
  - `kiosk-deploy-ubuntu-v2.png`, `kiosk-deploy-lubuntu-v2.png`, `kiosk-deploy-windows-v2.png` (`KioskDeployWindow` 3 HĐH, 1040×860)
  - `dual-pane-file-v2.png` (`DualPaneFileWindow`, 1080×660)
  - `virtual-keyboard-v2.png` (`VirtualKeyboardWindow` + chế độ phím vật lý, 820×340)
- **Sơ đồ `.png` mới:** `architecture-overview-v2.png` (5.8"×3.8", 250 DPI, thay thế sơ đồ ASCII cũ).
- **Tài liệu đã cập nhật:** `docs/user-manuals/MANUAL-ccu-zcu-remote-control.md` lên **Phiên bản 2.0 (2026-12-03)** — 80 ảnh tham chiếu (0 thiếu), 0 vi phạm Rule R15 (0 Mermaid thô, 0 cây ASCII, 0 LaTeX thô, 0 "Futech").
- **File DOCX xuất bản:** `docs/user-manuals/MANUAL-ccu-zcu-remote-control.docx` (`5,654,569` bytes).
- **Ghi chú:** Hộp thoại xác nhận "Reboot ngay / Để sau" sau Deploy Kiosk và log console cài đặt trên thiết bị thật được mô tả chi tiết bằng lời (do chạy trong Avalonia Headless không có SSH target thật).
- **Chuyển tiếp:** Bước 2.2 — Documentation Reviewer thẩm định độc lập 5 trục.
