---
step: 1.2
plan: ../PLAN-MASTER.md
agent: tech-lead
status: done
completed_at: 2026-12-07 14:56
deps: ["1.1"]
---

# STEP 1.2 — Code & Merge Review (Two-Eyes Principle) sau hợp nhất `origin/tamth` vào `main`

## Input nhận
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md`
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-1.1-restore-gemini-and-merge-tamth.md` (đọc mục `Handoff Payload`)
- Merge commit `29ec333` (`29ec33373c6c3175adb4fa46a3fbcf952fecc3a6`) trên nhánh `main`

## Nhiệm vụ
Thực hiện Code & Merge Review độc lập theo nguyên tắc Two-Eyes Principle đối với merge commit từ `origin/tamth`: kiểm tra cấu trúc file `.sln`, danh mục project mới (`ArmDrmAgent`, `WinAgent`), tính nhất quán của `.gitignore`, `.gemini/shared/GOTCHAS.md`, `TEST-CATALOG.md` và xác nhận không có bất kỳ tài liệu nào thuộc `docs/architecture/01..04_*` hoặc `docs/plans/*` bị ghi đè hay thất lạc.

## Definition of Done
- [x] Đối soát `git diff` của merge commit với cả hai cha (`HEAD^1` là `main` cũ, `HEAD^2` là `origin/tamth`) để xác nhận không rớt bất kỳ file code hay tài liệu nào.
- [x] Kiểm tra cấu trúc `IPGS.RemoteControl.sln`, `TargetFramework` và tham chiếu giữa các project cũ và mới (`ArmDrmAgent`, `WinAgent`).
- [x] Đối chiếu `.gemini/shared/GOTCHAS.md` và `.gitignore` sau hợp nhất đảm bảo không che khuất file cần track và không lọt rác build (`bin/`, `obj/`).
- [x] Đưa ra kết luận Review (`APPROVED` hoặc yêu cầu chỉnh sửa ngay nếu phát hiện sai sót) và ghi `Handoff Payload` cho `QA Engineer` (Bước 2.1).

## Đã làm
1. **Kiểm toán độc lập Merge Commit `29ec333` so với 2 cha (`29ec333^1` = `c2a0cc6` `main` trước merge, `29ec333^2` = `b96a208` `origin/tamth`):**
   - **So với `29ec333^2` (`origin/tamth`):** `git diff 29ec333^2..29ec333 --name-status` xác nhận chỉ có đúng **65 tệp** khác biệt: `1 Modified` (`.gitignore` hợp nhất) và `64 Added` gồm toàn bộ tài liệu riêng của `main` (`27` tệp trong `docs/architecture/*` = 12 tệp `01..04_*` + 15 ảnh PNG trong `assets/`, `30` tệp trong `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/*`, và `7` tệp trong `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/*`). **0 dòng code C#/AXAML/csproj/script/test của `origin/tamth` bị rớt, sửa sai hoặc lệch byte.**
   - **So với `29ec333^1` (`main`):** `git diff 29ec333^1..29ec333 --name-status` ghi nhận đủ **504 tệp** từ `origin/tamth`; chỉ có 3 tệp UI cũ đã ngừng dùng (`NetworkScanFoundItem.cs`, `NetworkScanWindow.axaml`, `NetworkScanWindow.axaml.cs`) mang trạng thái `D` đúng theo lịch sử refactor của `origin/tamth`. Đối chiếu `docs/architecture` xác nhận đủ 100% **27 tệp** (12 tài liệu + 15 ảnh PNG), không mất hay bị ghi đè bất kỳ tệp nào trong `docs/architecture/*` và `docs/plans/*`.
   - **Kiểm tra `.gemini` & parity script đóng gói:** Xác nhận `.gemini` là thư mục thật (`Attributes = Directory`, 145 tệp, không phải Junction/ReparsePoint); mã băm SHA256 của `scripts/md_to_docx_kztek.py` và `IPGS.RemoteControl.CcuUI/Resources/scripts/md_to_docx_kztek.py` khớp tuyệt đối (`9F9E02B406481A6F51226E10CA3F4AD1305E952F81358161A2F7913AD73BB57A`).
