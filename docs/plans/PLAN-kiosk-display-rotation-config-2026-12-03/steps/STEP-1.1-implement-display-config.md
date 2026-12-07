# STEP 1.1 — Implement Display Rotation & Touch Calibration Config

**Agent:** Senior Developer (L4)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. **`IPGS.RemoteControl.CcuClient/KioskDeployService.cs`:**
   - Thêm enum/constants & pure helpers (testable):
     - `DisplayRotation` (`Normal`, `Right`, `Left`, `Inverted`)
     - `GetTouchTransformationMatrix(DisplayRotation rotation)`:
       - `Normal`: `"1 0 0 0 1 0 0 0 1"`
       - `Right`: `"0 1 0 -1 0 1 0 0 1"`
       - `Left`: `"0 -1 1 1 0 0 0 0 1"`
       - `Inverted`: `"-1 0 1 0 -1 1 0 0 1"`
     - `BuildXorgMonitorConf(string outputName, DisplayRotation rotation)`
     - `BuildXorgTouchCalibrationConf(DisplayRotation rotation)`
     - `ProbeDisplayConfigAsync(host, port, user, password, ct)` + `ParseDisplayProbeOutput(string output)` đọc danh sách output từ `xrandr --query`, rotation hiện tại, và nội dung `10-monitor.conf` / `99-calibration.conf`.
     - `ApplyDisplayConfigAsync(DisplayConfigOptions options, Action<string>? log, CancellationToken ct)` ghi `/etc/X11/xorg.conf.d/10-monitor.conf`, `/etc/X11/xorg.conf.d/99-calibration.conf` (hoặc xóa nếu chọn khôi phục mặc định / bỏ tick touch calibration), và áp dụng nóng `xrandr` + `xinput` nếu bật.
2. **`IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml` & `.axaml.cs`:**
   - Thêm `<TabItem Header="Config màn hình">` trong `TabControl` của `KioskDeployWindow.axaml`:
     - Chọn/nạp cổng màn hình (`PART_CmbDisplayOutput` / `PART_TxtDisplayOutput` + `PART_BtnLoadDisplays`)
     - Chọn hướng xoay (`PART_CmbDisplayRotation`: Ngang mặc định / Xoay phải 90° / Xoay trái 270° / Xoay ngược 180°)
     - Checkbox: `Lưu cố định Xorg (10-monitor.conf)`, `Tự động xoay cảm ứng (99-calibration.conf)`, `Áp dụng nóng ngay trên X11 (xrandr)`
     - Preview cấu hình Xorg sẽ ghi (hoặc mô tả ngắn rõ ràng)
     - Nút `Khôi phục mặc định` (`PART_BtnResetDisplayConfig`) & `Áp dụng Config màn hình` (`PART_BtnDeployDisplay`)
   - Khi deploy/reset Xorg xong, hỏi **Reboot ngay / Để sau** qua `KzMessageBox`.
   - Ẩn/vô hiệu hóa phù hợp khi máy đích là Windows (kèm thông báo rõ chỉ hỗ trợ Linux X11).

## Handoff Log
- **Agent thực hiện:** Senior Developer (L4) — 2026-12-03
- **Thay đổi đã thực hiện:**
  1. `IPGS.RemoteControl.CcuClient/KioskDeployService.cs`:
     - Thêm `DisplayRotation` (`Normal`, `Right`, `Left`, `Inverted`), `DisplayOutputProbeItem`, `DisplayProbeResult`, `DisplayConfigOptions`.
     - Thêm pure helpers: `GetXrandrRotateValue`, `GetTouchTransformationMatrix`, `ValidateOutputName`, `BuildXorgMonitorConf`, `BuildXorgTouchCalibrationConf`, `ParseDisplayProbeOutput`.
     - Thêm `ProbeDisplayConfigAsync` (tự dò `DISPLAY` + `XAUTHORITY` hỗ trợ GDM/LightDM/SDDM `/tmp/xauth_*`, đọc `xrandr --query`, `10-monitor.conf`, `99-calibration.conf`).
     - Thêm `ApplyDisplayConfigAsync` (ghi `/etc/X11/xorg.conf.d/10-monitor.conf` & `99-calibration.conf` qua base64 + sudo hỗ trợ cả `root`, xóa khi `ResetToDefault` hoặc bỏ tick `RotateTouchscreen`, và xoay nóng `xrandr` + `xinput` `Coordinate Transformation Matrix` best-effort).
  2. `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml` & `KioskDeployWindow.axaml.cs`:
     - Thêm Tab 3 `PART_TabDisplay` (`Config màn hình`): `PART_CmbDisplayOutput`, `PART_TxtDisplayOutput`, `PART_BtnLoadDisplays`, `PART_CmbDisplayRotation`, 3 checkbox (`PART_ChkPersistXorgMonitor`, `PART_ChkRotateTouchscreen`, `PART_ChkApplyXrandrNow`), khung preview live `PART_TxtDisplayPreview`, nút `PART_BtnResetDisplay` (`Khôi phục mặc định`) & `PART_BtnDeployDisplay` (`Áp dụng Config màn hình`).
     - Tự động dò màn hình khi mở cửa sổ trên Linux; vô hiệu hóa & hiển thị cảnh báo `PART_DisplayWindowsNotice` khi máy đích là Windows; hỏi `Reboot ngay / Để sau` qua `KzMessageBox` sau khi ghi/xóa file Xorg; hủy `CancellationTokenSource` khi đóng cửa sổ.
- **Kết quả build:** `dotnet build IPGS.RemoteControl.sln -c Release --no-restore` → **0 Error(s)**.
- **Chuyển giao cho Bước 1.2 (Tech Lead):** Review code, viết unit test (R16) cho pure helpers (`GetXrandrRotateValue`, `GetTouchTransformationMatrix`, `ValidateOutputName`, `BuildXorgMonitorConf`, `BuildXorgTouchCalibrationConf`, `ParseDisplayProbeOutput`), chạy test & `build-all.bat -Release`.
