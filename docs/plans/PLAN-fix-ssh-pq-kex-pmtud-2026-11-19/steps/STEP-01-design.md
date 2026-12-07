---
step: 01
plan: ../PLAN-MASTER.md
title: Phân tích Root Cause, Thiết kế Fix SshClientFactory & ComputerStatusChecker, Audit Test Cases & Spec Rule R16
agent: tech-lead, task-planner
status: done
started: 2026-11-19
completed_at: 2026-11-19 09:01
deps: []
---

# STEP 01: Phân tích Root Cause, Thiết kế Fix `SshClientFactory` & `ComputerStatusChecker`, Audit Test Cases & Spec Rule R16

## 1. Mục tiêu
1. Khảo sát hiện trạng mã nguồn `SshClientFactory.cs`, `ComputerStatusChecker.cs`, các điểm gọi trong `CcuClient` / `CcuUI` (đặc biệt `ConnectionEntryWindow.axaml.cs`), cùng các test suite liên quan (`SshClientFactoryTests.cs`, `ComputerStatusCheckerTests.cs`, `RemoteFileItemTests.cs`, `WindowsRemoteProvisioningTests.cs`).
2. Chốt thiết kế kỹ thuật chi tiết cho:
   - Loại bỏ thuật toán KEX hậu lượng tử kích thước gói lớn (`mlkem*`, `sntrup*`) ngay trong `SshClientFactory.Harden(...)` khi khởi tạo `SshClient`/`SftpClient`, bảo toàn `curve25519*` cho Linux và cơ chế fallback `ecdh-sha2-nistp256` cho `OpenSSH_for_Windows`.
   - Bổ sung in-flight deduplication guard theo `host:sshPort` (`ConcurrentDictionary<string, byte>`) và đảm bảo `ssh.Disconnect()` trong `finally` khi lấy SSH metrics trong `ComputerStatusChecker.ProbeAsync`.
3. Kiểm tra & chốt danh sách test cases cần bảo toàn và bổ sung theo **Defect Cluster** (`C06-ProvisioningInstall`, `C08-DeviceMgmt`) và **Rule R16**.
4. Kiểm tra **Rule R16** trong `.gemini/shared/CORE.md`, `RULES.md`, `GEMINI.md` và chốt nội dung bổ sung làm rõ phân nhóm kiểm thử theo **Defect Cluster (`[Trait("Cluster", "Cxx-...")]`)**.

---

## 2. Kết quả Audit Mã nguồn, Hạ tầng & Test Hiện tại

### 2.1. Phân tích Root Cause
1. **`SSH.NET 2026.0.0` ưu tiên KEX hậu lượng tử vượt PMTUD Black Hole (`IPGS.RemoteControl.CcuClient/SshClientFactory.cs`):**
   - `IPGS.RemoteControl.CcuClient.csproj` (dòng 13) sử dụng `SSH.NET` phiên bản `2026.0.0`. Kiểm tra trực tiếp assembly `Renci.SshNet.dll` xác nhận thư viện có 3 thuật toán KEX hậu lượng tử: `mlkem768x25519-sha256`, `sntrup761x25519-sha512`, và `sntrup761x25519-sha512@openssh.com`, cùng nhóm compact/classic: `curve25519-sha256`, `curve25519-sha256@libssh.org`, `ecdh-sha2-nistp256`, `ecdh-sha2-nistp384`, `ecdh-sha2-nistp521`, `diffie-hellman-*`.
   - `OpenSSH_10.0p2` trên Debian 13 (`trixie`, board RV1126B) quảng bá và ưu tiên `mlkem768x25519-sha256` / `sntrup761x25519-sha512@openssh.com`. Khóa KEX hậu lượng tử có kích thước lớn (> 1 KB mỗi chiều), đẩy gói bắt tay lên ngưỡng IP MTU 1500 byte. Khi đi qua cầu Wi-Fi↔Ethernet có **PMTUD Black Hole** (G005, G047: gói DF lớn bị drop âm thầm trên đường truyền và firewall Windows drop ICMP Fragmentation Needed), bắt tay SSH bị treo tới khi timeout.
   - Hiện tại `SshClientFactory.Harden(...)` (dòng 43–51) mới chỉ gắn sự kiện `ServerIdentificationReceived` để gọi `RemoveCurve25519(c.ConnectionInfo)` khi banner chứa `OpenSSH_for_Windows`, hoàn toàn **chưa loại bỏ các thuật toán KEX hậu lượng tử (`mlkem*`, `sntrup*`)**.
