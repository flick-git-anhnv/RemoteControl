---
step: 02
plan: ../PLAN-MASTER.md
title: Triển khai Fix SshClientFactory & ComputerStatusChecker, Unit Tests (C06/C08), Cập nhật Rule R16 & Tech Lead Review
agent: senior-developer, tech-lead
status: done
completed_at: 2026-11-19 09:11
deps: [STEP-01]
---

# STEP 02: Triển khai Fix `SshClientFactory` & `ComputerStatusChecker`, Unit Tests (`C06`/`C08`), Cập nhật Rule R16 & Tech Lead Review

## 1. Input nhận (Handoff Payload từ Step 01)
- `do_not_redo`: Đã đọc và audit xong `SshClientFactory.cs`, `ComputerStatusChecker.cs`, `ConnectionEntryWindow.axaml.cs`, `SshClientFactoryTests.cs`, `ComputerStatusCheckerTests.cs`, `RemoteFileItemTests.cs`, `WindowsRemoteProvisioningTests.cs`, `TEST-CATALOG.md`, `CORE.md` (`R16`), `RULES.md` (§5.3), `GEMINI.md` (§15.6). Không cần đọc lại toàn bộ giải pháp để điều tra root cause hay kiểm tra lại các callers của `SshClientFactory`.
- `watch_out`:
  1. Trong `SshClientFactoryTests`, test cũ `CreateSsh_AndSftp_LeaveAlgorithmsUntouchedUntilBannerArrives` kiểm tra `curve25519-sha256` và `curve25519-sha256@libssh.org` vẫn còn khi mới tạo client → chỉ xóa PQ KEX (`mlkem*`, `sntrup*`) trong `RemovePostQuantumKex`, tuyệt đối giữ nguyên `curve25519*` cho đến khi nhận banner `OpenSSH_for_Windows`.
  2. `RemovePostQuantumKex` (và `RemoveCurve25519`) phải có safety guard bảo toàn tối thiểu 1 KEX fallback, không bao giờ để `KeyExchangeAlgorithms` rỗng.
  3. Trong `ComputerStatusChecker.ProbeAsync`, truyền `CancellationToken.None` cho tham số scheduler của `Task.Run` (và check `cancellationToken.ThrowIfCancellationRequested()` bên trong khối `try/finally`) để tránh trường hợp token hủy tức thì làm ThreadPool bỏ qua delegate dẫn tới rò rỉ vĩnh viễn khóa `host:sshPort` trong `InFlightMetricsProbes`.
  4. Luôn gọi `if (ssh.IsConnected) ssh.Disconnect();` bên trong khối `finally` (bọc `try/catch`) bao quanh `ssh.Connect()` và `FetchSystemMetricsOverSshAsync`.
  5. Xuất `.docx` cho `CORE.md`, `RULES.md`, `GEMINI.md` và các file plan sau khi sửa bằng `python scripts/md_to_docx_kztek.py ... --no-pdf --no-open`.
- `next_inputs`: Thiết kế chi tiết mục 3, danh sách test `C06-ProvisioningInstall` + `C08-DeviceMgmt` mục 4.2, và đặc tả cập nhật Rule R16 (Defect Cluster) mục 5 tại `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/steps/STEP-01-design.md`.

## 2. Nhiệm vụ
1. **Triển khai Fix C# (Senior Developer):**
   - Cập nhật `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`: bổ sung `PostQuantumKexPrefixes`, `PostQuantumKexAlgorithms`, `IsPostQuantumKex`, `RemovePostQuantumKex` (kèm safety guard chống rỗng danh sách và guard cho `RemoveCurve25519`), gọi `RemovePostQuantumKex(client.ConnectionInfo)` trong `Harden(...)`, giữ nguyên `ServerIdentificationReceived` cho `OpenSSH_for_Windows`.
   - Cập nhật `IPGS.RemoteControl.CcuClient/ComputerStatusChecker.cs`: bổ sung `InFlightMetricsProbes` (`ConcurrentDictionary<string, byte>`), `BuildMetricsProbeKey`, `TryBeginMetricsProbe`, `EndMetricsProbe`, guard in-flight trong `ProbeAsync` với cleanup `finally` an toàn cancel, và `ssh.Disconnect()` trong `finally`.
