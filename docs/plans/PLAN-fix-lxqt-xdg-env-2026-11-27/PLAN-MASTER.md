# PLAN-MASTER — Nạp đầy đủ biến XDG LXQt khi bật lại `lxqt-panel` / `lxqt-globalkeysd`

**Ngày tạo:** 2026-11-27  
**Workflow:** WF-BUGFIX  
**Trạng thái:** ✅ Hoàn thành

---

## Mục tiêu
Khi bật lại `lxqt-panel` hoặc `lxqt-globalkeysd` từ SSH / `ZcuAgent` / `LxqtShellRestorer`, nạp đầy đủ các biến môi trường LXQt từ `systemctl --user show-environment` (`XDG_CONFIG_DIRS`, `XDG_DATA_DIRS`, `XDG_MENU_PREFIX`, `XDG_SESSION_DESKTOP`, `XDG_CONFIG_HOME`, `XDG_DATA_HOME`, `QT_QPA_PLATFORMTHEME`, fallback `XDG_MENU_PREFIX=lxqt-`), giúp `lxqt-panel` nạp đúng cấu hình Lubuntu và `mainmenu` tìm thấy `lxqt-applications.menu` khi bấm phím Windows (`Super_L`).

---

## Danh sách bước
| Bước | Tên bước | Agent | Trạng thái | File |
|---|---|---|---|---|
| 1.1 | Cập nhật `_x11_env_init` / `BuildX11AndDbusEnvPrelude` / `LxqtShellRestorer` + Tests | Senior Developer | ✅ Hoàn thành | [STEP-1.1-fix-lxqt-xdg-env.md](steps/STEP-1.1-fix-lxqt-xdg-env.md) |
| 1.2 | Tech Lead Review, Regression Tests & `build-all.bat -Release` | Tech Lead | ✅ Hoàn thành | [STEP-1.2-review-and-publish.md](steps/STEP-1.2-review-and-publish.md) |
