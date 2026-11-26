---
step: 1
title: Dọn dẹp sftp-server treo trên 192.168.21.33, kiểm tra scp, xác minh API SSH.NET ScpClient & Thiết kế giải pháp + Test Plan (C06-ProvisioningInstall)
agents: [task-planner, tech-lead]
status: done
started: 2026-11-19
completed: 2026-11-19
---

# STEP 01: Dọn dẹp `192.168.21.33`, Xác minh API `SSH.NET` `ScpClient` & Thiết kế Giải pháp Upload Nhanh (`SCP` 64 KB + `SFTP` 32 KB Fallback)

## 1. Mục tiêu Step 1

1. Dọn dẹp tiến trình `sftp-server` bị kẹt (`PID 305`) và file cài đặt dở dang `/root/ilocker_latest_arm64_1.deb` trên `root@192.168.21.33`.
2. Xác minh sự sẵn có của `scp` trên `192.168.21.33` (`OpenSSH_10.0p2`, Debian 13).
3. Khảo sát mã nguồn hiện tại (`IPGS.RemoteControl.CcuClient.csproj`, `SshClientFactory.cs`, `RemoteAppInstallService.cs`, `SshClientFactoryTests.cs`, `RemoteAppManagementTests.cs`) và xác minh chính xác API `Renci.SshNet.ScpClient` trong `SSH.NET 2026.0.0`.
4. Thiết kế kiến trúc bản vá (KHÔNG sửa file `.cs` trong Step 1), đặc tả test `TC_APP_15`..`TC_APP_17` (`Cluster=C06-ProvisioningInstall`, Rule R16), và xuất Handoff Payload cho Step 2.

---

## 2. Kết quả Dọn dẹp & Kiểm tra Thực tế trên `root@192.168.21.33`

Thực thi qua `paramiko` SSH tới `root@192.168.21.33:22`:

| Kiểm tra | Kết quả thực tế quan sát được | Trạng thái |
|---|---|---|
| Tiến trình treo trước cleanup | `root 305 303 94 14:39 ? 00:16:27 /usr/lib/openssh/sftp-server` (ngốn 94% CPU suốt >16 phút) | ✅ Đã xác nhận |
| File dở dang trước cleanup | `-rw-r--r-- 1 root root 30591974 Nov 19 14:57 /root/ilocker_latest_arm64_1.deb` (~29.17 MB) | ✅ Đã xác nhận |
| Dọn tiến trình & file tạm | `pkill -f sftp-server` → `NO_SFTP_SERVER`; `rm -f /root/ilocker_latest_arm64_1.deb /tmp/ilocker_latest_arm64_1.deb` → `CLEANED_OK` | ✅ Hoàn tất |
| Kiểm tra `scp` trên `.33` | `which scp` → `/usr/bin/scp`; `ssh -V` → `OpenSSH_10.0p2 Debian-7+deb13u4, OpenSSL 3.5.7 9 Jun 2026`; `scp --help` hỗ trợ đầy đủ (`usage: scp [-346ABCOpqRrsTv] ...`) | ✅ Sẵn sàng |

---

## 3. Khảo sát Mã nguồn & Xác minh API `Renci.SshNet.ScpClient` (`SSH.NET 2026.0.0`)

### 3.1. Hiện trạng Codebase

- `IPGS.RemoteControl.CcuClient/IPGS.RemoteControl.CcuClient.csproj`: sử dụng `<PackageReference Include="SSH.NET" Version="2026.0.0" />` trên `net8.0`.
- `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`:
  - Hiện chỉ có `CreateSsh` và `CreateSftp`, chưa có `CreateScp`.
  - `DefaultSftpBufferSize = 4096u` (`4 * 1024`), `PmtudSafeSftpBufferSize = 1024u`, `DefaultKeepAliveInterval = 15s`, `DefaultSftpOperationTimeout = 3m`.
  - `Harden<T>(T client, ...)` loại PQ KEX (`mlkem*`, `sntrup*`), đặt `KeepAliveInterval = 15s`, cấu hình `SftpClient`, và gắn `ServerIdentificationReceived` tránh `curve25519*` cho `OpenSSH_for_Windows`.