2. **Kiểm tra & Bổ sung Unit Tests theo Defect Cluster + Rule R16 (Senior Developer):**
   - Bảo toàn 100% các test cũ trong `SshClientFactoryTests.cs` (`C06-ProvisioningInstall`) và `ComputerStatusCheckerTests.cs` (`C08-DeviceMgmt`).
   - Bổ sung đầy đủ các unit test mới theo mục 4.2 của `STEP-01-design.md`.
3. **Cập nhật Rule R16 làm rõ Defect Cluster (Senior Developer / Tech Lead):**
   - Cập nhật `.gemini/shared/CORE.md` (`R16`), `RULES.md` (§5.3), `GEMINI.md` (§15.6) theo mục 5 của `STEP-01-design.md`.
   - Chạy `python scripts/md_to_docx_kztek.py RULES.md .gemini/shared/CORE.md GEMINI.md --no-pdf --no-open`.
4. **Build, Verification & Tech Lead Code Review:**
   - Chạy `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` (0 error).
   - Chạy `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Cluster=C06-ProvisioningInstall"` và `--filter "Cluster=C08-DeviceMgmt"`.
   - Chạy full regression `--filter "Status!=KnownDefect"` (100% PASS).
   - Tech Lead thực hiện review & cấp `APPROVED`, cập nhật `STEP-02` (`status: done`, Handoff Payload), `PLAN-MASTER.md` và xuất `.docx`.

## 3. Definition of Done
- [x] `SshClientFactory.cs` loại bỏ PQ KEX (`mlkem*`, `sntrup*`) ngay khi khởi tạo trong `Harden`, bảo toàn `curve25519*` cho Linux và fallback `ecdh-sha2-nistp256` cho `OpenSSH_for_Windows`, không bao giờ để rỗng `KeyExchangeAlgorithms`.
- [x] `ComputerStatusChecker.cs` có in-flight dedupe guard theo `host:sshPort` an toàn đa luồng/hủy token và gọi `ssh.Disconnect()` trong `finally` khi đã kết nối.
- [x] Toàn bộ test cũ (`C06` & `C08`) giữ nguyên + test mới theo mục 4.2 bổ sung đầy đủ và PASS 100%; full regression `Status!=KnownDefect` PASS 100%.
- [x] Rule R16 trong `CORE.md`, `RULES.md`, `GEMINI.md` đã làm rõ phân nhóm theo **Defect Cluster (`[Trait("Cluster", "Cxx-...")]`)** và xuất `.docx`.
- [x] Tech Lead review `APPROVED`, `STEP-02` & `PLAN-MASTER.md` cập nhật trạng thái + xuất `.docx`.

## 4. Đã làm
1. **Triển khai Fix C# (`IPGS.RemoteControl.CcuClient/SshClientFactory.cs`):**
   - Bổ sung `PostQuantumKexPrefixes` (`"mlkem"`, `"sntrup"`), `PostQuantumKexAlgorithms` (`"mlkem768x25519-sha256"`, `"sntrup761x25519-sha512"`, `"sntrup761x25519-sha512@openssh.com"`), `IsPostQuantumKex(string?)`, và `RemovePostQuantumKex(ConnectionInfo)`.
   - Gọi `RemovePostQuantumKex(client.ConnectionInfo)` ngay đầu `Harden<T>(T, Func<string?, bool>)` cho mọi `CreateSsh`/`CreateSftp`, giữ nguyên handler `ServerIdentificationReceived` để loại `curve25519*` và fallback `ecdh-sha2-nistp256` chỉ khi banner là `OpenSSH_for_Windows`.
   - Cả `RemovePostQuantumKex` (`nonPqRemaining > 0 ? toRemove.Count : Math.Max(0, Count - 1)`) và `RemoveCurve25519` (`Count <= 1` break) đều có safety guard không bao giờ làm rỗng `KeyExchangeAlgorithms`.
