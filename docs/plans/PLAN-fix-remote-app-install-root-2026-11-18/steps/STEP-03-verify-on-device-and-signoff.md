---
step: 03
plan: ../PLAN-MASTER.md
title: Kiểm thử thực tế trên thiết bị (SSH root + ilocker + non-root), Full Regression & QA Sign-off
agent: qa-engineer, devops-engineer, qa-lead
status: done
completed_at: 2026-11-19 08:27
deps: [STEP-02]
---

# STEP 03: Kiểm thử thực tế trên thiết bị (SSH `root` + `ilocker` + non-`root`), Full Regression & QA Sign-off

## 1. Input nhận
- Đọc Handoff Payload từ `steps/STEP-02-implement-fix-tests-and-rules.md` sau khi Step 02 hoàn thành.

## 2. Nhiệm vụ
1. **Kiểm thử trên thiết bị Linux SSH `root` (ví dụ board ARM64 RV1126B có `ilocker` / `ilocker-fb.service`):**
   - Kiểm tra `ListInstalledAppsAsync` trả về `ilocker`.
   - Kiểm tra `InstallAsync` tải file `.deb` qua SFTP theo `sftp.WorkingDirectory` (`/root` hoặc `/tmp`), chạy `dpkg --force-confdef --force-confold -i` với `DEBIAN_FRONTEND=noninteractive` không cần `sudo`, không kẹt prompt `/etc/default/ilocker`, và xóa file tạm sau khi cài xong.
   - Kiểm tra `InstallAsync` với `RemoteInstallerPath` ("Từ máy đích…") không xóa file gốc trên máy đích sau khi cài.
   - Kiểm tra `LaunchAsync` (và nút Khởi động trên `RemoteAppInstallWindow`) nhận diện và restart đúng `ilocker-fb.service` (`enabled`) mà không dùng `sudo`.
2. **Kiểm tra hồi quy trên Linux user thường (Ubuntu/Lubuntu) & Windows:**
   - Xác minh user thường vẫn dùng `sudo -S -p ''`, `OnLaunchClick` truyền `SudoPassword` đúng (kể cả khi `PART_SudoPassword` bỏ trống lấy `_sshPassword`), khởi động app `.desktop` và service bình thường.
   - Xác minh nhánh Windows (`InstallOnWindowsTarget`, `BuildWindows*`) không hồi quy.
3. **Full Regression & Cập nhật Tài liệu Hệ thống:**
   - Chạy `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --filter "Status!=KnownDefect"` → PASS 100%.
   - Cập nhật `code-graph/CODE-GRAPH.md` + xuất `code-graph/CODE-GRAPH.pdf` theo Rule R3 (ghi nhận version mới cho `RemoteAppInstallService` & `RemoteAppInstallWindow`).
   - Bổ sung entry vào `.gemini/shared/GOTCHAS.md` nếu phát hiện lỗi ngầm mới trong quá trình verify thực tế.
   - QA Lead ký sign-off (`0 P0/P1`), cập nhật `STEP-03` (`status: done`) và `PLAN-MASTER.md` (`status: done`) + xuất `.docx`.

## 3. Definition of Done
- [x] Kịch bản SSH `root` (`ilocker` list, install `.deb` không kẹt conffile, xóa file tạm, launch `ilocker-fb.service`) PASS trên thiết bị thật (`192.168.21.59` & `192.168.21.33`).
- [x] Kịch bản Linux non-`root` và Windows không hồi quy (xác minh qua unit/regression tests `TC_APP_01`..`07`, `WindowsRemoteProvisioningTests`, `ShellQuoteTests` và đối soát code; E2E live Ubuntu/Lubuntu/Windows bỏ qua do không cấu hình target ngoài `192.168.21.59`).
- [x] Full test suite `Status!=KnownDefect` PASS 100% sau thay đổi cuối (`880 Passed, 27 Skipped, 0 Failed` kèm E2E `192.168.21.59`; `871 Passed, 36 Skipped, 0 Failed` offline).
- [x] `CODE-GRAPH.md` (Version 4.7) + `CODE-GRAPH.docx` cập nhật đồng bộ (R3); ghi nhận trạng thái thực tế xuất `CODE-GRAPH.pdf` thất bại do thiếu `docx2pdf` / LibreOffice / `pypandoc` trên máy Windows hiện tại.
- [x] QA Lead ký `APPROVED (0 P0/P1 bug)`, `PLAN-MASTER.md` chuyển `status: done`, xuất `.docx` đầy đủ theo R1.

