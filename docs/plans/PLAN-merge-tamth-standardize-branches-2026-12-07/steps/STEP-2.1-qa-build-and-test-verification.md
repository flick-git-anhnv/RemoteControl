---
step: 2.1
plan: ../PLAN-MASTER.md
agent: qa-engineer
status: blocked
completed_at: 2026-12-07 15:05
deps: ["1.2"]
---

# STEP 2.1 — Kiểm chứng thực nghiệm `dotnet build --no-incremental` & `dotnet test` toàn Solution

## Input nhận
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md`
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-1.2-tech-lead-merge-review.md` (đọc mục `Handoff Payload`)
- Merge commit `29ec333` trên nhánh `main` (cộng commit hồ sơ Bước 1.2)

## Nhiệm vụ
Thực thi cổng kiểm định chất lượng thực nghiệm (Empirical QA Gate) trên nhánh `main` sau merge: chạy `dotnet build --no-incremental` (Debug & Release) và `dotnet test` cho toàn bộ Solution (bao gồm các project và test mới từ `origin/tamth`), thống kê số lượng warnings/errors/tests và xác nhận đạt 100% PASS trước khi cho phép DevOps phân nhánh và đẩy lên `origin`.

## Definition of Done
- [x] Chạy `dotnet build --no-incremental` toàn Solution (cả `Debug` và `Release`) đạt `0 Error(s)` (ghi nhận chi tiết số lượng warnings).
- [ ] Chạy `dotnet test` toàn bộ test suites hồi quy (`Status!=KnownDefect`) trong Solution đạt `100% Passed (0 Failed)` và đối chiếu số lượng test với `TEST-CATALOG.md` → **CHƯA ĐẠT (`2 Failed / 1.206 Total` — kích hoạt quyền VETO/BLOCK theo Rule R5)**.
- [x] Đảm bảo working tree sạch sau khi build/test (không phát sinh file rác untracked chưa nằm trong `.gitignore`; `TestResults/` đã được `.gitignore` chặn sạch).
- [x] Ghi biên bản kết quả thực thi thực chứng, lập báo cáo lỗi `BUG-001` và ghi `Handoff Payload` để yêu cầu khắc phục trước khi mở chốt chặn cho `DevOps Engineer` (Bước 3.1).

## Đã làm
1. **Kiểm chứng Build toàn Solution (`IPGS.RemoteControl.sln` — đủ 7 projects):**
   - **Debug (`dotnet build IPGS.RemoteControl.sln --no-incremental`):** Hoàn tất trong **`32.57 s`**, đạt **`0 Error(s)`**, **`7 Warning(s)`** (biên dịch thành công cả 7/7 projects: `KztekComponentAvalonia`, `CcuClient`, `CcuUI`, `ZcuAgent`, `WinAgent`, `ArmDrmAgent`, `Tests`).
   - **Release (`dotnet build IPGS.RemoteControl.sln -c Release --no-incremental`):** Hoàn tất trong **`40.53 s`**, đạt **`0 Error(s)`**, **`7 Warning(s)`**.
   - **Phân rã chi tiết 7 Warnings (100% pre-existing baseline, `0` warning trên 5 project sản phẩm cốt lõi `CcuClient`, `CcuUI`, `ZcuAgent`, `WinAgent`, `ArmDrmAgent`):**
     - `KztekComponentAvalonia` (5 warnings): `KzTelexEngine.cs(187,16)` (`CS8603`), `KzSearchBox.cs(176,13)` & `(183,9)` (`CS0618`), `KzRoundCountdown.cs(280,9)` (`CS8602`), `KzNavigation.axaml.cs(234,13)` (`CS8602`).
     - `IPGS.RemoteControl.Tests` (`net9.0`, 2 warnings): `TlsCertificateProvider.cs(31,34)` & `(47,24)` (`SYSLIB0057` — khớp đúng baseline `CODE-GRAPH.md` v5.9).

2. **Thực thi Kiểm thử Hồi quy chuẩn (`Status!=KnownDefect`) & Đối chiếu `KnownDefect` (`Status=KnownDefect`):**

