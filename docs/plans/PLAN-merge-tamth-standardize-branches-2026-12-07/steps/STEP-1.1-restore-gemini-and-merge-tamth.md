---
step: 1.1
plan: ../PLAN-MASTER.md
agent: senior-developer
status: todo
completed_at: —
deps: []
---

# STEP 1.1 — Khôi phục `.gemini`, rà soát 17 commits của `origin/tamth` & thực hiện `git merge --no-ff` vào `main`

## Input nhận
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md`
- `_workspace/CONTEXT-HINTS.md`
- `.gemini/shared/CORE.md` và `.gemini/shared/GOTCHAS.md`

## Nhiệm vụ
Xác nhận thư mục `.gemini` thật trên Git tree hoạt động nguyên vẹn (không còn Junction đứt đích), rà soát chi tiết toàn bộ 17 commits (`504 files changed`) của `origin/tamth` (`b96a208`) từ merge-base `38b3796`, thực hiện `git merge origin/tamth --no-ff` vào nhánh `main` và giải quyết xung đột tại `.gitignore` sao cho bảo toàn 100% mã nguồn mới của `origin/tamth` cùng toàn bộ tài liệu kiến trúc/plans trên `main`.

## Definition of Done
- [ ] Xác minh `.gemini` là thư mục thật từ Git tree và không phát sinh diff bất thường trong `git status`.
- [ ] Rà soát đầy đủ danh sách 17 commits của `origin/tamth` (`38b3796..origin/tamth`) và đối chiếu với 9 commits tài liệu trên `main` (`38b3796..HEAD`).
- [ ] Thực thi `git merge origin/tamth --no-ff`, hợp nhất sạch `.gitignore` (và bất kỳ xung đột phát sinh nào nếu có), tạo merge commit hoàn chỉnh trên `main` cục bộ (CHƯA push trước khi qua QA Gate ở Bước 2.1).
- [ ] Kiểm tra sơ bộ cây thư mục sau merge: đầy đủ `ArmDrmAgent`, `WinAgent`, `TEST-CATALOG.md`, `docs/architecture/01..04_*` và `docs/plans/*`.
- [ ] Cập nhật mục `Đã làm`, `Artifact`, `Handoff Payload` trong file step này và cập nhật dòng trạng thái `1.1` trong `PLAN-MASTER.md`.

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
- Đã push: Chưa (chờ QA Gate Bước 2.1 và DevOps Bước 3.1).

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
