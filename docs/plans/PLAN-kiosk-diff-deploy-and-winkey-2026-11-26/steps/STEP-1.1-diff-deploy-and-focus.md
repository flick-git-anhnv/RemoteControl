# STEP 1.1 — Implement Probe State, Diff-only Deploy, Panel & MultiRemote Focus

**Agent:** Senior Developer (L4)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. **`IPGS.RemoteControl.CcuClient/KioskDeployService.cs`:**
   - Thêm `KioskMachineProbeResult` (nullable `bool?` cho từng option: `HideTopBar`, `DisableDesktopIcons`, `InstallUnclutter`, `BlockSleep`, `EnableAutologin`, `LockSingleWorkspace`, `LockdownShell`, `EnableFirewall`, cộng thêm `HideActivities`, `HideWorkspaceSwitcher`, `HideDash`, `DisableUbuntuDock`, `HideVirtualKeyboard`, `DisableHotCorner`, `SkipInitialSetup` cho GNOME/Windows).
   - Thêm `ProbeMachineStateAsync(KioskTargetOs os, string host, int port, string user, string password, string sudoPass, CancellationToken ct)` chạy 1 lệnh SSH nhẹ đọc cấu hình thật trên Lubuntu (và Ubuntu GNOME / Windows).
   - Thêm hỗ trợ diff-only trong `KioskDeployOptions` / `DeployAsync`: nếu `RunInstallSoftware` hoặc `RunConfigureSystem` có các mục không đổi so với `_initialState`, truyền `SKIP_*` hoặc chỉ chạy script/mục thực sự thay đổi (đặc biệt trên Lubuntu: `2-configure-system.sh` hỗ trợ skip từng bước qua env `SKIP_SLEEP=1`, `SKIP_AUTOLOGIN=1`, `SKIP_LOCK_DESKTOP=1`, `SKIP_LOCKDOWN=1`, `SKIP_FIREWALL=1`; `1-install-software.sh` hỗ trợ `SKIP_PANEL=1`, `SKIP_DESKTOP_ICONS=1`, `SKIP_UNCLUTTER=1`).
2. **`IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml.cs`:**
   - Sau `DetectTargetOsAsync()`, gọi `ProbeMachineStateAsync` và cập nhật các checkbox trên Tab 1 theo đúng trạng thái máy thật, lưu `_initialProbeState`.
   - Trong `RunDeployAsync`: tính diff giữa checkbox hiện tại và `_initialProbeState`. Nếu không có thay đổi nào → thông báo không cần deploy; nếu có → chỉ chạy những phần thay đổi, cập nhật `_initialProbeState` sau khi thành công, và chỉ hỏi **Reboot ngay / Để sau** nếu có thay đổi cần reboot (`EnableAutologin`, `BlockSleep`, `EnableAutostart`, `EnableWatchdog`...).
3. **`IPGS.RemoteControl.CcuUI/Views/MultiRemoteWindow.axaml.cs`:**
   - Khi `Activated`, khi `PART_TabControl.SelectionChanged`, và khi `FocusSession(session)` (click card/cell), tự động gọi `session.Control.Focus()` nếu focus hiện tại không nằm trên `TextBox` (`PART_SidebarSearch`, `PART_RowsInput`, `PART_ColsInput`), giúp `WindowsSystemKeyHook` bắt phím `Win` ngay sau khi `Alt+Tab` quay lại cửa sổ.
4. **`scripts/lubuntu-kiosk/1-install-software.sh`:**
   - Đảm bảo `SKIP_PANEL=1`, `SKIP_DESKTOP_ICONS=1`, `SKIP_UNCLUTTER=1` hoạt động sạch sẽ, giữ nguyên LF.

