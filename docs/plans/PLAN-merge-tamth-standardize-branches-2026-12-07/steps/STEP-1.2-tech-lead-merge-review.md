---
step: 1.2
plan: ../PLAN-MASTER.md
agent: tech-lead
status: todo
completed_at: —
deps: ["1.1"]
---

# STEP 1.2 — Code & Merge Review (Two-Eyes Principle) sau hợp nhất `origin/tamth` vào `main`

## Input nhận
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md`
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-1.1-restore-gemini-and-merge-tamth.md` (đọc mục `Handoff Payload`)
- Merge commit trên nhánh `main`

## Nhiệm vụ
Thực hiện Code & Merge Review độc lập theo nguyên tắc Two-Eyes Principle đối với merge commit từ `origin/tamth`: kiểm tra cấu trúc file `.sln`, danh mục project mới (`ArmDrmAgent`, `WinAgent`), tính nhất quán của `.gitignore`, `.gemini/shared/GOTCHAS.md`, `TEST-CATALOG.md` và xác nhận không có bất kỳ tài liệu nào thuộc `docs/architecture/01..04_*` hoặc `docs/plans/*` bị ghi đè hay thất lạc.

## Definition of Done
- [ ] Đối soát `git diff` của merge commit với cả hai cha (`HEAD^1` là `main` cũ, `HEAD^2` là `origin/tamth`) để xác nhận không rớt bất kỳ file code hay tài liệu nào.
- [ ] Kiểm tra cấu trúc `IPGS.RemoteControl.sln`, `TargetFramework` và tham chiếu giữa các project cũ và mới (`ArmDrmAgent`, `WinAgent`).
- [ ] Đối chiếu `.gemini/shared/GOTCHAS.md` và `.gitignore` sau hợp nhất đảm bảo không che khuất file cần track và không lọt rác build (`bin/`, `obj/`).
- [ ] Đưa ra kết luận Review (`APPROVED` hoặc yêu cầu chỉnh sửa ngay nếu phát hiện sai sót) và ghi `Handoff Payload` cho `QA Engineer` (Bước 2.1).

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
- Đã push: Chưa.

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
