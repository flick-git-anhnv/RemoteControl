# PLAN-MASTER — Build gói CCU Linux (`linux-x64`) & Biên soạn Hướng dẫn sử dụng v2.0 (DOCX)

**Ngày tạo:** 2026-12-02  
**Workflow:** WF-DEVOPS + WF-DOCS  
**Trạng thái:** ✅ Hoàn thành

---

## Mục tiêu
1. **Build bản CCU đối với Linux (`linux-x64`):**
   - Kiểm tra tương thích đường dẫn `Resources` đa nền tảng (`Path.Combine`, không phụ thuộc `\`) trong `CcuUI` & `CcuClient`.
   - Nâng cấp `build-all.ps1` để khi chạy `-Release` tự động đóng gói cả **CCU Windows (`win-x64`)** lẫn **CCU Linux (`linux-x64`, self-contained + kèm `run-ccu.sh` LF-only + nhúng đủ 3 Agent & bộ scripts)** tại `IPGS.RemoteControl.CcuUI\bin\publish\linux-x64`, có bước kiểm tra gói tự động tương đương `win-x64`.
   - Cập nhật `docs/devops/BAN-GIAO.md` (+ xuất `BAN-GIAO.docx`).
2. **Biên soạn & xuất bản Hướng dẫn sử dụng đầy đủ ra `.docx` (`MANUAL-ccu-zcu-remote-control.docx`):**
   - Chụp mới bộ ảnh giao diện Avalonia mới nhất (Màn hình chính mới, Thêm/Sửa máy, Thêm nhiều máy dải IP không cuộn, Remote nhiều máy mới có Sidebar + Auto-Grid + Tab, Thiết lập Kiosk 3 HĐH Ubuntu/Lubuntu/Windows, Quản lý file 2 ngăn) và vẽ sơ đồ tổng quan `.png`.
   - Cập nhật toàn diện `docs/user-manuals/MANUAL-ccu-zcu-remote-control.md` lên **Phiên bản 2.0 (2026-12-02)** bao phủ cả **CCU Windows & CCU Linux** cùng **3 nhóm máy đích (Ubuntu/Lubuntu, Windows 10/11, ARM64 DRM)**.
   - Xuất bản `docs/user-manuals/MANUAL-ccu-zcu-remote-control.docx` chuẩn Kztek và thẩm định độc lập 5 trục (Documentation Reviewer).

---

## Danh sách bước
| Bước | Tên bước | Agent | Trạng thái | File |
|---|---|---|---|---|
| 1.1 | Kiểm tra tương thích Linux CCU, nâng cấp `build-all.ps1` & build `linux-x64` | Senior Developer + Tech Lead | ✅ Hoan thanh | [STEP-1.1-build-linux-ccu.md](steps/STEP-1.1-build-linux-ccu.md) |
| 2.1 | Chụp ảnh UI mới, vẽ sơ đồ `.png` & biên soạn User Manual v2.0 + xuất DOCX | Documentation Writer | ✅ Hoàn thành | [STEP-2.1-write-user-manual-v2.md](steps/STEP-2.1-write-user-manual-v2.md) |
| 2.2 | Thẩm định độc lập 5 trục (DOC-REVIEW) & kiểm định file `.docx` | Documentation Reviewer | ✅ Hoàn thành | [STEP-2.2-review-user-manual-docx.md](steps/STEP-2.2-review-user-manual-docx.md) |
