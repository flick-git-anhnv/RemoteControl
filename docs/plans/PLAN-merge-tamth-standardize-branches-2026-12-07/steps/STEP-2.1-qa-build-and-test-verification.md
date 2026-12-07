---
step: 2.1
plan: ../PLAN-MASTER.md
agent: qa-engineer
status: done
completed_at: 2026-12-07 15:17
deps: ["1.2"]
---

# STEP 2.1 — Kiểm chứng thực nghiệm `dotnet build --no-incremental` & `dotnet test` toàn Solution

## Input nhận
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md`
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-1.2-tech-lead-merge-review.md` (đọc mục `Handoff Payload`)
- Merge commit `29ec333` trên nhánh `main` và bản vá `.gitattributes` `3fbe13e` (đã qua Two-Eyes `APPROVED` của `Tech Lead` cho `BUG-001` & `D-LNX-01`)

## Nhiệm vụ
Thực thi cổng kiểm định chất lượng thực nghiệm (Empirical QA Gate) trên nhánh `main` sau merge: chạy `dotnet build --no-incremental` (Debug & Release) và `dotnet test` cho toàn bộ Solution (bao gồm các project và test mới từ `origin/tamth`), thống kê số lượng warnings/errors/tests và xác nhận đạt 100% PASS trước khi cho phép DevOps phân nhánh và đẩy lên `origin`.

## Definition of Done
- [x] Chạy `dotnet build --no-incremental` toàn Solution (cả `Debug` và `Release`) đạt `0 Error(s)` (ghi nhận chi tiết số lượng warnings nếu có).
- [x] Chạy `dotnet test` toàn bộ test suites hồi quy (`Status!=KnownDefect`) trong Solution đạt `100% Passed (0 Failed)` và đối chiếu số lượng test khớp chính xác với `TEST-CATALOG.md` (`1.219 Total: 1.183 Passed, 0 Failed, 36 Skipped`; nhóm `Status=KnownDefect`: `15 Total / 15 Failed`).
- [x] Đảm bảo working tree sạch sau khi build/test (không phát sinh file rác untracked chưa nằm trong `.gitignore`).
- [x] Ghi biên bản kết quả thực thi vào mục `Đã làm` + `Handoff Payload` và cấp chứng nhận `QA QUALITY GATE: PASSED` để mở chốt chặn cho `DevOps Engineer` (Bước 3.1).

## Đã làm
1. **Vòng 1 — Phát hiện lỗi hồi quy đóng gói script sau merge & Kích hoạt VETO (15:05):**
   - Build toàn Solution (`Debug` & `Release` `--no-incremental`) đạt `0 Error(s)` trên cả 7/7 projects, nhưng bộ test hồi quy `Status!=KnownDefect` phát hiện **2/1.206 ca FAILED** tại cụm `C12-Lubuntu` (`LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly` và `BundledScripts_AreIdenticalToSourceScripts`) do `.gitattributes` thiếu quy tắc EOL cho `lubuntu-kiosk/*.sh` và `CcuUI/Resources/scripts/**` dưới `core.autocrlf=true`.
   - QA Engineer đã lập báo cáo `docs/bugs/BUG-001-merge-crlf-script-packaging-2026-12-07.md` và kích hoạt quyền **BLOCK (Rule R5)**.
   - `Senior Developer` đã vá dứt điểm cả `BUG-001` lẫn defect lịch sử `D-LNX-01` tại commit `3fbe13e` (chuẩn hóa `.gitattributes` đối xứng toàn cục, gỡ nhãn `KnownDefect` của 13 case `ShellScript_UsesLfLineEndings_AndNoBom` nâng lên bộ hồi quy chính thức, cập nhật `TEST-CATALOG.md`, `CODE-GRAPH.md` và bổ sung Gotcha `G055`), đã được `Tech Lead` thẩm định Two-Eyes **`APPROVED`**.

2. **Vòng 2 — Re-Verification thực nghiệm toàn Solution sau bản vá `3fbe13e` (15:15–15:17):**