- `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`:
  - `InstallAsync` gọi `TryClampLinuxMtuForLargeTransfer(ssh, isRoot, sudoPass, Log)` (hạ `end0` MTU xuống `1400` → `TCP MSS = 1360`), sau đó gọi `UploadLinuxInstallerWithRetry(...)`.
  - `UploadLinuxInstallerWithRetry` hiện chỉ dùng `SftpClient` với `ExecuteUploadWithRetry` (`4096u` lần 1 → `1024u` lần 2–3), tạo ~36.340 gói `SSH_FXP_WRITE` cho gói `141.97 MB`, gây nghẽn CPU `sftp-server` trên ARM64.
- `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs`:
  - Class có `[Trait("Cluster", "C06-ProvisioningInstall")]`.
  - Test `CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive` (dòng 201–214) đang assert `Assert.Equal(4096u, SshClientFactory.DefaultSftpBufferSize)`.
- `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs`:
  - Class có `[Trait("Cluster", "C06-ProvisioningInstall")]`, hiện có `TC_APP_01`..`TC_APP_14`.

### 3.2. API Chính xác của `Renci.SshNet.ScpClient` (`SSH.NET 2026.0.0`)

Kiểm chứng trực tiếp qua reflection trên `Renci.SshNet.dll` (`2026.0.0`) và `Renci.SshNet.xml`:

- **Kế thừa:** `Renci.SshNet.ScpClient : Renci.SshNet.BaseClient` (tương thích hoàn toàn với `SshClientFactory.Harden<T>(T client) where T : BaseClient`).
- **Constructors khuyến nghị:**
  - `ScpClient(string host, int port, string username, string password, IRemotePathTransformation remotePathTransformation)`
  - `ScpClient(string host, int port, string username, IRemotePathTransformation remotePathTransformation, params IPrivateKeySource[] keyFiles)`
  - Dùng `RemotePathTransformation.ShellQuote` (an toàn cho POSIX shell trên Linux hơn `DoubleQuote` mặc định).
- **Properties:**
  - `uint BufferSize { get; set; }` (mặc định `16384`, đặt thành `DefaultScpBufferSize = 65536u`)
  - `TimeSpan OperationTimeout { get; set; }` (mặc định `-1 ms` vô hạn, đặt thành `DefaultScpOperationTimeout = TimeSpan.FromMinutes(5)`)
  - `TimeSpan KeepAliveInterval { get; set; }` (từ `BaseClient`, `Harden` đặt `15s`)
  - `ConnectionInfo ConnectionInfo { get; }` (từ `BaseClient`)
  - `bool UseDirectoryFlag { get; set; }` (mặc định `true`)
- **Events:**
  - `event EventHandler<ScpUploadEventArgs> Uploading`
  - `ScpUploadEventArgs`: `string Filename`, `long Size`, `long Uploaded`
- **Upload Methods:**
  - `void Upload(FileInfo fileInfo, string path)` — `path` là **đường dẫn file đích đầy đủ** trên máy từ xa (VD: `/root/ilocker_latest_arm64_1.deb` hoặc `/tmp/ilocker_latest_arm64_1.deb`; ném `ScpException` nếu `path` là thư mục đang tồn tại).
  - `void Upload(Stream source, string path)` — `path` cũng là đường dẫn file đích đầy đủ.

---

## 4. Thiết kế Kiến trúc Bản vá

### 4.1. `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`

1. Thêm hằng số:
   - `public const uint DefaultScpBufferSize = 64 * 1024;` (`65536u`)
   - `public static readonly TimeSpan DefaultScpOperationTimeout = TimeSpan.FromMinutes(5);`
2. Nâng `DefaultSftpBufferSize` từ `4 * 1024` lên `32 * 1024` (`32768u`):
   - Vì `TryClampLinuxMtuForLargeTransfer` đã hạ `MTU = 1400` (`TCP MSS = 1360`) trước khi mở kênh truyền dữ liệu, tầng TCP đảm bảo mọi gói IP `<= 1400` bytes; `SftpClient` fallback không còn cần ép `4 KB` ở lần đầu, chỉ hạ xuống `PmtudSafeSftpBufferSize` (`1024u`) khi retry.
3. Thêm `CreateScp`:
   - `public static ScpClient CreateScp(string host, int port, string username, string password)`
     → `Harden(new ScpClient(host, port, username, password, RemotePathTransformation.ShellQuote))`
   - `public static ScpClient CreateScp(string host, int port, string username, params PrivateKeyFile[] keys)`
     → `Harden(new ScpClient(host, port, username, RemotePathTransformation.ShellQuote, keys))`
