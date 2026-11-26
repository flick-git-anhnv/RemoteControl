---
step: 02
plan: ../PLAN-MASTER.md
title: Triển khai Fix RemoteAppInstallService & Window, Unit Tests (TC_APP_01..07), Rule R16 & Code Review
agent: senior-developer, tech-lead
status: done
completed_at: 2026-11-18 17:00
deps: [STEP-01]
---

# STEP 02: Triển khai Fix `RemoteAppInstallService` & `RemoteAppInstallWindow`, Unit Tests (`TC_APP_01`..`07`), Rule R16 & Tech Lead Review

## 1. Input nhận (Handoff Payload từ Step 01)
- `do_not_redo`: Đã đọc và audit xong `RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`, `ShellQuote.cs`, `WindowsRemoteProvisioningTests.cs` (dòng 317–381), `OsScriptTests.cs`, `LogicDefectTests.cs`, `RemoteAppManagementTests.cs`, `ShellQuoteTests.cs`, `ArmDrmInstallerTests.cs`, cùng `RULES.md`, `.gemini/shared/CORE.md`, `GEMINI.md`. Không cần đọc lại để điều tra root cause.
- `watch_out`:
  1. Dùng `sudo -S -p '' env DEBIAN_FRONTEND=noninteractive dpkg --force-confdef --force-confold -i ...` cho non-root vì `sudo` mặc định `env_reset` sẽ nuốt `DEBIAN_FRONTEND` nếu đặt trước `sudo`.
  2. Trong `LaunchAsync`, phải kiểm tra systemd `.service` unit (`enabled`/`active`, ưu tiên `ilocker-fb.service`) TRƯỚC fallback binary `/opt/...` và KHÔNG ghi `sudoPassword` vào stdin khi `isRoot == true` hay khi chạy lệnh không dùng `sudo` (`dpkg-query`, probe, `gtk-launch`).
  3. Không dùng `System.IO.Path.GetDirectoryName` trên đường dẫn SFTP Linux vì CCU chạy trên Windows sẽ đổi `/` thành `\` — dùng `ShellQuote.GetParentSftpPath`.
  4. Không sửa regex `ShellQuote.ValidateRemotePath` vì `ShellQuoteTests` khóa hành vi chặn khoảng trắng.
  5. Nhớ xuất `.docx` cho `RULES.md`, `.gemini/shared/CORE.md`, `GEMINI.md` và các file plan `.md` đã cập nhật bằng `python scripts/md_to_docx_kztek.py <file> --no-pdf --no-open`.
- `next_inputs`: Thiết kế chi tiết mục 3, danh sách unit test `TC_APP_01`..`TC_APP_07` mục 4.2, và nội dung chính xác Rule R16 mục 5 tại `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/steps/STEP-01-design-and-rule-spec.md`.

## 2. Nhiệm vụ
1. **Triển khai fix C# (Senior Developer):**
   - Cập nhật `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs` theo đúng thiết kế mục 3 của `STEP-01`: `DetectIsRoot`, `ResolveEffectiveSudoPassword`, `ResolveLinuxUploadPath` (`sftp.WorkingDirectory` / `/tmp`) + cleanup `finally` (`BuildLinuxCleanupUploadedFileCommand`, chỉ xóa khi `!useRemoteFile`), `BuildLinuxInstallCommand` (`--force-confdef --force-confold`, `DEBIAN_FRONTEND=noninteractive`, bỏ `sudo` khi `isRoot`), `UninstallAsync` hỗ trợ `isRoot`, `LinuxListAppsCommand` thêm `ilocker`, và `LaunchAsync` (`BuildLinuxLaunchProbeCommand`, `ParseLinuxLaunchProbeResult`, `BuildLinuxServiceRestartCommand` ưu tiên `enabled` như `ilocker-fb.service`, bỏ `sudo` khi `isRoot`).
   - Cập nhật `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`: bổ sung `ResolveSudoPassword` và sửa `OnLaunchClick` truyền `SudoPassword`.
2. **Kiểm tra & Bổ sung Test Cases theo Rule R16 (Senior Developer):**
   - Kiểm tra các test hiện có (`WindowsRemoteProvisioningTests.cs` dòng 317–381, `ShellQuoteTests.cs`, `ArmDrmInstallerTests.cs`).
   - Bổ sung `TC_APP_01`..`TC_APP_07` vào `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs`.
3. **Đồng bộ Rule R16 (Senior Developer / Tech Lead):**
   - Cập nhật `RULES.md` (§5.3), `.gemini/shared/CORE.md` (§6 bảng `R16`), `GEMINI.md` (§15.6 + nhắc tại §4).
   - Chạy `python scripts/md_to_docx_kztek.py RULES.md .gemini/shared/CORE.md GEMINI.md --no-pdf --no-open`.
4. **Verification & Tech Lead Code Review:**
   - Chạy `dotnet build IPGS.RemoteControl.sln -v minimal` (0 error).
   - Chạy `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Cluster=C06-ProvisioningInstall"` và full offline regression `--filter "Status!=KnownDefect"`.
   - Tech Lead thực hiện review độc lập & cấp `APPROVED`.
   - Cập nhật `STEP-02` (`status: done`, Handoff Payload) + `PLAN-MASTER.md` + xuất `.docx`.

