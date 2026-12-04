# STEP 1.2 — Tech Lead Review, Unit Tests (R16) & Release Publish

**Agent:** Tech Lead (L3)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. Review toàn bộ diff của Bước 1.1 (an toàn `set -e`, shell quoting, LF-only, thread-safety).
2. Bổ sung unit tests cho `ProbeMachineState` parser, diff-only deploy flags, và `MultiRemoteWindow` focus/reboot prompt logic.
3. Chạy `dotnet test` trên các cụm liên quan + full offline regression (`Status!=KnownDefect`).
4. Chạy `.\build.bat` và `.\build-all.bat -Release`.
5. Cập nhật `CODE-GRAPH.md` và `PLAN-MASTER.md` (`✅ Hoàn thành`).

## Handoff Log
- **Review & Các lỗi đã phát hiện + khắc phục (`2026-11-26`):**
  1. `IPGS.RemoteControl.CcuClient/KioskDeployService.cs`:
     - Chuyển `BuildWindowsProbeCommand()` từ `powershell.exe -Command "..."` sang `powershell.exe -NoProfile -NonInteractive -EncodedCommand <UTF-16LE Base64>` với `WindowsProbeScript`, tránh OpenSSH `DefaultShell = powershell.exe` mở rộng biến `$sr`/`$exp`/`$null` thành rỗng; kiểm tra `State\s+OFF` trước `State\s+ON` cho `FIREWALL`.
     - Sửa `BuildUbuntuGnomeProbeCommand()`: đọc đúng `workspace-switcher-should-show` (thay vì `workspace-switcher-size`), kiểm tra `/etc/dconf/db/local.d/locks/00-kiosk-lockdown` `|| .../kiosk-lockdown`, match `AutomaticLoginEnable[[:space:]]*=[[:space:]]*true` trong `/etc/gdm3/custom.conf` & `/etc/gdm/custom.conf`, và bổ sung `dconf` fallback cho extensions (`block-caribou`, `ubuntu-dock`, `ding@rastersoft.com`).
     - Làm chắc `BuildLubuntuProbeCommand()` + tách `LinuxFirewallProbeSnippet` dùng chung: chịu được `START_UNCLUTTER=true` không ngoặc kép, dùng `awk` POSIX cho `Enabled=false` trong `globalkeyshortcuts.conf`, kiểm tra `ufw status` active/inactive trước khi fallback `/etc/ufw/ufw.conf`.
  2. `scripts/lubuntu-kiosk/1-install-software.sh` (+ đồng bộ `IPGS.RemoteControl.CcuUI/Resources/scripts/lubuntu-kiosk/1-install-software.sh`):
     - Tăng `sleep 0.2` lên `sleep 0.5` trước `pgrep -u "$_uid" -x lxqt-panel`; xác minh an toàn `set -e`, giữ `chattr +i` trên `rc.xml` khi `SKIP_LOCKDOWN=1` trong `2-configure-system.sh`, định dạng LF-only không BOM.
  3. `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml.cs`:
     - Thêm `HasAnyProbedValue(KioskMachineProbeResult?)` trong `ProbeAndApplyCurrentStateAsync` để không set `_initialProbeState` hoặc ghi nhầm `" (Đã đọc cấu hình hiện tại)"` khi probe trả toàn bộ `null` (ví dụ SSH chưa kết nối).
     - Ghi log rõ ràng `"→ Cấu hình máy tính không có thay đổi so với hiện tại — bỏ qua deploy."` khi `!diff.AnyChanged`; tính `needsReboot` trước khi set `tabStatusMsg.Text` để không nhắc reboot giả khi chỉ đổi mục áp dụng tức thì.
  4. `IPGS.RemoteControl.CcuUI/Views/MultiRemoteWindow.axaml` & `.axaml.cs`:
     - Đặt `Focusable="False"` trong style cho `Border#PART_TopToolbar kz|KzButton` và `Border#PART_MachineSidebar kz|KzButton`, `PART_BtnExitFullscreen`, cùng các nút tạo động (`zoomButton`, `reconnectButton`, `closeButton`, `tabClose`, `actionBtn`) để click nút (bao gồm `PART_BtnToggleSidebar`) không cướp keyboard focus khỏi `RemoteScreenControl` (giữ WinKey hook) hoặc `PART_SidebarSearch`.
     - Thêm `ShouldAutoFocusRemoteControl` và `IsActiveTextInputFocused()`, dùng `DispatcherPriority.Loaded` trong `FocusActiveRemoteControl()` với kiểm tra `IsActive`, `!target.IsDisposed`, `_sessions.Contains(target)`, `target.Control.IsEffectivelyVisible`; gộp nhánh Grid của `FocusSession` và gọi `FocusActiveRemoteControl()` trong `ToggleSidebar()`, `ToggleFullscreen()`, `SetSidebarFilter()`, `RefreshLayout()`.
