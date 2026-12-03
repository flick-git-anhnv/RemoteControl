---
step: 1.1
plan: ../PLAN-MASTER.md
agent: senior-developer
status: todo
completed_at:
deps: []
---

# STEP 1.1 — Kiểm toán sâu mã nguồn, kiến trúc, giao thức, hiệu năng & bảo mật STRIDE

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- `_workspace/CONTEXT-HINTS.md`
- `code-graph/CODE-GRAPH.md` và `.gemini/shared/GOTCHAS.md` (đọc TRƯỚC source files theo Rule R2)
- Skill bắt buộc áp dụng: `.gemini/commands/security-audit-stride.md`

## Nhiệm vụ
Thực hiện kiểm toán kỹ thuật chuyên sâu từ mã nguồn thực tế trên toàn bộ 5 project trong `IPGS.RemoteControl.sln` (`CcuUI`, `ZcuAgent`, `CcuClient`, `KztekComponentAvalonia`, `Tests`), công cụ `KeyGen` và các project/file phụ (`TestAva`, `TestDeploy`, `TestSsh`, `GenerateKeys.cs`, `check*.cs`, `test.cs`). Phân tích chi tiết **Ưu điểm & Nhược điểm kỹ thuật** theo từng ứng dụng về kiến trúc, giao thức TCP/TLS/SSH, quản lý bộ nhớ/luồng, hiệu năng streaming, độ phủ test và lỗ hổng bảo mật theo mô hình OWASP Top 10 + STRIDE.

## Definition of Done
- [ ] Đọc code thật (Rule R15 — cấm suy đoán), lập bảng phân tích Ưu điểm / Nhược điểm / Nợ kỹ thuật ( kèm trích dẫn chính xác `File:Line`) cho từng project: `CcuUI`, `ZcuAgent`, `CcuClient`, `KztekComponentAvalonia`, `KeyGen` và nhóm project phụ `Test*`.
- [ ] Hoàn thành kiểm toán bảo mật OWASP + STRIDE đầy đủ 6 trục (Spoofing, Tampering, Repudiation, Information Disclosure, Denial of Service, Elevation of Privilege) cho giao thức nhị phân, TLS TOFU/Pinning, Auth Token, SSH STDIN sudo, DPAPI `SecretProtector` trên Windows/Linux, và hệ thống `LicenseManagerService` / `KeyGen` (bao gồm rủi ro backdoor cứng `"ANHNV"` và `HardwareId`).
- [ ] Đánh giá giới hạn kiến trúc hiện tại (1-client lock trên `ZcuAgent`, khóa cứng X11 chưa hỗ trợ Wayland/DRM `kmsgrab` trên Rockchip RV1126/RV1126B, full-frame JPEG chưa có dirty-rect/H.264, lệch `TargetFramework` `.NET 8/9/10`, code-behind phình to trong `CcuUI`).
- [ ] Ghi kết quả kiểm toán kỹ thuật chi tiết vào tệp nháp làm việc của Phase 1 và điền đầy đủ mục `Đã làm`, `Artifact`, `Handoff Payload` vào file step này (KHÔNG tự ý sửa source code sản phẩm).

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
