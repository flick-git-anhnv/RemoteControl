---
step: 3.1
plan: ../PLAN-MASTER.md
agent: project-manager
status: todo
completed_at:
deps: ["2.1", "2.2"]
---

# STEP 3.1 — Lập Master Execution Plan & Roadmap chi tiết cho từng loại ứng dụng

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- Handoff Payload từ Bước `2.1` (`ui-ux-designer`) và Bước `2.2` (`tech-lead`)
- Hai tài liệu đầu vào: `docs/architecture/01_Full_System_Audit_Report_v3.8.md` và `docs/architecture/02_Architecture_And_UIUX_Blueprint_v4.0.md`

## Nhiệm vụ
Xây dựng **Kế hoạch Thực thi Tổng thể & Lộ trình Phát triển Chi tiết (`03_Master_Execution_Roadmap_v4.0.md`)** tách bạch rõ ràng cho **từng loại ứng dụng** trong cả 6 nhóm. Chuyển hóa toàn bộ thiết kế kiến trúc, tính năng mới và đại tu UI/UX thành các Giai đoạn (Releases/Milestones), Sprints, Epics, Work Packages và Tasks cụ thể có thể bắt tay vào triển khai ngay khi User duyệt.

## Definition of Done
- [ ] Biên soạn `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` với lộ trình chi tiết **tách riêng cho từng loại ứng dụng**:
  1. Roadmap cho `IPGS.RemoteControl.CcuUI` (Tính năng, Đại tu UI Unified Shell, Chuẩn hóa UX/Hotkeys/R14, Tách `UserControl`).
  2. Roadmap cho `IPGS.RemoteControl.ZcuAgent` & biến thể Linux ARM64 DRM/Wayland (Tính năng, Security Banner/Tray UI, Hiệu năng & Độ bền).
  3. Roadmap cho `IPGS.RemoteControl.CcuClient` (Protocol v2 SDK, Multi-channel, Cross-platform Secret Store, Test Suite).
  4. Roadmap cho `KztekComponentAvalonia` (Chuẩn hóa Theme/Tokens, Fix lỗi hiển thị góc bo, Bổ sung bộ Controls chuyên dụng mới).
  5. Roadmap cho `KeyGen License Studio` & Hệ thống Bản quyền v2 (Xóa backdoor khẩn cấp, Thiết kế GUI Studio, Quota/Hardware-bound/Activation).
  6. Roadmap cho Nhóm Ứng dụng Mở rộng v4.0 (`WinAgent`, `RelayServer`, `Web HTML5 Viewer`, Multi-Viewer & Audit Vault, Fleet Auto-Updater).
- [ ] Mỗi Epic/Task đều ghi rõ: Mã định danh, Hạng mục (Tính năng / UI / UX / Kiến trúc / Bảo mật), Ước lượng nỗ lực (Story Points / Man-days), Phụ thuộc (Dependencies), Tiêu chí nghiệm thu (DoD) và phân loại theo Ma trận Ưu tiên (**Quick-Wins ngắn hạn** vs **Core Foundation trung hạn** vs **Strategic Expansion dài hạn**).
- [ ] Kèm biểu đồ lộ trình triển khai / phụ thuộc trực quan xuất ra ảnh `.png` (Rule R15 — không dùng sơ đồ chữ ASCII/Mermaid thô, không LaTeX).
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