| Hạng mục kiểm thử | Lệnh thực thi | Total | Passed | Failed | Skipped | Thời gian | Kết luận |
|---|---|---|---|---|---|---|---|
| **Build Debug (`--no-incremental`)** | `dotnet build IPGS.RemoteControl.sln --no-incremental` | 7 projects | 7 | **0** | 0 | `32.57 s` | **PASS (`0 Error(s)`, `7 Warning(s)`)** |
| **Build Release (`--no-incremental`)** | `dotnet build IPGS.RemoteControl.sln -c Release --no-incremental` | 7 projects | 7 | **0** | 0 | `40.53 s` | **PASS (`0 Error(s)`, `7 Warning(s)`)** |
| **Regression Suite (`Status!=KnownDefect`)** | `dotnet test IPGS.RemoteControl.Tests/... --no-build --filter "Status!=KnownDefect"` | **1.206** | **1.168** | **2** | **36** (`C13-E2E`) | `13.0 s` | **🛑 FAIL (`2` ca `C12-Lubuntu` gãy)** |
| **KnownDefect Suite (`Status=KnownDefect`)** | `dotnet test IPGS.RemoteControl.Tests/... --no-build --filter "Status=KnownDefect"` | **28** | **2** | **26** | **0** | `10.0 s` | Đúng 15 ca logic/bảo mật + 13 ca quét động `*.sh` (`D-LNX-01`: 11 trượt CRLF, 2 đạt LF) |

3. **Chẩn đoán nguyên nhân gốc rễ (Root Cause Analysis) cho 2 ca Regression FAILED:**
   - **Ca lỗi 1:** `IPGS.RemoteControl.Tests.LubuntuTargetTests.LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly` (`OsScriptTests.cs:334`) — báo `1-install-software.sh chứa CRLF`.
   - **Ca lỗi 2:** `IPGS.RemoteControl.Tests.ScriptPackagingTests.BundledScripts_AreIdenticalToSourceScripts` (`OsScriptTests.cs:400`) — báo lệch nội dung byte trên 5 cặp tệp giữa `scripts/` và `IPGS.RemoteControl.CcuUI/Resources/scripts/`:
     1. `linux-deb\build-deb.sh`
     2. `linux-kiosk\1-install-software.sh`
     3. `linux-kiosk\2-configure-system.sh`
     4. `linux-kiosk\Kiosk-Setup.desktop`
     5. `windows-tools\KioskDeployTool.ps1`
   - **Bằng chứng Git (`git ls-tree -r HEAD` & `git ls-files --eol`):**
     - Trong Git commit tree `HEAD` (`29ec333`), **100% mã băm blob SHA-1 của tất cả các cặp tệp trong `scripts/` và `CcuUI/Resources/scripts/` trùng khớp tuyệt đối** và đều lưu ở dạng `i/lf`.
     - Tuy nhiên, tệp `.gitattributes` hiện chỉ có duy nhất 1 dòng `scripts/linux-kiosk/*.sh text eol=lf` (không bao phủ `IPGS.RemoteControl.CcuUI/Resources/scripts/**` và không bao phủ `scripts/lubuntu-kiosk/*.sh`).
     - Khi chạy `git merge origin/tamth` trên Windows (`git config core.autocrlf = true`), Git giữ `w/lf` cho `scripts/linux-kiosk/*.sh` (nhờ `.gitattributes`) và các file cũ có sẵn trên working tree `main`, nhưng lại tự động chuyển toàn bộ các file mới checkout từ `origin/tamth` trong `CcuUI/Resources/scripts/**` và `scripts/lubuntu-kiosk/*.sh` thành **`w/crlf`** trên đĩa!
   - Đã lập hồ sơ lỗi chi tiết tại `docs/bugs/BUG-001-merge-crlf-script-packaging-2026-12-07.md`.

4. **Kiểm tra độ sạch Working Tree:**
   - `git status --short -b` trước khi ghi biên bản hoàn toàn sạch (`0` tệp rác lọt ngoài `.gitignore`; thư mục `TestResults/` đã được `.gitignore` chặn).

```text
Verification run: 2026-12-07 15:04 — Local Windows (.NET 8.0 / 9.0, main @ Merge Commit 29ec333)
Test case cuối đã chạy: Regression Suite (Status!=KnownDefect, 1.206 cases) & KnownDefect Suite (Status=KnownDefect, 28 cases)
Kết quả: FAIL (1.168 Passed / 2 Failed / 36 Skipped) — BLOCKED theo Rule R5 (xem docs/bugs/BUG-001-merge-crlf-script-packaging-2026-12-07.md)
```

## Artifact
- Báo cáo lỗi chi tiết: `docs/bugs/BUG-001-merge-crlf-script-packaging-2026-12-07.md` (+ `.docx`)
- Biên bản kiểm định QA Gate (trạng thái `blocked`): `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-2.1-qa-build-and-test-verification.md` (+ `.docx`)
- Cập nhật trạng thái `🛑` cho Bước 2.1 và mục `Blockers` trong `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md` (+ `.docx`)

