---
task: fast-scp-upload-192-168-21-33
created: 2026-11-19
updated: 2026-11-19
status: done
workflow: WF-FEATURE
priority: P1
---

# PLAN MASTER: Tăng tốc tải bộ cài Linux từ xa bằng SCP (`ScpClient` 64 KB) ưu tiên & SFTP (`32 KB` → `1 KB`) dự phòng trên `192.168.21.33`

> File này CHỈ chứa tổng quan và trạng thái. Chi tiết bằng chứng dọn dẹp trên `192.168.21.33`, kiểm chứng API `SSH.NET 2026.0.0` `ScpClient`, thiết kế kiến trúc bản vá, danh sách Test Case theo cụm `C06-ProvisioningInstall` (Rule R16) và Handoff Payload nằm trong từng file `steps/STEP-*.md`.

## 1. Bối cảnh & Vấn đề cần giải quyết

- **Hiện tượng thực tế trên `root@192.168.21.33`:**
  - Sau bản vá `PLAN-fix-remote-app-install-drop-2026-11-19`, `TryClampLinuxMtuForLargeTransfer` đã hạ `end0` MTU xuống `1400` (`TCP MSS = 1360`), triệt tiêu hoàn toàn lỗi rớt kết nối `10054 WSAECONNRESET`.
  - Tuy nhiên, vì `SshClientFactory.DefaultSftpBufferSize` bị ghim ở `4096u` (`4 KB`), mỗi lần tải gói `ilocker_latest_arm64_1.deb` (`148.86 MB`) qua SFTP tạo ra ~36.340 gói `SSH_FXP_WRITE` / `SSH_FXP_STATUS` khứ hồi. Trên board ARM64 RV1126B, tiến trình `/usr/lib/openssh/sftp-server` (`PID 305`) ngốn `94%` CPU và bị kẹt ở `~29.17 MB` (`30,591,974` bytes) sau ~18 phút.
- **Giải pháp thiết kế:**
  - **Kênh chính (Primary):** Dùng `Renci.SshNet.ScpClient` (`SSH.NET 2026.0.0`) với `BufferSize = 65536u` (`64 KB`), `OperationTimeout = 5 phút`, `KeepAliveInterval = 15s`, `RemotePathTransformation.ShellQuote`, kết hợp `TryClampLinuxMtuForLargeTransfer` (`MTU = 1400`) ở tầng TCP để truyền luồng thô trực tiếp qua `SSH_MSG_CHANNEL_DATA` (`scp -t`) với **0 overhead hàng đợi SFTP**.
  - **Kênh dự phòng (Fallback):** Nếu `scp` trên máy đích lỗi hoặc rớt kết nối, tự động kết nối lại `ssh` điều khiển, clamp lại MTU `1400`, và chuyển sang `SftpClient` với `DefaultSftpBufferSize = 32768u` (`32 KB` — an toàn nhờ `MTU = 1400` đã xử lý PMTUD ở tầng TCP), chỉ hạ xuống `PmtudSafeSftpBufferSize = 1024u` khi SFTP cần retry.

## 2. Phạm vi & Ràng buộc

