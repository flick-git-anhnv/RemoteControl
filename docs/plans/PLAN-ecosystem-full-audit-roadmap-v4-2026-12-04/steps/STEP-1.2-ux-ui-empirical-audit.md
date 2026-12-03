---
step: 1.2
plan: ../PLAN-MASTER.md
agent: ux-ui-reflection
status: todo
completed_at:
deps: []
---

# STEP 1.2 — Khảo sát thực nghiệm toàn bộ UI/UX (CcuUI, KztekComponentAvalonia, ZcuAgent, KeyGen)

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- `_workspace/CONTEXT-HINTS.md`
- `code-graph/CODE-GRAPH.md` và `.gemini/commands/kztek-brand-info.md`
- Quy chuẩn bắt buộc đối chiếu: Rule R9, Rule R14 (3 quy chuẩn UI/UX), GEMINI.md §20.2 (mức độ áp dụng `KztekComponentAvalonia`) & §20.4 (tách nhỏ `UserControl`)

## Nhiệm vụ
Thực hiện kiểm toán và phản biện thực nghiệm UI/UX trên toàn bộ **21 cửa sổ/view** của `IPGS.RemoteControl.CcuUI`, bộ **35+ controls/tokens** trong `KztekComponentAvalonia`, trải nghiệm người dùng phía máy đích `ZcuAgent` (headless/desktop notification/tray) và công cụ `KeyGen` (hiện mới là CLI). Đo lường tỷ lệ sử dụng thực tế `KztekComponentAvalonia` so với raw Avalonia controls, đánh giá mức độ tuân thủ Rule R14 và chỉ ra toàn bộ điểm nghẽn trải nghiệm vận hành.

## Definition of Done
- [ ] Kiểm kê đầy đủ 21 file AXAML/code-behind trong `CcuUI/Views/`, lập bảng chấm điểm từng màn hình theo 4 trục phản biện UI/UX (Bố cục & Nhịp thị giác; Tỷ lệ dùng `KztekComponentAvalonia` vs ad-hoc styles; Tuân thủ Rule R14: căn giữa dọc `VerticalAlignment`/`VerticalContentAlignment`, phím tắt + tooltip cho thao tác lặp lại, cột `DataGrid` auto-size `*`; Cấu trúc tách nhỏ `UserControl` theo §20.4).
- [ ] Chụp/kiểm chứng giao diện thực nghiệm (qua Avalonia Headless hoặc chạy kiểm chứng UI) để có bằng chứng trực quan xác thực các ưu điểm và khuyết điểm UI/UX hiện hành.
- [ ] Đánh giá độc lập thư viện `KztekComponentAvalonia`: các control đã tốt, các lỗi tiềm ẩn về theme Light/Dark, corner clipping (G008, G020), và danh sách các control còn thiếu cần bổ sung cho ứng dụng điều khiển từ xa chuyên nghiệp (Docking/TabHost, SplitPane, TerminalView, TreeBreadcrumb, Toast/Notification Banner...).
- [ ] Phân tích khoảng trống UX trên `ZcuAgent` (thiếu On-Screen Security Banner khi đang có người điều khiển, thiếu khay hệ thống/trạng thái kết nối trên máy có màn hình) và `KeyGen` (chưa có GUI quản lý/cấp phát license).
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