## Quyết định quan trọng
- **🛑 QA QUALITY GATE: BLOCKED (VETO THEO RULE R5) — CHƯA CẤP PHÉP CHUYỂN SANG BƯỚC 3.1 & REMOTE PUSH:**
  - Mặc dù toàn bộ mã nguồn C#/AXAML của 7 projects biên dịch sạch `0 Error(s)` ở cả `Debug` lẫn `Release` và 100% logic/UI/protocol/agent tests đều PASS (`1.168/1.168`), việc thiếu quy tắc EOL trong `.gitattributes` làm gãy 2 bài test đóng gói script (`C12-Lubuntu`) ngay sau merge trên Windows (`core.autocrlf=true`) và tiềm ẩn rủi ro đóng gói script Lubuntu dính `CRLF` khi publish `CcuUI`.
  - Theo **Rule R4** (QA không tự ý sửa file cấu hình/code rồi tự approve) và **Rule R5** (QA VETO khi tập Regression có bất kỳ lỗi P0/P1 Fail nào), QA Engineer chặn cổng tại Bước 2.1 và trả về Dispatcher để điều phối `Senior Developer` sửa `.gitattributes` + chuẩn hóa working tree → `Tech Lead` review nhanh → `QA Engineer` chạy lại Bước 2.1 đạt `0 Failed` rồi mới mở Bước 3.1.

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo:
  - Đã kiểm chứng thực nghiệm biên dịch sạch 100% cả 7 projects trong `IPGS.RemoteControl.sln` với **`0 Error(s)`** ở cả 2 cấu hình: `Debug --no-incremental` (`32.57 s`, `7 Warning(s)` baseline) và `Release --no-incremental` (`40.53 s`, `7 Warning(s)` baseline).
  - Đã chạy đầy đủ `Status!=KnownDefect` (`1.206` case: `1.168 Passed, 2 Failed, 36 Skipped`) và `Status=KnownDefect` (`28` case: `26 Failed, 2 Passed`, khớp 15 defect cố định + 13 case quét động `*.sh` của `D-LNX-01`).
  - Đã xác định chính xác 100% root cause của 2 ca Fail (`BUG-001`): các blob SHA-1 trong `HEAD` giữa `scripts/` và `CcuUI/Resources/scripts/` đã khớp 100% (`i/lf`), lỗi chỉ do `.gitattributes` hiện mới khai báo `scripts/linux-kiosk/*.sh text eol=lf`, bỏ sót `scripts/lubuntu-kiosk/*.sh` và toàn bộ `IPGS.RemoteControl.CcuUI/Resources/scripts/**` khiến Git Windows (`core.autocrlf=true`) checkout ra `w/crlf`.
- watch_out:
  1. **Cấm chạy Bước 3.1 / cấm `git push` khi Bước 2.1 đang `🛑 BLOCKED`:** Cần `Senior Developer` cập nhật `.gitattributes` để đồng nhất EOL giữa `scripts/**` và `IPGS.RemoteControl.CcuUI/Resources/scripts/**` (ép `eol=lf` cho `*.sh` và `*.desktop`, đồng nhất EOL cho các cặp tệp đối xứng như `windows-tools/KioskDeployTool.ps1`), làm mới checkout working tree để `w/lf` / `w/crlf` đồng bộ 100%.
  2. **Lưu ý tương tác với `D-LNX-01` (`ShellScript_UsesLfLineEndings_AndNoBom`):** Test `ShellScript_UsesLfLineEndings_AndNoBom` trong `OsScriptTests.cs:408` đang gắn `[Trait("Status", "KnownDefect")]` chính vì lỗi thiếu `*.sh text eol=lf` trong `.gitattributes` (ghi rõ ở comment dòng 404 và `TEST-CATALOG.md` §3 `D-LNX-01`). Nếu Senior Developer thêm `*.sh text eol=lf` toàn repo, toàn bộ 13 case `ShellScript_UsesLfLineEndings_AndNoBom` sẽ chuyển sang **PASS** — khi đó nhớ gỡ `[Trait("Status", "KnownDefect")]` trên hàm test này và cập nhật `TEST-CATALOG.md` đúng theo hướng dẫn tại `TEST-CATALOG.md` §1 & §3!
  3. **Kiểm tra đủ 4 bài test đóng gói script trước khi gửi lại QA:** `BundledScripts_AreIdenticalToSourceScripts`, `LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly`, `PowerShellScriptsWithVietnamese_HaveUtf8Bom_ForWindowsPowerShell51`, và `BatchFiles_ArePureAscii_WithCrlf`.
- next_inputs:
  - `docs/bugs/BUG-001-merge-crlf-script-packaging-2026-12-07.md`
  - `.gitattributes`
  - `IPGS.RemoteControl.Tests/OsScriptTests.cs` (dòng 311–439)
  - `docs/testing/TEST-CATALOG.md` (§1 & §3 `D-LNX-01`)

## Commit
- Hash: (cập nhật trong commit cục bộ ghi nhận kết quả QA Gate BLOCKED Bước 2.1 trên `main`)
- Đã push: Chưa (BLOCKED — chờ fix `BUG-001` và re-verify Bước 2.1 PASS trước khi qua Bước 3.1).

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