## Handoff Log
- **Ngày hoàn thành:** 2026-11-26
- **Tóm tắt thay đổi:**
  1. `IPGS.RemoteControl.CcuClient/KioskDeployService.cs`:
     - Thêm `KioskMachineProbeResult` (`bool?` cho 15 tùy chọn Kiosk trên Lubuntu / Ubuntu GNOME / Windows).
     - Thêm `ProbeMachineStateAsync(...)`, `ParseMachineStateProbeOutput(KioskTargetOs, string?)`, `BuildLubuntuProbeCommand()`, `BuildUbuntuGnomeProbeCommand()`, `BuildWindowsProbeCommand()`.
     - Bổ sung cờ `SkipPanel`, `SkipDesktopIcons`, `SkipUnclutter`, `SkipSleep`, `SkipLockDesktop`, `SkipAutologin`, `SkipLockdown`, `SkipFirewall` vào `KioskDeployOptions`, `BuildSkipEnvVars(options)`, truyền vào `envCmd` khi chạy Linux scripts, và short-circuit trong `DeployAsync` nếu cả `RunInstallSoftware` và `RunConfigureSystem` đều `false`.
  2. `scripts/lubuntu-kiosk/1-install-software.sh` & `2-configure-system.sh` (đã đồng bộ sang `IPGS.RemoteControl.CcuUI/Resources/scripts/lubuntu-kiosk/`, giữ nguyên LF):
     - Hỗ trợ `SKIP_PANEL=1`, `SKIP_DESKTOP_ICONS=1`, `SKIP_UNCLUTTER=1` trong `1-install-software.sh` và verify `lxqt-panel` sau khi bật lại (`sleep 0.2` + `pgrep -u "$_uid" -x lxqt-panel`).
     - Hỗ trợ `SKIP_SLEEP=1`, `SKIP_LOCK_DESKTOP=1`, `SKIP_AUTOLOGIN=1`, `SKIP_LOCKDOWN=1`, `SKIP_FIREWALL=1` trong `2-configure-system.sh` (kể cả giữ nguyên `chattr +i` của `rc.xml` khi `SKIP_LOCKDOWN=1` & `LOCKDOWN_SHELL=1`).
  3. `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml.cs`:
     - Gọi `ProbeAndApplyCurrentStateAsync(_target.Os)` ngay sau `DetectTargetOsAsync()` thành công, lưu `_initialProbeState`, tự động tick/bỏ tick checkbox và cập nhật `PART_OsDetectStatus` (`"(Đã đọc cấu hình hiện tại)"`).
     - Thêm `ComputeMachineDiff(...)`: trong `RunDeployAsync` (Tab Config máy tính), nếu không có mục nào thay đổi thì thông báo bỏ qua deploy; nếu có thay đổi thì chỉ chạy script/mục thay đổi, cập nhật `_initialProbeState` sau khi deploy xong, và thêm overload `ShouldPromptRebootAfterDeploy(isWindows, isLubuntu, ...)` để chỉ hỏi Reboot khi có thay đổi cần reboot (`EnableAutologin`/`BlockSleep` trên Lubuntu).
  4. `IPGS.RemoteControl.CcuUI/Views/MultiRemoteWindow.axaml.cs`:
     - Đăng ký `Activated += OnWindowActivated` (gỡ trong `OnWindowClosed`), bổ sung `FocusActiveRemoteControl()` gọi `Dispatcher.UIThread.Post(() => target.Control.Focus())` khi không focus `TextBox` trong `OnWindowActivated`, `PART_TabControl.SelectionChanged`, và `FocusSession(session)`.
- **Build & Test:**
  - `dotnet build IPGS.RemoteControl.sln -c Release --no-restore`: **0 Warning(s), 0 Error(s)**.
  - `dotnet test IPGS.RemoteControl.sln -c Release --no-build --filter "Cluster=C06-ProvisioningInstall|Cluster=C07-Kiosk|Cluster=C09-CcuUI|Cluster=C12-Lubuntu"`: **396 Passed, 7 Failed** (7 fail đều ở `ShellScript_UsesLfLineEndings_AndNoBom` trên các file `.sh` có sẵn CRLF không thuộc phạm vi sửa; `BundledScripts_AreIdenticalToSourceScripts` và toàn bộ 396 tests còn lại **Passed**).
- **Chuyển tiếp cho Bước 1.2 (Tech Lead):** Review code diff, bổ sung unit test cho `ParseMachineStateProbeOutput`, `ComputeMachineDiff`, `BuildSkipEnvVars`, `ShouldPromptRebootAfterDeploy(isLubuntu)`, và `MultiRemoteWindow` focus/activation theo Rule R16, sau đó chạy `build-all.bat -Release`.
