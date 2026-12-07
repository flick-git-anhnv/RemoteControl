---
step: 04
title: Kiểm thử thực tế trên 192.168.21.59, Regression toàn solution, QA Sign-off & Cập nhật Docs
agent: qa-engineer, qa-lead, devops-engineer
status: done
started: 2026-11-18
completed: 2026-11-18
---

# STEP 04: Kiểm thử thực tế trên `192.168.21.59`, Regression toàn solution, QA Sign-off & Cập nhật Docs

## 1. Mục tiêu
1. Kiểm thử toàn trình trên thiết bị thật `192.168.21.59` (Rockchip RV1126B-P EVB V14): cài đặt thông qua `ZcuRemoteInstallerService` (luồng "Cài remote"), kết nối từ CCU / `ArmDrmE2ETests`, xác minh hình ảnh thật của `/opt/ilocker/ILocker.App` (`800x1280`, không đen G007), tương tác, file transfer, bộ nhớ RAM và ổn định service.
2. Chạy regression test toàn solution (`dotnet test IPGS.RemoteControl.sln`) và xác minh `WinAgent` & `ZcuAgent` không bị ảnh hưởng.
3. QA Lead kiểm tra bằng chứng và sign-off; DevOps Engineer cập nhật `code-graph/CODE-GRAPH.md` & `.gemini/shared/GOTCHAS.md`.

## 2. Đầu việc chi tiết

### 2.1. Kiểm thử cài đặt "Cài remote" lên thiết bị thật `192.168.21.59` (QA Engineer)
- Kiểm tra trước dung lượng trống và RAM trên `192.168.21.59`.
- Chạy luồng cài đặt của `ZcuRemoteInstallerService.InstallZcuAgentAsync` (và kiểm tra trực tiếp trên CCU UI nếu chạy được trên máy dev) tới `192.168.21.59` (`root` / `root`):
  - Xác minh nhận diện đúng `aarch64` + DRM/KMS (không đụng X11/xclip/ufw).
  - Xác minh upload gói `linux-arm64 --self-contained true` thành công (lưu ý G005 nếu gặp PMTUD/SSH trên Wi-Fi — ghi nhận nếu phát sinh).
  - Xác minh `ipgs-remote-agent.service` lên trạng thái `active`, lắng nghe port `17600`, không làm gián đoạn `ilocker-fb.service`.
  - Xác minh cài lại lần 2 bảo toàn `agent-tls.pfx` (G028), `ReadAgentConfigAsync` đọc đúng `(Port, Token)` và `RestartAgentAsync` trả về `"active"`.

### 2.2. Chạy bộ `ArmDrmE2ETests` & kiểm tra chất lượng thực tế trên `192.168.21.59` (QA Engineer)
- Chạy đầy đủ 9 test case trong `ArmDrmE2ETests` (`E2E01` → `E2E09`) hướng vào `192.168.21.59` (không commit file chứa token thật nếu dùng `e2e-targets.json` — dùng `.gitignore` / biến môi trường `RC_E2E_TARGETS`).
- Kiểm tra trực quan frame JPEG nhận được từ `192.168.21.59`: đúng độ phân giải `800x1280`, đúng màu sắc, hiển thị nội dung thật của `ILocker.App` (không đen, không xé hình).
- Kiểm tra tương tác input trên `/dev/input/event0` (nếu hỗ trợ theo thiết kế Step 01) và xác nhận gửi phím không gây lỗi/crash session khi thiếu `/dev/uinput`.
- Theo dõi `VmRSS` / `free -m` trên `192.168.21.59` trước/trong/sau khi stream để đảm bảo an toàn trên board 986 MiB RAM.

### 2.3. Regression toàn Solution (QA Engineer)
- Chạy `dotnet build IPGS.RemoteControl.sln` và `dotnet test IPGS.RemoteControl.sln`.
- Kiểm tra `IPGS.RemoteControl.WinAgent` và `IPGS.RemoteControl.ZcuAgent` vẫn build/publish bình thường (`win-x64`, `linux-x64`).
- Thu thập đầy đủ log kết quả test (số test pass/fail/skip, log dịch vụ trên `192.168.21.59`, thông số FPS/RTT/RAM).