2. **Polling 30s không dedupe + chưa đóng SSH trong `finally` kích hoạt `PerSourcePenalties` (`IPGS.RemoteControl.CcuClient/ComputerStatusChecker.cs`):**
   - `ConnectionEntryWindow.axaml.cs` (dòng 23, 40–42, 153–167) chạy `RefreshResourcesPeriodicallyAsync` mỗi 30 giây và `RefreshList` khi mở/tìm kiếm/chuyển tab, gọi `ComputerStatusChecker.ProbeAsync(...)`.
   - Trong `ComputerStatusChecker.ProbeAsync` (dòng 191–249): sau khi `IsPortOpenAsync` hoàn tất (~1.5s), hàm đẩy tác vụ SSH metrics vào `_ = Task.Run(async () => { ... }, cancellationToken);` theo kiểu fire-and-forget và trả về `ComputerStatusProbeResult` ngay lập tức. Vì vậy cờ `_periodicProbeRunning` của `ConnectionEntryWindow` tắt trước khi phiên SSH nền xong; nếu phiên SSH nền bị treo/chậm hoặc có `RefreshList` mới, CCU mở chồng nhiều kết nối SSH đồng thời tới cùng `host:sshPort`.
   - Ngoài ra `ssh.Disconnect()` (dòng 229) hiện đứng sau `FetchSystemMetricsOverSshAsync` ngoài khối `finally`: nếu bị cancel hoặc lỗi trong lúc lấy metrics sau khi đã `Connect()`, kết nối không gửi gói ngắt phiên sạch trước khi `Dispose()`.
   - Hệ quả trên `OpenSSH_10.0p2` Debian 13: các kết nối treo hoặc ngắt sớm tích lũy `exceeded LoginGraceTime`, làm `sshd` kích hoạt `PerSourcePenalties` (`"Not allowed at this time"`) khóa toàn bộ kết nối SSH từ CCU.

### 2.2. Kiểm tra Callers trong Solution
- Toàn bộ điểm tạo `SshClient` / `SftpClient` trong `CcuClient` và `CcuUI` (`ComputerStatusChecker`, `KioskDeployService`, `KioskTargetDetector`, `RemoteAppInstallService`, `RemoteAppUpdateService`, `RemoteMountService`, `RemoteNetworkConfigService`, `ZcuRemoteInstallerService`, `BulkActionWindow`, `ComputerEditWindow`, `CronJobWindow`, `DualPaneFileWindow`, `FileManagerWindow`, `HealthMonitorWindow`, `RemoteCommandWindow`, `RemoteFilePickerWindow`) đều đi qua `SshClientFactory.CreateSsh` / `CreateSftp`. Không có nơi nào tự `new SshClient`/`SftpClient` trong production code.
- `InternalsVisibleTo("IPGS.RemoteControl.Tests")` đã được bật sẵn trong `IPGS.RemoteControl.CcuClient/IPGS.RemoteControl.CcuClient.csproj` (dòng 20–22).

### 2.3. Kết quả Audit Bộ Test Hiện có
1. **`IPGS.RemoteControl.Tests/SshClientFactoryTests.cs`** (`[Trait("Cluster", "C06-ProvisioningInstall")]`, 5 hàm / 14 cases):
   - `ShouldAvoidCurve25519_OnlyForOpenSshForWindows` (7 `[InlineData]`)
   - `CreateSsh_AndSftp_LeaveAlgorithmsUntouchedUntilBannerArrives` (kiểm tra `curve25519-sha256` trên `SshClient` và `curve25519-sha256@libssh.org` trên `SftpClient` còn nguyên sau `CreateSsh`/`CreateSftp`)
   - `RemoveCurve25519_KeepsEcdhFallbacks` (kiểm tra loại `curve25519*`, còn `ecdh-sha2-nistp256`)
   - `UploadHelperCommands_StayUnderSafeExecLength` (4 `[InlineData]`)
   - `FinalizeScript_VerifiesHash_AndOnlyMovesIntoCacheWhenCaching`
   - **Nhận xét:** 100% 5 cụm test cũ không xung đột với việc loại PQ KEX ngay trong `Harden(...)`, vì chúng kiểm tra `curve25519*` và `ecdh-sha2-nistp256`.
