# STEP 1.1 — Implement fixes for LXQt panel, Win key, and Kiosk Reboot Prompt

**Agent:** Senior Developer (L4)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`:
   - Trong `BuildLxqtRefreshBashScript()`, kiểm tra xem `~/.config/autostart/lxqt-panel.desktop` (hoặc `lxqtpanel.desktop`) có chứa `Hidden=true` không; nếu có thì KHÔNG khởi chạy `lxqt-panel`. Tương tự cho `lxqt-desktop.desktop` (`pcmanfm-qt --desktop`).
2. `scripts/lubuntu-kiosk/1-install-software.sh`:
   - Áp dụng ẩn/hiện ngay lập tức cho `lxqt-panel` và `pcmanfm-qt --desktop` (kill khi `1`, hoặc bật lại bằng `systemd-run --user --scope` khi `0` nếu có X11 session).
3. `scripts/lubuntu-kiosk/2-configure-system.sh`:
   - Sửa `pkill -x lxqt-globalkeyshortcutsd` → `pkill -x lxqt-globalkeysd`; nếu sau `0.5s` chưa tự respawn thì tự bật lại `lxqt-globalkeysd` trong `systemd-run --user --scope` với `DISPLAY`/`XAUTHORITY`/`DBUS_SESSION_BUS_ADDRESS`.
   - Chạy `openbox --reconfigure` với `DISPLAY`/`XAUTHORITY` để áp dụng `rc.xml` ngay.
4. `IPGS.RemoteControl.CcuUI/Input/WindowsSystemKeyHook.cs` & `RemoteScreenControl.axaml.cs`:
   - Fallback `SetWindowsHookEx(WH_KEYBOARD_LL, _proc, IntPtr.Zero, 0)` nếu `hMod` trả về `IntPtr.Zero`.
   - Trong `RemoteScreenControl.UpdateSystemKeyCapture()`: chỉ cho phép `_systemKeyHook.IsCapturing = true` khi control đang `IsEffectivelyVisible` và (là single remote hoặc `IsKeyboardFocusWithin == true`), tránh xung đột hook trong `MultiRemoteWindow` và đảm bảo phím `Win` không lọt xuống CCU khi đang remote.
5. `IPGS.RemoteControl.CcuClient/KioskDeployService.cs` & `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml.cs`:
   - Thêm `RebootTargetAsync(KioskDeployOptions options)` trong `KioskDeployService`.
   - Trong `KioskDeployWindow.RunDeployAsync`: khi deploy thành công trên thiết bị cần reboot để áp dụng đầy đủ (Linux: Autologin / Sleep mask / Autostart / Watchdog / Lockdown), hiện hộp thoại `KzMessageBox` cho user chọn **Reboot ngay** (`YesNo` → "Reboot ngay" / "Để sau") và thực hiện reboot nếu user đồng ý.
6. Cập nhật unit tests liên quan (Rule R16): `ResolutionAdaptationTests.cs`, `RemoteScreenInteractionTests.cs` (nếu có).

## Handoff Log
- **Agent:** Senior Developer (L4)
- **Ngày hoàn thành:** 2026-11-26
- **Tóm tắt thay đổi:**
  1. `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`: Bổ sung helper `is_autostart_hidden` trong `BuildLxqtRefreshBashScript()` kiểm tra `~/.config/autostart/lxqt-desktop.desktop`, `pcmanfm-qt-desktop-pref.desktop`, `lxqt-panel.desktop`, `lxqtpanel.desktop` có `Hidden=true` hay không trước khi khởi chạy `pcmanfm-qt --desktop` / `lxqt-panel`.
  2. `scripts/lubuntu-kiosk/1-install-software.sh` (LF): Áp dụng ẩn/hiện ngay cho `lxqt-panel` và `pcmanfm-qt --desktop` (`pkill` khi `1`; khởi chạy qua `systemd-run --user --scope` với fallback `setsid nohup` cùng `DISPLAY`/`XAUTHORITY`/`DBUS_SESSION_BUS_ADDRESS` khi `0` nếu phiên X11 đang chạy).
  3. `scripts/lubuntu-kiosk/2-configure-system.sh` (LF): Nạp `_x11_env_init` trước `openbox --reconfigure` ở `[6/9]`; sửa `pkill -x lxqt-globalkeyshortcutsd` → `pkill -u "$USER" -x lxqt-globalkeysd` ở `[6b/9]`, chờ `0.5s` và tự bật lại `lxqt-globalkeysd` nếu `lxqt-session` chưa tự respawn.
  4. `IPGS.RemoteControl.CcuUI/Input/WindowsSystemKeyHook.cs` & `RemoteScreenControl.axaml.cs`: Fallback `SetWindowsHookEx(..., IntPtr.Zero, 0)` khi `hMod` trả về `IntPtr.Zero`; thêm overload `ShouldCaptureSystemKeys(..., bool isControlActive)` kiểm tra `IsEffectivelyVisible && (isSingleWindow || IsKeyboardFocusWithin)` để tránh xung đột hook trong `MultiRemoteWindow`; chặn `e.Handled = true` không gửi trùng `LWin`/`RWin` trong `OnKeyDown`/`OnKeyUp` khi hook đang capture; chỉ auto-`Focus()` trong `OnHostWindowActivationChanged`/`OnVmPropertyChanged` khi host là `RemoteScreenWindow`.
  5. `IPGS.RemoteControl.CcuClient/KioskDeployService.cs` & `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml.cs`: Thêm `RebootTargetAsync(...)` (Windows: `shutdown /r /t 0`; Linux: `sudo -S sh -c 'nohup sh -c "sleep 1; reboot" >/dev/null 2>&1 &'`); thêm hộp thoại `KzMessageBox.ShowAsync(..., KzMessageBoxButtons.YesNo, KzMessageBoxKind.Question)` hỏi **Reboot ngay / Để sau** sau khi deploy thành công cấu hình cần reboot.
  6. Unit tests: Thêm `LxqtRefreshScript_RespectsKioskHiddenAutostartOverrides` trong `ResolutionAdaptationTests.cs` và `ShouldCaptureSystemKeys_RespectsControlActiveInMultiSession` trong `RemoteScreenInteractionTests.cs`.
- **Kết quả kiểm thử:**
  - `dotnet build IPGS.RemoteControl.sln -c Release`: **0 Error(s)**.
  - `dotnet test IPGS.RemoteControl.sln -c Release --no-build --filter "Cluster=C04-DisplayResolution|Cluster=C04-HeadlessDisplay|Cluster=C09-CcuUI|Cluster=C06-ProvisioningInstall"`: **385/385 Passed** (0 Failed, 0 Skipped).
- **Chuyển tiếp:** Tech Lead (L3) — STEP 1.2 (Review, kiểm tra tổng thể & Build/Publish).