4. Cập nhật `Harden<T>`:
   - Bổ sung `else if (client is ScpClient scp)` gán `scp.BufferSize = DefaultScpBufferSize;` và `scp.OperationTimeout = DefaultScpOperationTimeout;`.

### 4.2. `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`

1. **Xác định thư mục upload trên phiên `ssh` điều khiển (`ResolveLinuxUploadDirectory`):**
   - Chạy lệnh nhẹ 1 round-trip trên `ssh` (`d="${HOME:-}"; if [ -n "$d" ] && [ -d "$d" ] && [ -w "$d" ]; then printf '%s' "$d"; else printf '/tmp'; fi`), trả về thư mục hợp lệ (VD `/root` hoặc `/tmp`), rồi ghép `ResolveLinuxUploadPath(dir, fileName)` → `/root/ilocker_latest_arm64_1.deb`.
   - Không cần mở `SftpClient` chỉ để hỏi `sftp.WorkingDirectory` khi dùng SCP!
2. **Hàm điều phối `ExecuteLinuxUploadWithFallback` (tách delegate để test Fault-Injection):**
   ```csharp
   internal static string ExecuteLinuxUploadWithFallback(
       Func<string> resolveRemotePath,
       Action<string> scpUpload,
       Action<string, uint> sftpUpload,
       Action<int, Exception>? beforeRetryAction = null,
       Action<string>? log = null,
       CancellationToken cancellationToken = default)
   ```
   - **Bước 1 (Primary — Fast SCP `64 KB`):** Gọi `scpUpload(remotePath)`. Nếu thành công → trả về `remotePath`.
   - **Bước 2 (Fallback — SFTP `32 KB` → `1 KB`):** Nếu `scpUpload` thất bại với lỗi không phải fatal (`OperationCanceledException`, `ArgumentException`, `FileNotFoundException`, `DirectoryNotFoundException`, `UnauthorizedAccessException`, `SshAuthenticationException`):
     - Ghi log cảnh báo chuyển sang SFTP fallback.
     - Gọi `beforeRetryAction?.Invoke(2, ex)` (reconnect `ssh` điều khiển nếu đứt + gọi lại `TryClampLinuxMtuForLargeTransfer`).
     - Gọi `ExecuteUploadWithRetry(uploadAttempt: (bufferSize, _) => sftpUpload(remotePath, bufferSize), beforeRetryAction: beforeRetryAction, log: log, maxAttempts: 2, cancellationToken: cancellationToken)` (lần 1 SFTP dùng `DefaultSftpBufferSize = 32768u`, lần 2 SFTP nếu đứt dùng `PmtudSafeSftpBufferSize = 1024u`).
   - Giữ nguyên hợp đồng của `ExecuteUploadWithRetry` (`attempt == 1 ? DefaultSftpBufferSize : PmtudSafeSftpBufferSize`) để `TC_APP_12` tiếp tục hoạt động đúng.
3. **Helper `UploadInstallerViaScp`:**
   - Tạo `using var scp = SshClientFactory.CreateScp(options.Host, options.SshPort, options.Username, options.Password);`
   - Gắn `scp.Uploading += (_, e) => ...` (throttle update theo `%` thay đổi, báo `InstallProgress(pct, $"Đang tải lên (SCP): {pct}% ({mbSent:F0}/{totalMb:F0} MB, {speed:F1} MB/s)")` và log mỗi `25%`).
   - `scp.Connect();` → `scp.Upload(new FileInfo(options.AppInstallerFile), remotePath);` → `finally { if (scp.IsConnected) scp.Disconnect(); }`.
4. **Cập nhật `UploadLinuxInstallerWithRetry` & `InstallAsync`:**
   - `UploadLinuxInstallerWithRetry` gọi `ExecuteLinuxUploadWithFallback(...)` kết hợp `UploadInstallerViaScp` và `UploadInstallerToPath` (`SftpClient` fallback).
   - `InstallAsync` cập nhật dòng log: `--- [1/2] Tải ứng dụng lên máy đích (SCP ưu tiên / SFTP dự phòng) ---`.

### 4.3. Đặc tả Test Cases mới (`Cluster=C06-ProvisioningInstall`, Rule R16)

