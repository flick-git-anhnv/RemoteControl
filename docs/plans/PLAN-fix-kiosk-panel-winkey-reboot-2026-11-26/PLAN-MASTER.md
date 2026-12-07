# PLAN-MASTER — Fix ẩn thanh panel LXQt, phím Windows (Lubuntu + CCU) & Hộp thoại Reboot ngay/Để sau

**Ngày tạo:** 2026-11-26  
**Workflow:** WF-BUGFIX  
**Trạng thái:** ✅ Hoàn thành

---

## Mục tiêu
1. **Thanh ngang dưới cùng (`lxqt-panel`):**
   - `HeadlessResolutionAdapter.BuildLxqtRefreshBashScript()` tôn trọng file `~/.config/autostart/lxqt-panel.desktop` (`Hidden=true`) và `lxqt-desktop.desktop` (`Hidden=true`), không tự bật lại panel/desktop khi Kiosk đã ẩn.
   - `scripts/lubuntu-kiosk/1-install-software.sh` áp dụng ẩn/hiện `lxqt-panel` và `pcmanfm-qt --desktop` ngay lập tức (dùng `systemd-run --user --scope` khi bật lại để tránh G052).
2. **Nút Windows (`Win` / `Super_L`):**
   - `scripts/lubuntu-kiosk/2-configure-system.sh`: sửa `pkill -x lxqt-globalkeyshortcutsd` → `pkill -x lxqt-globalkeysd` (tên daemon thật trên Lubuntu) + tự respawn nếu cần + chạy `openbox --reconfigure` với `DISPLAY`/`XAUTHORITY` để áp dụng ngay.
   - `IPGS.RemoteControl.CcuUI/Input/WindowsSystemKeyHook.cs` & `RemoteScreenControl.axaml.cs`: đảm bảo `WH_KEYBOARD_LL` cài đặt ổn định (fallback `IntPtr.Zero`) và chỉ capture trên `RemoteScreenControl` đang active/visible/focused (trong `MultiRemoteWindow` tránh xung đột nhiều hook), chặn triệt để `Win` không lọt xuống Windows CCU khi đang remote.
3. **Thông báo Reboot ngay hoặc Để sau sau khi đổi config (`KioskDeployWindow`):**
   - Thêm `KioskDeployService.RebootTargetAsync(...)`.
   - Sau khi Deploy Config máy tính / phần mềm thành công (khi cần reboot để áp dụng đầy đủ), hiện hộp thoại hỏi người dùng chọn **Reboot ngay** hoặc **Để sau**.

---

## Danh sách bước
| Bước | Tên bước | Agent | Trạng thái | File |
|---|---|---|---|---|
| 1.1 | Sửa Agent, Scripts Lubuntu, CCU Win Hook & Kiosk Reboot Dialog | Senior Developer | ✅ Hoàn thành | [STEP-1.1-fix-panel-winkey-reboot.md](steps/STEP-1.1-fix-panel-winkey-reboot.md) |
| 1.2 | Review, cập nhật Unit Tests (R16), Build & Publish (`build-all.bat -Release`) | Tech Lead | ✅ Hoàn thành | [STEP-1.2-review-test-and-publish.md](steps/STEP-1.2-review-test-and-publish.md) |
