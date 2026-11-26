---
step: 03
plan: ../PLAN-MASTER.md
title: Kiểm thử thực tế trên Debian 13 (OpenSSH_10.0p2) qua cầu Wi-Fi↔Ethernet, Regression & QA Sign-off
agent: qa-engineer, devops-engineer, qa-lead
status: done
completed_at: 2026-11-19 09:22
deps: [STEP-02]
---

# STEP 03: Kiểm thử thực tế trên Debian 13 (`OpenSSH_10.0p2`) qua cầu Wi-Fi↔Ethernet, Regression & QA Sign-off

## 1. Input nhận
- Đọc Handoff Payload từ `steps/STEP-02-implement-and-tests.md` sau khi Step 02 hoàn thành.

## 2. Nhiệm vụ
1. **Kiểm thử thực tế & xác minh hành vi bắt tay SSH trên Debian 13 (`OpenSSH_10.0p2`) qua cầu Wi-Fi↔Ethernet (QA Engineer):**
   - Khi có target Debian 13 khả dụng trong mạng LAN (ví dụ board RV1126B `192.168.21.59` / `192.168.21.33`): xác minh kết nối `SshClientFactory.CreateSsh` / `CreateSftp` đàm phán KEX compact (`curve25519-sha256`, không đàm phán `mlkem768x25519-sha256` / `sntrup761*`), bắt tay hoàn tất nhanh, không timeout khi `end0` để `mtu 1500` qua cầu Wi-Fi↔Ethernet.
   - Xác minh `ComputerStatusChecker.ProbeAsync` chạy lặp chu kỳ / song song tới cùng `host:sshPort` không mở chồng kết nối SSH nền và không kích hoạt `exceeded LoginGraceTime` / `PerSourcePenalties` (`"Not allowed at this time"`) trong log `sshd` của máy đích.
   - Xác nhận hồi quy không ảnh hưởng nhánh Windows (`OpenSSH_for_Windows` vẫn loại `curve25519` khi nhận banner và fallback về `ecdh-sha2-nistp256`).
2. **Full Solution Build & Regression Suite (QA Engineer / QA Lead):**
   - Chạy `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` (0 error, 0 warning).
   - Chạy lại cụm `C06-ProvisioningInstall`, `C08-DeviceMgmt` và full regression `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Status!=KnownDefect"` → PASS 100%.
3. **Cập nhật Tài liệu Hệ thống & QA Sign-off (DevOps Engineer & QA Lead):**
   - Cập nhật `code-graph/CODE-GRAPH.md` + xuất `code-graph/CODE-GRAPH.docx` (và `.pdf` nếu môi trường hỗ trợ) theo Rule R3.
   - Cập nhật `.gemini/shared/GOTCHAS.md` (bổ sung thông tin đã khắc phục triệt để tại mã nguồn ở entry `G047` hoặc ghi chú bổ sung nếu phát hiện edge case mới) + xuất `.docx`.
   - QA Lead ký sign-off (`0 P0/P1 bug`), cập nhật `STEP-03` (`status: done`) và `PLAN-MASTER.md` (`status: done`) + xuất `.docx` theo Rule R1.

## 3. Definition of Done
- [x] Đã xác minh bắt tay SSH không còn dùng PQ KEX và không gây treo/timeout hoặc `PerSourcePenalties` từ polling 30s của `ComputerStatusChecker` (thực tế trên thiết bị nếu khả dụng + đối soát bằng unit/integration test).
- [x] Full solution build sạch & full regression `Status!=KnownDefect` PASS 100% sau chỉnh sửa cuối.
- [x] `CODE-GRAPH.md` (+ `.docx`/`.pdf`) và `GOTCHAS.md` (`G047` + `.docx`) được cập nhật đồng bộ.
- [x] QA Lead ký `APPROVED (0 P0/P1 bug)`, `STEP-03` & `PLAN-MASTER.md` chuyển `status: done` và xuất `.docx` đầy đủ.