2. **`IPGS.RemoteControl.Tests/ComputerStatusCheckerTests.cs`** (`[Trait("Cluster", "C08-DeviceMgmt")]`, 6 hàm / 6 cases):
   - `ProbeResult_BothReachable_ReturnsOnline`
   - `ProbeResult_SshReachableOnly_ReturnsOffline`
   - `ProbeResult_AgentReachableOnly_ReturnsOffline`
   - `ProbeResult_NeitherReachable_ReturnsOffline`
   - `ProbeAsync_InvalidOrUnreachableHost_ReturnsBothFalse`
   - `ProbeAsync_EmptyHost_ReturnsImmediatelyWithoutThrowing`
   - **Nhận xét:** Hiện chưa có test cho key normalization (`host:sshPort`) và in-flight deduplication guard.
3. **Tests liên quan khác:**
   - `IPGS.RemoteControl.Tests/RemoteFileItemTests.cs` (dòng 127–135): `ConfigureSftpClient_SetsOperationTimeoutAndKeepAlive` gọi `SshClientFactory.CreateSftp`, chỉ kiểm tra timeout/keepalive.
   - `IPGS.RemoteControl.Tests/WindowsRemoteProvisioningTests.cs` (dòng 190–235): kiểm tra `ComputerStatusChecker.BuildWindowsMetricsCommand` và `ParseMetricsOutput`.

### 2.4. Kết quả Kiểm tra Rule R16
- Đã kiểm tra `.gemini/shared/CORE.md` (dòng 135, bảng `R16`), `RULES.md` (§5.3, dòng 198–204), `GEMINI.md` (§15.6, dòng 1096–1106).
- **Hiện trạng:** Rule **R16** đã tồn tại ở cả 3 file, nhưng văn bản hiện tại mới nói chung chung "tìm toàn bộ test case liên quan" / "chạy test cụm liên quan", **chưa nêu rõ quy ước phân nhóm kiểm thử theo Defect Cluster (`[Trait("Cluster", "Cxx-...")]`)** đang áp dụng trong repo (`docs/testing/TEST-CATALOG.md`, ví dụ `C06-ProvisioningInstall`, `C08-DeviceMgmt`). Cần bổ sung làm rõ điều này ở Step 2.

---

## 3. Thiết kế Kỹ thuật Chi tiết

### 3.1. Fix `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
1. **Nhận diện KEX hậu lượng tử gói lớn:**
   - Thêm danh sách và predicate:
     ```csharp
     public static readonly string[] PostQuantumKexPrefixes = { "mlkem", "sntrup" };

     public static readonly string[] PostQuantumKexAlgorithms =
     {
         "mlkem768x25519-sha256",
         "sntrup761x25519-sha512",
         "sntrup761x25519-sha512@openssh.com"
     };

     public static bool IsPostQuantumKex(string? algorithmName)
     {
         if (string.IsNullOrWhiteSpace(algorithmName))
             return false;

         foreach (var exact in PostQuantumKexAlgorithms)
         {
             if (string.Equals(algorithmName, exact, StringComparison.OrdinalIgnoreCase))
                 return true;
         }

         foreach (var prefix in PostQuantumKexPrefixes)
         {
             if (algorithmName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                 return true;
         }

         return false;
     }
     ```
2. **Helper `RemovePostQuantumKex(ConnectionInfo info)` với Safety Guard chống rỗng danh sách:**
   - Kiểm tra `ArgumentNullException.ThrowIfNull(info);`.
   - Thu thập toàn bộ khóa KEX khớp `IsPostQuantumKex`:
     ```csharp
     var toRemove = info.KeyExchangeAlgorithms.Keys
         .Where(IsPostQuantumKex)
         .ToList();
     if (toRemove.Count == 0)
         return;

     // Guard an toàn: luôn bảo toàn ít nhất 1 thuật toán KEX (ưu tiên các thuật toán compact
     // như curve25519 / ecdh còn lại; nếu ConnectionInfo tùy biến chỉ có PQ KEX thì giữ lại 1).
     int nonPqRemaining = info.KeyExchangeAlgorithms.Count - toRemove.Count;
     int maxRemovable = nonPqRemaining > 0
         ? toRemove.Count
         : Math.Max(0, info.KeyExchangeAlgorithms.Count - 1);

     for (int i = 0; i < maxRemovable; i++)
         info.KeyExchangeAlgorithms.Remove(toRemove[i]);
     ```
   - Đồng thời bổ sung guard tương tự trong `RemoveCurve25519(ConnectionInfo info)` (`if (info.KeyExchangeAlgorithms.Count <= 1) break;`) để không bao giờ xóa rỗng `KeyExchangeAlgorithms`.