- **Workflow:** `WF-FEATURE` (Priority: P1)
- **File code dự kiến sửa (Step 2):**
  - `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
  - `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`
  - `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs` (`[Trait("Cluster", "C06-ProvisioningInstall")]`)
  - `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs` (`[Trait("Cluster", "C06-ProvisioningInstall")]`)
- **Ràng buộc Step 1:** KHÔNG sửa bất kỳ file `.cs` nào trong Step 1; dọn dẹp phiên `sftp-server` treo trên `.33`, kiểm tra `scp` trên `.33`, xác minh API `ScpClient` của `SSH.NET 2026.0.0`, lập kế hoạch + thiết kế chi tiết và xuất `.docx`.

## 3. Phases & Steps

| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|---|---|---|---|---|
| 1 | Dọn dẹp `sftp-server` treo trên `192.168.21.33`, kiểm tra `scp`, xác minh API `SSH.NET` `ScpClient` & Thiết kế giải pháp + Test Plan (`C06-ProvisioningInstall`) | task-planner, tech-lead | ✅ Hoàn thành | `steps/STEP-01-design.md` | 2026-11-19 |
| 2 | Triển khai `CreateScp` + `ExecuteLinuxUploadWithFallback` (`SshClientFactory.cs`, `RemoteAppInstallService.cs`), cập nhật & bổ sung tests `TC_APP_15`..`17` (`C06-ProvisioningInstall`) & Tech Lead Review (`/verify-pr`) | senior-developer, tech-lead | ✅ Hoàn thành | `steps/STEP-02-implement-and-tests.md` | 2026-11-19 |
| 3 | Kiểm chứng tốc độ upload thực tế gói `141.97 MB` trên `root@192.168.21.33`, Full Regression (`Status!=KnownDefect`), cập nhật `CODE-GRAPH`/`GOTCHAS`/`TEST-CATALOG` & QA Sign-off | qa-engineer, qa-lead, devops-engineer | ✅ Hoàn thành | `steps/STEP-03-verify-and-regression.md` | 2026-11-19 |

## 4. Artifacts dự kiến (tổng)

- [x] `docs/plans/PLAN-fast-scp-upload-192-168-21-33-2026-11-19/PLAN-MASTER.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fast-scp-upload-192-168-21-33-2026-11-19/steps/STEP-01-design.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fast-scp-upload-192-168-21-33-2026-11-19/steps/STEP-02-implement-and-tests.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fast-scp-upload-192-168-21-33-2026-11-19/steps/STEP-03-verify-and-regression.md` (+ `.docx`)
- [x] `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
- [x] `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`
- [x] `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs`
- [x] `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs`
- [x] `code-graph/CODE-GRAPH.md`, `.gemini/shared/GOTCHAS.md`, `docs/testing/TEST-CATALOG.md` (+ `.docx`)

## 5. Lịch sử cập nhật

| Ngày | Cập nhật | Agent |
|---|---|---|
| 2026-11-19 | Khởi tạo plan `PLAN-fast-scp-upload-192-168-21-33-2026-11-19` và hoàn thành Step 1: dọn dẹp `sftp-server` (`PID 305`, file dở `/root/ilocker_latest_arm64_1.deb` `30,591,974` bytes) trên `root@192.168.21.33`, xác nhận `/usr/bin/scp` (`OpenSSH_10.0p2 Debian-7+deb13u4`), kiểm chứng API `Renci.SshNet.ScpClient` (`SSH.NET 2026.0.0`), hoàn tất thiết kế & Handoff Payload cho Step 2 | task-planner, tech-lead |
| 2026-11-19 | Hoàn thành Step 2a & 2b (`APPROVED`): triển khai `CreateScp` (`64 KB`), `DefaultSftpBufferSize = 32768u`, `ResolveLinuxUploadDirectory`, `UploadInstallerViaScp`, `ExecuteLinuxUploadWithFallback`; bổ sung `TC_APP_15`..`17`; Tech Lead review độc lập PASS (`0` lỗi/cảnh báo build, `212/212` cụm `C06-ProvisioningInstall`, `912/912` `Status!=KnownDefect`) & bàn giao Step 3 | senior-developer, tech-lead |
| 2026-11-19 | Hoàn thành Step 3a & 3b (`APPROVED — 0 P0/P1`): E2E thực tế trên `root@192.168.21.33` (`ilocker_latest_arm64_1.deb` `141.97 MiB`) clamp `end0` `1500`→`1400`, upload SCP `64 KB` trong **`41.382 s`** (**`3.43 MB/s`**, ~36× nhanh hơn `4 KB` SFTP), tổng `InstallAsync` `151.224 s`, `ilocker-fb: active`; Release build `0 Warning(s), 0 Error(s)`; `C06-ProvisioningInstall` `212/212 Passed`; `Status!=KnownDefect` `912 Passed, 0 Failed, 36 Skipped, 948 Total`; đồng bộ `G051`, `CODE-GRAPH.md` v5.2, `TEST-CATALOG.md` & xuất `.docx` | qa-engineer, qa-lead, devops-engineer |

---
**Status icons:** ⬜ Pending | 🔄 In Progress | ✅ Hoàn thành | 🛑 Blocked | ⏭️ Skipped
