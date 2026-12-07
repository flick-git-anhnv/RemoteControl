---
step: 2.2
plan: ../PLAN-MASTER.md
agent: senior-developer
status: done
completed_at: 2026-11-17 14:10
deps: ["2.1"]
---

# STEP 2.2 — Fix lỗi LXQt 1024x768 nền đen 1920x1080 & bổ sung Unit Tests + /verify-pr

## Input nhận
- `do_not_redo`: Đã hoàn tất sửa `LinuxVirtualDisplayCleaner.cs` (SDDM XAUTHORITY, `MapDrmToXrandrName`, `ExternalDrmWithEdid`, Ubuntu `:e` vs Lubuntu, `NEEDS_REBOOT`) và `ZcuRemoteInstallerService.cs` (`XDG_RUNTIME_DIR`, kiểm tra exit code `xrandr` & sudo persistent, auto-reboot + `WaitForRebootAndAgentActive`).
- `watch_out`: Tiến trình `IPGS.RemoteControl.CcuUI` (PID 19912) đang chạy lock `IPGS.RemoteControl.CcuUI\bin\Debug\net8.0\IPGS.RemoteControl.CcuClient.dll` (build Debug bị lock; build Release pass 0 error). Không có `git` CLI trong PATH.
- `next_inputs`: `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`, `IPGS.RemoteControl.Tests/LinuxVirtualDisplayCleanerTests.cs`, `IPGS.RemoteControl.Tests/ResolutionAdaptationTests.cs`.

## Nhiệm vụ
1. Cập nhật `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs` (và `RemoteControlHostedService.cs` nếu cần):
   - Khi áp `ApplyHeadless1080p` (hoặc khi phát hiện desktop LXQt đang chạy ở trạng thái X11 screen `1920x1080` nhưng `pcmanfm-qt` / `lxqt-panel` vẫn kẹt kích thước nhỏ hơn như `1024x768` trên output `disconnected`): chỉ kích hoạt khi phát hiện phiên **LXQt** (`lxqt-session` / `pcmanfm-qt`, **tuyệt đối không chạy trên GNOME**), làm mới/khởi động lại nhẹ `pcmanfm-qt --desktop` / `lxqt-panel` (hoặc đồng bộ geometry qua cơ chế an toàn nhất của LXQt/Openbox) để bung đầy `1920x1080` không còn nền đen.
   - Đảm bảo không làm lại liên tục mỗi 15s (chỉ làm khi kích thước màn thay đổi hoặc phát hiện window `pcmanfm-desktop0` / `lxqt-panel` thực sự lệch khỏi kích thước screen).
2. Bổ sung unit tests đầy đủ trong `IPGS.RemoteControl.Tests/LinuxVirtualDisplayCleanerTests.cs` và `IPGS.RemoteControl.Tests/ResolutionAdaptationTests.cs`.
3. Chạy `/verify-pr` (build + `dotnet test` + diff review + security quick note) và đính kèm VERIFICATION REPORT vào step file.

## Definition of Done
- [x] `HeadlessResolutionAdapter.cs` xử lý sạch lỗi LXQt `1024x768` nền đen `1920x1080`, giữ nguyên 100% hành vi GNOME.
- [x] Unit tests mới cho SDDM Xauthority, Ubuntu `:e` vs Lubuntu, DRM→Xorg mapping, và LXQt headless refresh đều PASS.
- [x] `dotnet build` & `dotnet test` pass 100%, hoàn tất VERIFICATION REPORT.

## Đã làm
1. Cập nhật `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`:
   - Thêm hàm pure static `HasUndersizedLxqtWindows(string? xwininfoOutput, int screenWidth, int screenHeight)` phân tích output `xwininfo -root -tree` để phát hiện `"pcmanfm-desktop*"` (`w < screenWidth || h < screenHeight`) hoặc `"LXQt Panel"` (`w < screenWidth && h < screenHeight`), bỏ qua cửa sổ file manager thường của `pcmanfm-qt`.
   - Thêm `IsLxqtDesktopSession(string? processCommOutput)` (kiểm tra `lxqt-session` / `pcmanfm-qt` / `lxqt-panel` và **tuyệt đối trả `false` nếu có `gnome-shell`**), kết hợp kiểm tra nhanh `XDG_CURRENT_DESKTOP` không chứa `GNOME`.
   - Thêm cơ chế cooldown `2 phút` & giới hạn tối đa `2` lần liên tiếp (`ShouldAttemptLxqtRefresh`) tránh vòng lặp restart mỗi 15s nếu LXQt không resize; tự reset ngay khi cửa sổ đã đạt `1920x1080` hoặc khi vừa áp `ApplyHeadless1080p`.
   - Thêm `EnsureLxqtDesktopSizedAsync`, `BuildX11AndDbusEnvPrelude` (dò `DISPLAY`, `XAUTHORITY` gồm SDDM `/tmp/xauth_*` & `systemctl --user show-environment` & `Xorg -auth`, `DBUS_SESSION_BUS_ADDRESS`) và `BuildLxqtRefreshBashScript` (`pcmanfm-qt --desktop-off`, `pkill -u "$uid" -TERM`, đợi đúng PID cũ thoát, kiểm tra nếu `lxqt-session` chưa tự respawn thì chạy `nohup pcmanfm-qt --desktop --profile=lxqt` và `nohup lxqt-panel` với stdio redirected).
   - Kích hoạt `EnsureLxqtDesktopSizedAsync` ngay sau `ApplyHeadless1080p` thành công VÀ trong nhánh `None` khi đang headless `>= 1920x1080` (giữ nguyên 100% hành vi khi có màn hình vật lý bình thường hoặc trên GNOME).
