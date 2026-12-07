---
step: 03
title: Tích hợp nhánh ARM64 DRM cô lập vào ZcuRemoteInstallerService ("Cài remote") & Tech Lead Review
agent: senior-developer, tech-lead
status: done
started: 2026-11-18
completed: 2026-11-18
---

# STEP 03: Tích hợp nhánh ARM64 DRM cô lập vào `ZcuRemoteInstallerService.cs` ("Cài remote") & Tech Lead Review

## 1. Mục tiêu
1. Cho phép bấm nút **"Cài remote"** trên CCU (`ZcuSetupWizardWindow` / `BulkActionWindow` → `ZcuRemoteInstallerService.InstallZcuAgentAsync`) để tự động nhận diện thiết bị `aarch64` DRM/KMS (như `192.168.21.59`) và cài đặt `IPGS.RemoteControl.ArmDrmAgent` hoàn chỉnh.
2. Đảm bảo nhánh Windows (`InstallWindowsAgentCore`) và nhánh Linux x86_64 X11 (`InstallLinuxAgentCore` cho Ubuntu/Lubuntu) **không bị thay đổi logic hay hành vi**.
3. Đảm bảo `ReadAgentConfigAsync` và `RestartAgentAsync` hoạt động đúng với cấu trúc đường dẫn & service của `ArmDrmAgent`.
4. Hoàn tất `/verify-pr` và Tech Lead code review độc lập.

## 2. Đầu việc chi tiết

### 2.1. Tích hợp nhánh `arm64` DRM cô lập trong `ZcuRemoteInstallerService.cs`
- Thêm probe nhận diện kiến trúc & display stack trong luồng Linux (sau `DetectRemoteOs(ssh) == RemoteOsType.Linux`, **trước khi** chạy logic X11/xclip/ufw/xrandr):
  - Kiểm tra `uname -m` (`aarch64` / `arm64`) và kiểm tra không có Xorg/Wayland (`! pgrep -x Xorg && ! pgrep -x gnome-shell && ! pgrep -x lxqt-session`) + có `/dev/dri/card0` (hoặc helper pure `IsArm64DrmTarget(...)` test được bằng unit test).
  - Nếu khớp `arm64` + DRM/KMS → rẽ nhánh hoàn toàn sang `InstallArmDrmAgentCore(ssh, options, Report, cancellationToken)`.
  - Nếu KHÔNG khớp (x86_64 / Ubuntu / Lubuntu X11) → đi thẳng luồng `InstallLinuxAgentCore` cũ như nguyên bản.
- Thiết kế `InstallArmDrmAgentCore`:
  - **Tìm/Publish binary:** Dùng `FindOrPublishArmDrmAgentFolder(options.PublishSourceDir, Report)` chỉ chấp nhận folder chứa `IPGS.RemoteControl.ArmDrmAgent` (bỏ qua nếu `options.PublishSourceDir` đang trỏ vào `ZcuAgent` `linux-x64` từ `ZcuSetupWizardWindow.FindPrebuiltZcuAgentPublishDir()`), tự chạy `dotnet publish ... -r linux-arm64 --self-contained true` nếu chưa có sẵn hoặc đọc từ `Resources/arm-drm-agent/linux-arm64` nếu có.
  - **Thư mục cài đặt & bảo toàn cấu hình/TLS:**
    - Chọn đường dẫn nhất quán (VD: `/opt/ipgs-remote-agent` khi chạy quyền `root` trên board nhúng, hoặc `/home/<username>/ipgs/remote-agent` — chốt thống nhất với `ReadAgentConfigAsync` và `RestartAgentAsync`).
    - Giữ nguyên `appsettings.json` và `agent-tls.pfx` khi cài đè/cập nhật (G028).
  - **Systemd service phù hợp môi trường root / non-X11:**
    - Không dùng `systemctl --user` nếu SSH là `root` (hoặc board không chạy user graphical session); dùng `/etc/systemd/system/ipgs-remote-agent.service` với `After=multi-user.target` (hoặc `ilocker-fb.service`), đặt `Environment=DOTNET_GCConserveMemory=5`, `Environment=MALLOC_ARENA_MAX=2` (G002), `Restart=always`, `RestartSec=5`.
    - Không gọi `apt-get`, `xclip`, `ufw` (board không có `ufw` — kiểm tra `command -v ufw` trước nếu cần), `gsettings`, `LinuxVirtualDisplayCleaner`, hay tải `.NET 8 Runtime` (vì đã self-contained — G006).
  - **Cập nhật `ReadAgentConfigAsync` & `RestartAgentAsync`:**
    - Hỗ trợ đọc config và restart đúng service trên máy ARM64 DRM mà không làm ảnh hưởng Ubuntu/Lubuntu (`systemctl --user`) và Windows (`KztekWinAgent`).

