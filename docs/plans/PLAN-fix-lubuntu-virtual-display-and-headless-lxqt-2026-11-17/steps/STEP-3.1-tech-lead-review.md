---
step: 3.1
plan: ../PLAN-MASTER.md
agent: tech-lead
status: done
completed_at: 2026-11-17 14:14
deps: ["2.2"]
---

# STEP 3.1 — Tech Lead Code Review

## Input nhận
- `do_not_redo`: Đã hoàn tất sửa `HeadlessResolutionAdapter.cs` (LXQt headless refresh + `gnome-shell` guard + cooldown), bổ sung đủ unit tests trong `LinuxVirtualDisplayCleanerTests.cs` và `ResolutionAdaptationTests.cs`, và chạy `/verify-pr` (build Release 0 error/0 warning, 370/370 tests PASS).
- `watch_out`: Build `Debug` vẫn có thể bị lock nếu tiến trình `IPGS.RemoteControl.CcuUI` (PID 19912) chưa đóng — dùng `-c Release`. Chưa kiểm chứng runtime trên máy thật `192.168.21.16` (dành cho Bước 3.2 QA Engineer). `scripts/check-sdlc-docs.py` và `git` CLI không có sẵn trên host này.
- `next_inputs`: `LinuxVirtualDisplayCleaner.cs`, `ZcuRemoteInstallerService.cs`, `HeadlessResolutionAdapter.cs`, `LinuxVirtualDisplayCleanerTests.cs`, `ResolutionAdaptationTests.cs` + VERIFICATION REPORT trong `STEP-2.2-fix-headless-lxqt-and-tests.md`.

## Nhiệm vụ
- Review toàn bộ thay đổi ở `LinuxVirtualDisplayCleaner.cs`, `ZcuRemoteInstallerService.cs`, `HeadlessResolutionAdapter.cs` và unit tests; đối chiếu VERIFICATION REPORT; kiểm tra bảo mật shell quoting, tính an toàn cho Ubuntu GNOME và cơ chế auto-reboot.

## Definition of Done
- [x] Code review pass các tiêu chí correctness, security (ShellQuote), maintainability, không regression Ubuntu GNOME.
- [x] Phê duyệt chuyển sang QA kiểm thử thực tế trên `192.168.21.16`.

## Đã làm
1. **Review kiến trúc & tách biệt Ubuntu GNOME vs Lubuntu (PASS):**
   - **Ubuntu GNOME (`KioskTargetOs.UbuntuGnome`):** `AnalyzeDisplayProbe` theo dõi riêng `ExternalDrmWithEdid` (`IsConnected && EdidBytes > 0`); `BuildPersistentDisableSudoScript` chỉ thêm `video=<ext_drm>:e` khi `ExternalDrmWithEdid` có phần tử (đúng tên DRM như `HDMI-A-1`), thiết lập `WaylandEnable=false` trong `/etc/gdm3/custom.conf`, cảnh báo khi thiếu EDID và chưa có `:e` trong GRUB. Trên `ZcuAgent`, `EnsureLxqtDesktopSizedAsync` chặn cứng GNOME qua `XDG_CURRENT_DESKTOP` và `IsLxqtDesktopSession` (trả `false` ngay khi thấy `gnome-shell` trong `ps -eo comm=`), giữ nguyên 100% luồng `HeadlessResolutionAdapter` cho GNOME.
   - **Lubuntu (SDDM + LXQt):** `BuildX11EnvSnippet` dò `XDG_RUNTIME_DIR="/run/user/$uid" systemctl --user show-environment` rồi fallback qua `~/.Xauthority`, `gdm/Xauthority`, `/run/user/$uid/xauth_*`, `/tmp/xauth_*`, `Xorg -auth`; `MapDrmToXrandrName` quy đổi `HDMI-A-*` → `HDMI-*` khi `xrandr` rỗng; `BuildRuntimeDisableCommand` trả exit code thật (`exit $rc`) không nuốt lỗi; `BuildPersistentDisableSudoScript` cho `Lubuntu` tuyệt đối không thêm `video=<ext>:e` và không đụng `gdm3`. `HeadlessResolutionAdapter` chỉ refresh `pcmanfm-qt` / `lxqt-panel` khi không có màn hình vật lý (`!hasPhysicalMonitor`), screen `>= 1920x1080`, nhận diện tiến trình LXQt không có `gnome-shell`, cửa sổ `pcmanfm-desktop*` hoặc `LXQt Panel` nhỏ hơn màn hình (bỏ qua cửa sổ File Manager thường), có cooldown 2 phút & tối đa 2 lần liên tiếp.
2. **Review bảo mật Shell & Password handling (PASS):**
   - `ShellQuote.ValidateUsername` được áp dụng trước khi nội suy `username` vào `BuildDisplayProbeCommand`, `BuildRuntimeDisableCommand` và `InstallLinuxAgentCore`; tên connector qua `SafeConnectorRegex` (`ValidateConnector`); nội dung `10-monitor-ignore-virtual.conf` và script persistent được truyền bằng Base64 (`Convert.ToBase64String`).
   - `ExecuteSudoCommandDetailed` bọc `options.Password` bằng `ShellQuote.Quote(password)` với `sudo -S -p ''`, không ghi password vào log/progress report/exception.
