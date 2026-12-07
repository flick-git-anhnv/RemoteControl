---
task: merge-tamth-standardize-branches
created: 2026-12-07
updated: 2026-12-07
status: active
workflow: WF-DEVOPS + WF-REVIEW-STD
priority: P1
---

# PLAN MASTER: Hợp Nhất Nhánh `origin/tamth` Vào `main`, Kiểm Chứng Toàn Solution & Chuẩn Hóa Hệ Thống Nhánh Git

> File này CHỈ chứa tổng quan + trạng thái. Chi tiết từng bước (mô tả đầy đủ, Handoff Log, artifact chi tiết) nằm ở `steps/STEP-[N.M]-[tên].md` tương ứng — xem cột "Step file" bên dưới.

## Mô tả
Thực hiện hợp nhất an toàn toàn bộ 17 commits phát triển từ `origin/tamth` (`b96a208`, `504 files changed`: `ArmDrmAgent`, `WinAgent`, multi-client broadcast, multi-remote redesign, dual-pane file v2, Windows/Linux kiosk deploy, `SshClientFactory`, `TEST-CATALOG.md`...) vào nhánh `main` (`3aecef8`, có 9 commits tài liệu kiến trúc & master roadmap v4.0 từ merge-base `38b3796`). Khôi phục và duy trì thư mục `.gemini` thật từ Git tree, giải quyết xung đột duy nhất tại `.gitignore` bảo toàn 100% mã nguồn `tamth` + tài liệu `main`, chạy chốt chặn build/test toàn Solution, sau đó lưu vết tag `archive/*` và quy hoạch lại toàn bộ nhánh Local & Remote `origin` theo chuẩn Git (`main`, `staging`, `develop`, `feat/wayland`).

## Nguồn yêu cầu
- **Yêu cầu gốc:** Hợp nhất toàn bộ code từ `origin/tamth` vào `main`, kiểm chứng build/test và dọn dẹp, chuẩn hóa lại hệ thống nhánh Git Local & Remote.
- **Workflow:** `WF-DEVOPS + WF-REVIEW-STD`
- **Agent chain:** `Senior Developer` → `Tech Lead` → `QA Engineer` → `DevOps Engineer` → `DevOps Lead`

## Phases & Steps

> **Session isolation (GEMINI.md §16.5):** Mỗi bước ⬜/🔄 PHẢI chạy tách session — LOCAL dùng `Agent` subagent, WEB dùng `RemoteTrigger`. Agent tự tạo/cập nhật step file riêng, rồi cập nhật đúng 1 dòng status ở bảng dưới đây.

### Phase 1: Khôi phục `.gemini`, Hợp nhất `origin/tamth` vào `main` & Code/Merge Review
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1.1 | Kiểm tra thư mục `.gemini` thật từ Git tree; rà soát chi tiết 17 commits của `origin/tamth`; chạy `git merge origin/tamth --no-ff` vào `main` và hợp nhất `.gitignore` bảo toàn 100% code `tamth` + tài liệu `main` | senior-developer | ✅ | `steps/STEP-1.1-restore-gemini-and-merge-tamth.md` | 2026-12-07 14:52 |
| 1.2 | Code & Merge Review (Two-Eyes Principle): đối chiếu `.sln`, cấu trúc các project mới (`ArmDrmAgent`, `WinAgent`), `.gemini/shared/GOTCHAS.md` và độ toàn vẹn của bộ tài liệu kiến trúc `docs/architecture/01..04_*` | tech-lead | ✅ | `steps/STEP-1.2-tech-lead-merge-review.md` | 2026-12-07 14:56 |

### Phase 2: Kiểm Chứng Thực Nghiệm Build & Unit/Integration Tests (Quality Gate)
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 2.1 | Thực thi kiểm chứng `dotnet build --no-incremental` và `dotnet test` trên toàn bộ Solution sau merge — chốt chặn bắt buộc 100% PASS trước khi phân nhánh & push lên `origin` | qa-engineer | 🛑 | `steps/STEP-2.1-qa-build-and-test-verification.md` | 2026-12-07 15:05 (BLOCKED) |

### Phase 3: Lưu Vết Archive Tags, Quy Hoạch Bộ Nhánh Chuẩn & Nghiệm Thu Remote
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 3.1 | Gắn tag lưu vết `archive/*` cho toàn bộ nhánh cũ trước khi xóa; khởi tạo đồng bộ `main` + `staging` + `develop` và chuyển `wayland` → `feat/wayland`; xóa các nhánh cũ (`Lubuntu`, `feature/remote-improve-rustdesk`, `improve-v1-remaining`, `research/rustdesk-2026-09-29`, `feat/to-do-app`, `tamth`, `wayland`) ở cả Local & `origin`; push đầy đủ bộ branch chuẩn & `archive/*` tags lên `origin` | devops-engineer | ⬜ | `steps/STEP-3.1-archive-tags-and-branch-standardization.md` | — |
| 3.2 | Đối soát độc lập cấu trúc nhánh & tags giữa Local và GitHub Remote (`git ls-remote`), xác nhận trạng thái đồng bộ sạch 100% và ký nghiệm thu | devops-lead | ⬜ | `steps/STEP-3.2-devops-lead-remote-audit-signoff.md` | — |