3. **Áp dụng ngay trong `Harden<T>(T client, Func<string?, bool> shouldAvoidCurve25519)`:**
   - Gọi `RemovePostQuantumKex(client.ConnectionInfo);` ngay đầu hàm `Harden(...)`, **trước** khi gắn `ServerIdentificationReceived` (mọi `CreateSsh` và `CreateSftp` đều đi qua `Harden`).
   - Giữ nguyên hoàn toàn xử lý `ServerIdentificationReceived`: khi `shouldAvoidCurve25519(e.SshIdentification?.SoftwareVersion)` trả `true` (tức `OpenSSH_for_Windows`) mới gọi `RemoveCurve25519(c.ConnectionInfo)` để fallback sang `ecdh-sha2-nistp256`.
   - Máy Linux (Debian 13 `OpenSSH_10.0p2`, Ubuntu, Lubuntu) giữ nguyên `curve25519-sha256`, `curve25519-sha256@libssh.org` và `ecdh-sha2-nistp256` (gói nhỏ, vượt qua cầu Wi-Fi↔Ethernet PMTUD Black Hole an toàn).
   - Cập nhật XML summary của `SshClientFactory` để giải thích rõ cả 2 lớp bảo vệ: (1) loại bỏ PQ KEX ngay khi khởi tạo, (2) loại `curve25519` khi gặp banner `OpenSSH_for_Windows`.

### 3.2. Fix `IPGS.RemoteControl.CcuClient/ComputerStatusChecker.cs`
1. **In-flight Deduplication Guard theo `host:sshPort`:**
   - Bổ sung `using System.Collections.Concurrent;`.
   - Khai báo bộ theo dõi các phiên dò SSH metrics đang chạy:
     ```csharp
     private static readonly ConcurrentDictionary<string, byte> InFlightMetricsProbes =
         new(StringComparer.OrdinalIgnoreCase);

     internal static string BuildMetricsProbeKey(string? host, int sshPort)
     {
         string normalizedHost = (host ?? string.Empty).Trim().ToLowerInvariant();
         int normalizedPort = sshPort > 0 ? sshPort : 22;
         return $"{normalizedHost}:{normalizedPort}";
     }

     internal static bool TryBeginMetricsProbe(string probeKey)
         => InFlightMetricsProbes.TryAdd(probeKey, 0);

     internal static void EndMetricsProbe(string probeKey)
         => InFlightMetricsProbes.TryRemove(probeKey, out _);
     ```
2. **Cập nhật luồng SSH nền trong `ProbeAsync`:**
   - Khi `sshOk && !string.IsNullOrEmpty(profile.SshUsername) && !string.IsNullOrEmpty(profile.SshPassword) && !cancellationToken.IsCancellationRequested`:
     - Tính `string probeKey = BuildMetricsProbeKey(profile.Host, sshPort);`.
     - Chỉ khi `TryBeginMetricsProbe(probeKey)` trả `true` mới chạy `Task.Run(...)`; nếu trả `false` → đã có phiên SSH metrics tới `host:sshPort` đang chạy → bỏ qua không mở chồng kết nối SSH mới.
     - **Quan trọng — chống rò rỉ `probeKey` nếu cancel tức thì:** Truyền `CancellationToken.None` vào `Task.Run(async () => { ... }, CancellationToken.None)` (thay vì truyền `cancellationToken` vào tham số scheduler của `Task.Run`, vì nếu token vừa bị cancel trước khi ThreadPool chạy delegate thì ThreadPool bỏ qua delegate khiến `finally` không bao giờ chạy), và kiểm tra `cancellationToken.ThrowIfCancellationRequested()` bên trong khối `try { ... } finally { EndMetricsProbe(probeKey); }`. Ngoài ra bọc lời gọi `Task.Run(...)` trong `try/catch` để gọi `EndMetricsProbe(probeKey)` nếu `Task.Run` ném ngoại lệ đồng bộ.
   - **Đóng session SSH sạch trong `finally`:**
     ```csharp
     using var ssh = SshClientFactory.CreateSsh(profile.Host, sshPort, profile.SshUsername, profile.SshPassword);
     ssh.ConnectionInfo.Timeout = TimeSpan.FromSeconds(3);
     try
     {
         ssh.Connect();
         var (cpu, ram, disk) = await FetchSystemMetricsOverSshAsync(ssh, cancellationToken);
         SetUsages(cpu ?? "", ram ?? "", disk ?? "");
     }
     finally
     {
         try
         {
             if (ssh.IsConnected)
                 ssh.Disconnect();
         }
         catch
         {
             // Đóng phiên best-effort trước khi Dispose để tránh socket dở dang trên sshd
         }
     }
     ```

