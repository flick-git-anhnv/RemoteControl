---
step: 2.1
plan: ../PLAN-MASTER.md
agent: qa-engineer
status: todo
completed_at: —
deps: ["1.2"]
---

# STEP 2.1 — Kiểm chứng thực nghiệm `dotnet build --no-incremental` & `dotnet test` toàn Solution

## Input nhận
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md`
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-1.2-tech-lead-merge-review.md` (đọc mục `Handoff Payload`)

## Nhiệm vụ
Thực thi cổng kiểm định chất lượng thực nghiệm (Empirical QA Gate) trên nhánh `main` sau merge: chạy `dotnet build --no-incremental` và `dotnet test` cho toàn bộ Solution (bao gồm các project và test mới từ `origin/tamth`), thống kê số lượng warnings/errors/tests và xác nhận đạt 100% PASS trước khi cho phép DevOps phân nhánh và đẩy lên `origin`.

## Definition of Done
- [ ] Chạy `dotnet build --no-incremental` toàn Solution đạt `0 Error(s)` (ghi nhận chi tiết số lượng warnings nếu có).
- [ ] Chạy `dotnet test` toàn bộ test suites trong Solution đạt `100% Passed (0 Failed)` và đối chiếu số lượng test với `TEST-CATALOG.md`.
- [ ] Đảm bảo working tree sạch sau khi build/test (không phát sinh file rác untracked chưa nằm trong `.gitignore`).
- [ ] Ghi biên bản kết quả thực thi vào mục `Đã làm` + `Handoff Payload` để mở chốt chặn cho `DevOps Engineer` (Bước 3.1).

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