## Artifacts dự kiến (tổng)
- [ ] `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md` (+ `.docx`) và bộ 5 tệp `steps/STEP-*.md`
- [x] Merge commit `--no-ff` (`29ec333`) hợp nhất `origin/tamth` (`b96a208`) vào `main` kèm `.gitignore` đã hợp nhất sạch và thư mục `.gemini` thật từ Git tree
- [ ] Kết quả thực thi `dotnet build --no-incremental` & `dotnet test` PASS 100% toàn Solution (bao gồm `ArmDrmAgent`, `WinAgent` và toàn bộ test suites)
- [ ] Bộ tags lưu vết `archive/*` trên `origin` cho toàn bộ nhánh lịch sử trước khi dọn dẹp
- [ ] Cấu trúc 4 nhánh chuẩn sạch trên cả Local & `origin`: `main`, `staging`, `develop`, `feat/wayland` (kèm biên bản đối soát `git ls-remote`)

## Blockers
- **🛑 Bước 2.1 BLOCKED bởi QA Engineer (Rule R5 — `BUG-001`):** Build toàn Solution (7 projects) đạt `0 Error(s)` ở cả `Debug --no-incremental` (`32.57 s`) và `Release --no-incremental` (`40.53 s`), nhưng bộ kiểm thử hồi quy `Status!=KnownDefect` trượt **2/1.206 ca** (`1.168 Passed, 2 Failed, 36 Skipped`) tại cụm `C12-Lubuntu` (`LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly` và `BundledScripts_AreIdenticalToSourceScripts`). Nguyên nhân gốc: blob SHA-1 trong `HEAD` khớp 100% (`i/lf`), nhưng `.gitattributes` mới chỉ có `scripts/linux-kiosk/*.sh text eol=lf` (thiếu `lubuntu-kiosk/*.sh` và `IPGS.RemoteControl.CcuUI/Resources/scripts/**`) làm Git Windows (`core.autocrlf=true`) checkout ra `w/crlf`. Cần `Senior Developer` bổ sung `.gitattributes` + đồng bộ EOL working tree → `Tech Lead` review → `QA Engineer` chạy lại Bước 2.1 đạt `0 Failed` trước khi sang Bước 3.1. Chi tiết: `docs/bugs/BUG-001-merge-crlf-script-packaging-2026-12-07.md`.

## Quyết định / Ghi chú tổng
- **Xử lý an toàn Junction `.gemini`:** Đã dùng `cmd /c rmdir .gemini` để tháo điểm nối Junction trên Windows mà không đụng chạm dữ liệu đích và chạy `git checkout HEAD -- .gemini` để khôi phục hoàn chỉnh thư mục `.gemini` thật từ Git tree; Bước 1.1 tiếp tục giám sát đảm bảo `.gemini` nguyên vẹn xuyên suốt quá trình merge.
- **Bảo toàn tuyệt đối 2 luồng lịch sử (`--no-ff`):** Giữ nguyên toàn bộ 9 commits tài liệu trên `main` (`docs/architecture/01..04_*` & `PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04`) và 17 commits code/tính năng từ `origin/tamth`; không rebase hay force-push `main`.
- **An toàn dữ liệu nhánh cũ Zero-Data-Loss:** Mọi nhánh bị xóa (`Lubuntu`, `feature/remote-improve-rustdesk`, `improve-v1-remaining`, `research/rustdesk-2026-09-29`, `feat/to-do-app`, `tamth`, `wayland`) đều phải được gắn tag `archive/<tên-nhánh>` và push tag lên `origin` thành công trước khi chạy lệnh xóa nhánh.

## Lịch sử cập nhật
| Ngày | Cập nhật | Agent |
|------|----------|-------|
| 2026-12-07 | Khởi tạo và kích hoạt (`status: active`) PLAN-MASTER sau khi User xác nhận "ok", tháo Junction `.gemini` đứt đích và khôi phục `.gemini` thật từ Git tree | task-planner |
| 2026-12-07 | Hoàn thành Bước 1.1: rà soát 17 commits `origin/tamth`, thực thi `git merge origin/tamth --no-ff` (`29ec333`), hợp nhất Union Preserve `.gitignore`, xác nhận đủ 7 projects (`dotnet build` 0 lỗi) + bảo toàn 100% tài liệu `docs/architecture/01..04_*` | senior-developer |
| 2026-12-07 | Hoàn thành Bước 1.2: Two-Eyes Merge Review cấp phán quyết `APPROVED` cho Merge Commit `29ec333` (0 lệch code `origin/tamth`, bảo toàn 100% 27 tệp `docs/architecture/*` & 7 projects `.sln`), bàn giao chỉ dẫn Quality Gate cho QA Engineer | tech-lead |
| 2026-12-07 | Thực thi Bước 2.1 (Empirical QA Gate): Build `Debug` & `Release` `--no-incremental` đạt `0 Error(s)` (7/7 projects), nhưng Regression `Status!=KnownDefect` phát hiện `2 Failed / 1.206 Total` (`C12-Lubuntu` lệch CRLF do thiếu rule `.gitattributes` dưới `core.autocrlf=true`) → lập `BUG-001` và kích hoạt **BLOCK (Rule R5)** trước Bước 3.1 | qa-engineer |

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
**Cách đọc nhanh:** đọc MASTER trước → nếu cần chi tiết bước cụ thể mới mở step file tương ứng.