## 3. Definition of Done
- [x] `RemoteAppInstallService.cs` hoạt động đúng cho cả SSH `root` (`id -u == 0`, không dùng `sudo`) lẫn user thường Ubuntu/Lubuntu (`sudo -S -p ''`), upload đồng nhất theo `sftp.WorkingDirectory` / `/tmp` và xóa file tạm trong `finally` (chỉ khi đã upload).
- [x] Hỗ trợ `ilocker`: `LinuxListAppsCommand` có `ilocker`, `dpkg` dùng `--force-confdef --force-confold -i` + `DEBIAN_FRONTEND=noninteractive`, `LaunchAsync` ưu tiên restart `.service` `enabled` (`ilocker-fb.service`), `OnLaunchClick` truyền `SudoPassword`.
- [x] `TC_APP_01`..`TC_APP_07` được thêm mới và toàn bộ unit tests liên quan + regression PASS 100%.
- [x] **Rule R16** được bổ sung đồng bộ vào `RULES.md`, `.gemini/shared/CORE.md`, `GEMINI.md` và đã xuất `.docx` thành công.
- [x] Tech Lead review `APPROVED`, `STEP-02` & `PLAN-MASTER.md` cập nhật trạng thái + xuất `.docx`.

## 4. Đã làm
1. **Triển khai Fix C# (`IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs` & `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`):**
   - Bổ sung `DetectIsRoot(SshClient)` (`id -u == 0`), `ResolveEffectiveSudoPassword(...)`, cập nhật `RunSudoCommand(..., bool isRoot = false)` chỉ ghi mật khẩu stdin khi `!isRoot && !string.IsNullOrEmpty(sudoPassword)`.
   - Bổ sung `ResolveLinuxUploadPath` (ưu tiên `sftp.WorkingDirectory`, fallback `/tmp` nếu không hợp lệ/từ chối/không tồn tại), dùng `ShellQuote.GetParentSftpPath` thay cho `Path.GetDirectoryName`, bật `OperationTimeout = 3 phút` & `KeepAliveInterval = 15 giây`, và dọn file tạm trong `finally` qua `BuildLinuxCleanupUploadedFileCommand` (chỉ xóa khi `!useRemoteFile`, gọi trước `ssh.Disconnect()`).
   - Chuẩn hóa lệnh cài đặt & gỡ Linux qua `BuildLinuxInstallCommand` (`env DEBIAN_FRONTEND=noninteractive`, `--force-confdef --force-confold` cho `.deb`, bỏ `sudo` khi `isRoot`), `BuildLinuxPackageInstalledCheckCommand`, `BuildLinuxUninstallPurgeCommand`, `BuildPrivilegedShellCommand`.
   - Hỗ trợ `ilocker`: thêm `ilocker` vào `LinuxListAppsCommand`; tách `LaunchAsync` thành 2 bước (`BuildLinuxLaunchProbeCommand` không dùng `sudo`/stdin + `ParseLinuxLaunchProbeResult` + `ValidateSystemdUnitName` + `BuildLinuxServiceRestartCommand` / `BuildLinuxDesktopLaunchCommand` / `BuildLinuxExecLaunchCommand`), ưu tiên unit `.service` `enabled`/`active` (`ilocker-fb.service`) trước `.desktop` và binary `/opt/...`.
   - Cập nhật `RemoteAppInstallWindow.axaml.cs` thêm helper `ResolveSudoPassword` dùng chung cho `OnLaunchClick`, `OnDeployClick`, `OnUninstallClick` và truyền `SudoPassword` trong `OnLaunchClick`.
2. **Kiểm tra & Bổ sung Test Cases (Rule R16):**
   - Xác minh các test hiện có (`WindowsRemoteProvisioningTests`, `ShellQuoteTests`, `ArmDrmInstallerTests`) giữ nguyên và PASS.
   - Bổ sung 7 nhóm test mới `TC_APP_01`..`TC_APP_07` trong `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs`.
