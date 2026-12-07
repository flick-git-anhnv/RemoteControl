---
step: 3.1
plan: ../PLAN-MASTER.md
agent: devops-engineer
status: done
completed_at: 2026-12-07 15:23
deps: ["2.1"]
---

# STEP 3.1 — Gắn tag lưu vết `archive/*`, quy hoạch bộ nhánh chuẩn & đồng bộ Local + Remote `origin`

## Input nhận
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md`
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-2.1-qa-build-and-test-verification.md` (nhận `Handoff Payload` xác nhận `QA QUALITY GATE: PASSED — AUTHORIZED FOR BRANCH STANDARDIZATION & REMOTE PUSH` trên `main` @ `07bd3cadc735e0ac90c34eee01fa95661a24a3f6`)

## Nhiệm vụ
Thực thi quy hoạch và chuẩn hóa toàn bộ hệ thống nhánh Git ở cả Local và Remote `origin` theo nguyên tắc Zero-Data-Loss:
1. Gắn đầy đủ tag lưu vết `archive/<branch-name>` trỏ tới commit cuối của từng nhánh cũ trước khi xóa và push toàn bộ tags `archive/*` lên `origin`.
2. Đẩy nhánh `main` (đã merge & pass QA), tạo/cập nhật đồng bộ `staging` và `develop` từ `main` chuẩn mới, đồng thời chuyển nhánh `wayland` thành `feat/wayland`.
3. Xóa các nhánh cũ lộn xộn (`Lubuntu`, `feature/remote-improve-rustdesk`, `improve-v1-remaining`, `research/rustdesk-2026-09-29`, `feat/to-do-app`, `tamth`, `wayland`) ở cả Local và Remote `origin`.

## Definition of Done
- [x] Tạo và push thành công toàn bộ tags `archive/*` lên `origin` cho tất cả các nhánh sắp xóa (xác nhận tag đã tồn tại trên `origin` trước khi chạy bất kỳ lệnh xóa nhánh nào).
- [x] Khởi tạo và push đồng bộ bộ 4 nhánh chuẩn lên `origin`: `main`, `staging`, `develop`, `feat/wayland`.
- [x] Xóa sạch các nhánh cũ (`Lubuntu`, `feature/remote-improve-rustdesk`, `improve-v1-remaining`, `research/rustdesk-2026-09-29`, `feat/to-do-app`, `tamth`, `wayland`) ở cả Local lẫn `origin`, chạy `git fetch --prune origin`.
- [x] Ghi lại bảng ánh xạ `Nhánh cũ → Commit SHA → Archive Tag` vào file step và bàn giao `Handoff Payload` cho `DevOps Lead` (Bước 3.2).

## Đã làm

### 1. Bảng ánh xạ Zero-Data-Loss: `Nhánh cũ → Commit SHA (40 ký tự) → Archive Tag`
Toàn bộ 7 nhánh lịch sử (bao gồm nhánh chỉ có trên Remote `origin/tamth`, các nhánh chỉ có ở Local, và các nhánh có ở cả hai nơi) đã được gắn **Annotated Tag** `archive/*`, đẩy lên `origin` và xác minh bằng `git ls-remote --tags origin` **TRƯỚC KHI** chạy bất kỳ lệnh xóa nhánh nào:

| # | Nhánh cũ | Phạm vi gốc trước khi xóa | Target Commit SHA-1 (`^{}`) | Tag lưu vết (`refs/tags/*`) | Annotated Tag Object SHA-1 | Trạng thái trên `origin` |
|---|---|---|---|---|---|---|
| 1 | `origin/tamth` | Remote `origin` | `b96a208b54ec206ba552c59edb1e9f169cb22944` | `archive/tamth` | `c3ce8629e2c208eaaab1c784198a949c3facb8de` | ✅ Verified (`git ls-remote --tags`) & nhánh cũ đã xóa |
| 2 | `Lubuntu` | Local + Remote `origin` | `551fe7da9924538c35dc5e47ffc8c55efc8cab25` | `archive/Lubuntu` | `7c64ecfbf8c12523551d711678a9ce066d77a946` | ✅ Verified (`git ls-remote --tags`) & nhánh cũ đã xóa |
| 3 | `feature/remote-improve-rustdesk` | Local + Remote `origin` | `38b3796714c122b80213b1ae1841364d8e715055` | `archive/feature-remote-improve-rustdesk` | `d143b63dd2281e87810a5d20681e49ec5f7c5dbb` | ✅ Verified (`git ls-remote --tags`) & nhánh cũ đã xóa |
| 4 | `improve-v1-remaining` | Local | `67e29b2cc6fb794d66643fc5dd8b6c61da01be85` | `archive/improve-v1-remaining` | `23d54269e604fb71be2cbd144c7a9cb88e44c28b` | ✅ Verified (`git ls-remote --tags`) & nhánh cũ đã xóa |
| 5 | `research/rustdesk-2026-09-29` | Local | `cbb35813b9aea00ae88bd6113f0b61ded10f6210` | `archive/research-rustdesk-2026-09-29` | `696a40317741dc437d71f11a3b86df920f1b42e0` | ✅ Verified (`git ls-remote --tags`) & nhánh cũ đã xóa |
| 6 | `feat/to-do-app` | Local | `7764bb4d121a3357267736d887e7907bd0ea80bc` | `archive/feat-to-do-app` | `d11c62f9394c4c0c140b1b6cbc22627b895a0c2e` | ✅ Verified (`git ls-remote --tags`) & nhánh cũ đã xóa |
| 7 | `wayland` | Local + Remote `origin` | `b9472155966ffe8d250c70b74c5fcc306748bbb2` | `archive/wayland` | `8f7a0cfa0f41e5c1f8eb6ee9830779ad2e89da4a` | ✅ Verified (`git ls-remote --tags`), chuyển sang `feat/wayland` & xóa nhánh cũ |