---

## 4. Kế hoạch Test Cases (theo Defect Cluster & Rule R16)

### 4.1. Bảo toàn toàn bộ Test hiện có (Regression)
- Giữ nguyên 100% 5 cụm test cũ trong `SshClientFactoryTests.cs` (`C06-ProvisioningInstall`).
- Giữ nguyên 100% 6 test cũ trong `ComputerStatusCheckerTests.cs` (`C08-DeviceMgmt`).
- Chạy cả `RemoteFileItemTests`, `WindowsRemoteProvisioningTests` và toàn bộ regression suite `--filter "Status!=KnownDefect"`.

### 4.2. Tests mới bắt buộc bổ sung (Step 2)
1. **Cụm `C06-ProvisioningInstall` (`IPGS.RemoteControl.Tests/SshClientFactoryTests.cs`):**
   - `IsPostQuantumKex_MatchesMlKemAndSntrupAlgorithmsAndPrefixes`: `[Theory]` kiểm tra `"mlkem768x25519-sha256"`, `"sntrup761x25519-sha512"`, `"sntrup761x25519-sha512@openssh.com"`, `"MLKEM1024-SHA384"` → `true`; `"curve25519-sha256"`, `"ecdh-sha2-nistp256"`, `""`, `null` → `false`.
   - `CreateSsh_AndSftp_RemovePostQuantumKexOnCreation_WhileKeepingCurve25519AndEcdh`: `[Fact]` kiểm tra `CreateSsh` và `CreateSftp` loại bỏ toàn bộ key `IsPostQuantumKex` (`mlkem*`, `sntrup*`) ngay lúc khởi tạo, trong khi vẫn giữ `curve25519-sha256`, `curve25519-sha256@libssh.org`, `ecdh-sha2-nistp256`.
   - `RemovePostQuantumKex_LinuxVsOpenSshForWindows_PreservesCompactFallback`: `[Fact]` kiểm tra:
     - Nhánh Linux (`"OpenSSH_10.0p2 Debian-5"`): `ShouldAvoidCurve25519` là `false`; sau `RemovePostQuantumKex`, không còn `mlkem*`/`sntrup*`, còn nguyên `curve25519-sha256`, `curve25519-sha256@libssh.org`, `ecdh-sha2-nistp256`.
     - Nhánh `OpenSSH_for_Windows_9.5`: `ShouldAvoidCurve25519` là `true`; sau `RemovePostQuantumKex` + `RemoveCurve25519`, không còn PQ KEX lẫn `curve25519*`, vẫn còn `ecdh-sha2-nistp256`.
   - `RemovePostQuantumKex_WhenOnlyPostQuantumAlgorithmsPresent_KeepsAtLeastOneFallback`: `[Fact]` kiểm tra safety guard khi xóa hết non-PQ trong `ConnectionInfo` trước khi gọi `RemovePostQuantumKex`, kết quả `KeyExchangeAlgorithms.Count >= 1`.
   - `Harden_WhenServerSendsOpenSshForWindowsBanner_RemovesBothPostQuantumAndCurve25519`: `[Fact]` (dùng loopback `TcpListener` localhost bắn banner `"SSH-2.0-OpenSSH_for_Windows_9.5\r\n"` với timeout ngắn) kiểm chứng event `ServerIdentificationReceived` thực sự chạy kết hợp với `RemovePostQuantumKex` và giữ lại `ecdh-sha2-nistp256`.