2. **Thẩm định cấu trúc `IPGS.RemoteControl.sln` & 7 tệp `.csproj`:**
   - Solution khai báo đầy đủ **7 projects** với ma trận cấu hình `Debug|Release` × `Any CPU|x64|x86` nhất quán:
     1. `KztekComponentAvalonia` (`net8.0`, Avalonia `12.1.2`).
     2. `IPGS.RemoteControl.CcuClient` (`net8.0`, `SSH.NET 2026.0.0`, `ProtectedData 8.0.0`, `InternalsVisibleTo` cho `Tests`).
     3. `IPGS.RemoteControl.CcuUI` (`net8.0`, `WinExe`, `RuntimeIdentifiers: win-x64;linux-x64`, `SkiaSharp 3.119.4`, `CommunityToolkit.Mvvm 8.4.2`, `ProjectReference` tới `KztekComponentAvalonia` + `CcuClient`, đóng gói `Resources\**`, tuân thủ Rule R9 dùng `KztekComponentAvalonia`).
     4. `IPGS.RemoteControl.ZcuAgent` (`net8.0`, `linux-x64`, `SkiaSharp 2.88.9` + `NativeAssets.Linux`, source-link `Protocol/*` từ `CcuClient`).
     5. `IPGS.RemoteControl.WinAgent` (`net8.0-windows`, `win-x64`, `SelfContained=false`, `app.manifest`, `SkiaSharp 2.88.9` + `NativeAssets.Win32`, `Hosting.WindowsServices 8.0.1`, source-link `Protocol/*` và shared core từ `ZcuAgent`, cô lập sạch không link X11).
     6. `IPGS.RemoteControl.ArmDrmAgent` (`net8.0`, `linux-arm64`, `SelfContained=true`, `InvariantGlobalization=true` theo G043, `AllowUnsafeBlocks=true`, `SkiaSharp 2.88.9` + `NativeAssets.Linux`, source-link `Protocol/*` và shared core từ `ZcuAgent`, cài đặt riêng `libdrm` + `evdev` + `ArmDrmTurboJpegEncoder` + `ArmDrmPipelinedBroadcaster`).
     7. `IPGS.RemoteControl.Tests` (`net9.0`, xUnit `2.9.2`, `ProjectReference` tới `CcuClient` + `CcuUI`, source-link các module kiểm thử của `ZcuAgent`, `WinAgent`, `ArmDrmAgent`).
3. **Thẩm định `.gitignore`, `.gemini/shared/GOTCHAS.md`, `TEST-CATALOG.md` & `run-tests.bat`:**
   - **`.gitignore`:** Hợp nhất Union Preserve chính xác — bảo toàn `_workspace/`, `_workspace_*/`, `.gemini_backup*/` (từ `main`) cùng `!IPGS.RemoteControl.CcuUI/Resources/libturbojpeg-deb/**/*.deb`, `scratch/`, `e2e-targets.json`, `.~lock.*#` (từ `origin/tamth`). Kiểm chứng `git check-ignore -v` xác nhận `bin/`, `obj/`, `TestResults/` bị chặn sạch (`0` tệp rác `bin/`/`obj/` lọt vào Git index) trong khi gói `.deb` ngoại lệ trong `CcuUI/Resources/libturbojpeg-deb/` và `mount-deb/` không bị che khuất.
   - **Nhận xét Review gắn nhãn Severity:**
     - **FYI:** `.gemini/shared/GOTCHAS.md` (1.508 dòng, cập nhật đến `G054`) có bảng mục lục lịch sử từ nhánh `tamth` đánh trùng mã `G041`, `G043` và khuyết `G031`–`G032`; không ảnh hưởng tra cứu kỹ thuật hay quá trình build/test, giữ nguyên trong phạm vi merge để bảo toàn 100% lịch sử `origin/tamth`.
     - **FYI:** `IPGS.RemoteControl.Tests` dùng `TargetFramework = net9.0` (6 project production dùng `net8.0`/`net8.0-windows`) và có sẵn 2 cảnh báo `SYSLIB0057` khi build — đây là baseline đã ghi nhận trong `CODE-GRAPH.md` v5.9.
4. **Phán quyết Two-Eyes Review:** **APPROVED** (Đạt 100% tiêu chí toàn vẹn code, tài liệu, cấu trúc Solution và `.gitignore`; cho phép chuyển sang Bước 2.1 Quality Gate).

## Artifact
- Biên bản Two-Eyes Merge Review & Handoff chỉ dẫn kiểm thử chi tiết tại `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-1.2-tech-lead-merge-review.md` (+ `.docx`)
- Cập nhật trạng thái dòng `1.2` (`✅`) tại `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md` (+ `.docx`)