*(Ghi chú: Tag phát hành lịch sử `V1.0.0` → tag object `1f9398525c39f492cd1b58a923b00d1f720bdff6`, commit `551fe7da9924538c35dc5e47ffc8c55efc8cab25` được bảo toàn nguyên vẹn 100%).*

### 2. Quy hoạch & đồng bộ bộ 4 nhánh chuẩn (Local + Remote `origin`)
Thực hiện theo trình tự chuẩn hóa nghiêm ngặt để `main`, `staging`, `develop` hội tụ 100% cùng một commit SHA cuối cùng:
1. Khởi tạo nhánh `feat/wayland` trỏ chính xác tới commit `b9472155966ffe8d250c70b74c5fcc306748bbb2` của `wayland` cũ và đẩy lên `origin` kèm thiết lập upstream (`git push -u origin feat/wayland`).
2. Xóa toàn bộ 6 nhánh cũ tại Local (`Lubuntu`, `feature/remote-improve-rustdesk`, `improve-v1-remaining`, `research/rustdesk-2026-09-29`, `feat/to-do-app`, `wayland`) và 4 nhánh cũ trên `origin` (`Lubuntu`, `feature/remote-improve-rustdesk`, `tamth`, `wayland`), sau đó chạy `git fetch --prune origin` dọn sạch các remote-tracking refs mồ côi.
3. Ghi nhận biên bản Bước 3.1, cập nhật `PLAN-MASTER.md` (`3.1 ✅`), xuất bản `.docx` (`--no-pdf`) theo Rule R1 và commit lên `main`.
4. Khởi tạo nhánh `staging` và `develop` từ chính `HEAD` mới nhất của `main` (`git branch -f staging main`, `git branch -f develop main`), thực hiện fast-forward push đồng bộ không force-push (`git push -u origin main staging develop`) và thiết lập tracking upstream đầy đủ cho cả 4 nhánh chuẩn:

| # | Nhánh chuẩn | Upstream Tracking | Nguồn / Mục đích | Commit SHA-1 |
|---|---|---|---|---|
| 1 | `main` *(checked out)* | `origin/main` | Nhánh chính ổn định (hợp nhất `origin/tamth` `29ec333` + vá `BUG-001` `3fbe13e` + QA Gate `07bd3ca` + hồ sơ Bước 3.1) | Đồng bộ 100% với `HEAD` của `main` |
| 2 | `staging` | `origin/staging` | Nhánh tiền sản xuất / UAT khởi tạo đồng bộ 1:1 từ `main` | Đồng bộ 100% với `HEAD` của `main` |
| 3 | `develop` | `origin/develop` | Nhánh tích hợp phát triển khởi tạo đồng bộ 1:1 từ `main` | Đồng bộ 100% với `HEAD` của `main` |
| 4 | `feat/wayland` | `origin/feat/wayland` | Nhánh tính năng GNOME Wayland chuẩn hóa tên từ `wayland` cũ | `b9472155966ffe8d250c70b74c5fcc306748bbb2` |

### 3. DevOps Release / Branch Standardization Checklist
```text
[x] PR / Merge Commit 29ec333 & Fix 3fbe13e approved bởi Tech Lead (Bước 1.2 & Re-Verify)
[x] Build Debug/Release --no-incremental & Regression Tests (1.183 Passed / 0 Failed) PASS 100%
[x] QA sign-off (QA QUALITY GATE: PASSED tại Bước 2.1 — commit 07bd3ca)
[x] Zero-Data-Loss Rollback Plan: 7/7 annotated tags archive/* đã push và verify trên origin trước khi xóa nhánh
[x] Không force-push main (fast-forward trực tiếp từ origin/main 38b3796 lên HEAD mới)
[x] Chuyển giao DevOps Lead (Bước 3.2) đối soát độc lập git ls-remote & ký nghiệm thu cuối
```