| Hạng mục kiểm thử (Re-Verification @ `3fbe13e`) | Lệnh thực thi | Total | Passed | Failed | Skipped | Thời gian | Kết luận |
|---|---|---|---|---|---|---|---|
| **Build Debug (`--no-incremental`)** | `dotnet build IPGS.RemoteControl.sln --no-incremental` | 7 projects | 7 | **0** | 0 | `23.62 s` | **✅ PASS (`0 Error(s)`, `7 Warning(s)`)** |
| **Build Release (`--no-incremental`)** | `dotnet build IPGS.RemoteControl.sln -c Release --no-incremental` | 7 projects | 7 | **0** | 0 | `20.80 s` | **✅ PASS (`0 Error(s)`, `7 Warning(s)`)** |
| **Regression Suite (`Status!=KnownDefect`)** | `dotnet test IPGS.RemoteControl.Tests/... --no-build --filter "Status!=KnownDefect"` | **1.219** | **1.183** | **0** | **36** (`C13-E2E`) | `12.0 s` | **✅ PASS 100% (`0 Failed`, gồm +13 ca `D-LNX-01` mới đóng)** |
| **KnownDefect Suite (`Status=KnownDefect`)** | `dotnet test IPGS.RemoteControl.Tests/... --no-build --filter "Status=KnownDefect"` | **15** | **0** | **15** | **0** | `10.0 s` | **✅ Khớp 100% `TEST-CATALOG.md` (15 defect mở còn lại)** |

   - **Chi tiết 7 Warnings khi Build (100% pre-existing baseline, `0` warning trên 5 project sản phẩm cốt lõi `CcuClient`, `CcuUI`, `ZcuAgent`, `WinAgent`, `ArmDrmAgent`):**
     - `KztekComponentAvalonia` (5 warnings): `KzTelexEngine.cs(187,16)` (`CS8603`), `KzSearchBox.cs(176,13)` & `(183,9)` (`CS0618`), `KzRoundCountdown.cs(280,9)` (`CS8602`), `KzNavigation.axaml.cs(234,13)` (`CS8602`).
     - `IPGS.RemoteControl.Tests` (`net9.0`, 2 warnings): `TlsCertificateProvider.cs(31,34)` & `(47,24)` (`SYSLIB0057`).
   - **Kiểm tra Working Tree & đóng Bug:**
     - `git status --short -b` sau toàn bộ quá trình build Debug/Release và test hoàn toàn sạch (`0` tệp rác untracked; `TestResults/` đã được `.gitignore` chặn sạch).
     - Đã chuyển trạng thái `docs/bugs/BUG-001-merge-crlf-script-packaging-2026-12-07.md` sang **`✅ VERIFIED & CLOSED`**.

```text
Verification run: 2026-12-07 15:16 — Local Windows (.NET 8.0 / 9.0, main @ 3fbe13e)
Test case cuối đã chạy: Regression Suite (Status!=KnownDefect: 1.183 Passed / 0 Failed / 36 Skipped / 1.219 Total) & KnownDefect Suite (15/15 matched)
Kết quả: PASS — QA QUALITY GATE: PASSED — AUTHORIZED FOR BRANCH STANDARDIZATION & REMOTE PUSH (TestResults/qa-step21-reverify-regression.trx)
```

## Artifact
- Báo cáo lỗi đã xác minh & đóng (`VERIFIED & CLOSED`): `docs/bugs/BUG-001-merge-crlf-script-packaging-2026-12-07.md` (+ `.docx`)
- Biên bản nghiệm thu Empirical QA Gate (`PASSED`): `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-2.1-qa-build-and-test-verification.md` (+ `.docx`)
- Cập nhật trạng thái dòng `2.1` (`✅`) tại `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md` (+ `.docx`)

