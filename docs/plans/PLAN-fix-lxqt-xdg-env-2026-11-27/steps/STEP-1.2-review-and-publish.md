# STEP 1.2 — Tech Lead Review, Regression Tests & Release Publish

**Agent:** Tech Lead (L3)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. Review diff Bước 1.1 (LF-only, `set -e` safety).
2. Chạy `dotnet test IPGS.RemoteControl.sln -c Release --filter "Status!=KnownDefect"`.
3. Chạy `.\build.bat` và `.\build-all.bat -Release`.
4. Cập nhật `PLAN-MASTER.md` (`✅ Hoàn thành`).

## Handoff Log
- **Thực hiện bởi:** Tech Lead (L3) — 2026-11-27
- **Kết quả Code Review (`set -e`, quoting, LF-only, single-line shell command):**
  1. `scripts/lubuntu-kiosk/1-install-software.sh` & `2-configure-system.sh` (đồng bộ 100% SHA256 với `IPGS.RemoteControl.CcuUI/Resources/scripts/lubuntu-kiosk/` và gói publish `win-x64/Resources/scripts/lubuntu-kiosk/`):
     - Định dạng **LF-only (`hasCR=False`), UTF-8 no BOM (`hasBOM=False`)**, vượt qua `bash -n` (GNU bash 5.2.37, exit `0`).
     - `_x11_env_init()` + `_import_sysenv()` an toàn dưới `set -e` (`systemctl --user show-environment 2>/dev/null || true`, `[ -n "$val" ] && export "${key}=${val}" || true`), không dùng `eval`, luôn double-quote `export "${key}=${val}"` và `printf '%s\n' "$sysenv"` (đã mô phỏng chạy `bash -e` thành công cả với giá trị chứa khoảng trắng/`=`/`$HOME` lẫn khi `sysenv` rỗng).
  2. `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`:
     - `BuildX11AndDbusEnvPrelude()` nạp đủ 7 biến (`XDG_CONFIG_DIRS`, `XDG_DATA_DIRS`, `XDG_MENU_PREFIX`, `XDG_SESSION_DESKTOP`, `XDG_CONFIG_HOME`, `XDG_DATA_HOME`, `QT_QPA_PLATFORMTHEME`) + `export XDG_MENU_PREFIX="${XDG_MENU_PREFIX:-lxqt-}"`, double-quoted, an toàn `set -e`; script ghép từ `BuildLxqtRefreshBashScript()` chỉ dùng `\n` và vượt qua `bash -n` (exit `0`).
  3. **Bổ sung nhỏ khi Review (`IPGS.RemoteControl.CcuClient/LxqtShellRestorer.cs` & `IPGS.RemoteControl.Tests/LxqtShellRestorerTests.cs`):**
     - `BuildRestoreCommand()` trước đó chỉ nạp 4 biến (`XDG_CONFIG_DIRS`, `XDG_DATA_DIRS`, `XDG_MENU_PREFIX`, `XDG_SESSION_DESKTOP`), thiếu `XDG_CONFIG_HOME`, `XDG_DATA_HOME`, `QT_QPA_PLATFORMTHEME` so với `PLAN-MASTER.md` và 3 file còn lại (có thể làm `lxqt-panel`/`pcmanfm-qt` sau khi "Cài lại remote" thiếu theme `QT_QPA_PLATFORMTHEME=lxqt`). Đã bổ sung đủ 7 biến vào vòng `for k in ...` của `BuildRestoreCommand()` (vẫn là lệnh 1 dòng không chứa `\r`/`\n`, vượt qua `bash -n` exit `0`).
     - `LxqtShellRestorerTests.cs`: bổ sung `Assert.DoesNotContain("\n", restore)` vào `ProbeAndRestore_AreSingleLineShellCommands()` và assertion cho `XDG_DATA_DIRS`, `XDG_SESSION_DESKTOP`, `XDG_CONFIG_HOME`, `XDG_DATA_HOME`, `QT_QPA_PLATFORMTHEME`.
  4. **Rule R14 & Memory/UI safety:** Đổi trong kế hoạch này 100% ở bash scripts, agent/client command builders và unit tests (không chỉnh sửa Avalonia XAML/UI control, không phát sinh event subscription hay vấn đề Dispatcher).
  5. **Tài liệu (G054, Rule R1/R3):** Bổ sung `G054` vào `.gemini/shared/GOTCHAS.md` và cập nhật `code-graph/CODE-GRAPH.md` (v5.7) kèm xuất `CODE-GRAPH.docx` (`CODE-GRAPH.pdf` chưa xuất lại do máy build hiện tại chưa cài `docx2pdf` / LibreOffice / pandoc).
- **Kết quả Build & Test (sau chỉnh sửa cuối cùng):**
  - `.\build.bat` (Debug): **PASS** (`Build succeeded. 2 Warning(s), 0 Error(s)` — 2 warning pre-existing `SYSLIB0057` ở `TlsCertificateProvider.cs` trên `Tests`; `27.61s`).
  - `.\build-all.bat -Release`: **PASS** (`Build Solution (Release): 0 Warning(s), 0 Error(s)`; `[1/7]` sync scripts `0.08s`; `[2/7]` ZcuAgent `2.44s`; `[3/7]` 35 files, 0 `libhost*/libclr*`; `[4/7]` WinAgent `4.71s`; `[5/7]` ArmDrmAgent `2.81s`; `[6/7]` CcuUI Release `11.07s`; `[7/7]` gói bàn giao hợp lệ: `12 file bat buoc, 11 script trung nguon, 0 file cam. Tong 570 file / 350.3 MB`; tổng `23.07s`).
  - `dotnet test IPGS.RemoteControl.sln -c Release --no-build --filter "(Cluster=C04-HeadlessDisplay|Cluster=C06-ProvisioningInstall|Cluster=C12-Lubuntu)&Status!=KnownDefect"`: **PASS** (`Failed: 0, Passed: 243, Skipped: 0, Total: 243, Duration: 2 s`).
  - `dotnet test IPGS.RemoteControl.sln -c Release --no-build --filter "Status!=KnownDefect"`: **PASS** (`Failed: 0, Passed: 1076, Skipped: 36, Total: 1112, Duration: 12 s` — 36 skipped là `C13-E2E` máy thật do chưa cấu hình `RC_E2E_TARGETS`).
- **Kết luận:** **APPROVED** — sẵn sàng đóng gói/bàn giao `IPGS.RemoteControl.CcuUI\bin\publish\win-x64`.