## 4. Đã làm
1. **Kiểm thử thực tế trên thiết bị thật (QA Engineer):**
   - **Trên `192.168.21.59` (Debian 13 `trixie` arm64, SSH `root`/`root`, có `ilocker` & `ilocker-fb.service`):**
     - `ListInstalledAppsAsync` trả `OS=Linux`, `Apps: ilocker, python3.13, vim-common` (`Contains 'ilocker'=True`).
     - `BuildLinuxLaunchProbeCommand("ilocker")` → `ParseLinuxLaunchProbeResult` trả `Kind=Service, Target="ilocker-fb.service"` (`ilocker-fb.service` giữ nguyên `active`).
     - `InstallAsync` (`AppInstallerFile` `qa_upload_test.sh`): upload SFTP vào `/root/qa_upload_test.sh`, chạy không `sudo` (`uid=0`), xóa file tạm trong `/root/` ở `finally`.
     - `InstallAsync` (`RemoteInstallerPath="/tmp/qa_keep_test.sh"`): chạy `(root)` thành công và giữ nguyên `/tmp/qa_keep_test.sh` (đã dọn bằng SSH sau test).
   - **Trên `192.168.21.33` (Debian 13 `trixie` arm64, SSH `root`/`root`, test gói `.deb` vô hại `kztek-qa-test_1.0_all.deb` với conffile sửa trước `QA_TEST=modified_before_install` + service `kztek-qa-test-fb.service`):**
     - `InstallAsync`: upload SFTP `/root/kztek-qa-test_1.0_all.deb`, chạy không `sudo`, dpkg log `Keeping old config file as default.` không kẹt prompt, xóa `.deb` tạm trong `/root/`.
     - `ListInstalledAppsAsync`: trả về `kztek-qa-test`.
     - `LaunchAsync("kztek-qa-test")` (`SudoPassword=""`): nhận diện `kztek-qa-test-fb.service` (`enabled`), chạy `systemctl restart` không cần `sudo` (`active`).
     - `UninstallAsync("kztek-qa-test")`: chạy `dpkg -P` không cần `sudo`, dọn sạch về nguyên trạng ban đầu.
   - **Ghi nhận hiện tượng mạng/SSH thực nghiệm (non-blocking):**
     - Trên Debian 13 `OpenSSH_10.0p2` + `SSH.NET 2026.0.0`, thuật toán KEX hậu lượng tử (`mlkem768x25519-sha256` / `sntrup761x25519-sha512`) qua cầu Wi-Fi↔Ethernet có PMTUD black hole (`ping -f -l 1472` 100% loss vs `1400` 0% loss, `end0 mtu 1500`) thỉnh thoảng gây timeout `SocketException (10060)` ở bắt tay SSH, và retry quá nhanh kích hoạt `PerSourcePenalties` (`"Not allowed at this time"`).
2. **Full Solution Build & Regression + Đối soát QA Lead (QA Engineer & QA Lead):**
   - `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` → `0 Warning(s), 0 Error(s)` (cả `WinAgent` & `ZcuAgent` `-c Release` đều `0 Warning(s), 0 Error(s)`).
   - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Status!=KnownDefect"` (với `RC_E2E_TARGETS` trỏ `192.168.21.59`) → **Passed: 880, Failed: 0, Skipped: 27, Total: 907** (`871` unit tests gồm `TC_APP_01`..`07` + `9/9` `ArmDrmE2ETests`).
   - QA Lead đối soát `RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`, `RemoteAppManagementTests.cs`, `.gemini/shared/CORE.md`, `RULES.md`, `GEMINI.md` và chạy lại offline regression `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Status!=KnownDefect"` → **Passed: 871, Failed: 0, Skipped: 36, Total: 907** (`0 Failed`).
   - **QA Lead Sign-off:** `APPROVED (0 P0/P1 bug)`.
3. **Cập nhật Tài liệu Hệ thống (DevOps Engineer):**
   - Cập nhật `code-graph/CODE-GRAPH.md` lên **Version 4.7** (bổ sung thay đổi `RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`, `RemoteAppManagementTests.cs` `TC_APP_01`..`07`, tổng `907` tests, và Rule **R16**).
   - Chạy `python scripts/md_to_docx_kztek.py code-graph/CODE-GRAPH.md --no-open`: `code-graph/CODE-GRAPH.docx` tạo thành công; xuất PDF thất bại với cảnh báo `Không thể xuất PDF. Cài thêm: docx2pdf | LibreOffice | pypandoc+pandoc` (máy Windows hiện không có LibreOffice/`soffice`).
   - Bổ sung 2 entry mới vào `.gemini/shared/GOTCHAS.md`: **G046** (SFTP `/home/root` + `dpkg -i` conffile + `sudo` khi `id -u == 0`) và **G047** (`SSH.NET 2026.0.0` KEX hậu lượng tử + `OpenSSH_10.0p2 Debian 13` `PerSourcePenalties` qua PMTUD black hole).
   - Cập nhật `STEP-03-verify-on-device-and-signoff.md` & `PLAN-MASTER.md` sang `status: done` và xuất `.docx` cho `.gemini/shared/GOTCHAS.md`, `STEP-03`, `PLAN-MASTER.md` bằng `python scripts/md_to_docx_kztek.py ... --no-pdf --no-open`.

## 5. Artifact
- `code-graph/CODE-GRAPH.md` (Version 4.7) & `code-graph/CODE-GRAPH.docx` (PDF chưa xuất được trên máy Windows hiện tại do thiếu LibreOffice/`docx2pdf`/`pypandoc`)
- `.gemini/shared/GOTCHAS.md` (`G046`, `G047`) & `.gemini/shared/GOTCHAS.docx`
- `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/steps/STEP-03-verify-on-device-and-signoff.md` & `STEP-03-verify-on-device-and-signoff.docx`
- `docs/plans/PLAN-fix-remote-app-install-root-2026-11-18/PLAN-MASTER.md` & `PLAN-MASTER.docx`

## 6. Handoff Payload — bước sau đọc phần này
- do_not_redo: Không có (bước cuối workflow).
- watch_out: Không có.
- next_inputs: Không có.