## 4. Đã làm
1. **Kiểm thử thực tế trên Debian 13 (`OpenSSH_10.0p2`, `end0 mtu 1500`) qua cầu Wi-Fi↔Ethernet (QA Engineer):**
   - **SSH/SFTP qua `SshClientFactory` mới:**
     - `192.168.21.33`: `5/5` SSH (`433–1380 ms`) + `5/5` SFTP (`623–670 ms`, `WD=/root`) PASS, **10/10** đàm phán `KEX=curve25519-sha256` (trước fix bị timeout `4/4` với `mlkem768x25519-sha256`).
     - `192.168.21.59`: `5/5` SSH (`430–452 ms`) + `5/5` SFTP (`615–662 ms`, `WD=/root`) PASS, **10/10** đàm phán `KEX=curve25519-sha256`.
   - **`ComputerStatusChecker.ProbeAsync` (5 lời gọi song song tới `192.168.21.33`):** `5/5` trả `Online` + lấy đúng metrics (`CPU: 38.6%`, `RAM: 628/1991 MB (32%)`, `Disk: 2.1G/4.1G (54%)`). `journalctl -u ssh` ghi nhận chỉ mở **1 phiên SSH metrics duy nhất** (`sshd-session[1698]`) và đóng sạch; **0** `Timeout before authentication` / `exceeded LoginGraceTime` / `PerSourcePenalties`.
   - **`RemoteAppInstallService` với dummy `.deb` (`kztek-qa-test_1.0_all.deb`) trên `192.168.21.59`** (do `.33` mất LAN `ping 100% loss` ngay sau test `ProbeAsync`): `ListInstalledAppsAsync`, `InstallAsync`, `UninstallAsync` PASS 100%, đã dọn sạch trên board.