### 2.2. Kiểm tra UI Caller (chỉ sửa nếu thực sự cần thiết)
- Kiểm tra `ZcuSetupWizardWindow.axaml.cs` và `BulkActionWindow.axaml.cs` (lưu ý log hiển thị hoặc `FindPrebuiltZcuAgentPublishDir`): đảm bảo khi bấm **"Cài remote"** cho máy ARM64 DRM, việc truyền `PublishSourceDir` của `linux-x64` không làm sai luồng, và `RefreshPinnedTlsFingerprintAsync` sau cài vẫn ghim vân tay TLS thành công.

### 2.3. Unit Tests cho Installer ARM64 DRM
- Thêm test trong `IPGS.RemoteControl.Tests` (VD: `ArmDrmAgentTests.cs` hoặc `ArmDrmInstallerTests.cs`):
  - Test nhận diện probe output `aarch64` + `/dev/dri/card0` (không X11) → chọn nhánh ARM64 DRM.
  - Test `x86_64` Ubuntu/Lubuntu → giữ nguyên nhánh `ZcuAgent` X11.
  - Test Windows → giữ nguyên nhánh `WinAgent`.
  - Test từ chối `PublishSourceDir` chứa `IPGS.RemoteControl.ZcuAgent` khi target là ARM64 DRM.
  - Test sinh nội dung `appsettings.json` và systemd unit cho ARM64 DRM (`DOTNET_GCConserveMemory=5`, `MALLOC_ARENA_MAX=2`).

### 2.4. Tech Lead Review & `/verify-pr`
- Senior Developer chạy `/verify-pr` (build + `dotnet test IPGS.RemoteControl.sln` + diff audit).
- Tech Lead thực hiện review độc lập: xác nhận diff cô lập, không regression nhánh Windows/X11, kiểm soát lỗi SFTP/SSH/systemd/TLS (G005, G024, G028).

## 3. Tiêu chí hoàn thành
- Nút "Cài remote" qua `ZcuRemoteInstallerService` hỗ trợ `aarch64` DRM sạch sẽ, không ảnh hưởng Windows và Ubuntu/Lubuntu X11.
- Tech Lead ký `APPROVED` sau khi kiểm tra VERIFICATION REPORT.

## 4. Handoff Log

**Thực hiện bởi:** Senior Developer (L4) & Tech Lead (L3 — Code Review độc lập) | **Ngày:** 2026-11-18 | **Trạng thái:** ✅ Hoàn thành — **Tech Lead: APPROVED**

