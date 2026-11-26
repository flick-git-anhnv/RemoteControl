---
task: fix-remote-app-install-root
created: 2026-11-18
updated: 2026-11-19
status: done
workflow: WF-BUGFIX
priority: P1
---

# PLAN MASTER: Sửa lỗi `RemoteAppInstallService` cho SSH `root` & `ilocker` + Bổ sung Rule R16

> File này CHỈ chứa tổng quan và trạng thái. Chi tiết thiết kế, danh sách test case, nội dung Rule R16 và Handoff Payload nằm trong từng file `steps/STEP-*.md`.

## 1. Mô tả yêu cầu & Root Cause

### Yêu cầu 1 — Fix `RemoteAppInstallService.cs` & `RemoteAppInstallWindow.axaml.cs` (SSH `root`, mọi user Linux, và hỗ trợ `ilocker`)
- **Nguyên nhân gốc đã xác định trong Bước 1:**
  1. `UploadInstaller` trong `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs` (dòng 562) hardcode đường dẫn `/home/{username}/{fileName}`, trong khi user `root` có home directory là `/root` (gây lỗi SFTP `No such file`), đồng thời `InstallAsync` (dòng 304) chạy lệnh cài đặt trên `$HOME/{fileName}` nên không đồng nhất với đường dẫn upload và **không có khối `finally` xóa file tạm trên Linux** (khác với `InstallOnWindowsTarget` đã có `finally` dọn file tạm).
  2. Mọi lệnh đặc quyền Linux trong `InstallAsync` (dòng 310, 316), `UninstallAsync` (dòng 469, 477, 484, 492, 497) đều hardcode `sudo -S -p ''`, và `RunSudoCommand` (dòng 598) ghi password vào stdin; khi SSH là `root` (`id -u == 0`) trên board nhúng tối giản thường không cài `sudo` hoặc không cần `sudo`.
  3. Thiếu hỗ trợ `ilocker`:
     - `LinuxListAppsCommand` (dòng 219–223) chỉ lọc `kztek|ipgs|kiosk`, bỏ sót gói `ilocker`.
     - `dpkg -i` không có `--force-confdef --force-confold` và `DEBIAN_FRONTEND=noninteractive`, dẫn đến treo/lỗi prompt conffile `/etc/default/ilocker` trong phiên SSH non-interactive.
     - `LaunchAsync` (dòng 536–545) chỉ tìm `.desktop` và binary trong `/usr/bin|/usr/games|/opt`, chưa nhận diện & khởi động/restart systemd `.service` unit (ưu tiên unit `enabled` như `ilocker-fb.service`).
     - `RemoteAppInstallWindow.OnLaunchClick` (`IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`, dòng 224–231) không truyền `SudoPassword` vào `RemoteAppInstallOptions` (và `LaunchAsync` dòng 547 truyền `string.Empty`), làm user thường trên Ubuntu/Lubuntu không chạy được `sudo systemctl restart`.

### Yêu cầu 2 — Bổ sung Rule R16 đồng bộ vào `RULES.md`, `.gemini/shared/CORE.md`, `GEMINI.md`
- **Kết quả kiểm tra hiện trạng:** Bảng Rules cứng trong `.gemini/shared/CORE.md` (§6) hiện dừng ở `R1`–`R15`; `RULES.md` (§5.1–§5.2) và `GEMINI.md` (§15.1–§15.5) mới quy định cập nhật tài liệu SDLC/test docs khi đổi AC nhưng **chưa có Rule cứng bắt buộc rà soát, cập nhật và bổ sung test case tự động liên quan mỗi khi sửa code**.
- Cần bổ sung **Rule R16** đồng bộ vào cả 3 file (`RULES.md`, `.gemini/shared/CORE.md`, `GEMINI.md`) kèm xuất `.docx` theo Rule R1.

## 2. Phạm vi & Ràng buộc
- **Workflow:** `WF-BUGFIX` (Priority: P1)
- **File code dự kiến sửa (Step 2):**
  - `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`
  - `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`
  - `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs` (bổ sung unit test `TC_APP_01`..`TC_APP_07`)
