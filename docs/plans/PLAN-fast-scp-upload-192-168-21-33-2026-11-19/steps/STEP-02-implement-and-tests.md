---
step: 2
title: Triển khai CreateScp & ExecuteLinuxUploadWithFallback (SshClientFactory, RemoteAppInstallService), Tests TC_APP_15..17 & Tech Lead Review (/verify-pr)
agents: [senior-developer, tech-lead]
status: done
started: 2026-11-19
completed: 2026-11-19
---

# STEP 02: Triển khai `CreateScp` & `ExecuteLinuxUploadWithFallback`, Bổ sung Tests `TC_APP_15`..`17` & Tech Lead Review (`/verify-pr`)

## 1. Mục tiêu Step 2

1. Nhận Handoff Payload từ `steps/STEP-01-design.md`.
2. Triển khai bản vá trong:
   - `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
   - `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`
3. Cập nhật & bổ sung Unit/Fault-Injection Tests trong:
   - `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs` (`CreateSftp_*` update `32768u` + `TC_APP_15`)
   - `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs` (`TC_APP_16`, `TC_APP_17`, `[Trait("Cluster", "C06-ProvisioningInstall")]`)
4. Chạy build Release + test cụm `C06-ProvisioningInstall` + full regression (`Status!=KnownDefect`), lập báo cáo `/verify-pr` và thực hiện Tech Lead Code Review.

## 2. Checklist Thực thi

- [x] Cập nhật `IPGS.RemoteControl.CcuClient/SshClientFactory.cs` (`DefaultScpBufferSize = 65536u`, `DefaultScpOperationTimeout = 5m`, `DefaultSftpBufferSize = 32768u`, `CreateScp`, `Harden<T>`).
- [x] Cập nhật `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs` (`ResolveLinuxUploadDirectory`, `UploadInstallerViaScp`, `ExecuteLinuxUploadWithFallback`, `UploadLinuxInstallerWithRetry`, log `InstallAsync`).
- [x] Cập nhật `SshClientFactoryTests.cs` & bổ sung `TC_APP_15`..`TC_APP_17` trong `RemoteAppManagementTests.cs`.
- [x] Chạy `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` (`0 Error(s), 0 Warning(s)`).
- [x] Chạy `dotnet test --filter "Cluster=C06-ProvisioningInstall"` (`212/212 Passed`) & `dotnet test --filter "Status!=KnownDefect"` (`912/912 Passed, 0 Failed, 36 Skipped`).
- [x] Tech Lead review & ghi Handoff Log cho Step 3.

## 3. Ghi chú Triển khai (Step 2a — Senior Developer)

- **`IPGS.RemoteControl.CcuClient/SshClientFactory.cs`:**
  - Thêm `DefaultScpBufferSize = 64 * 1024` (`65536u`) và `DefaultScpOperationTimeout = TimeSpan.FromMinutes(5)`.
  - Nâng `DefaultSftpBufferSize` từ `4 * 1024` lên `32 * 1024` (`32768u`), giữ `PmtudSafeSftpBufferSize = 1024u`.
  - Thêm `CreateScp(host, port, username, password)` và `CreateScp(host, port, username, params PrivateKeyFile[] keys)` sử dụng `RemotePathTransformation.ShellQuote` + `Harden(...)`.
  - Cập nhật `Harden<T>` để cấu hình `ScpClient` (`BufferSize = DefaultScpBufferSize`, `OperationTimeout = DefaultScpOperationTimeout`).
- **`IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`:**
  - Thêm `ResolveLinuxUploadDirectory(SshClient? ssh)` kiểm tra nhanh `$HOME` (tồn tại & ghi được) so với `/tmp` ngay trên phiên `ssh` điều khiển.
  - Thêm `UploadInstallerViaScp(...)` sử dụng `SshClientFactory.CreateScp`, `FileInfo(options.AppInstallerFile)` + `remotePath` đầy đủ, sự kiện `Uploading` throttle theo từng `1%` (`0%..100% (X/Y MB, Z MB/s)` + log mốc `25%`), hỗ trợ `CancellationToken` và `Disconnect()`/`Dispose()` an toàn.
  - Thêm `ExecuteLinuxUploadWithFallback(...)` ưu tiên SCP; ném thẳng nếu `OperationCanceledException` hoặc `SshAuthenticationException`/`ArgumentException`/`FileNotFoundException`/`DirectoryNotFoundException`/`UnauthorizedAccessException`; ngược lại log cảnh báo, gọi `beforeRetryAction?.Invoke(0, ex)` (re-connect SSH + clamp MTU 1400) và ủy quyền `ExecuteUploadWithRetry(..., maxAttempts: 2)` cho SFTP (`32768u` → `1024u`). Giữ nguyên hợp đồng `ExecuteUploadWithRetry` cho `TC_APP_12`.
  - Nối `UploadLinuxInstallerWithRetry` sang `ExecuteLinuxUploadWithFallback` và cập nhật log pha 1 trong `InstallAsync` (`--- [1/2] Tải ứng dụng lên máy đích qua SCP/SFTP ---`).
- **`IPGS.RemoteControl.Tests/` (`[Trait("Cluster", "C06-ProvisioningInstall")]`):**
  - `SshClientFactoryTests.cs`: cập nhật `CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive` (`32768u`) và thêm `TC_APP_15_CreateScp_Configures64KbBufferSize_OperationTimeout_KeepAlive_AndHardenedKex`.
  - `RemoteAppManagementTests.cs`: thêm `TC_APP_16_ExecuteLinuxUploadWithFallback_UsesScpFirst_AndSkipsSftpWhenScpSucceeds` và `TC_APP_17_ExecuteLinuxUploadWithFallback_WhenScpFails_FallsBackToSftpWithMtuReclampAndRetry`.

## 4. Kết quả Tech Lead Review (Step 2b — Two-Eyes Principle)

- **Phán quyết:** `APPROVED` (Tech Lead L3 — kiểm tra độc lập toàn bộ diff & chạy lại build/tests).
- **Kiểm tra code độc lập:**
  - `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`: xác nhận `DefaultScpBufferSize = 65536u`, `DefaultScpOperationTimeout = TimeSpan.FromMinutes(5)`, `DefaultSftpBufferSize = 32768u`, `PmtudSafeSftpBufferSize = 1024u`; cả 2 overload `CreateScp` truyền `RemotePathTransformation.ShellQuote` qua `Harden<T>`; `Harden<T>` cấu hình `KeepAliveInterval = 15s`, `BufferSize`, `OperationTimeout`, loại PQ KEX và gắn `ServerIdentificationReceived`.
  - `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`:
    - `ResolveLinuxUploadDirectory(SshClient? ssh)`: kiểm tra `$HOME` tồn tại & ghi được, fallback `/tmp`, xử lý `ssh == null || !ssh.IsConnected` và ngoại lệ, không có tham số người dùng nên không có rủi ro injection.
    - `UploadInstallerViaScp`: dùng `using var scp` (đảm bảo `Dispose()`), gọi `scp.Upload(FileInfo, remotePath)` với đường dẫn đích đầy đủ, throttle sự kiện `Uploading` theo `1%` và log mỗi `25%`, đăng ký `CancellationToken` ngắt kết nối và `Disconnect()` an toàn trong `finally`.
    - `ExecuteLinuxUploadWithFallback`: không retry/fallback với `OperationCanceledException`, `SshAuthenticationException`, `ArgumentException`, `FileNotFoundException`, `DirectoryNotFoundException`, `UnauthorizedAccessException`; các lỗi SCP khác log cảnh báo, gọi `beforeRetryAction?.Invoke(0, ex)` (reconnect SSH + clamp MTU `1400`) và fallback sang `ExecuteUploadWithRetry(..., maxAttempts: 2)` cho SFTP (`32768u` → `1024u`), giữ nguyên hợp đồng cho `TC_APP_12`.
  - `IPGS.RemoteControl.Tests/`: `CreateSftp_*` cập nhật `32768u`; `TC_APP_15`, `TC_APP_16`, `TC_APP_17` bao phủ đầy đủ cấu hình `ScpClient`, ưu tiên SCP và fallback SFTP + non-transient exceptions.
- **Kết quả Build & Rule R16 Test Execution (Tech Lead chạy độc lập):**
  - `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` → `Build succeeded. 0 Warning(s), 0 Error(s)`.
  - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build -c Release --filter "Cluster=C06-ProvisioningInstall" -v normal` → `212/212 Passed, 0 Failed, 0 Skipped`.
  - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build -c Release --filter "Status!=KnownDefect" -v minimal` → `912/912 Passed, 0 Failed, 36 Skipped` (36 E2E cần VM/thiết bị thật).

## 5. Handoff Payload cho Step 3 (QA Engineer)

```yaml
handoff:
  from_step: 2b
  to_step: 3
  reviewer_verdict: APPROVED
  target_device: "root@192.168.21.33:22"
  live_test_scope:
    action: "RemoteAppInstallService.InstallAsync"
    installer_file: "ilocker_latest_arm64_1.deb (141.97 MB)"
    measurements_required:
      - "Xác nhận log pha 1 sử dụng kênh SCP (64 KB buffer) và KHÔNG fallback sang SFTP"
      - "Đo chính xác thời gian upload SCP (giây) và tốc độ truyền trung bình (MB/s)"
      - "Xác nhận cài đặt gói .deb thành công sau khi upload"
      - "Kiểm tra trên .33 không còn sftp-server treo và file tạm được dọn sạch"
  regression_and_docs:
    - "Full Regression: dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj -c Release --filter \"Status!=KnownDefect\""
    - "Cập nhật code-graph/CODE-GRAPH.md, .gemini/shared/GOTCHAS.md, docs/testing/TEST-CATALOG.md"
    - "QA Sign-off & cập nhật steps/STEP-03-verify-and-regression.md + PLAN-MASTER.md"
```
