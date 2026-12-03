---
step: 3.2
plan: ../PLAN-MASTER.md
agent: engineering-manager
status: todo
completed_at:
deps: ["3.1"]
---

# STEP 3.2 — Thẩm định nguồn lực, quản trị rủi ro, chiến lược Zero-Regression & Quality Gates

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- Handoff Payload từ Bước `3.1` (`project-manager`)
- Bộ tài liệu `01_Full_System_Audit_Report_v3.8.md`, `02_Architecture_And_UIUX_Blueprint_v4.0.md`, `03_Master_Execution_Roadmap_v4.0.md`

## Nhiệm vụ
Thực hiện phản biện và thẩm định cấp Quản lý Kỹ thuật (Two-Eyes Principle) đối với toàn bộ Master Execution Roadmap v4.0: cân đối phân bổ nhân sự theo từng chuyên môn (.NET Avalonia UI, Linux Embedded C/PInvoke, Network/Security, Web/Backend), thiết lập chiến lược chuyển đổi không gây gián đoạn các thiết bị ZCU đang chạy ngoài hiện trường (Zero-Regression Migration), quản trị rủi ro kỹ thuật và áp đặt các cổng chất lượng bắt buộc (Quality Gates).

## Definition of Done
- [ ] Rà soát tính khả thi về ước lượng effort, thứ tự ưu tiên và đường găng (Critical Path) trong `03_Master_Execution_Roadmap_v4.0.md`; hiệu chỉnh trực tiếp nếu có xung đột tài nguyên hoặc thiếu bước chuyển tiếp.
- [ ] Bổ sung vào `03_Master_Execution_Roadmap_v4.0.md` chương **Phân bổ Nguồn lực, Quản trị Rủi ro Kỹ thuật & Chiến lược Di chuyển An toàn**:
  - Phương án tương thích ngược giữa `CcuUI v4.0` và hàng loạt `ZcuAgent v3.x` đã cài đặt tại các bãi xe/tủ iLocker thực tế.
  - Chiến lược kiểm thử tự động mở rộng từ 117 unit tests hiện tại sang Avalonia Headless UI Tests, Protocol Fuzzing Tests, Hardware-in-the-loop Tests (Rockchip RV1126/RV1126B + Ubuntu x64 + Windows).
  - Bảng Rủi ro Kỹ thuật & Biện pháp giảm thiểu (Risk Register) + Hệ thống Quality Gates (`verify-pr`, `security-audit-stride`, `UX-UI Reflection`, `Document Quality Gate` 17 tài liệu SDLC R13/R15).
- [ ] Ghi nhận biên bản thẩm định của Engineering Manager và điền đầy đủ `Đã làm`, `Artifact`, `Handoff Payload` vào file step này để trình CTO phê duyệt.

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