## Quyết định quan trọng
- **Phán quyết `APPROVED` cho Merge Commit `29ec333`:** Xác nhận hợp nhất `--no-ff` giữa `main` và `origin/tamth` đạt độ toàn vẹn tuyệt đối (Zero-Data-Loss ở cả hai nhánh cha), không cần tạo commit sửa chữa trên code hay `.gitignore`.
- **Chuẩn hóa tiêu chí Quality Gate cho QA Engineer (Bước 2.1):** Chốt lệnh kiểm chứng bắt buộc gồm (1) `dotnet build IPGS.RemoteControl.sln --no-incremental` (`0 Error(s)`) và (2) bộ test hồi quy `Status!=KnownDefect` (`run-tests.bat regression` hoặc `dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"`), đối chiếu khớp mốc baseline `CODE-GRAPH.md` v5.9 & `TEST-CATALOG.md` (**1.206 Total: 1.170 Passed, 0 Failed, 36 Skipped `C13-E2E`**), tách bạch rõ với nhóm test gài bắt lỗi tồn đọng `Status=KnownDefect`.

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: Đã hoàn tất Two-Eyes Merge Review và cấp phán quyết `APPROVED` cho Merge Commit `29ec333`: đã xác minh `git diff` với cả 2 cha (`29ec333^1` & `29ec333^2`) bảo toàn 100% 504 tệp từ `origin/tamth` và 100% tài liệu `docs/architecture/*` (27 tệp) + `docs/plans/*` từ `main`; đã kiểm tra cấu trúc `IPGS.RemoteControl.sln` + 7 tệp `.csproj`, `.gitignore` (`0` file `bin/`/`obj/` bị track, `TestResults/` đã được ignore), `.gemini` là thư mục thật (145 tệp), và SHA256 của `scripts/md_to_docx_kztek.py` khớp 100% với bản trong `IPGS.RemoteControl.CcuUI/Resources/scripts/md_to_docx_kztek.py`.
- watch_out:
  1. **Lệnh Build bắt buộc:** Chạy `dotnet build IPGS.RemoteControl.sln --no-incremental` (tắt mọi tiến trình `IPGS.RemoteControl.CcuUI` nếu đang chạy để không khóa file output). Kỳ vọng: **0 Error(s)** (lưu ý `IPGS.RemoteControl.Tests` target `net9.0` có sẵn 2 warning `SYSLIB0057` là bình thường theo `CODE-GRAPH.md` v5.9).
  2. **Lệnh Test Regression chuẩn:** Bộ test xUnit trong `IPGS.RemoteControl.Tests` chia làm 2 nhóm theo `docs/testing/TEST-CATALOG.md` — có 23 case gắn `[Trait("Status", "KnownDefect")]` là test gài bắt defect mở có chủ đích (§3 `TEST-CATALOG.md`, sẽ Fail nếu chạy không filter). Để kiểm chứng Quality Gate hồi quy chuẩn, chạy `cmd /c run-tests.bat regression` hoặc `dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"`. Kỳ vọng khớp baseline v5.9: **Total: 1.206, Passed: 1.170, Failed: 0, Skipped: 36** (36 case `C13-E2E` tự động Skip khi không có `e2e-targets.json`). Có thể chạy thêm `--filter "Status=KnownDefect"` để ghi nhận riêng số lượng KnownDefect đúng bằng catalog (23 case), nhưng cổng chặn PASS/FAIL là `0 Failed` trên tập `Status!=KnownDefect`.
  3. **Timing & Script Parity:** Collection `TimingSensitive` chạy tuần tự (~25–30s), tuyệt đối không đặt timeout ngắn hay ngắt sớm; tuyệt đối không sửa lẻ `scripts/md_to_docx_kztek.py` vì `ScriptPackagingTests.BundledScripts_AreIdenticalToSourceScripts` kiểm tra khớp byte-for-byte với `CcuUI/Resources/scripts/md_to_docx_kztek.py`.
  4. **Không Push sớm:** Chỉ commit kết quả Bước 2.1 cục bộ trên `main` (`TestResults/` đã được `.gitignore` chặn sạch), **CHƯA `git push`** lên `origin` cho tới Bước 3.1.
- next_inputs: `IPGS.RemoteControl.sln` (7 projects: `KztekComponentAvalonia`, `CcuClient`, `CcuUI`, `ZcuAgent`, `WinAgent`, `ArmDrmAgent`, `Tests`), `run-tests.bat`, `docs/testing/TEST-CATALOG.md`, `code-graph/CODE-GRAPH.md` (v5.9 baseline), `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-2.1-qa-build-and-test-verification.md`.

## Commit
- Hash: (cập nhật trong commit hoàn tất Bước 1.2 trên `main`, review merge commit `29ec333`)
- Đã push: Chưa (chờ Bước 3.1 sau khi qua Quality Gate Bước 2.1).

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