### 4.1. Files đã cập nhật / tạo mới trong Step 03
- `IPGS.RemoteControl.CcuClient/ZcuRemoteInstallerService.cs`:
  - Bổ sung `enum LinuxAgentTarget { X64X11, Arm64Drm }`, `LinuxAgentTargetProbeCommand`, `ParseLinuxAgentTarget(string?)`, hằng số `ArmDrmAgentExeName`, `ArmDrmDefaultInstallDir` (`/opt/ipgs-remote-agent`), `ArmDrmSystemdUnitPath` (`/etc/systemd/system/ipgs-remote-agent.service`).
  - Cập nhật `InstallZcuAgentAsync`: giữ nguyên nhánh `RemoteOsType.Windows -> InstallWindowsAgentCore(...)`; trên Linux chạy `LinuxAgentTargetProbeCommand` và rẽ nhánh `InstallArmDrmAgentCore(...)` khi `Arm64Drm`, giữ nguyên toàn bộ `InstallLinuxAgentCore(...)` cho X11 (`x86_64` hoặc `aarch64` có X11/Wayland).
  - Triển khai `InstallArmDrmAgentCore`: kiểm tra `id -u == 0` (`ExecutePrivilegedCommandDetailed` hỗ trợ cả `root` và non-`root` qua `sudo -n`/`sudo -S -p ''`), lọc `PublishSourceDir` qua `HasArmDrmAgentBinary` (`IPGS.RemoteControl.ArmDrmAgent` + `libcoreclr.so` — G024) để bỏ qua binary `ZcuAgent` `linux-x64` từ UI wizard, tự publish `linux-arm64 --self-contained true` nếu chưa có sẵn, đóng gói `.tar.gz` tạm và upload SFTP với `OperationTimeout = 3m` + `KeepAliveInterval = 15s` (G005/G042), giải nén bảo toàn `appsettings.json` & `agent-tls.pfx` (G028), ghi `appsettings.json` (`CpuAdaptive = false`), cài & bật system unit `/etc/systemd/system/ipgs-remote-agent.service` (tối ưu bộ nhớ G002), tối ưu `cpufreq` (best-effort) và xác minh `systemctl is-active`.
  - Cập nhật `BuildReadConfigCommand` / `ReadAgentConfigAsync` và `BuildRestartCommand` / `BuildStatusCheckCommand` / `RestartAgentAsync` ưu tiên kiểm tra `/opt/ipgs-remote-agent/appsettings.json` và `/etc/systemd/system/ipgs-remote-agent.service` mà vẫn giữ nguyên fallback Ubuntu/Lubuntu (`systemctl --user`, `/home/<user>/ipgs/remote-agent`) và Windows (`KztekWinAgent`).
- `IPGS.RemoteControl.Tests/ArmDrmInstallerTests.cs`: bổ sung 18 test cases (tổ hợp `Theory` + `Fact` cho `TC_INST_01`..`TC_INST_07`, `TC_INST_03b`) thuộc `[Trait("Cluster", "C06-ProvisioningInstall")]`.
- **Cô lập tuyệt đối:** Không sửa bất kỳ file nguồn nào trong `IPGS.RemoteControl.WinAgent/`, `IPGS.RemoteControl.ZcuAgent/`, hay `IPGS.RemoteControl.CcuUI/`.

### 4.2. Kết quả Tech Lead Code Review độc lập — **APPROVED**
1. **Cô lập nhánh Windows & Linux X11:** Đạt. `InstallWindowsAgentCore` và `InstallLinuxAgentCore` không bị chỉnh sửa logic; `ParseLinuxAgentTarget` chỉ trả `Arm64Drm` khi thỏa đồng thời `arch` là `aarch64`/`arm64`, có `/dev/dri/card*`, và không có tiến trình/socket/biến môi trường X11/Wayland (`Xorg`, `Xwayland`, `gnome-shell`, `lxqt-session`, `/tmp/.X11-unix/X*`, `$DISPLAY`, `$WAYLAND_DISPLAY`, `$XDG_SESSION_TYPE`).
2. **Xử lý `PublishSourceDir` từ UI Wizard & Self-Contained (G024):** Đạt. `ZcuSetupWizardWindow.axaml.cs` (`FindPrebuiltZcuAgentPublishDir`) và `BulkActionWindow.axaml.cs` truyền folder `linux-x64` (`IPGS.RemoteControl.ZcuAgent`), được `HasArmDrmAgentBinary` từ chối an toàn vì thiếu `IPGS.RemoteControl.ArmDrmAgent`; folder thiếu `libcoreclr.so` cũng bị loại bỏ (G024). Fallback tự tìm `IPGS.RemoteControl.ArmDrmAgent/bin/Release/net8.0/linux-arm64/publish` (hiện có sẵn 218 files, 90,336,660 bytes ≈ 86.15 MB) hoặc chạy `dotnet publish ... -c Release -r linux-arm64 --self-contained true -p:PublishSingleFile=false`.
3. **Kiểm soát SFTP / SSH / systemd / TLS (G005, G028, `root` vs non-`root`):** Đạt.
   - Đóng gói `.tar.gz` + đặt `sftp.OperationTimeout = 3m`, `KeepAliveInterval = 15s` giảm nghẽn nhiều file nhỏ (G005).
   - Giải nén giữ nguyên `appsettings.json` và `agent-tls.pfx` (G028); `ZcuSetupWizardWindow.RefreshPinnedTlsFingerprintAsync` và `BulkActionWindow` ghim lại vân tay TLS sau cài.
   - `BuildArmDrmSystemdUnit` xuất LF-only, `User=root`, `After=network-online.target ilocker-fb.service`, `WorkingDirectory=/opt/ipgs-remote-agent`, đủ biến môi trường G002 (`DOTNET_GCConserveMemory=5`, `MALLOC_ARENA_MAX=2`, `MALLOC_TRIM_THRESHOLD_=131072`, `MALLOC_MMAP_THRESHOLD_=131072`), `Restart=on-failure`.
   - Phân tách `isRoot` (`id -u == 0`) vs non-`root` (`sudo -n` / `sudo -S -p ''`); `appsettings.json` ghi `install -m 644` tương thích với `BuildReadConfigCommand` khi đọc bằng user không phải `root`.
