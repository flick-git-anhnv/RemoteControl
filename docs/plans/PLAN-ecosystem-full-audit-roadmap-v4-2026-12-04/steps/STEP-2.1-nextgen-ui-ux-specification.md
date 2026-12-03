---
step: 2.1
plan: ../PLAN-MASTER.md
agent: ui-ux-designer
status: todo
completed_at:
deps: ["1.2", "1.3"]
---

# STEP 2.1 — Thiết kế kiến trúc UI/UX nâng cấp toàn diện cho từng loại ứng dụng

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- Handoff Payload từ Bước `1.2` (`ux-ui-reflection` — kết quả kiểm toán thực nghiệm 21 cửa sổ `CcuUI`, `KztekComponentAvalonia`, Rule R14, §20.2, §20.4)
- Handoff Payload từ Bước `1.3` (`product-manager` — danh mục tính năng mới & hệ sinh thái 6 nhóm ứng dụng)
- Skill bắt buộc áp dụng: `.gemini/commands/kztek-brand-info.md` (Navy `#251C53`, Cam `#F05922`)

## Nhiệm vụ
Thiết kế đặc tả kiến trúc UI/UX thế hệ mới v4.0 chi tiết cho từng loại ứng dụng trong hệ sinh thái: đại tu `CcuUI` từ 21 cửa sổ rời rạc sang mô hình **Unified Workspace Shell** (Sidebar + Tabbed Multi-Session + Split/Dockable Tool Panes), nâng cấp thư viện `KztekComponentAvalonia`, thiết kế UX phía máy đích (`ZcuAgent` / `WinAgent` Security Overlay Banner & System Tray), thiết kế giao diện **KeyGen License Studio GUI**, và thiết kế giao diện **Web HTML5 Zero-Install Viewer**.

## Definition of Done
- [ ] Đặc tả hoàn chỉnh kiến trúc điều hướng (Information Architecture) và bố cục `CcuUI v4.0 Unified Workspace Shell`: quy hoạch toàn bộ 21 cửa sổ cũ về các phân khu hợp nhất + cấu trúc tách nhỏ thành các `UserControl` độc lập theo GEMINI.md §20.4.
- [ ] Lập bảng ánh xạ 100% thành phần giao diện sang `KztekComponentAvalonia` (bao gồm đặc tả API/Props/Theme Tokens Light & Dark cho các `Kz*` control mới cần xây thêm vào thư viện).
- [ ] Đảm bảo thiết kế thỏa mãn 100% **Rule R14**: quy tắc căn giữa dọc (`VerticalAlignment="Center"`, `VerticalContentAlignment="Center"`), bảng hệ thống phím tắt toàn cục & ngữ cảnh (Command Palette `Ctrl+K`, Session Tabs, Quick Actions + Tooltip), và quy chuẩn cột `DataGrid` co giãn `*`.
- [ ] Đặc tả chi tiết màn hình và luồng UX cho: (a) `ZcuAgent` / `WinAgent` (Floating Security Banner báo đang có người điều khiển, nút Ngắt khẩn cấp, Tray Status & Pairing Dialog); (b) `KeyGen License Studio GUI` (Quản lý khóa gốc, Hồ sơ khách hàng, Sinh/Gia hạn/Thu hồi License, Xuất file `.lic` / QR); (c) `Web HTML5 Viewer` nhúng CMS.
- [ ] Kết xuất các sơ đồ bố cục wireframe / user flow trực quan thành tệp ảnh `.png` sắc nét (Rule R15 — cấm dùng sơ đồ cây chữ ASCII hoặc Mermaid thô trong tài liệu).
- [ ] Điền đầy đủ `Đã làm`, `Artifact`, `Handoff Payload` vào file step này.

## Đã làm


## Artifact


## Quyết định quan trọng


## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo:
- watch_out:
- next_inputs:

## Commit
- Hash:
- Đã push:

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
