---
step: 2
title: Triển khai Fix C# (SshClientFactory, RemoteAppInstallService, RemoteAppInstallWindow), Unit & Fault-Injection Tests (C06) & Tech Lead Review (/verify-pr)
agents: [senior-developer, tech-lead]
status: done
started: 2026-11-19 12:08
completed: 2026-11-19 12:22
---

# STEP 02: Triển khai Fix C# (`SshClientFactory.cs`, `RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`), Unit & Fault-Injection Tests (`C06-ProvisioningInstall`) & Tech Lead Review (`/verify-pr`)

## 1. Mục tiêu Step 2

1. Nhận Handoff Payload từ `steps/STEP-01-triage-and-design.md` (KHÔNG suy luận lại).
2. Triển khai bản vá trong:
   - `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
   - `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`
   - `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`
3. Bổ sung đầy đủ Unit Tests & Fault-Injection Tests trong:
   - `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs` (`[Trait("Cluster", "C06-ProvisioningInstall")]`)
   - `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs` (`TC_APP_08`..`TC_APP_14`, `[Trait("Cluster", "C06-ProvisioningInstall")]`)
4. Chạy build Release + test cụm `C06-ProvisioningInstall` + regression (`Status!=KnownDefect`), lập báo cáo `/verify-pr` và thực hiện Tech Lead Code Review.

## 2. Checklist Thực thi

- [x] Cập nhật `IPGS.RemoteControl.CcuClient/SshClientFactory.cs` (`DefaultSftpBufferSize = 4096u`, `PmtudSafeSftpBufferSize = 1024u`, `DefaultKeepAliveInterval = 15s`, `DefaultSftpOperationTimeout = 3m`, gán trong `Harden<T>`).
- [x] Cập nhật `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`:
  - [x] `BuildLinuxPmtudMtuClampCommand` + `TryClampLinuxMtuForLargeTransfer`
  - [x] `IsTransientSshOrNetworkException` + `ExecuteUploadWithRetry` / `UploadLinuxInstallerWithRetry`
  - [x] `BuildLinuxPreUninstallStopServicesCommand` + `BuildLinuxPostUninstallCleanupCommand` + `ExecuteLinuxUninstallCore` (chịu lỗi post-purge cleanup `10060`/`10054` & reconnect verify sau `dpkg -P` qua `TryVerifyPackagePurgedAfterDrop`)
  - [x] `RunSudoCommand` hỗ trợ `TimeSpan? commandTimeout` & `CancellationToken`
- [x] Cập nhật `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs` (gọi `LoadInstalledPackagesAsync()` sau khi cài/gỡ thành công).
- [x] Bổ sung unit tests trong `SshClientFactoryTests.cs` (`CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive`) và `RemoteAppManagementTests.cs` (`TC_APP_08`..`TC_APP_14`).
- [x] Chạy `dotnet test --filter "Cluster=C06-ProvisioningInstall"` (`209/209 Passed`) và `dotnet test --filter "Status!=KnownDefect"` (`909 Passed, 0 Failed, 36 Skipped, 945 Total`).
- [x] Tech Lead review & ghi Handoff Log cho Step 3.

## 3. Ghi chú Triển khai Step 2a (Senior Developer)

1. **`IPGS.RemoteControl.CcuClient/SshClientFactory.cs`:**
   - Thêm các hằng số `DefaultSftpBufferSize = 4096u` (`4 * 1024`), `PmtudSafeSftpBufferSize = 1024u`, `DefaultKeepAliveInterval = TimeSpan.FromSeconds(15)` và `DefaultSftpOperationTimeout = TimeSpan.FromMinutes(3)`.
   - Trong `Harden<T>(T client, Func<string?, bool> shouldAvoidCurve25519)`: đặt `client.KeepAliveInterval = DefaultKeepAliveInterval;` cho mọi `BaseClient`; nếu `client is SftpClient sftp`, tự động đặt `sftp.BufferSize = DefaultSftpBufferSize` và `sftp.OperationTimeout = DefaultSftpOperationTimeout` (thay vì `32 KB` và `-1` vô hạn mặc định của SSH.NET).
2. **`IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`:**
   - **Pre-SFTP Linux MTU Clamp (`BuildLinuxPmtudMtuClampCommand` + `TryClampLinuxMtuForLargeTransfer`):** Trước khi mở phiên `SftpClient` trên máy đích Linux trong `InstallAsync`, chạy lệnh hạ nóng MTU của interface default route (`ip -4 route show default`) từ `> 1400` xuống `1400` trên phiên `ssh` điều khiển đang mở sẵn. Nhờ đó kernel Linux quảng bá `TCP MSS = 1360` ngay từ gói `SYN-ACK` của kết nối SFTP kế tiếp, giữ mọi gói IP `<= 1400` bytes (đi lọt 100% qua cầu Wi-Fi↔Ethernet có PMTUD Black Hole ở ngưỡng `1466` bytes).
   - **Resilient SFTP Upload with Retry (`IsTransientSshOrNetworkException` + `ExecuteUploadWithRetry` + `UploadLinuxInstallerWithRetry`):**
     - `IsTransientSshOrNetworkException` nhận diện chính xác Winsock `10054 WSAECONNRESET` (`"An existing connection was forcibly closed by the remote host."`), `10060 WSAETIMEDOUT` (`"A connection attempt failed because the connected party did not properly respond..."`), `SocketException`, `SshConnectionException`, `SshOperationTimeoutException`, `IOException` bọc `SocketException`, đồng thời loại trừ dứt khoát `SftpPermissionDeniedException`, `SftpPathNotFoundException`, `SshAuthenticationException`, `ArgumentException`, `FileNotFoundException`, `OperationCanceledException`.
     - `ExecuteUploadWithRetry` & `UploadLinuxInstallerWithRetry` thử lại tối đa 3 lần: lần 1 dùng `DefaultSftpBufferSize` (`4096u`), từ lần 2 trở đi hạ xuống `PmtudSafeSftpBufferSize` (`1024u`), tự động kết nối lại `ssh` điều khiển (nếu rớt) và gọi lại `TryClampLinuxMtuForLargeTransfer` trước khi mở phiên `SftpClient` mới.
     - Trước khi chạy `dpkg -i` với gói `.deb` có tên chứa `ilocker`, dừng best-effort `ilocker-fb.service` qua `BuildLinuxPreUninstallStopServicesCommand("ilocker")` để tránh ghi đè `/opt/ilocker` khi app đang mở camera/DRM/VPU.
     - Trong khối `finally` của `InstallAsync`: nếu phiên `ssh` điều khiển bị đóng giữa chừng khi xảy ra lỗi upload SFTP, tự động kết nối lại `ssh.Connect()` trong `try/catch` để vẫn thực thi `rm -f` dọn sạch file bộ cài tạm trên máy đích.
   - **Pre-Uninstall Service Stop & Resilient Post-Purge Cleanup (`BuildLinuxPreUninstallStopServicesCommand`, `BuildLinuxPostUninstallCleanupCommand`, `ExecuteLinuxUninstallCore`, `TryVerifyPackagePurgedAfterDrop`):**
     - Trước khi chạy `dpkg -P`, dừng nhẹ nhàng các systemd unit thuộc package (`dpkg -L` + `systemctl list-units --type=service --state=running`) kèm `sync`.
     - Nếu `dpkg -P` bị gián đoạn kết nối ở giây cuối, `TryVerifyPackagePurgedAfterDrop` thử kết nối lại SSH và chạy `BuildLinuxPackageInstalledCheckCommand`: nếu package đã được gỡ sạch (`installedRc != 0`), ghi nhận gỡ thành công.
     - Sau khi `dpkg -P` trả về `0`, chạy lệnh gộp `BuildLinuxPostUninstallCleanupCommand` (timeout `20s`) trong `try/catch` best-effort: nếu rớt kết nối (`10060`/`10054`) ở bước phụ dọn shortcut `.desktop`, chỉ ghi log cảnh báo và vẫn kết thúc thành công (`=== HOÀN THÀNH GỠ CÀI ĐẶT ===`).
   - **Timeout & Cancellation trong `RunSudoCommand`:** Bổ sung `TimeSpan? commandTimeout = null` và `CancellationToken cancellationToken = default` vào `RunSudoCommand`.
3. **`IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`:**
   - Gọi `LoadInstalledPackagesAsync()` ngay sau khi `InstallAsync` (`OnDeployClick`) và `UninstallAsync` (`OnUninstallClick`) hoàn tất thành công để làm mới danh sách ứng dụng trong dropdown `▼`.
4. **Unit & Fault-Injection Tests (`[Trait("Cluster", "C06-ProvisioningInstall")]`, Rule R16):**
   - `SshClientFactoryTests.cs`: thêm `CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive`.
   - `RemoteAppManagementTests.cs`: thêm `TC_APP_08`..`TC_APP_14` (7 test methods mới).
   - Kết quả chạy test sau chỉnh sửa `.cs` cuối cùng:
     - `dotnet build IPGS.RemoteControl.sln -c Release -v minimal`: **0 Error(s), 0 Warning(s)**.
     - `dotnet test --filter "Cluster=C06-ProvisioningInstall"`: **209 Passed, 0 Failed** (tăng từ 201 lên 209 tests).
     - `dotnet test --filter "Status!=KnownDefect"`: **909 Passed, 0 Failed, 36 Skipped, 945 Total** (tăng từ 901 lên 909 Passed).

---

## 4. Tech Lead Independent Code Review & `/verify-pr` Report (Step 2b — Two-Eyes Principle)

### 4.1. Checklist Thẩm định Độc lập (Tech Lead L3)

1. **PMTUD MTU Clamp & SFTP Retry Correctness (`SshClientFactory.cs` & `RemoteAppInstallService.cs`):**
   - `BuildLinuxPmtudMtuClampCommand` (`RemoteAppInstallService.cs:324-330`) & `TryClampLinuxMtuForLargeTransfer` (`336-361`):
     - Cú pháp POSIX/Bash chuẩn trên Debian 13 (`ip -4 route show default` fallback sang `ip -4 -o addr show scope global`, đọc `/sys/class/net/$iface/mtu`, chỉ hạ xuống `1400` khi `cur -gt 1400`, có `|| true`).
     - Hoạt động đúng cho cả `root` (`isRoot == true`, không gắn `sudo`) lẫn non-root (`sudo -S -p ''` qua `BuildPrivilegedShellCommand`).
     - Bọc `try/catch` hoàn toàn trong `TryClampLinuxMtuForLargeTransfer`, kiểm tra `ssh is null || !ssh.IsConnected` trước khi gọi, timeout `10s`, không bao giờ ném lỗi chặn luồng cài đặt nếu môi trường hạn chế quyền `ip`.
   - `ExecuteUploadWithRetry` (`467-506`) & `UploadLinuxInstallerWithRetry` (`1162-1244`):
     - Lần thử 1 dùng `SshClientFactory.DefaultSftpBufferSize` (`4096u`); lần thử 2–3 tự động hạ xuống `SshClientFactory.PmtudSafeSftpBufferSize` (`1024u`).
     - Trong `beforeRetryAction`, nếu `ssh` điều khiển bị đứt kết nối thì tự gọi `ssh.Connect()` rồi gọi `TryClampLinuxMtuForLargeTransfer` bên trong `try/catch`, tuyệt đối không để văng `ObjectDisposedException` hay `SshConnectionException`.
     - Trong khối `finally` của `InstallAsync` (`881-901`): nếu `ssh` bị ngắt kết nối giữa chừng sau khi đã upload file tạm (`uploadedRemotePath`), khối `finally` tự gọi `if (!ssh.IsConnected) ssh.Connect();` trong `try/catch` trước khi chạy `rm -f` để dọn sạch file tạm trên máy đích.
2. **Pre-Uninstall Service Stop & Post-Purge Resilience (`RemoteAppInstallService.cs`):**
   - `BuildLinuxPreUninstallStopServicesCommand` (`368-380`): kết hợp `dpkg -L <pkg>` và `systemctl list-units --type=service --state=running` khớp `<pkg>.service|<pkg>[-_.]*.service` (bắt chính xác `ilocker-fb.service`), loại bỏ template `@.service`, dừng từng unit với `2>/dev/null || true` và `sync 2>/dev/null || true`.
   - `BuildLinuxPackageInstalledCheckCommand` (`301-305`): dùng `dpkg-query -W -f='${db:Status-Abbrev}\n' <pkg> 2>/dev/null | grep -qE '^(ii|rc|hi|iU|iF)'`. Khi `dpkg -P` (purge) đã chạy xong, trạng thái gói chuyển sang `un` / `pn` (hoặc `dpkg-query` trả exit code `1`), nên `grep` trả `1` (`installedRc != 0`). Còn nếu gói chỉ mới `remove` mà còn config (`rc`) hoặc chưa gỡ xong (`ii`, `iU`, `iF`, `hi`), `grep` trả `0` (`installedRc == 0`), giúp `TryVerifyPackagePurgedAfterDrop` phân biệt chính xác gói đã purge hoàn tất với gói chưa purge xong!
   - `ExecuteLinuxUninstallCore` (`518-596`) & `BuildLinuxPostUninstallCleanupCommand` (`387-408`): gộp 5 lệnh rời rạc trước đây thành **1 lệnh shell duy nhất** với timeout `20s`, bọc trong `try/catch (Exception ex) when (ex is not OperationCanceledException)` để mọi lỗi rớt mạng `10060`/`10054` sau khi `purgeRc == 0` chỉ ghi cảnh báo và vẫn hoàn tất thành công.
3. **`RunSudoCommand` Timeout, Cancellation & Resource Cleanup (`RemoteAppInstallService.cs:1270-1350`):**
   - `cmd.CommandTimeout` được gán khi `commandTimeout.HasValue && commandTimeout.Value > TimeSpan.Zero`.
   - Vòng lặp chờ `while (!async.IsCompleted)` kiểm tra cả `cancellationToken.IsCancellationRequested` và `Stopwatch` timeout, chủ động gọi `cmd.CancelAsync()` trước khi ném `OperationCanceledException` / `SshOperationTimeoutException`.
   - Mọi `SshClient`, `SftpClient`, `SshCommand`, `FileStream`, `StreamReader` đều nằm trong khối `using` / `try-finally` an toàn, không rò rỉ tài nguyên.
4. **Rule R16 Test Quality & Independent Verification:**
   - Đã chạy độc lập sau chỉnh sửa `.cs` cuối cùng:
     - `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` → **Build succeeded (0 Warning(s), 0 Error(s))**.
     - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build -c Release --filter "Cluster=C06-ProvisioningInstall" -v normal` → **209 Passed, 0 Failed**.
     - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build -c Release --filter "Status!=KnownDefect" -v minimal` → **909 Passed, 0 Failed, 36 Skipped, 945 Total**.
   - **Quyết định của Tech Lead:** **APPROVED** (0 lỗi blocking).

---

## 5. Handoff Log (Dành cho Step 3 — `qa-engineer` + `qa-lead` + `devops-engineer`)

```yaml
handoff:
  from_step: 2
  to_step: 3
  status: APPROVED_FOR_QA_LIVE_VERIFICATION
  reviewer: tech-lead (L3)
  modified_files:
    - "IPGS.RemoteControl.CcuClient/SshClientFactory.cs"
    - "IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs"
    - "IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs"
    - "IPGS.RemoteControl.Tests/SshClientFactoryTests.cs"
    - "IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs"
  build_and_test_verification:
    release_build: "0 Warnings, 0 Errors"
    cluster_c06_tests: "209 Passed, 0 Failed (+8 new tests: CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive & TC_APP_08..TC_APP_14)"
    full_regression_suite: "909 Passed, 0 Failed, 36 Skipped, 945 Total"
  qa_step_3_instructions:
    - "1. Trên board root@192.168.21.33 (password: root), kiểm tra và dọn tiến trình sftp-server mồ côi từ phiên lỗi cũ (pid 2090 / 2327 giữ /root/ilocker_latest_arm64_1.deb (deleted) nếu còn sống) và kiểm tra trạng thái MTU ban đầu của end0."
    - "2. Kiểm thử thực tế trên 192.168.21.33 qua RemoteAppInstallService / lệnh thực thi tương đương: (a) TryClampLinuxMtuForLargeTransfer hạ nóng end0 MTU xuống 1400 (ping -f -l 1438 & truyền SFTP file lớn không còn bị kẹt 0 byte / Winsock 10054); (b) Luồng InstallAsync / LaunchAsync / UninstallAsync đối với gói trên 192.168.21.33 hoạt động thông suốt, không còn lỗi 10054 hay 10060."
    - "3. Cập nhật tài liệu đồng bộ trong cùng session: code-graph/CODE-GRAPH.md, .gemini/shared/GOTCHAS.md, docs/testing/TEST-CATALOG.md và xuất .docx theo Rule R1."
```