## Quyết định quan trọng
- **✅ QA QUALITY GATE: PASSED — AUTHORIZED FOR BRANCH STANDARDIZATION & REMOTE PUSH:**
  - Xác nhận nhánh `main` sau hợp nhất `origin/tamth` (`29ec333`) cùng bản vá chuẩn hóa `.gitattributes` (`3fbe13e`) biên dịch sạch 100% cả 7 projects (`0 Error(s)` ở cả `Debug` và `Release`) và đạt **`0 Failed`** trên toàn bộ **1.219** bài kiểm thử hồi quy (`1.183 Passed, 36 Skipped`), đồng thời thu gọn danh sách `KnownDefect` xuống đúng **15** case.
  - Chính thức mở chốt chặn Quality Gate, ủy quyền cho `DevOps Engineer` thực thi Bước 3.1 (lưu vết tags `archive/*`, chuẩn hóa 4 nhánh `main`, `staging`, `develop`, `feat/wayland`, dọn nhánh cũ và đồng bộ lên `origin`).

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo:
  - Đã hoàn tất Empirical QA Build & Test Gate trên nhánh `main` (sau merge `29ec333` và fix `BUG-001`/`D-LNX-01` tại `3fbe13e`) và cấp chứng nhận **`QA QUALITY GATE: PASSED — AUTHORIZED FOR BRANCH STANDARDIZATION & REMOTE PUSH`**.
  - Đã xác minh thực nghiệm: `dotnet build IPGS.RemoteControl.sln --no-incremental` (Debug `23.62 s` & Release `20.80 s`) đều đạt **`0 Error(s)`** trên toàn bộ 7 projects; bộ test hồi quy `Status!=KnownDefect` đạt **`1.219 Total | 1.183 Passed | 0 Failed | 36 Skipped (C13-E2E)`** (`12.0 s`); tập `Status=KnownDefect` khớp đúng **15/15** defect mở trong `TEST-CATALOG.md`; working tree sạch 100% (`TestResults/` đã được `.gitignore` chặn).
- watch_out:
  1. **Zero-Data-Loss Archive Tags TRƯỚC KHI XÓA NHÁNH:** Phải tạo đầy đủ tags `archive/<branch-name>` trỏ tới đúng commit SHA cuối của **tất cả** các nhánh cũ sắp xóa (`Lubuntu`, `feature/remote-improve-rustdesk`, `improve-v1-remaining`, `research/rustdesk-2026-09-29`, `feat/to-do-app`, `tamth`, `wayland` — kiểm tra cả nhánh Local lẫn `origin/*` để không bỏ sót nhánh nào chỉ có ở Remote hoặc chỉ có ở Local) và **push toàn bộ `archive/*` tags lên `origin` thành công, verify đã lên `origin` rồi mới được chạy lệnh xóa nhánh**.
  2. **Đồng bộ 4 nhánh chuẩn (`main`, `staging`, `develop`, `feat/wayland`):** Nhánh `staging` và `develop` phải trỏ đồng bộ từ commit mới nhất của `main` (đã gồm hồ sơ QA Gate Bước 2.1); nhánh `feat/wayland` phải giữ nguyên đúng commit của nhánh `wayland` cũ (`origin/wayland` / `wayland`). Lưu ý khi cập nhật hồ sơ Bước 3.1 trên `main`, nhớ đồng bộ fast-forward lại `staging` và `develop` khớp `main` trước khi bàn giao sang Bước 3.2 để 3 nhánh `main`/`staging`/`develop` đồng nhất hoặc ghi rõ SHA từng nhánh trong biên bản đối soát!
  3. **Bảo toàn thư mục `.gemini` thật & `.gitattributes` mới:** Tuyệt đối không dùng `git clean -fdx` xóa nhầm dữ liệu local ngoài ý muốn và không force-push lịch sử `main` (chỉ fast-forward push `main` lên `origin/main`).
- next_inputs:
  - Nhánh `main` hiện tại (đã pass QA Gate 100%, sẵn sàng push lên `origin/main`)
  - Danh sách toàn bộ local branches & remote-tracking branches (`git branch -a`, `git show-ref`)
  - `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-3.1-archive-tags-and-branch-standardization.md`

## Commit
- Hash: (cập nhật trong commit hoàn tất Bước 2.1 `QA QUALITY GATE: PASSED` trên `main`, nối tiếp `3fbe13e`)
- Đã push: Chưa (bàn giao cho `devops-engineer` thực hiện đồng bộ `origin` tại Bước 3.1).

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