2. **Triển khai Fix C# (`IPGS.RemoteControl.CcuClient/ComputerStatusChecker.cs`):**
   - Bổ sung `InFlightMetricsProbes` (`ConcurrentDictionary<string, byte>` với `StringComparer.OrdinalIgnoreCase`), `BuildMetricsProbeKey(host, sshPort)` (trim, lowercase, fallback port `<= 0` → `22`), `TryBeginMetricsProbe`, `EndMetricsProbe`.
   - Trong `ProbeAsync`, khóa chồng phiên SSH metrics theo `host:sshPort`, truyền `CancellationToken.None` cho scheduler của `Task.Run` kết hợp `cancellationToken.ThrowIfCancellationRequested()` và `finally { EndMetricsProbe(probeKey); }` (+ `catch` bọc ngoài `Task.Run`) để tránh rò rỉ khóa khi token hủy tức thì.
   - Bọc `ssh.Connect()` + `FetchSystemMetricsOverSshAsync` trong `try/finally` gọi `if (ssh.IsConnected) ssh.Disconnect();` (best-effort `try/catch`) trước `using var ssh` `Dispose()`.
3. **Bổ sung Unit Tests theo Defect Cluster & Rule R16:**
   - `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs` (`[Trait("Cluster", "C06-ProvisioningInstall")]`): giữ nguyên 5 cụm test cũ (14 cases) và bổ sung đủ 5 hàm / 12 cases mới theo thiết kế Step 01 (`IsPostQuantumKex_MatchesMlKemAndSntrupAlgorithmsAndPrefixes`, `CreateSsh_AndSftp_RemovePostQuantumKexOnCreation_WhileKeepingCurve25519AndEcdh`, `RemovePostQuantumKex_LinuxVsOpenSshForWindows_PreservesCompactFallback`, `RemovePostQuantumKex_WhenOnlyPostQuantumAlgorithmsPresent_KeepsAtLeastOneFallback`, `Harden_WhenServerSendsOpenSshForWindowsBanner_RemovesBothPostQuantumAndCurve25519`).
   - `IPGS.RemoteControl.Tests/ComputerStatusCheckerTests.cs` (`[Trait("Cluster", "C08-DeviceMgmt")]`): giữ nguyên 6 test cũ (6 cases) và bổ sung đủ 2 hàm / 5 cases mới (`BuildMetricsProbeKey_NormalizesHostCasingWhitespaceAndDefaultPort`, `MetricsProbeGuard_PreventsConcurrentDuplicatesForSameHostPort_AndReleasesOnEnd`).
4. **Đồng bộ Rule R16 (Defect Cluster) & Xuất `.docx`:**
   - Cập nhật đồng bộ `.gemini/shared/CORE.md` (bảng `R16`), `RULES.md` (§5.3), `GEMINI.md` (§15.6) và xuất `CORE.docx`, `RULES.docx`, `GEMINI.docx`.
5. **Tech Lead Review: APPROVED**
   - **SshClientFactory:** Đạt chuẩn — loại PQ KEX (`mlkem*`, `sntrup*`) ngay khi khởi tạo cho cả `SshClient`/`SftpClient`, Linux giữ `curve25519*` & `ecdh*`, `OpenSSH_for_Windows` loại cả PQ KEX lẫn `curve25519*` và fallback `ecdh-sha2-nistp256`; safety guard chống rỗng `KeyExchangeAlgorithms` kiểm tra chuẩn. Toàn bộ callers tạo `SshClient`/`SftpClient` trong production code đều đi qua `SshClientFactory` (0 nơi gọi `new SshClient`/`new SftpClient` trực tiếp).
   - **ComputerStatusChecker:** Đạt chuẩn — in-flight deduplication guard theo `host:sshPort` an toàn đa luồng, không rò rỉ khóa khi hủy `CancellationToken` tức thì hoặc lỗi `Task.Run`, đóng `ssh.Disconnect()` trong `finally` trước `Dispose()`.
   - **Phạm vi & Rule R16:** Không có thay đổi nào ở `IPGS.RemoteControl.WinAgent`, `IPGS.RemoteControl.ZcuAgent`, `IPGS.RemoteControl.ArmDrmAgent`. Rule R16 đồng bộ giữa `CORE.md`, `RULES.md`, `GEMINI.md` kèm `.docx`.
   - **Build & Test Verification:**
     - `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` → `0 Warning(s), 0 Error(s)`.
     - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Cluster=C06-ProvisioningInstall"` → `201/201 Passed` (`0 Failed, 0 Skipped`).
     - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Cluster=C08-DeviceMgmt"` → `65/65 Passed` (`0 Failed, 0 Skipped`).
     - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Status!=KnownDefect"` → `Passed: 888, Failed: 0, Skipped: 36 (live E2E thiếu e2e-targets.json), Total: 924`.