2. Bổ sung unit tests trong `IPGS.RemoteControl.Tests/LinuxVirtualDisplayCleanerTests.cs` (+5 tests):
   - `BuildDisplayProbeCommand_And_BuildRuntimeDisableCommand_SupportSddmAndDoNotSwallowDisableErrors`
   - `AnalyzeDisplayProbe_WhenXrandrEmpty_MapsDrmHdmiAToXrandrHdmiAndTracksEdid`
   - `BuildPersistentDisableSudoScript_UbuntuGnome_WithExternalEdidAndNoVirtual_AddsGrubForceEnableAndWaylandFalse`
   - `BuildPersistentDisableSudoScript_Lubuntu_WithExternalEdidAndVirtual_NeverAddsGrubForceEnable`
   - `BuildPersistentDisableSudoScript_Lubuntu_WhenShouldDisableFalse_ReturnsNull`
3. Bổ sung unit tests trong `IPGS.RemoteControl.Tests/ResolutionAdaptationTests.cs` (+7 test cases across 5 test methods):
   - `HasUndersizedLxqtWindows_Real192_168_21_16StuckAt1024x768_ReturnsTrue` (đúng dữ liệu `xwininfo` từ `192.168.21.16`)
   - `HasUndersizedLxqtWindows_WhenResizedTo1920x1080_ReturnsFalse`
   - `HasUndersizedLxqtWindows_EmptyOrNonLxqtDesktop_ReturnsFalse` (3 InlineData cases)
   - `IsLxqtDesktopSession_DetectsLxqtAndNeverTriggersOnGnome`
   - `ShouldAttemptLxqtRefresh_EnforcesCooldownAndMaxAttempts`

## VERIFICATION REPORT
Generated: 2026-11-17 14:10 | Branch: N/A (git CLI unavailable) | By: Senior Developer

| # | Kiểm tra | Kết quả | Ghi chú |
|---|----------|---------|---------|
| 1 | Build | PASS | `dotnet build IPGS.RemoteControl.sln -c Release` — 0 Error(s), 0 Warning(s), 14.43s |
| 2 | Lint / Type-check | SKIP | Không có `.editorconfig` / lint config riêng trong repo |
| 3 | Test | PASS | `dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj -c Release --no-build` — 370/370 passed, 0 failed, 0 skipped, 2s |
| 4 | Security Quick Note | PASS | Không có hard-code credential/secret; bash script dùng biến nội bộ được quote đầy đủ (`"$uid"`, `"$xa"`, `"$p"`), không ghép input người dùng |
| 5 | Diff Self-review | PASS | Không dead code/TODO; guard `gnome-shell` + cooldown 2 phút/max 2 lần; giữ nguyên luồng physical monitor & GNOME |
| 6 | SDLC Docs Compliance | SKIP | `scripts/check-sdlc-docs.py` không tồn tại trong repo (`Test-Path` = `False`) |

**Tổng kết:** READY FOR REVIEW

## Artifact
- `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`
- `IPGS.RemoteControl.Tests/LinuxVirtualDisplayCleanerTests.cs`
- `IPGS.RemoteControl.Tests/ResolutionAdaptationTests.cs`

## Quyết định quan trọng
- Kiểm tra cửa sổ `pcmanfm-desktop*` và `LXQt Panel` theo tiêu đề cửa sổ thay vì khớp tên tiến trình `pcmanfm-qt` chung để không kích hoạt nhầm khi người dùng mở cửa sổ File Manager kích thước nhỏ.
- Chụp PID cũ (`old_pcman`, `old_panel`) trước `pkill -TERM` và chỉ kiểm tra `pgrep` sau khi PID cũ thoát + `sleep 0.3`, giúp tương thích cả trường hợp `lxqt-session` tự respawn lẫn trường hợp cần tự `nohup` lại.
- Tách `HasUndersizedLxqtWindows`, `IsLxqtDesktopSession`, `ShouldAttemptLxqtRefresh` thành các hàm pure static để kiểm thử đơn vị độc lập trên Windows (.NET 9).

## Handoff Payload — bước sau đọc phần này
- do_not_redo: Đã hoàn tất sửa `HeadlessResolutionAdapter.cs` (LXQt headless refresh + `gnome-shell` guard + cooldown), bổ sung đủ unit tests trong `LinuxVirtualDisplayCleanerTests.cs` và `ResolutionAdaptationTests.cs`, và chạy `/verify-pr` (build Release 0 error/0 warning, 370/370 tests PASS).
- watch_out: Build `Debug` vẫn có thể bị lock nếu tiến trình `IPGS.RemoteControl.CcuUI` (PID 19912) chưa đóng — dùng `-c Release`. Chưa kiểm chứng runtime trên máy thật `192.168.21.16` (dành cho Bước 3.2 QA Engineer). `scripts/check-sdlc-docs.py` và `git` CLI không có sẵn trên host này.
- next_inputs: Toàn bộ diff các file trong Phase 2 (`LinuxVirtualDisplayCleaner.cs`, `ZcuRemoteInstallerService.cs`, `HeadlessResolutionAdapter.cs`, `LinuxVirtualDisplayCleanerTests.cs`, `ResolutionAdaptationTests.cs`) + VERIFICATION REPORT chuyển sang Tech Lead review ở Bước 3.1.

## Commit
- Hash: N/A (git CLI unavailable)
- Đã push: không
