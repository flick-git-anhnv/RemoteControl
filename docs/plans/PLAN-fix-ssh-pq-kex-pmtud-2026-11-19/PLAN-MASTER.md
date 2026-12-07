---
task: fix-ssh-pq-kex-pmtud
created: 2026-11-19
updated: 2026-11-19
status: done
workflow: WF-BUGFIX
priority: P1
---

# PLAN MASTER: Sửa lỗi treo bắt tay SSH hậu lượng tử (`SSH.NET 2026.0.0`) qua PMTUD Black Hole & `PerSourcePenalties`

> File này CHỈ chứa tổng quan và trạng thái. Chi tiết phân tích Root Cause, thiết kế kỹ thuật, danh sách Test Case theo Defect Cluster, đặc tả Rule R16 và Handoff Payload nằm trong từng file `steps/STEP-*.md`.

## 1. Mô tả yêu cầu & Root Cause

- **Hiện tượng lỗi:**
  1. `SSH.NET 2026.0.0` mặc định ưu tiên các thuật toán KEX hậu lượng tử kích thước gói lớn (`mlkem768x25519-sha256`, `sntrup761x25519-sha512`, `sntrup761x25519-sha512@openssh.com`) khi đàm phán với Debian 13 (`OpenSSH_10.0p2`). Khi đi qua cầu Wi-Fi↔Ethernet có **PMTUD Black Hole** (gói lớn bị drop âm thầm không trả ICMP Fragmentation Needed về client), bắt tay SSH bị treo cho tới khi timeout (tham chiếu `.gemini/shared/GOTCHAS.md` G005, G047).
  2. Quá trình polling 30 giây định kỳ của `ConnectionEntryWindow` (`RefreshResourcesPeriodicallyAsync` / `RefreshList`) gọi `ComputerStatusChecker.ProbeAsync` kích hoạt `Task.Run` mở phiên SSH nền (fire-and-forget) mà chưa có khóa chống mở chồng cho cùng `host:sshPort`, đồng thời `ssh.Disconnect()` chỉ nằm sau `FetchSystemMetricsOverSshAsync` (không nằm trong `finally`). Khi kết nối SSH treo/lặp lại, `sshd` trên Debian 13 ghi nhận `exceeded LoginGraceTime` và kích hoạt `PerSourcePenalties` (`"Not allowed at this time"`), làm chặn toàn bộ tác vụ SSH từ CCU.
- **Chi tiết thiết kế:** xem `steps/STEP-01-design.md`.

## 2. Phạm vi & Ràng buộc

- **Workflow:** `WF-BUGFIX` (Priority: P1)
- **File code dự kiến sửa (Step 2):**
  - `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
  - `IPGS.RemoteControl.CcuClient/ComputerStatusChecker.cs`
  - `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs` (`[Trait("Cluster", "C06-ProvisioningInstall")]`)
  - `IPGS.RemoteControl.Tests/ComputerStatusCheckerTests.cs` (`[Trait("Cluster", "C08-DeviceMgmt")]`)
- **File quy trình/rules dự kiến sửa (Step 2):**
  - `.gemini/shared/CORE.md` (bảng `R16` + `.docx`)
  - `RULES.md` (§5.3 + `.docx`)
  - `GEMINI.md` (§15.6 + `.docx`)
- **Ràng buộc Step 1:** KHÔNG sửa mã nguồn C# hay file rules trong Step 1; chỉ khảo sát, chốt thiết kế & xuất `.docx` cho các file plan.

## 3. Phases & Steps

| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1 | Phân tích Root Cause, Thiết kế Fix `SshClientFactory` & `ComputerStatusChecker`, Audit Test Cases (`C06`/`C08`) & Chốt cập nhật Rule R16 (Defect Cluster) | tech-lead, task-planner | ✅ Hoàn thành | `steps/STEP-01-design.md` | 2026-11-19 09:01 |
| 2 | Triển khai Fix C# (`SshClientFactory.cs`, `ComputerStatusChecker.cs`), Unit Tests (`C06`/`C08`), Cập nhật Rule R16 (Defect Cluster) & Tech Lead Review (`/verify-pr`) | senior-developer, tech-lead | ✅ Hoàn thành | `steps/STEP-02-implement-and-tests.md` | 2026-11-19 09:11 |
| 3 | Kiểm thử thực tế trên Debian 13 (`OpenSSH_10.0p2`) qua cầu Wi-Fi↔Ethernet, Full Regression (`Status!=KnownDefect`), cập nhật `CODE-GRAPH`/`GOTCHAS` & QA Sign-off | qa-engineer, devops-engineer, qa-lead | ✅ Hoàn thành | `steps/STEP-03-verify-and-signoff.md` | 2026-11-19 09:22 |

## 4. Artifacts dự kiến (tổng)

- [x] `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/PLAN-MASTER.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/steps/STEP-01-design.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/steps/STEP-02-implement-and-tests.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/steps/STEP-03-verify-and-signoff.md` (+ `.docx`)
- [x] `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
- [x] `IPGS.RemoteControl.CcuClient/ComputerStatusChecker.cs`
- [x] `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs`
- [x] `IPGS.RemoteControl.Tests/ComputerStatusCheckerTests.cs`
- [x] `.gemini/shared/CORE.md`, `RULES.md`, `GEMINI.md` (+ `.docx`)
- [x] `code-graph/CODE-GRAPH.md` (+ `.docx`; `.pdf` chưa xuất được do thiếu LibreOffice/docx2pdf/pandoc) & `.gemini/shared/GOTCHAS.md` (cập nhật G047 + `.docx`) & `docs/testing/TEST-CATALOG.md` (+ `.docx`)

## 5. Lịch sử cập nhật

| Ngày | Cập nhật | Agent |
|------|----------|-------|
| 2026-11-19 | Khởi tạo plan `PLAN-fix-ssh-pq-kex-pmtud-2026-11-19` và hoàn thành Bước 1 (audit mã nguồn & test hiện tại, chốt thiết kế `SshClientFactory` loại PQ KEX & `ComputerStatusChecker` in-flight dedupe + `finally Disconnect`, chốt nội dung làm rõ Defect Cluster trong Rule R16) | tech-lead, task-planner |
| 2026-11-19 | Hoàn thành Bước 2: triển khai fix `SshClientFactory.cs` & `ComputerStatusChecker.cs`, bổ sung unit tests `C06`/`C08`, đồng bộ Rule R16 (Defect Cluster) + `.docx`, build Release 0 warning/0 error, regression `888 Passed / 0 Failed / 36 live-E2E Skipped`, Tech Lead Review `APPROVED` | senior-developer, tech-lead |
| 2026-11-19 | Hoàn thành Bước 3: kiểm thử thực tế trên Debian 13 `192.168.21.33`/`192.168.21.59` (`20/20` SSH/SFTP `KEX=curve25519-sha256`, `ProbeAsync` 5 lời gọi song song chỉ mở 1 phiên `sshd-session`, `0` `PerSourcePenalties`, dummy `.deb` trên `.59` PASS), build Release & Debug, regression `897 Passed / 27 Skipped / 0 Failed` kèm E2E `.59` (`888 Passed / 36 Skipped / 0 Failed` offline), cập nhật `CODE-GRAPH.md` v4.8 + `GOTCHAS.md` `G047` + `TEST-CATALOG.md` + `.docx`, QA Lead Sign-off `APPROVED (0 P0/P1 bug)` | qa-engineer, devops-engineer, qa-lead |

---
**Status icons:** ⬜ Pending | 🔄 In Progress | ✅ Hoàn thành | 🛑 Blocked | ⏭️ Skipped