### 2.4. QA Lead Sign-off & DevOps Documentation Update
- **QA Lead:** Đối soát kết quả Unit Tests + `ArmDrmE2ETests` trên `192.168.21.59` + Regression toàn solution. Ký `APPROVED` (chỉ duyệt khi 0 P0/P1 bug).
- **DevOps Engineer:**
  - Cập nhật `code-graph/CODE-GRAPH.md` (R3) bổ sung module `IPGS.RemoteControl.ArmDrmAgent` và các thay đổi trong `ZcuRemoteInstallerService.cs`.
  - Bổ sung entry vào `.gemini/shared/GOTCHAS.md` nếu gặp lỗi ngầm mới trong quá trình triển khai trên RV1126B Debian 13 (DRM/KMS / evdev / SSH).
  - Xác nhận workspace sạch sẽ (không để lộ token thật, dọn file tạm test trên board nếu cần).

## 3. Tiêu chí hoàn thành
- 100% Unit Tests & Regression Tests trên `IPGS.RemoteControl.sln` PASS.
- Toàn bộ kịch bản cài đặt + E2E trên `192.168.21.59` PASS (hoặc các case có điều kiện phần cứng như `TestPrivacy`/keyboard không có `uinput` được ghi rõ lý do kỹ thuật đúng thiết kế).
- `WinAgent` và `ZcuAgent` không bị ảnh hưởng.
- QA Lead Sign-off `APPROVED` và `CODE-GRAPH.md` đã cập nhật.

## 4. Handoff Log

**Thực hiện bởi:** QA Engineer (L5), QA Lead (L3 — Sign-off) & DevOps Engineer (L5 — Docs & Export) | **Ngày:** 2026-11-18 | **Trạng thái:** ✅ Hoàn thành — **QA Lead Sign-off: APPROVED (0 P0/P1 bug)**

### 4.1. Kết quả kiểm thử thực tế & xử lý lỗi từ QA Engineer (`192.168.21.59`)
1. **2 lỗi thực tế phát hiện & khắc phục triệt để trên board `192.168.21.59` (RV1126B-P EVB V14, Debian 13 minimal):**
   - **Lỗi 1 (`SIGABRT` do thiếu `libicu`, G043):** Debian 13 minimal không cài `libicu`, khiến `ArmDrmAgent` crash ngay khi khởi động. Đã thêm `<InvariantGlobalization>true</InvariantGlobalization>` (`IPGS.RemoteControl.ArmDrmAgent/IPGS.RemoteControl.ArmDrmAgent.csproj`), thêm `Environment=DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` trong systemd unit (`IPGS.RemoteControl.CcuClient/ZcuRemoteInstallerService.cs`), sửa kiểm tra `systemctl is-active` và bổ sung assertion trong `TC_INST_05_BuildArmDrmSystemdUnit_ContainsRequiredMemoryTuningAndRootExec` (`IPGS.RemoteControl.Tests/ArmDrmInstallerTests.cs`).
   - **Lỗi 2 (lệch ABI `drmModeFB2`, G044):** `libdrm.so.2` (`2.124.0` `aarch64`) có trường `uint32_t flags` tại offset `24` ngay sau `ulong Modifier` (trước `Handles[4]`, `Pitches[4]`, `Offsets[4]`). Đã bổ sung `public uint Flags;` vào `LibDrmInterop.DrmModeFB2` (`IPGS.RemoteControl.ArmDrmAgent/Interop/LibDrmInterop.cs`) và khóa cứng bằng unit test `TC_DRM_11_DrmModeFB2_LayoutMatchesLibdrm2AbiOnAarch64` (`IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs`).
2. **Kiểm thử cài đặt thực tế "Cài remote" (`ZcuRemoteInstallerService` → `192.168.21.59`):**
   - **Lần 1** (truyền `PublishSourceDir` của `ZcuAgent` `linux-x64` để kiểm tra cơ chế lọc): tự động bỏ qua `linux-x64`, nhận diện đúng `Arm64Drm`, triển khai `ArmDrmAgent` vào `/opt/ipgs-remote-agent`, `ipgs-remote-agent.service` lên `active` lắng nghe `:17600`, không gián đoạn `ilocker-fb.service` (vẫn `active`), `ReadAgentConfigAsync` & `RestartAgentAsync` pass.
   - **Lần 2** (cài đè): bảo toàn 100% `agent-tls.pfx` (SHA-256 giữ nguyên `b9b2a520...`, tuân thủ G028).