## 5. Artifact
- `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
- `IPGS.RemoteControl.CcuClient/ComputerStatusChecker.cs`
- `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs` (`C06-ProvisioningInstall`)
- `IPGS.RemoteControl.Tests/ComputerStatusCheckerTests.cs` (`C08-DeviceMgmt`)
- `.gemini/shared/CORE.md` & `.gemini/shared/CORE.docx`
- `RULES.md` & `RULES.docx`
- `GEMINI.md` & `GEMINI.docx`
- `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/PLAN-MASTER.md` & `PLAN-MASTER.docx`
- `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/steps/STEP-02-implement-and-tests.md` & `STEP-02-implement-and-tests.docx`

## 6. Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- Đã làm: Hoàn tất triển khai fix `SshClientFactory.cs` (loại PQ KEX ngay khi khởi tạo, giữ `curve25519*` cho Linux và fallback `ecdh-sha2-nistp256` cho `OpenSSH_for_Windows`), `ComputerStatusChecker.cs` (in-flight deduplication guard theo `host:sshPort` an toàn cancel + `ssh.Disconnect()` trong `finally`), bổ sung unit tests `C06-ProvisioningInstall` (`201/201 Passed`) và `C08-DeviceMgmt` (`65/65 Passed`), đồng bộ Rule R16 ở `CORE.md`/`RULES.md`/`GEMINI.md` (+ `.docx`), đạt full regression `888 Passed, 0 Failed, 36 live-E2E Skipped` và Tech Lead Review `APPROVED`.
- do_not_redo: Không sửa lại `SshClientFactory.cs`, `ComputerStatusChecker.cs`, `SshClientFactoryTests.cs`, `ComputerStatusCheckerTests.cs` hoặc Rule R16 (`CORE.md`, `RULES.md`, `GEMINI.md`) trừ khi kiểm thử thực tế trên board Debian 13 phát hiện edge case mới.
- watch_out: (1) Môi trường hiện tại không có `git` CLI trong `PATH` nên chưa thực hiện `git commit`/`push` — kiểm tra/commit sau ở terminal có Git nếu cần; (2) Nếu có target Debian 13 (`OpenSSH_10.0p2`) trong LAN, kiểm chứng thực tế KEX đàm phán là `curve25519-sha256` (không phải `mlkem768x25519-sha256` / `sntrup761*`) qua cầu Wi-Fi↔Ethernet và log `sshd` không còn `exceeded LoginGraceTime` / `PerSourcePenalties` khi CCU polling 30s; (3) Step 3 cần cập nhật `code-graph/CODE-GRAPH.md` (+ `.docx`/`.pdf` theo Rule R3), `.gemini/shared/GOTCHAS.md` (entry `G047` + `.docx`), cân nhắc đồng bộ số lượng test mới `C06`/`C08` vào `docs/testing/TEST-CATALOG.md`, và xuất `.docx` cho `STEP-03` + `PLAN-MASTER.md` sau khi hoàn thành.
- next_inputs: Thực hiện nhiệm vụ mục 2 trong `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/steps/STEP-03-verify-and-signoff.md` (kiểm thử thực tế trên Debian 13 `OpenSSH_10.0p2` qua cầu Wi-Fi↔Ethernet nếu target khả dụng + regression Windows fallback, chạy lại full regression `Status!=KnownDefect`, cập nhật `CODE-GRAPH.md` & `GOTCHAS.md` `G047`, QA Lead sign-off `0 P0/P1 bug`).

## 7. Commit
- Hash: Chưa commit (môi trường shell hiện tại không có `git` CLI; nhánh hiện tại `.git/HEAD`: `tamth`)
- Đã push: không

---
**Status icons:** ⬜ Pending | 🔄 In Progress | ✅ Hoàn thành | 🛑 Blocked | ⏭️ Skipped
