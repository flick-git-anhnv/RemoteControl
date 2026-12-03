---
step: 1.1
plan: ../PLAN-MASTER.md
agent: senior-developer
status: done
completed_at: 2026-12-04 00:30
deps: []
---

# STEP 1.1 — Kiểm toán sâu mã nguồn, kiến trúc, giao thức, hiệu năng & bảo mật STRIDE

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- `_workspace/CONTEXT-HINTS.md`
- `code-graph/CODE-GRAPH.md` và `.gemini/shared/GOTCHAS.md` (đọc TRƯỚC source files theo Rule R2)
- Skill bắt buộc áp dụng: `.gemini/commands/security-audit-stride.md`

## Nhiệm vụ
Thực hiện kiểm toán kỹ thuật chuyên sâu từ mã nguồn thực tế trên toàn bộ 5 project trong `IPGS.RemoteControl.sln` (`CcuUI`, `ZcuAgent`, `CcuClient`, `KztekComponentAvalonia`, `Tests`), công cụ `KeyGen` và các project/file phụ (`TestAva`, `TestDeploy`, `TestSsh`, `GenerateKeys.cs`, `check*.cs`, `test.cs`). Phân tích chi tiết **Ưu điểm & Nhược điểm kỹ thuật** theo từng ứng dụng về kiến trúc, giao thức TCP/TLS/SSH, quản lý bộ nhớ/luồng, hiệu năng streaming, độ phủ test và lỗ hổng bảo mật theo mô hình OWASP Top 10 + STRIDE.

## Definition of Done
- [x] Đọc code thật (Rule R15 — cấm suy đoán), lập bảng phân tích Ưu điểm / Nhược điểm / Nợ kỹ thuật (kèm trích dẫn chính xác `File:Line`) cho từng project: `CcuUI`, `ZcuAgent`, `CcuClient`, `KztekComponentAvalonia`, `KeyGen` và nhóm project phụ `Test*`.
- [x] Hoàn thành kiểm toán bảo mật OWASP + STRIDE đầy đủ 6 trục (Spoofing, Tampering, Repudiation, Information Disclosure, Denial of Service, Elevation of Privilege) cho giao thức nhị phân, TLS TOFU/Pinning, Auth Token, SSH STDIN sudo, DPAPI `SecretProtector` trên Windows/Linux, và hệ thống `LicenseManagerService` / `KeyGen` (bao gồm rủi ro backdoor cứng `"ANHNV"` và `HardwareId`).
- [x] Đánh giá giới hạn kiến trúc hiện tại (1-client lock trên `ZcuAgent`, khóa cứng X11 chưa hỗ trợ Wayland/DRM `kmsgrab` trên Rockchip RV1126/RV1126B, full-frame JPEG chưa có dirty-rect/H.264, lệch `TargetFramework` `.NET 8/9/10`, code-behind phình to trong `CcuUI`).
- [x] Ghi kết quả kiểm toán kỹ thuật chi tiết vào tệp nháp làm việc của Phase 1 và điền đầy đủ mục `Đã làm`, `Artifact`, `Handoff Payload` vào file step này (KHÔNG tự ý sửa source code sản phẩm).

## Đã làm
1. **Thực thi Verification Gate thực nghiệm (`dotnet build --no-incremental` + `dotnet test`):**
   - Solution build đạt `0 Error(s), 5 Warning(s)` (cả 5 warning nằm tại `KztekComponentAvalonia`: 2 lỗi `CS0618` obsolete `TextBox.Watermark` ở `KzSearchBox.cs:176,183` và 3 lỗi nullability `CS8602`/`CS8603` ở `KzRoundCountdown.cs:280`, `KzNavigation.axaml.cs:234`, `KzTelexEngine.cs:187`).
   - Test suite đạt `117/117 Passed (0 Failed)` trong `6.37s` trên 11 file test (`76` `[Fact]`/`[Theory]`).
2. **Đối chiếu mã nguồn thực tế & phát hiện 5 sai lệch quan trọng so với `CODE-GRAPH.md` v3.8:**
   - Giao thức thực tế đã có **32 `MessageType`** (`MessageTypes.cs:6-57`), không phải 12.
   - `KioskDeployService.cs:299` vẫn truyền `KIOSK_SUDO_PASS` trên cmdline/environ; `ZcuRemoteInstallerService.cs:407` và `RemoteMountService.cs:240` vẫn truyền `echo pass | sudo -S` trên cmdline (chưa chuyển 100% sang STDIN `CreateInputStream()`).
   - `MessageCodec.ReadMessageAsync:84` phía CCU vẫn cấp phát `new byte[length]` mỗi khung hình (gây rác LOH 1.5–4.5 MB/s/phiên) và `SKBitmap.Decode` (`RemoteScreenViewModel.cs:407`) cấp phát 8.3 MB unmanaged mỗi khung hình.
   - `MessageType.PrivacyMode` trên `ZcuAgent` (`ClientSession.cs:574-579`) chỉ ghi log mà không hề làm tối màn hình máy đích.
3. **Kiểm toán bảo mật toàn diện OWASP Top 10 + STRIDE (`SEC-01` → `SEC-14`):**
   - Phát hiện **3 lỗ hổng CRITICAL** (`SEC-01`: TLS Certificate Pinning bị vô hiệu hóa hoàn toàn do `catch (Exception)` tự hạ cấp về TCP thường và gửi lộ Token tại `RemoteControlClient.cs:674-684`; `SEC-02`: `App.axaml.cs:16` bỏ qua không gọi kiểm tra License, backdoor cứng `"ANHNV"` tại `LicenseManagerService.cs:62`, crash `RSACryptoServiceProvider` trên Linux, `KeyGen` 20 dòng rỗng; `SEC-03`: Local Root Privilege Escalation qua `sudo dpkg -i /tmp/ipgs-offline/.../*.deb` tại `ZcuRemoteInstallerService.cs:166,197` và `/tmp/ipgs-conf.new` tại `RemoteMountService.cs:201`) cùng **4 lỗ hổng HIGH** (`SEC-04` 0% xác thực SSH Host Key; `SEC-05` lộ mật khẩu sudo/token qua `/proc`, file `0644` và pass cứng `"123456"` trong `check_ssh.cs`/`TestSsh`; `SEC-06` Symlink Escape trong `FileTransferHandler` & SFTP Download traversal trên Windows; `SEC-07` nút `🕶️ Privacy` giả).