3. **Đồng bộ Rule R16 & Xuất `.docx`:**
   - Cập nhật `.gemini/shared/CORE.md` (§6 bảng `R16`), `RULES.md` (§5.3), `GEMINI.md` (§15.6 + nhắc R16 tại §4 `WF-FEATURE`, `WF-BUGFIX`, `WF-HOTFIX`, `WF-REFACTOR`, `WF-FASTTRACK`) và xuất `.docx` tương ứng.
4. **Tech Lead Review: APPROVED**
   - **Bảo mật & Chống Command Injection:** `ShellQuote.ValidateRemotePath` giữ nguyên regex gốc (`ShellQuote.cs` không sửa). Toàn bộ `ResolveLinuxUploadPath`, `BuildLinuxCleanupUploadedFileCommand`, `BuildLinuxInstallCommand`, `BuildLinuxUninstallPurgeCommand`, `BuildLinuxLaunchProbeCommand`, `ValidateSystemdUnitName`, `BuildLinuxServiceRestartCommand`, `BuildLinuxDesktopLaunchCommand`, `BuildLinuxExecLaunchCommand` đều validate whitelist/quote đúng ngữ cảnh `bash -c '...'` và `ssh.CreateCommand(...)`, không có lỗ hổng injection.
   - **Hành vi `root` vs non-`root` & Bảo toàn Ubuntu/Lubuntu/Windows:** Xác nhận `isRoot == true` bỏ hoàn toàn `sudo` và không ghi stdin; `isRoot == false` giữ nguyên `sudo -S -p '' env DEBIAN_FRONTEND=noninteractive ...` và `sudo -S -p '' systemctl restart ...`; Windows branch, `WinAgent`, `ZcuAgent`, `ArmDrmAgent` không bị thay đổi.
   - **Build & Test Verification:**
     - `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` → `0 Warning(s), 0 Error(s)`.
     - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Cluster=C06-ProvisioningInstall"` → `189/189 Passed`.
     - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Status!=KnownDefect"` → `Passed: 871, Failed: 0, Skipped: 36 (live E2E), Total: 907`.

## 5. Artifact
- `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`
- `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`
- `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs` (`TC_APP_01`..`TC_APP_07`)
- `.gemini/shared/CORE.md` & `.gemini/shared/CORE.docx`
- `RULES.md` & `RULES.docx`
- `GEMINI.md` & `GEMINI.docx`
- `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/PLAN-MASTER.md` & `PLAN-MASTER.docx`
- `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/steps/STEP-02-implement-fix-tests-and-rules.md` & `STEP-02-implement-fix-tests-and-rules.docx`

## 6. Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: Đã hoàn tất triển khai fix C# (`RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`), bổ sung và PASS 100% unit test `TC_APP_01`..`TC_APP_07` cùng bộ test offline (`871 Passed, 0 Failed, 36 live-E2E Skipped`), đồng bộ Rule R16 vào `CORE.md`/`RULES.md`/`GEMINI.md` (+ `.docx`), và đạt Tech Lead Review `APPROVED`. Không sửa lại code hay viết lại unit test offline nếu verify thiết bị không phát hiện lỗi mới.
- watch_out: (1) Nếu verify thực tế trên board ARM64 RV1126B (SSH `root`, `ilocker` / `ilocker-fb.service`) hoặc Ubuntu/Lubuntu non-root phát hiện edge case mới (VD: MTU/SFTP hoặc hành vi `systemctl` đặc thù), bổ sung fix + test + entry `GOTCHAS.md` trước khi ký QA Sign-off; (2) Sau khi verify thiết bị xong, nhớ cập nhật `code-graph/CODE-GRAPH.md` + xuất `code-graph/CODE-GRAPH.pdf` theo Rule R3 và chạy lại `dotnet test --filter "Status!=KnownDefect"`; (3) Nhớ xuất `.docx` cho `STEP-03` và `PLAN-MASTER.md` sau khi đánh dấu hoàn thành.
- next_inputs: Thực hiện nhiệm vụ mục 2 trong `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/steps/STEP-03-verify-on-device-and-signoff.md` (kiểm thử thực tế trên thiết bị SSH `root` + `ilocker` + non-`root` Ubuntu/Lubuntu + Windows regression, cập nhật `CODE-GRAPH.md`/`CODE-GRAPH.pdf`, QA Lead Sign-off).