- **File quy trình/rules dự kiến sửa (Step 2):**
  - `.gemini/shared/CORE.md` (+ `.docx`)
  - `RULES.md` (+ `.docx`)
  - `GEMINI.md` (+ `.docx`)
- **Không sửa code trong Step 1:** Step 1 chỉ đọc mã nguồn, phân tích, lập plan & chốt thiết kế/spec.

## 3. Phases & Steps

| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1 | Phân tích Root Cause, Thiết kế Fix `RemoteAppInstallService` (`root` & `ilocker`), Liệt kê Test Cases & Chốt Spec Rule R16 | tech-lead, task-planner | ✅ Hoàn thành | `steps/STEP-01-design-and-rule-spec.md` | 2026-11-18 16:47 |
| 2 | Triển khai Fix C# (`RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`), Unit Tests (`TC_APP_01`..`07`), Cập nhật Rule R16 (`RULES.md`, `CORE.md`, `GEMINI.md` + `.docx`) & `/verify-pr` | senior-developer, tech-lead | ✅ Hoàn thành | `steps/STEP-02-implement-fix-tests-and-rules.md` | 2026-11-18 17:00 |
| 3 | Kiểm thử thực tế trên thiết bị (`root` + `ilocker` + Ubuntu/Lubuntu non-root), Full Regression & QA Sign-off + Cập nhật `CODE-GRAPH.md` / `GOTCHAS.md` | qa-engineer, devops-engineer, qa-lead | ✅ Hoàn thành | `steps/STEP-03-verify-on-device-and-signoff.md` | 2026-11-19 08:27 |

## 4. Artifacts dự kiến (tổng)
- [x] `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/PLAN-MASTER.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/steps/STEP-01-design-and-rule-spec.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/steps/STEP-02-implement-fix-tests-and-rules.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/steps/STEP-03-verify-on-device-and-signoff.md` (+ `.docx`)
- [x] `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`
- [x] `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`
- [x] `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs`
- [x] `RULES.md` (+ `RULES.docx`), `.gemini/shared/CORE.md` (+ `CORE.docx`), `GEMINI.md` (+ `GEMINI.docx`)
- [x] `code-graph/CODE-GRAPH.md` (v4.7 + `CODE-GRAPH.docx`)
- [x] `.gemini/shared/GOTCHAS.md` (`G046`, `G047` + `GOTCHAS.docx`)

## 5. Lịch sử cập nhật
| Ngày | Cập nhật | Agent |
|------|----------|-------|
| 2026-11-18 | Tạo plan `PLAN-fix-remote-app-install-root-2026-11-18` và hoàn thành Bước 1 (thiết kế chi tiết `RemoteAppInstallService` cho `root`/`ilocker`, audit test suite, chốt nội dung Rule R16) | tech-lead, task-planner |
| 2026-11-18 | Hoàn thành Bước 2: Fix `RemoteAppInstallService.cs` & `RemoteAppInstallWindow.axaml.cs`, bổ sung `TC_APP_01`..`TC_APP_07`, đồng bộ Rule R16 (`RULES.md`, `CORE.md`, `GEMINI.md` + `.docx`), Tech Lead Review `APPROVED` (871 passed, 0 failed) | senior-developer, tech-lead |
| 2026-11-19 | Hoàn thành Bước 3: Verify thực tế trên `192.168.21.59` (`ilocker`, `ilocker-fb.service`) & `192.168.21.33` (`.deb` conffile, launch, `dpkg -P`), Full Regression (`880/907` kèm E2E `.59`, `871/907` offline, 0 failed), QA Lead Sign-off `APPROVED (0 P0/P1 bug)`, cập nhật `CODE-GRAPH.md` v4.7 (+ `.docx`) & `GOTCHAS.md` (`G046`, `G047` + `.docx`) | qa-engineer, devops-engineer, qa-lead |

---
**Status icons:** ⬜ Pending | 🔄 In Progress | ✅ Hoàn thành | 🛑 Blocked | ⏭️ Skipped
