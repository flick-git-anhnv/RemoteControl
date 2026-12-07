---
step: 3.1
plan: ../PLAN-MASTER.md
agent: devops-engineer
status: todo
completed_at: —
deps: ["2.1"]
---

# STEP 3.1 — Gắn tag lưu vết `archive/*`, quy hoạch bộ nhánh chuẩn & đồng bộ Local + Remote `origin`

## Input nhận
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md`
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-2.1-qa-build-and-test-verification.md` (đọc mục `Handoff Payload` xác nhận 100% PASS)

## Nhiệm vụ
Thực thi quy hoạch và chuẩn hóa toàn bộ hệ thống nhánh Git ở cả Local và Remote `origin` theo nguyên tắc Zero-Data-Loss:
1. Gắn đầy đủ tag lưu vết `archive/<branch-name>` trỏ tới commit cuối của từng nhánh cũ trước khi xóa và push toàn bộ tags `archive/*` lên `origin`.
2. Đẩy nhánh `main` (đã merge & pass QA), tạo/cập nhật đồng bộ `staging` và `develop` từ `main` chuẩn mới, đồng thời chuyển nhánh `wayland` thành `feat/wayland`.
3. Xóa các nhánh cũ lộn xộn (`Lubuntu`, `feature/remote-improve-rustdesk`, `improve-v1-remaining`, `research/rustdesk-2026-09-29`, `feat/to-do-app`, `tamth`, `wayland`) ở cả Local và Remote `origin`.

## Definition of Done
- [ ] Tạo và push thành công toàn bộ tags `archive/*` lên `origin` cho tất cả các nhánh sắp xóa (xác nhận tag đã tồn tại trên `origin` trước khi chạy bất kỳ lệnh xóa nhánh nào).
- [ ] Khởi tạo và push đồng bộ bộ 4 nhánh chuẩn lên `origin`: `main`, `staging`, `develop`, `feat/wayland`.
- [ ] Xóa sạch các nhánh cũ (`Lubuntu`, `feature/remote-improve-rustdesk`, `improve-v1-remaining`, `research/rustdesk-2026-09-29`, `feat/to-do-app`, `tamth`, `wayland`) ở cả Local lẫn `origin`, chạy `git fetch --prune origin`.
- [ ] Ghi lại bảng ánh xạ `Nhánh cũ → Commit SHA → Archive Tag` vào file step và bàn giao `Handoff Payload` cho `DevOps Lead` (Bước 3.2).

## Đã làm
_(Chờ thực hiện)_

## Artifact
_(Chờ thực hiện)_

## Quyết định quan trọng
_(Chờ thực hiện)_

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: _(Chờ điền)_
- watch_out: _(Chờ điền)_
- next_inputs: _(Chờ điền)_

## Commit
- Hash: —
- Đã push: —

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