1. **Cập nhật `SshClientFactoryTests.cs`:**
   - Cập nhật `CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive`: assert `DefaultSftpBufferSize == 32768u` (`32 * 1024`).
   - Thêm **`TC_APP_15` (`CreateScp_Configures64KbBufferSize_OperationTimeout_KeepAlive_AndHardenedKex`):**
     - Kiểm tra `DefaultScpBufferSize == 65536u`, `DefaultScpOperationTimeout == TimeSpan.FromMinutes(5)`.
     - Kiểm tra `SshClientFactory.CreateScp("127.0.0.1", 22, "u", "p")` có `BufferSize == 65536u`, `OperationTimeout == 5m`, `KeepAliveInterval == 15s`, `RemotePathTransformation == RemotePathTransformation.ShellQuote`, và `KeyExchangeAlgorithms` không chứa PQ KEX (`mlkem*`, `sntrup*`).
2. **Bổ sung trong `RemoteAppManagementTests.cs`:**
   - **`TC_APP_16_ExecuteLinuxUploadWithFallback_UsesScpFirst_AndSkipsSftpWhenScpSucceeds`:**
     - Gọi `ExecuteLinuxUploadWithFallback`; kiểm tra `scpUpload` được gọi đúng 1 lần với `/root/ilocker_latest_arm64_1.deb`, `sftpUpload` không bị gọi (`0` lần), trả về đúng `remotePath`.
   - **`TC_APP_17_ExecuteLinuxUploadWithFallback_WhenScpFails_FallsBackToSftpWithMtuReclampAndRetry`:**
     - Kịch bản A: `scpUpload` ném `ScpException` / `SocketException(10054)` → `beforeRetryAction` được gọi (re-clamp MTU), `sftpUpload` lần 1 nhận `32768u` ném `SocketException(10054)`, `sftpUpload` lần 2 nhận `1024u` thành công!
     - Kịch bản B: `scpUpload` ném `SshAuthenticationException` hoặc `OperationCanceledException` → ném thẳng ra ngoài, không fallback sang SFTP.

---

## 5. Handoff Payload cho Step 2a (Senior Developer)

```yaml
handoff:
  from_step: 1
  to_step: 2a
  target_files:
    - IPGS.RemoteControl.CcuClient/SshClientFactory.cs
    - IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs
    - IPGS.RemoteControl.Tests/SshClientFactoryTests.cs
    - IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs
  design_contracts:
    ssh_client_factory:
      DefaultScpBufferSize: 65536u
      DefaultScpOperationTimeout: "TimeSpan.FromMinutes(5)"
      DefaultSftpBufferSize: 32768u
      CreateScp_overloads: "(string host, int port, string username, string password) & (string host, int port, string username, params PrivateKeyFile[] keys)"
      RemotePathTransformation: "RemotePathTransformation.ShellQuote"
      Harden_ScpClient: "sets scp.BufferSize = DefaultScpBufferSize and scp.OperationTimeout = DefaultScpOperationTimeout"
    remote_app_install_service:
      primary_transport: "ScpClient (64 KB buffer, FileInfo + full remotePath, Uploading event progress throttled per 1%)"
      fallback_transport: "SftpClient via ExecuteUploadWithRetry (32 KB -> 1 KB on retry)"
      orchestrator: "ExecuteLinuxUploadWithFallback(resolveRemotePath, scpUpload, sftpUpload, beforeRetryAction, log, cancellationToken)"
      keep_existing_contract: "ExecuteUploadWithRetry keeps (attempt == 1 ? DefaultSftpBufferSize : PmtudSafeSftpBufferSize) for TC_APP_12"
  tests_to_add_or_update:
    - "SshClientFactoryTests.CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive (update 4096u -> 32768u)"
    - "TC_APP_15 / CreateScp_Configures64KbBufferSize_OperationTimeout_KeepAlive_AndHardenedKex"
    - "TC_APP_16_ExecuteLinuxUploadWithFallback_UsesScpFirst_AndSkipsSftpWhenScpSucceeds"
    - "TC_APP_17_ExecuteLinuxUploadWithFallback_WhenScpFails_FallsBackToSftpWithMtuReclampAndRetry"
  verification_commands:
    - "dotnet build IPGS.RemoteControl.sln -c Release -v minimal"
    - "dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter \"Cluster=C06-ProvisioningInstall\""
    - "dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter \"Status!=KnownDefect\""
```