2. **Cụm `C08-DeviceMgmt` (`IPGS.RemoteControl.Tests/ComputerStatusCheckerTests.cs`):**
   - `BuildMetricsProbeKey_NormalizesHostCasingWhitespaceAndDefaultPort`: `[Theory]` kiểm tra `(" 192.168.21.59 ", 0)` → `"192.168.21.59:22"`, `("ZCU-01.LOCAL", 22)` → `"zcu-01.local:22"`, `("zcu-01.local", 2222)` → `"zcu-01.local:2222"`, `("", -1)` → `":22"`.
   - `MetricsProbeGuard_PreventsConcurrentDuplicatesForSameHostPort_AndReleasesOnEnd`: `[Fact]` kiểm tra `TryBeginMetricsProbe` lần 1 (`true`), lần 2 trùng key (`false`), khác cổng (`true`), sau `EndMetricsProbe` trong `finally` gọi lại thành công (`true`).

---

## 5. Đặc tả Cập nhật Rule R16 (Làm rõ Defect Cluster)

> Trong Step 2, cập nhật đồng bộ 3 file dưới đây và xuất `.docx` theo Rule R1 (`python scripts/md_to_docx_kztek.py RULES.md .gemini/shared/CORE.md GEMINI.md --no-pdf --no-open`):

1. **`.gemini/shared/CORE.md` (bảng `## 6. Rules cứng`, dòng `R16`):**
   ```markdown
   | R16 | Khi sửa code (feature, bugfix, hotfix, refactor, fast-track) → BẮT BUỘC truy vết & kiểm tra toàn bộ test case liên quan theo **Defect Cluster** (`[Trait("Cluster", "Cxx-...")]`, vd `C06-ProvisioningInstall`, `C08-DeviceMgmt`), cập nhật test bị lỗi thời và bổ sung test cho behavior/edge case mới trong cùng session; chạy các test theo cụm liên quan + regression PASS trước khi gửi review/merge. Chi tiết §5.3 RULES.md & §15.6 GEMINI.md |
   ```
2. **`RULES.md` (§5.3, thay thế nội dung mục 1–3 để làm rõ Defect Cluster):**
   - Mục 1: xác định **Defect Cluster** bị tác động (`[Trait("Cluster", "Cxx-...")]`, tra `docs/testing/TEST-CATALOG.md`, ví dụ `C06-ProvisioningInstall`, `C08-DeviceMgmt`) trước và ngay sau khi sửa mã nguồn.
   - Mục 2: khi bổ sung test case mới, gắn đúng `[Trait("Cluster", "Cxx-...")]` ở cấp class theo quy ước Defect Cluster.
   - Mục 3: chạy toàn bộ test theo cụm Defect Cluster liên quan (`--filter "Cluster=Cxx-..."`) + regression (`Status!=KnownDefect`) đạt 100% PASS và đính kèm kết quả vào PR / `/verify-pr`.
3. **`GEMINI.md` (§15.6, làm rõ Defect Cluster trong blockquote và 4 bước quy trình bắt buộc):**
   - Nhấn mạnh truy vết test theo **Defect Cluster** (`[Trait("Cluster", "Cxx-...")]` trong `docs/testing/TEST-CATALOG.md`), gắn đúng trait cluster khi viết test mới, chạy `--filter "Cluster=Cxx-..."` + `--filter "Status!=KnownDefect"`, và Tech Lead kiểm tra tính đầy đủ theo Defect Cluster trước khi approve.

---

## 6. Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")