3. **E2E Tests (`ArmDrmE2ETests`, `RC_E2E_TARGETS` trỏ `192.168.21.59:17600`):**
   - 2 lần chạy liên tiếp đều **9/9 PASS, 0 Failed** (`E2E01`..`E2E09`: `ArmDrmAgent/1.3`, frame `800x1280` JPEG khác đen `sampledColors=294`, `FPS ≈ 13.4`, `RTT ≈ 30 ms`, clipboard UTF-8, file transfer 2 MB, sysinfo/monitors `DSI-1`, privacy backlight ON→OFF, wrong token rejected, reconnect).
   - Input `/dev/input/event0` + `NoopKeyboardInjector` không gây lỗi/crash (`AFTER_INPUT_STATE=Streaming`).
   - Tài nguyên trên board: RAM `cgroup 48.8M` (`VmRSS ~91 MiB`), `FD_COUNT = 154` (0 rò rỉ FD/DMA-BUF), `journalctl` sạch.
4. **Regression toàn Solution:**
   - `dotnet build IPGS.RemoteControl.sln`: **0 Warning, 0 Error**.
   - `dotnet build WinAgent` & `ZcuAgent` `-c Release`: **0 Warning, 0 Error**.
   - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"` (kèm E2E `192.168.21.59`): **Total 882, Passed 855, Skipped 27, Failed 0**.

### 4.2. QA Lead Đối soát & Sign-off
- **Đối soát file sửa đổi & test tự động (QA Lead):**
  - Đã kiểm tra trực tiếp `IPGS.RemoteControl.ArmDrmAgent.csproj` (`<InvariantGlobalization>true</InvariantGlobalization>`), `LibDrmInterop.cs` (`DrmModeFB2.Flags` sau `Modifier`), `ZcuRemoteInstallerService.cs` (`DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` & `systemctl is-active`), `ArmDrmAgentTests.cs` (`TC_DRM_11`, offset `Modifier=16`, `Flags=24`, `Handles=28`, `Pitches=44`, `Offsets=60`), `ArmDrmInstallerTests.cs` (`TC_INST_05`).
  - Đã chạy lại kiểm chứng offline tại workspace:
    - `ArmDrmAgentTests` + `ArmDrmInstallerTests`: **29/29 Passed, 0 Failed**.
    - Toàn suite `--no-build --filter "Status!=KnownDefect"`: **Total 882, Passed 846, Skipped 36** (9 `ArmDrmE2ETests` skip do chạy offline không đặt `RC_E2E_TARGETS`, khớp chính xác chênh lệch 846 + 9 = 855 của lượt chạy E2E thật từ QA Engineer), **Failed 0**.
- **QA Lead Sign-off:** **APPROVED (0 P0/P1 bug)**.

### 4.3. DevOps Engineer — Cập nhật Tài liệu & Artifact Export
- **`.gemini/shared/GOTCHAS.md`:** Bổ sung **G043** (`InvariantGlobalization` trên Debian 13 minimal thiếu `libicu`) và **G044** (`drmModeFB2.Flags` tại offset `24` trên `libdrm.so.2` `2.124.0` `aarch64`), cập nhật mục lục nhanh.
- **`code-graph/CODE-GRAPH.md`:** Cập nhật **Version 4.5** bổ sung module `IPGS.RemoteControl.ArmDrmAgent`, nhánh cô lập `LinuxAgentTarget.Arm64Drm` trong `ZcuRemoteInstallerService.cs`, bộ test `ArmDrmAgentTests` / `ArmDrmInstallerTests` / `RealDeviceE2ETests` và số liệu `882` tests.
- **`PLAN-MASTER.md` & `STEP-04-e2e-verify-and-regression.md`:** Đóng trạng thái `done`, đánh dấu hoàn thành toàn bộ bước & artifacts.
- **DOCX Export (R1):** Xuất bản DOCX (`--no-pdf`) cho các file Markdown đã cập nhật bằng `scripts/md_to_docx_kztek.py`.