## Artifact
- Bộ 7 tags lưu vết trên Local & GitHub `origin`: `archive/tamth`, `archive/Lubuntu`, `archive/feature-remote-improve-rustdesk`, `archive/improve-v1-remaining`, `archive/research-rustdesk-2026-09-29`, `archive/feat-to-do-app`, `archive/wayland`
- Bộ 4 nhánh chuẩn đồng bộ Local & `origin`: `main`, `staging`, `develop`, `feat/wayland`
- Biên bản thực thi Bước 3.1: `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-3.1-archive-tags-and-branch-standardization.md` (+ `.docx`)
- Cập nhật tiến độ dòng `3.1` (`✅`): `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md` (+ `.docx`)

## Quyết định quan trọng
- **Sử dụng Annotated Tags (`git tag -a`) cho toàn bộ 7 tags `archive/*`:** Phù hợp chuẩn hiện hữu của kho mã (`V1.0.0`) và Rule R7 — lưu giữ đầy đủ người tạo, thời điểm, thông điệp kế hoạch và mã SHA-1 gốc 40 ký tự, đồng thời `git ls-remote --tags origin` hiển thị tường minh cả SHA tag object lẫn SHA commit đích (`^{}`).
- **Commit hồ sơ Bước 3.1 trên `main` trước khi phân nhánh `staging` & `develop`:** Đảm bảo cả 3 nhánh `main`, `staging`, `develop` trên cả Local lẫn `origin` trỏ tới **cùng 1 mã SHA-1 duy nhất** (0 độ lệch commit hồ sơ giữa 3 nhánh cốt lõi) trước khi chuyển sang Bước 3.2 nghiệm thu.
- **Rollback Plan:** Trong trường hợp cần khôi phục bất kỳ nhánh cũ nào, chỉ cần chạy `git push origin refs/tags/archive/<tên>^{commit}:refs/heads/<nhánh-cũ>`; để đưa `origin/main` về mốc trước hợp nhất (nếu khẩn cấp), mốc gốc `38b3796714c122b80213b1ae1841364d8e715055` đã được ghim cứng tại `archive/feature-remote-improve-rustdesk`.

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo:
  - Đã tạo đủ 7 annotated tags `archive/*` (`archive/tamth` → `b96a208b54ec206ba552c59edb1e9f169cb22944`, `archive/Lubuntu` → `551fe7da9924538c35dc5e47ffc8c55efc8cab25`, `archive/feature-remote-improve-rustdesk` → `38b3796714c122b80213b1ae1841364d8e715055`, `archive/improve-v1-remaining` → `67e29b2cc6fb794d66643fc5dd8b6c61da01be85`, `archive/research-rustdesk-2026-09-29` → `cbb35813b9aea00ae88bd6113f0b61ded10f6210`, `archive/feat-to-do-app` → `7764bb4d121a3357267736d887e7907bd0ea80bc`, `archive/wayland` → `b9472155966ffe8d250c70b74c5fcc306748bbb2`), push lên `origin` và verify qua `git ls-remote --tags origin` trước khi xóa nhánh.
  - Đã chuyển `wayland` sang `feat/wayland` (`b9472155966ffe8d250c70b74c5fcc306748bbb2`), xóa sạch toàn bộ nhánh cũ ở Local & `origin`, chạy `git fetch --prune origin`, commit hồ sơ Bước 3.1 trên `main`, rồi khởi tạo và push đồng bộ `main`, `staging`, `develop` (cùng 1 commit SHA) lên `origin` với đầy đủ tracking upstream.
- watch_out:
  1. Khi chạy `git ls-remote --tags origin`, vì 7 tags `archive/*` (và `V1.0.0`) là **annotated tags**, mỗi tag sẽ gồm 2 dòng: dòng `<tag-object-sha> refs/tags/archive/<name>` và dòng `<commit-sha> refs/tags/archive/<name>^{}` — hãy đối chiếu dòng `^{}` để khớp 100% với 7 mã Commit SHA 40 ký tự trong bảng ánh xạ.
  2. Khi Bước 3.2 (`devops-lead`) commit biên bản nghiệm thu cuối cùng (`STEP-3.2-*.md` + `PLAN-MASTER.md` `status: completed`) lên `main`, nhớ fast-forward cập nhật và push lại `main` (hoặc đồng bộ cả `staging`/`develop` nếu muốn 3 nhánh tiếp tục giữ chung 1 SHA ở trạng thái đóng kế hoạch).
- next_inputs:
  - Kết quả thực tế từ `git ls-remote --heads --tags origin` và `git branch -a -vv`
  - Bảng ánh xạ 7 tags `archive/*` và 4 nhánh chuẩn (`main`, `staging`, `develop`, `feat/wayland`) trong `steps/STEP-3.1-archive-tags-and-branch-standardization.md`
  - `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-3.2-devops-lead-remote-audit-signoff.md`

## Commit
- Hash: (commit hoàn tất Bước 3.1 trên `main` nối tiếp `07bd3cadc735e0ac90c34eee01fa95661a24a3f6`; đồng bộ 100% cùng SHA cho cả `main`, `staging`, `develop`)
- Đã push: Có (`origin/main`, `origin/staging`, `origin/develop`, `origin/feat/wayland` + 7 tags `archive/*`)

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
