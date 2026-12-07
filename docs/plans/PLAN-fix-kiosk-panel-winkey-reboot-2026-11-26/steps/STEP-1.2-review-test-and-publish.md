# STEP 1.2 — Tech Lead Review, Tests & Release Publish

**Agent:** Tech Lead (L3)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. Review toàn bộ diff của Bước 1.1.
2. Chạy `dotnet test` toàn bộ cụm liên quan (`C04-DisplayResolution`, `C06-ProvisioningInstall`, `C07-Kiosk`, `C09-CcuUI`, `C12-Lubuntu`) và regression `Status!=KnownDefect`.
3. Chạy `.\build.bat` và `.\build-all.bat -Release` để đóng gói bản mới nhất.
4. Cập nhật `GOTCHAS.md` (nếu có bài học mới), `CODE-GRAPH.md`, `PLAN-MASTER.md` thành `✅ Hoàn thành`.

## Handoff Log
- **Agent:** Tech Lead (L3)
- **Ngày hoàn thành:** 2026-11-26
- **Kết quả Review & Các lỗi/edge-case đã sửa thêm:**
  1. `scripts/lubuntu-kiosk/2-configure-system.sh` (LF, UTF-8 no BOM):
     - **Sửa bug nghiêm trọng (G053):** Tên binary `lxqt-globalkeysd` dài 16 ký tự nhưng Linux `/proc/<pid>/comm` bị cắt còn 15 ký tự (`lxqt-globalkeys`), khiến `pkill -u "$USER" -x lxqt-globalkeysd` và `pgrep -u "$USER" -x lxqt-globalkeysd` luôn trả về 0 match (daemon cũ không bị kill còn daemon thứ 2 bị spawn chồng). Thay bằng helper `_gks_pids()` dò `pgrep -u "$_uid" '^lxqt-globalkeys'` và đối chiếu chính xác `/proc/$p/cmdline` (`lxqt-globalkeysd|*/lxqt-globalkeysd`), vừa tránh giới hạn 15 ký tự vừa tránh tự khớp của `pgrep -f`.
     - Chuyển `_uid` + `_x11_env_init()` lên đầu script để bước `[1/9]` (`xset`) cũng nhận đủ `XAUTHORITY` trên SDDM và tránh `[ -n "$xa" ] && ...` dưới `set -e`.
  2. `scripts/lubuntu-kiosk/1-install-software.sh` (LF, UTF-8 no BOM):
     - Sửa `_has_x11_session()` kiểm tra `pgrep -u "$_uid" -x lxqt-session || pgrep -u "$_uid" -x openbox` thay vì `pgrep -x Xorg` (tránh kích hoạt khi máy đang dừng ở màn hình đăng nhập SDDM).
     - Bổ sung `_has_pcmanfm_desktop()` kiểm tra `--desktop` trong `/proc/$p/cmdline` (không bị nhầm bởi cửa sổ quản lý file `pcmanfm-qt`) + gọi `pcmanfm-qt --desktop-off` trước `pkill`; khởi chạy `unclutter` qua `_x11_env_init` + `_launch_x11_detached` và cập nhật thông báo cuối script.
  3. `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`:
     - Đạt review — `is_autostart_hidden` kiểm tra đúng 4 file `.desktop`, dùng `systemd-run --user --scope` (fallback `nohup`), LF-only.
  4. `IPGS.RemoteControl.CcuUI/Input/WindowsSystemKeyHook.cs` & `RemoteScreenControl.axaml.cs`:
     - Bổ sung `WindowsSystemKeyHook.IsHookInstalled` (`_hookId != IntPtr.Zero && !_disposed`) và `RemoteScreenControl.ShouldSwallowWinKey(...)` để `OnKeyDown`/`OnKeyUp` chỉ nuốt `LWin`/`RWin` khi OS hook thực sự được cài thành công; xác nhận `OnDetachedFromVisualTree` huỷ đăng ký đầy đủ `_hostWindow`/`vm` events và dispose hook, `OnInterceptedSystemKey` đẩy qua `Dispatcher.UIThread.Post`.
  5. `IPGS.RemoteControl.CcuClient/KioskDeployService.cs`, `KztekComponentAvalonia/Controls/KzMessageBox.cs`, `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml(.cs)`:
     - Trong `RebootTargetAsync`: tách helper `BuildWindowsRebootCommand()` (`shutdown /r /t 1 /f` — chờ 1s để SSH trả exit code 0 sạch trước khi `sshd` tắt) và `BuildLinuxRebootCommand(...)` (dùng `printf '%s\n'`, `sudo -S -p ''`, `sudo -n`, `</dev/null`, `PATH="$PATH:/sbin:/usr/sbin" reboot`).
     - Trong `KioskDeployWindow.axaml.cs`: tách `ShouldPromptRebootAfterDeploy(...)`; tách riêng `try/catch` cho `RebootTargetAsync` (nếu gửi lệnh reboot lỗi không báo nhầm "Deploy thất bại"); mở rộng `KzMessageBox.ShowAsync` hỗ trợ tùy chọn nhãn nút (`yesText: "Reboot ngay", noText: "Để sau"`) để khớp hoàn toàn nội dung hộp thoại; bổ sung `VerticalAlignment="Center"` trên các nút/icon ở `KioskDeployWindow.axaml` (Rule R14).
  6. Bổ sung Unit Tests theo Rule R16:
     - `OsScriptTests.cs` (`C12-Lubuntu`): `LubuntuKioskScripts_ApplyPanelAndDesktopIconsImmediately_WithUserSessionAndSystemdScope`, `LubuntuKioskScripts_ReloadsOpenboxAndGlobalKeysDaemonSafely_Without15CharCommBug`.
     - `WindowsKioskDeployTests.cs` (`C07-Kiosk`): `RebootCommands_UseDelayedForcedWindowsShutdown_AndSafeLinuxNohup`, `ShouldPromptRebootAfterDeploy_MatchesRequiredOptions` (11 cases).
     - `RemoteScreenInteractionTests.cs` (`C09-CcuUI`): `SystemKeyHook_NotInstalled_DoesNotSwallowWinKeyInControl`.
- **Kết quả Build & Publish:**
  - `.\build-all.bat -Release`: **Thành công (85.3s)** — 7 bước hoàn tất (`0 Error(s)` Release), gói bàn giao `IPGS.RemoteControl.CcuUI\bin\publish\win-x64` hợp lệ (`12` file bắt buộc, `11` script trùng byte với nguồn, `0` file cấm, tổng `570` file / `350.2 MB`).
  - `.\build.bat` (Debug): **Thành công (58.92s)** — `0 Error(s)`.
- **Kết quả Kiểm thử (`Release`):**
  - Cụm liên quan (`C04-DisplayResolution`, `C06-ProvisioningInstall`, `C07-Kiosk`, `C09-CcuUI`, `C12-Lubuntu`, `Status!=KnownDefect`): **442/442 Passed** (0 Failed, 0 Skipped).
  - Toàn bộ regression offline (`dotnet test IPGS.RemoteControl.sln -c Release --filter "Status!=KnownDefect"`): **1,054 Passed, 36 Skipped (`C13-E2E`), 0 Failed, 1,090 Total** (`13s`).
- **Tài liệu đã cập nhật:** `.gemini/shared/GOTCHAS.md` (G053), `code-graph/CODE-GRAPH.md` (v5.4), `STEP-1.2-review-test-and-publish.md`, `PLAN-MASTER.md`.
