---
step: 3.2
plan: ../PLAN-MASTER.md
agent: devops-lead
status: todo
completed_at: —
deps: ["3.1"]
---

# STEP 3.2 — Đối soát độc lập cấu trúc nhánh Local & GitHub Remote (`git ls-remote`) và ký nghiệm thu

## Input nhận
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md`
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-3.1-archive-tags-and-branch-standardization.md` (đọc mục `Handoff Payload`)

## Nhiệm vụ
Thực hiện kiểm toán độc lập (Two-Eyes Principle) trạng thái cuối cùng của kho lưu trữ Git ở cả Local và GitHub Remote (`git ls-remote --heads --tags origin`, `git branch -vv`, `git status`), xác nhận 4 nhánh chuẩn đồng bộ tuyệt đối, toàn bộ `archive/*` tags an toàn, working tree sạch 100%, biên dịch lại `PLAN-MASTER.docx` và đóng kế hoạch (`status: done`).

## Definition of Done
- [ ] Kiểm tra độc lập bằng `git ls-remote --heads origin` xác nhận trên Remote CHỈ còn đúng 4 nhánh chuẩn (`main`, `staging`, `develop`, `feat/wayland`) với commit SHA khớp kỳ vọng.
- [ ] Kiểm tra độc lập bằng `git ls-remote --tags origin` xác nhận đầy đủ toàn bộ `archive/*` tags lưu vết không thiếu nhánh cũ nào.
- [ ] Kiểm tra Local (`git branch -a`, `git status`) sạch 100%, đang đứng tại `main` tracking `origin/main`.
- [ ] Cập nhật `PLAN-MASTER.md` sang `status: done`, xuất bản lại `PLAN-MASTER.docx` theo Rule R1, commit và đồng bộ hoàn tất.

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