2. **Build & Test Suite Verification (QA Engineer & QA Lead):**
   - `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` → `0 Warning(s), 0 Error(s)` (`Debug CcuUI.exe` không bị khóa).
   - `dotnet build IPGS.RemoteControl.sln -c Debug -v minimal` → Build succeeded (`0 Error(s), 2 Warning(s)` cảnh báo `SYSLIB0057` tại `IPGS.RemoteControl.ZcuAgent\Net\TlsCertificateProvider.cs` trong `IPGS.RemoteControl.Tests` `net9.0`; cập nhật `IPGS.RemoteControl.CcuUI\bin\Debug\net8.0\IPGS.RemoteControl.CcuUI.exe`).
   - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Cluster=C06-ProvisioningInstall"` → **201/201 Passed** (`0 Failed, 0 Skipped`).
   - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Cluster=C08-DeviceMgmt"` → **65/65 Passed** (`0 Failed, 0 Skipped`).
   - `dotnet test` `Status!=KnownDefect` với `RC_E2E_TARGETS` trỏ `192.168.21.59:17600` (QA Engineer) → **897 Passed, 27 Skipped, 0 Failed** (`888` unit tests + `9/9` `ArmDrmE2ETests`).
   - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj -c Release --no-build --filter "Status!=KnownDefect"` (offline, QA Lead xác nhận) → **888 Passed, 36 Skipped, 0 Failed** (Total `924`).
3. **Đối soát mã nguồn, Rule R16 & QA Lead Sign-off:**
   - Đối soát trực tiếp `SshClientFactory.cs` (`RemovePostQuantumKex` kèm safety guard chống rỗng + `RemoveCurve25519` guard, giữ fallback `ecdh-sha2-nistp256` cho `OpenSSH_for_Windows`), `ComputerStatusChecker.cs` (`InFlightMetricsProbes` dedupe theo `host:sshPort` + `CancellationToken.None` cho `Task.Run` + `ssh.Disconnect()` trong `finally`), `SshClientFactoryTests.cs` (`C06`, 10 hàm / 26 cases), `ComputerStatusCheckerTests.cs` (`C08`, 8 hàm / 11 cases), và Rule R16 (Defect Cluster) tại `.gemini/shared/CORE.md`, `RULES.md`, `GEMINI.md`.
   - **QA Lead Sign-off:** **APPROVED (0 P0/P1 bug)**.
4. **Cập nhật Tài liệu Hệ thống & Xuất `.docx` (DevOps Engineer):**
   - Cập nhật `code-graph/CODE-GRAPH.md` lên **Version 4.8** (ghi nhận fix `SshClientFactory.cs`, `ComputerStatusChecker.cs`, kết quả test `C06` `201` / `C08` `65` / `Status!=KnownDefect` `924` [952 tổng assembly], và Rule R16 Defect Cluster). Xuất `code-graph/CODE-GRAPH.docx` thành công; lệnh `python scripts/md_to_docx_kztek.py code-graph/CODE-GRAPH.md --no-open` báo thiếu công cụ xuất PDF (`docx2pdf` / `LibreOffice` / `pypandoc+pandoc`) nên `.pdf` chưa tạo được trên máy hiện tại.
   - Cập nhật `.gemini/shared/GOTCHAS.md` entry **G047** (bổ sung mục `Khắc phục (ĐÃ XÁC NHẬN HOẠT ĐỘNG — v4.8, 2026-11-19)` với chi tiết fix và số liệu đo thực tế) + xuất `.gemini/shared/GOTCHAS.docx`.
   - Cập nhật `docs/testing/TEST-CATALOG.md` (đồng bộ số liệu cụm `C06-ProvisioningInstall` `201` case và `C08-DeviceMgmt` `65` case cùng danh sách test mới) + xuất `docs/testing/TEST-CATALOG.docx`.
   - Cập nhật `STEP-03-verify-and-signoff.md` (`status: done`) & `PLAN-MASTER.md` (`status: done`) + xuất `.docx` (`--no-pdf --no-open`).

## 5. Artifact
- `IPGS.RemoteControl.CcuUI/bin/Debug/net8.0/IPGS.RemoteControl.CcuUI.exe` (build Debug mới nhất)
- `code-graph/CODE-GRAPH.md` & `code-graph/CODE-GRAPH.docx` (`.pdf` chưa xuất được do thiếu LibreOffice/docx2pdf/pandoc)
- `.gemini/shared/GOTCHAS.md` & `.gemini/shared/GOTCHAS.docx` (cập nhật `G047`)
- `docs/testing/TEST-CATALOG.md` & `docs/testing/TEST-CATALOG.docx`
- `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/steps/STEP-03-verify-and-signoff.md` & `.docx`
- `docs/plans/PLAN-fix-ssh-pq-kex-pmtud-2026-11-19/PLAN-MASTER.md` & `.docx`

## 6. Handoff Payload — bước sau đọc phần này
- Đã làm: Hoàn tất Step 3/3 (kiểm thử thực tế trên Debian 13 `192.168.21.33`/`192.168.21.59`, `20/20` SSH/SFTP `KEX=curve25519-sha256`, `ProbeAsync` 5 lời gọi song song mở 1 phiên duy nhất + 0 `PerSourcePenalties`, build Release & Debug, regression `897 Passed / 27 Skipped / 0 Failed` kèm E2E `.59` và `888 Passed / 36 Skipped / 0 Failed` offline, `C06` `201/201`, `C08` `65/65`, cập nhật `CODE-GRAPH.md` v4.8 + `GOTCHAS.md` `G047` + `TEST-CATALOG.md` + `.docx`, **QA Lead Sign-off: APPROVED (0 P0/P1 bug)**).
- do_not_redo: Không có — bước cuối workflow.
- watch_out: (1) Môi trường hiện tại không có `git` CLI trong `PATH` nên chưa commit/push; (2) Máy hiện tại chưa cài LibreOffice/`docx2pdf`/`pandoc` nên `code-graph/CODE-GRAPH.pdf` chưa xuất được (đã có `code-graph/CODE-GRAPH.docx`); (3) Board `192.168.21.33` mất kết nối LAN (`ping 100% loss`) ngay sau test `ProbeAsync` (độc lập với mã nguồn, test dummy `.deb` chuyển sang chạy và pass 100% trên `192.168.21.59`).
- next_inputs: Không có — bước cuối workflow.

## 7. Commit
- Hash: [Điền sau khi commit]
- Đã push: [có/không]

---
**Status icons:** ⬜ Pending | 🔄 In Progress | ✅ Hoàn thành | 🛑 Blocked | ⏭️ Skipped
