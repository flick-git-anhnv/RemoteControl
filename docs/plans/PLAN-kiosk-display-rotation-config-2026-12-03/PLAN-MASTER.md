# PLAN-MASTER — Thêm mục Config màn hình (Xoay màn hình & Cảm ứng Xorg) trong Thiết lập Kiosk

**Ngày tạo:** 2026-12-03  
**Workflow:** WF-FEATURE  
**Trạng thái:** ✅ Hoàn thành

---

## Mục tiêu
Bổ sung **Tab 3: `Config màn hình`** vào `KioskDeployWindow` (dành cho máy đích Linux X11 — Ubuntu / Lubuntu) để cấu hình từ xa qua SSH:
1. **Nạp danh sách cổng màn hình thật** (`xrandr --query`: `HDMI-1`, `DP-1`, ...) và trạng thái xoay/cảm ứng hiện tại (`10-monitor.conf` & `99-calibration.conf`).
2. **Chọn hướng xoay màn hình:** `normal` (0°), `right` (90° phải), `left` (90° trái), `inverted` (180°) và **góc xoay tọa độ cảm ứng độc lập** (`Tự động theo hướng màn hình`, `0°`, `90°`, `180°`, `270°`).
3. **Ghi file cấu hình Xorg cố định** (áp dụng ngay từ màn hình đăng nhập GDM/SDDM/LightDM):
   - `/etc/X11/xorg.conf.d/10-monitor.conf` (`Section "Monitor"`, `Identifier "<output>"`, `Option "Rotate" "<rotation>"`)
   - `/etc/X11/xorg.conf.d/99-calibration.conf` (`Section "InputClass"`, `MatchIsTouchscreen "on"`, `Option "TransformationMatrix" "<matrix>"` tương ứng góc cảm ứng đã chọn)
4. **Áp dụng nóng ngay trên X11** (`xrandr --output <output> --rotate <rotation>` + cập nhật `Coordinate Transformation Matrix` qua `xinput` nếu có) và hỗ trợ nút **Khôi phục mặc định** (xóa 2 file `.conf` + trả về `normal`), kèm hỏi **Reboot ngay / Để sau**.

---

## Danh sách bước
| Bước | Tên bước | Agent | Trạng thái | File |
|---|---|---|---|---|
| 1.1 | Implement `DisplayConfigService` helpers trong `KioskDeployService.cs` & Tab `Config màn hình` trong `KioskDeployWindow` | Senior Developer | ✅ Hoàn thành | [STEP-1.1-implement-display-config.md](steps/STEP-1.1-implement-display-config.md) |
| 1.2 | Tech Lead Review, Touch Rotation độc lập, Unit Tests (R16), Build & Publish (`build-all.bat -Release`) | Tech Lead | ✅ Hoàn thành | [STEP-1.2-review-test-and-publish.md](steps/STEP-1.2-review-test-and-publish.md) |