3. **Review cơ chế Auto-Reboot & TLS Pinning (PASS):**
   - Script persistent chỉ đặt `NEEDS_REBOOT=1` khi `10-monitor-ignore-virtual.conf` thay đổi (`cmp -s`), GRUB thiếu tham số mới hoặc `WaylandEnable=false` đổi — đảm bảo idempotent khi cài lại.
   - `InstallLinuxAgentCore` đợi 5s sau lệnh reboot nền (`sleep 2; systemctl reboot || reboot`) và chạy `WaitForRebootAndAgentActive` (poll tối đa 90s kiểm tra `is-system-running != stopping` và `systemctl --user is-active ipgs-remote-agent.service == active` + 1s settle) trước khi return để `ZcuSetupWizardWindow` và `BulkActionWindow` gọi `ProbeTlsFingerprintAsync` thành công.
4. **Review SOLID, Clean Code & Xác minh Build/Test độc lập (PASS):**
   - Chạy trực tiếp `dotnet build IPGS.RemoteControl.sln -c Release` (0 Warning, 0 Error) và `dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj -c Release --no-build` (370/370 Passed, 0 Failed, 0 Skipped).
   - Các nhận xét không chặn (Nit/Optional):
     - **Optional:** Trong `BuildX11EnvSnippet` (`LinuxVirtualDisplayCleaner.cs:70`) và `BuildX11AndDbusEnvPrelude` (`HeadlessResolutionAdapter.cs:376`), `ls ... /tmp/xauth_* | head -n1` có thể chọn nhầm file `/tmp/xauth_*` cũ không đọc được nếu có nhiều file thuộc user khác; dùng vòng `for` kiểm tra `[ -r "$f" ]` sẽ chắc chắn hơn khi `systemctl --user show-environment` vắng `XAUTHORITY`.
     - **Optional:** `WaitForRebootAndAgentActive` (`ZcuRemoteInstallerService.cs:944-1022`) có thể đối chiếu `/proc/sys/kernel/random/boot_id` trước/sau reboot (hữu ích nếu nhánh `publishDir == null` không dừng service ở dòng 478) và đặt `CommandTimeout` (~8s) cho `probeSsh.CreateCommand` để tránh chờ lâu khi `sshd` tắt đột ngột.
     - **Nit:** `ZcuRemoteInstallerService.cs:617` chỉ in log `"🔒 Đã cập nhật cấu hình hiển thị vĩnh viễn..."` khi `ShouldDisable || ExternalDrmWithEdid.Count > 0`; nếu Ubuntu GNOME chỉ cập nhật `WaylandEnable=false` mà không có EDID/virtual thì bỏ qua dòng log đó dù `needsReboot` vẫn hoạt động đúng ở dòng 632.
     - **Nit:** `ExecuteSudoCommandDetailed` (`ZcuRemoteInstallerService.cs:940`) dùng `echo` (nhất quán với `ExecuteSudoCommand:932`); trên `dash` (`/bin/sh`), `printf '%s\n'` an toàn hơn nếu password chứa `\` hoặc `-n`.

## Artifact
- Kết quả review cho:
  - `IPGS.RemoteControl.CcuClient/LinuxVirtualDisplayCleaner.cs`
  - `IPGS.RemoteControl.CcuClient/ZcuRemoteInstallerService.cs`
  - `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`
  - `IPGS.RemoteControl.Tests/LinuxVirtualDisplayCleanerTests.cs`
  - `IPGS.RemoteControl.Tests/ResolutionAdaptationTests.cs`
- Tài liệu cập nhật: `steps/STEP-3.1-tech-lead-review.md`, `PLAN-MASTER.md`

## Quyết định quan trọng
- **APPROVED — Đủ điều kiện chuyển sang Bước 3.2 (QA Engineer):** Không phát hiện lỗi `Critical` hay `Required` blocker; tách biệt an toàn giữa Ubuntu GNOME (`video=<ext_drm>:e` + `WaylandEnable=false`) và Lubuntu (tắt nóng SDDM + LXQt headless refresh); shell quoting và luồng auto-reboot + TLS pinning đạt yêu cầu; toàn bộ 370/370 unit tests pass.

## Handoff Payload — bước sau đọc phần này
- do_not_redo: Tech Lead đã review xong toàn bộ diff Phase 2 (`LinuxVirtualDisplayCleaner.cs`, `ZcuRemoteInstallerService.cs`, `HeadlessResolutionAdapter.cs`, `LinuxVirtualDisplayCleanerTests.cs`, `ResolutionAdaptationTests.cs`) và xác minh độc lập `dotnet build -c Release` (0 error/0 warning) + `dotnet test -c Release --no-build` (370/370 PASS). Quyết định: APPROVED.
- watch_out: Build `Debug` vẫn có thể bị lock bởi tiến trình `IPGS.RemoteControl.CcuUI` (nếu còn chạy) — dùng `-c Release` hoặc đóng app trước khi build/publish `CcuUI`. Các ghi chú `Optional`/`Nit` trong STEP-3.1 không chặn merge/test; trọng tâm Bước 3.2 là kiểm chứng thực tế trên máy Lubuntu `192.168.21.16` (SDDM XAUTHORITY tắt nóng `xrandr`, LXQt desktop/panel bung full `1920x1080` không còn vùng đen, auto-reboot khi đổi GRUB/Xorg và ghim TLS sau reboot).
- next_inputs: Publish/deploy `ZcuAgent` + chạy Cài Remote từ `CcuUI` (hoặc service) kiểm chứng thực tế trên `192.168.21.16` ở Bước 3.2 (`steps/STEP-3.2-qa-verify-real-device.md`).

## Commit
- Hash: N/A (git CLI không có sẵn trong PATH trên host này)
- Đã push: không
