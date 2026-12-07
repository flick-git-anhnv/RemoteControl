# STEP 1.1 — Propagate LXQt XDG Env Vars in Scripts, ZcuAgent, and LxqtShellRestorer

**Agent:** Senior Developer (L4)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. `scripts/lubuntu-kiosk/1-install-software.sh` & `scripts/lubuntu-kiosk/2-configure-system.sh` (sync to `IPGS.RemoteControl.CcuUI/Resources/scripts/lubuntu-kiosk/`, LF-only):
   - Trong `_x11_env_init()`: nạp `XDG_CONFIG_DIRS`, `XDG_DATA_DIRS`, `XDG_MENU_PREFIX`, `XDG_SESSION_DESKTOP`, `XDG_CONFIG_HOME`, `XDG_DATA_HOME`, `QT_QPA_PLATFORMTHEME` từ `systemctl --user show-environment` (an toàn với `set -e`, fallback `export XDG_MENU_PREFIX="${XDG_MENU_PREFIX:-lxqt-}"`).
2. `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`:
   - Trong `BuildX11AndDbusEnvPrelude()`: nạp các biến `XDG_*` tương tự từ `systemctl --user show-environment` + `XDG_MENU_PREFIX="${XDG_MENU_PREFIX:-lxqt-}"`.
3. `IPGS.RemoteControl.CcuClient/LxqtShellRestorer.cs`:
   - Trong `BuildRestoreCommand()`: nạp `XDG_CONFIG_DIRS`, `XDG_DATA_DIRS`, `XDG_MENU_PREFIX` từ `systemctl --user show-environment` (fallback `XDG_MENU_PREFIX=lxqt-`).
4. Cập nhật unit tests (Rule R16) trong `OsScriptTests.cs`, `ResolutionAdaptationTests.cs`, `LxqtShellRestorerTests.cs`.

## Handoff Log
- **Thực hiện bởi:** Senior Developer (L4) — 2026-11-27
- **Thay đổi đã triển khai:**
  1. `scripts/lubuntu-kiosk/1-install-software.sh` & `scripts/lubuntu-kiosk/2-configure-system.sh` (đồng bộ sang `IPGS.RemoteControl.CcuUI/Resources/scripts/lubuntu-kiosk/`, LF-only, UTF-8 no BOM):
     - Trong `_x11_env_init()`, thêm helper `_import_sysenv()` (không dùng `eval`, an toàn với `set -e`) để nạp `XDG_CONFIG_DIRS`, `XDG_DATA_DIRS`, `XDG_MENU_PREFIX`, `XDG_SESSION_DESKTOP`, `XDG_CONFIG_HOME`, `XDG_DATA_HOME`, `QT_QPA_PLATFORMTHEME` từ `systemctl --user show-environment 2>/dev/null || true`, kèm `export XDG_MENU_PREFIX="${XDG_MENU_PREFIX:-lxqt-}"`.
  2. `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`:
     - Trong `BuildX11AndDbusEnvPrelude()`, nạp 7 biến `XDG_*` / `QT_QPA_PLATFORMTHEME` tương tự từ `sysenv` và `export XDG_MENU_PREFIX="${XDG_MENU_PREFIX:-lxqt-}"`.
  3. `IPGS.RemoteControl.CcuClient/LxqtShellRestorer.cs`:
     - Trong `BuildRestoreCommand()`, giữ lệnh một dòng (`string.Join("; ", parts)`), nạp `XDG_CONFIG_DIRS`, `XDG_DATA_DIRS`, `XDG_MENU_PREFIX`, `XDG_SESSION_DESKTOP` từ `systemctl --user show-environment 2>/dev/null || true` và `export XDG_MENU_PREFIX="${XDG_MENU_PREFIX:-lxqt-}"`.
  4. Unit tests (Rule R16):
     - Cập nhật `OsScriptTests.cs` (`LubuntuTargetTests`), `ResolutionAdaptationTests.cs`, và `LxqtShellRestorerTests.cs` để kiểm tra `XDG_CONFIG_DIRS` và `XDG_MENU_PREFIX`.
- **Kiểm tra:**
  - `dotnet build IPGS.RemoteControl.sln -c Release --no-restore`: PASS (0 errors).
  - `dotnet test IPGS.RemoteControl.sln -c Release --no-build --filter "(Cluster=C04-HeadlessDisplay|Cluster=C06-ProvisioningInstall|Cluster=C12-Lubuntu)&Status!=KnownDefect"`: PASS (243/243 passed, 0 failed, 0 skipped).
- **Chuyển tiếp:** Tech Lead (Bước 1.2 — Review & Publish).