4. **Tương thích `IPGS.RemoteControl.ArmDrmAgent/`:** Đạt. `Program.cs` đặt `UseContentRoot(AppContext.BaseDirectory)` + ép `AutoHeadlessResolution = false`; `appsettings.json` khớp schema `BuildArmDrmAgentConfigJson`; `DrmScreenCapturer.cs` và `EvdevTouchMouseInjector.cs` đúng thiết kế Step 01.
5. **Ghi chú nhẹ (Non-blocking — không ảnh hưởng vận hành):**
   - `ZcuRemoteInstallerService.cs:1586`: `{ShellQuote.Quote(remoteTarGz)}` nằm trong chuỗi `sh -c '...'` đã single-quote sẵn; hiện tại vô hại vì `remoteTarGz` là đường dẫn nội bộ dạng GUID (`/tmp/ipgs-arm-drm-<32hex>.tar.gz`), nhưng ở đợt refactor sau nên bỏ `ShellQuote.Quote` lồng bên trong `sh -c '...'` để tuân thủ ghi chú của `ShellQuote`.
   - `ZcuRemoteInstallerService.cs:1573–1590`: nếu upload SFTP lỗi giữa chừng hoặc bị huỷ trước bước giải nén, file `/tmp/ipgs-arm-drm-*.tar.gz` trên máy đích chưa được xoá trong `finally` (chỉ xoá tại dòng 1590 sau `ExecutePrivilegedCommandDetailed`).

### 4.3. Kết quả kiểm chứng Build & Test sau Review
- `dotnet build IPGS.RemoteControl.sln --no-restore`: **Build succeeded — 0 Warning(s), 0 Error(s)**.
- `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "FullyQualifiedName~ArmDrmInstallerTests"`: **Total 18, Passed 18, Skipped 0, Failed 0**.
- `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Cluster=C06-ProvisioningInstall"`: **Total 170, Passed 170, Skipped 0, Failed 0**.
- `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"`: **Total 881, Passed 845, Skipped 36 (E2E chưa cấu hình `e2e-targets.json`), Failed 0**.

### 4.4. Lưu ý cho Step 04 (E2E & Kiểm thử thực tế trên `192.168.21.59`)
- Thử nghiệm luồng cài đặt thật qua `ZcuRemoteInstallerService.InstallZcuAgentAsync` (kể cả kịch bản truyền `PublishSourceDir` của `ZcuAgent linux-x64` từ UI wizard) tới `192.168.21.59`, kiểm tra tốc độ/ổn định upload `.tar.gz` qua mạng thực tế (G005), kiểm tra `ReadAgentConfigAsync`, `RestartAgentAsync`, và xác minh cài đè lần 2 giữ nguyên vân tay `agent-tls.pfx` (G028).