- **Unit Tests bổ sung (Rule R16) & cập nhật `docs/testing/TEST-CATALOG.md`:**
  - `IPGS.RemoteControl.Tests/WindowsKioskDeployTests.cs`: `ShouldPromptRebootAfterDeploy_Lubuntu_OnlyPromptsForRebootRequiredChanges`, `ParseMachineStateProbeOutput_Lubuntu_ParsesAllFlagsAndIgnoresNoise`, `ParseMachineStateProbeOutput_UbuntuGnome_ParsesAllGnomeFlags_AndPartialLeavesNull`, `ParseMachineStateProbeOutput_Windows_ParsesPolicies_AndEmptyReturnsAllNull`, `BuildProbeCommands_TargetCorrectGnomeKeysAndEncodedWindowsPowerShell`, `BuildSkipEnvVars_IncludesOnlyEnabledSkipFlags`, `ComputeMachineDiff_Lubuntu_HandlesNoChanges_PartialChanges_AndNullInitialState`, `ComputeMachineDiff_UbuntuGnomeAndWindows_HandleNoChanges_Partial_AndNullInitial`.
  - `IPGS.RemoteControl.Tests/OsScriptTests.cs` (`LubuntuTargetTests`): `LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly`.
  - `IPGS.RemoteControl.Tests/MultiRemoteTests.cs`: `ShouldAutoFocusRemoteControl_HandlesActivationLifecycleAndTextInputSafely`.
- **Kết quả Build & Test chính xác (sau lần chỉnh sửa cuối):**
  - `.\build.bat` (Debug): **0 Error(s)**, 2 Warning(s) (`SYSLIB0057` trong `TlsCertificateProvider.cs` của `Tests`), `build-app.ps1 hoan tat trong 59.22s`.
  - `.\build-all.bat -Release`: **Build Solution (Release) 0 Warning(s), 0 Error(s)** (`10.22s`); gói bàn giao `[7/7]` hợp lệ: 12 file bắt buộc, 11 script trùng nguồn, 0 file cấm, tổng **570 file / 350.3 MB** (`TONG=48.64s`) tại `IPGS.RemoteControl.CcuUI\bin\publish\win-x64`.
  - `dotnet test IPGS.RemoteControl.sln -c Release --no-build --filter "(Cluster=C06-ProvisioningInstall|Cluster=C07-Kiosk|Cluster=C09-CcuUI|Cluster=C12-Lubuntu)&Status!=KnownDefect"`: **411 Passed, 0 Failed, 0 Skipped, 411 Total** (2 s) — cụ thể `C07-Kiosk`: **60/60**, `C09-CcuUI`: **108/108**, `C12-Lubuntu`: **11/11**.
  - `dotnet test IPGS.RemoteControl.sln -c Release --no-build --filter "Status!=KnownDefect"`: **1,075 Passed, 0 Failed, 36 Skipped (`C13-E2E` offline), 1,111 Total** (13 s).
- **Cập nhật tài liệu & Code Graph:**
  - Cập nhật `code-graph/CODE-GRAPH.md` (Version **5.5**) và xuất `code-graph/CODE-GRAPH.docx` bằng `scripts/md_to_docx_kztek.py` (DOCX thành công; PDF cảnh báo thiếu `docx2pdf`/`LibreOffice`/`pandoc`).
  - Cập nhật `PLAN-MASTER.md` (`✅ Hoàn thành`).