- Đã làm: Khảo sát xong `SshClientFactory.cs`, `ComputerStatusChecker.cs`, `ConnectionEntryWindow.axaml.cs`, `Renci.SshNet.dll` (`2026.0.0`), `SshClientFactoryTests.cs`, `ComputerStatusCheckerTests.cs`, `TEST-CATALOG.md`, và trạng thái Rule R16 trong `CORE.md`/`RULES.md`/`GEMINI.md`; lập đầy đủ plan 3 bước và chốt thiết kế chi tiết cho Step 2.
- do_not_redo: Đã đọc và audit xong `SshClientFactory.cs`, `ComputerStatusChecker.cs`, `ConnectionEntryWindow.axaml.cs`, `SshClientFactoryTests.cs`, `ComputerStatusCheckerTests.cs`, `RemoteFileItemTests.cs`, `WindowsRemoteProvisioningTests.cs`, `TEST-CATALOG.md`, `CORE.md` (`R16`), `RULES.md` (§5.3), `GEMINI.md` (§15.6). Không cần đọc lại toàn bộ giải pháp để điều tra root cause hay kiểm tra lại các callers của `SshClientFactory`.
- watch_out: (1) Trong `SshClientFactoryTests`, test cũ `CreateSsh_AndSftp_LeaveAlgorithmsUntouchedUntilBannerArrives` kiểm tra `curve25519-sha256` và `curve25519-sha256@libssh.org` vẫn còn khi mới tạo client → chỉ xóa PQ KEX (`mlkem*`, `sntrup*`) trong `RemovePostQuantumKex`, tuyệt đối giữ nguyên `curve25519*` cho đến khi nhận banner `OpenSSH_for_Windows`; (2) `RemovePostQuantumKex` (và `RemoveCurve25519`) phải có safety guard bảo toàn tối thiểu 1 KEX fallback không bao giờ để `KeyExchangeAlgorithms` rỗng; (3) Trong `ComputerStatusChecker.ProbeAsync`, truyền `CancellationToken.None` cho tham số scheduler của `Task.Run` (và check `cancellationToken.ThrowIfCancellationRequested()` bên trong khối `try/finally`) để tránh trường hợp token hủy tức thì làm ThreadPool bỏ qua delegate dẫn tới rò rỉ vĩnh viễn khóa `host:sshPort` trong `InFlightMetricsProbes`; (4) Luôn gọi `if (ssh.IsConnected) ssh.Disconnect();` bên trong khối `finally` (bọc `try/catch`) bao quanh `ssh.Connect()` và `FetchSystemMetricsOverSshAsync`; (5) Xuất `.docx` cho `CORE.md`, `RULES.md`, `GEMINI.md` và các file plan sau khi sửa bằng `python scripts/md_to_docx_kztek.py ... --no-pdf --no-open`.
- next_inputs: Triển khai đầy đủ tại Step 2 theo thiết kế mục 3, danh sách test `C06-ProvisioningInstall` + `C08-DeviceMgmt` mục 4.2, và đặc tả cập nhật Rule R16 (Defect Cluster) mục 5 trong `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/steps/STEP-01-design.md`. Tóm tắt hạng mục: (a) `SshClientFactory.cs`: thêm `PostQuantumKexPrefixes` (`"mlkem"`, `"sntrup"`), `PostQuantumKexAlgorithms` (`"mlkem768x25519-sha256"`, `"sntrup761x25519-sha512"`, `"sntrup761x25519-sha512@openssh.com"`), `IsPostQuantumKex`, `RemovePostQuantumKex(ConnectionInfo)` có safety guard giữ ít nhất 1 KEX, gọi `RemovePostQuantumKex(client.ConnectionInfo)` trong `Harden(...)`, giữ `ServerIdentificationReceived` cho `OpenSSH_for_Windows`; (b) `ComputerStatusChecker.cs`: thêm `InFlightMetricsProbes` (`ConcurrentDictionary<string, byte>`), `BuildMetricsProbeKey`, `TryBeginMetricsProbe`, `EndMetricsProbe`, guard in-flight trong `ProbeAsync` và `ssh.Disconnect()` trong `finally`; (c) Bổ sung unit tests trong `SshClientFactoryTests.cs` (`C06`) và `ComputerStatusCheckerTests.cs` (`C08`) giữ nguyên toàn bộ test cũ; (d) Cập nhật làm rõ **Defect Cluster (`[Trait("Cluster", "Cxx-...")]`)** cho Rule R16 trong `.gemini/shared/CORE.md`, `RULES.md` §5.3, `GEMINI.md` §15.6 + xuất `.docx`; (e) Chạy `dotnet build` và `dotnet test` cụm `C06-ProvisioningInstall`, `C08-DeviceMgmt`, và `--filter "Status!=KnownDefect"` 100% PASS trước Tech Lead Review.

---
**Status icons:** ⬜ Pending | 🔄 In Progress | ✅ Hoàn thành | 🛑 Blocked | ⏭️ Skipped