4. **Phân tích sâu Ưu/Nhược điểm & Nợ kỹ thuật cả 6 nhóm phân hệ (`ZcuAgent`, `CcuClient`, `CcuUI`, `KztekComponentAvalonia`, `KeyGen/License`, `Solution/Tests/Repo Hygiene`):**
   - Làm rõ nguyên nhân gốc rễ lỗi style `KzButton` trên toàn `CcuUI` (dùng sai class `kz-primary`/`kz-outline`/`kz-danger` không tồn tại thay vì `kz-btn-*`), thiếu `HotKey` trên cả 21 màn hình, 20/21 cửa sổ không có ViewModel (5,742 dòng code-behind), 3 màn hình File trùng lặp (`FileManagerWindow` quên làm nút Download), trần 4 GB của `SessionRecorder` AVI 32-bit, khóa cứng X11 chưa có DRM/KMS cho Rockchip RV1126/RV1126B, và khoảng trống 0% test trên tầng Auth/Session/SSH/License/UI.

## Artifact
- `_workspace/01_senior_dev_code_security_audit.md` — Báo cáo kiểm toán kỹ thuật mã nguồn, kiến trúc, hiệu năng & bảo mật OWASP/STRIDE đầy đủ kèm trích dẫn `File:Line` và 6 trụ cột kiến trúc đề xuất cho v4.0 (0 ký hiệu LaTeX, 100% Unicode sạch).

## Quyết định quan trọng
- **Xếp hạng Ưu tiên P0 (Blocker trước phát hành thương mại v4.0):** Nhóm 7 lỗ hổng bảo mật Critical/High (`SEC-01` đến `SEC-07`) — đặc biệt lỗi tự động hạ cấp TLS về plaintext khi sai vân tay chứng chỉ (`SEC-01`), leo thang đặc quyền `root` qua `/tmp/ipgs-offline` (`SEC-03`), thiếu xác thực SSH Host Key (`SEC-04`) và hệ thống License đang bỏ ngỏ + backdoor `"ANHNV"` (`SEC-02`) — phải được đưa vào Phase 1 (Security & Foundation Hardening) của Master Execution Roadmap.
- **Định hướng tách `IPGS.RemoteControl.Protocol` độc lập:** Thay thế cơ chế `<Compile Include="..." Link="..." />` hiện tại bằng project thư viện riêng không phụ thuộc ngoài để làm nền tảng chung cho `Protocol v2` (Capability Bitmask, HMAC Challenge-Response, Channel Multiplexing, ArrayPool Read) phục vụ `ZcuAgent` (X11/DRM/Wayland), `Windows Agent`, `Relay Server` và `CcuClient`.

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo:
  - Đã chạy thực nghiệm `dotnet build --no-incremental` (0 errors, 5 warnings ở `KztekComponentAvalonia`) và `dotnet test` (117/117 pass trong 6.37s) và rà soát toàn bộ mã nguồn 5 project + `KeyGen` + `Test*` + scripts; kết quả chi tiết kèm `File:Line` đã lưu đầy đủ tại `_workspace/01_senior_dev_code_security_audit.md`.
- watch_out:
  - Không tin mù quáng vào `CODE-GRAPH.md` v3.8 ở 5 điểm lệch đã phát hiện: (1) Enum `MessageType` có 32 loại (không phải 12); (2) `KioskDeployService.cs:299`, `ZcuRemoteInstallerService.cs:407`, `RemoteMountService.cs:240` vẫn lộ mật khẩu sudo trên cmdline/env; (3) `RemoteControlClient.cs:674` tự hạ cấp về TCP thường ngay cả khi sai `ExpectedCertFingerprint` (phá vỡ hoàn toàn TLS Pinning); (4) `App.axaml.cs:16` chưa từng gọi `LicenseManagerService` và `RSACryptoServiceProvider` crash trên Linux; (5) `CcuUI` đang truyền sai tên class `kz-primary`/`kz-outline`/`kz-danger` (class thật của `KztekComponentAvalonia` là `kz-btn-primary`/`kz-btn-secondary`/`kz-btn-danger`) và thiếu `<StyleInclude>` cho `KzDataGrid.axaml` + `KzTabControl.axaml`.
- next_inputs:
  - `UI/UX Designer` (Bước 2.1) và `Tech Lead` (Bước 2.2) đọc trực tiếp `_workspace/01_senior_dev_code_security_audit.md` (Mục 2 OWASP/STRIDE `SEC-01`→`SEC-14`, Mục 3 Phân tích A→F, Mục 4 Sáu trụ cột kiến trúc v4.0) để thiết kế Unified Workspace Shell, bổ sung 6 control mới cho `KztekComponentAvalonia`, thiết kế `KeyGen License Studio` GUI và đặc tả kiến trúc `Protocol v2` + Multi-OS/DRM Agents.

## Commit
- Hash: Chờ Dispatcher gom commit nguyên tử sau khi cả 3 bước song song Phase 1 (`1.1 ∥ 1.2 ∥ 1.3`) hoàn tất.
- Đã push: Chưa (theo điều phối song song Phase 1).

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
