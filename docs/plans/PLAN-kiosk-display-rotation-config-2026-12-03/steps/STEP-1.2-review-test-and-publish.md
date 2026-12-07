# STEP 1.2 — Tech Lead Review, Unit Tests (R16) & Release Publish

**Agent:** Tech Lead (L3)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. Review diff Bước 1.1 (an toàn shell/regex identifier `outputName`, quyền `sudo`, xóa sạch file khi reset, Rule R14).
2. Bổ sung tính năng **xoay tọa độ cảm ứng độc lập (`0°`, `90°`, `180°`, `270°`)** trên `KioskDeployService.cs` & `KioskDeployWindow.axaml(.cs)`.
3. Bổ sung unit tests trong `WindowsKioskDeployTests.cs` cho `GetTouchTransformationMatrix`, `ParseTouchTransformationMatrix`, `BuildXorgMonitorConf`, `BuildXorgTouchCalibrationConf`, `ParseDisplayProbeOutput`, `TouchRotationComboMapping`, `GetTouchRotationComboIndex`/`BuildDisplayConfigPreview`, và `BuildRuntimeX11RotationCommand`.
4. Chạy `dotnet test IPGS.RemoteControl.sln -c Release --filter "Status!=KnownDefect"`.
5. Chạy `.\build.bat` và `.\build-all.bat -Release` để đóng gói cả `win-x64` và `linux-x64`.
6. Cập nhật `CODE-GRAPH.md` (+ `.docx`), `TEST-CATALOG.md` (+ `.docx`), `STEP-1.2` Handoff Log và `PLAN-MASTER.md` (`✅ Hoàn thành`).

## Handoff Log
- **Agent thực hiện:** Tech Lead (L3) — 2026-12-03
- **Kết quả Review STEP 1.1 & Bổ sung Touch Rotation độc lập:**
  1. **`IPGS.RemoteControl.CcuClient/KioskDeployService.cs`:**
     - Thêm `DisplayRotation? TouchRotation` vào `DisplayConfigOptions` (`null` = mặc định tự dùng `Rotation`; khi có giá trị, cả `BuildXorgTouchCalibrationConf` lẫn `xinput` dùng `ResolveEffectiveTouchRotation(options)`).
     - Mở rộng `DisplayProbeResult` thêm `DisplayRotation? ProbedTouchRotation = null`, bổ sung `ParseTouchTransformationMatrix` (hỗ trợ chuẩn hóa float/khoảng trắng & loại bỏ matrix tùy chỉnh), cập nhật `ProbeDisplayConfigAsync` đọc nội dung `/etc/X11/xorg.conf.d/99-calibration.conf` và cập nhật `ParseDisplayProbeOutput` bỏ qua dòng `#` comment và trích xuất `Option "TransformationMatrix"`.
     - Nâng cấp `ResolveX11EnvSnippet` (ưu tiên `systemctl --user show-environment` + GDM/LightDM/SDDM `/tmp/xauth_*` + `ps` `Xorg -auth`), bổ sung `set -e` cho các lệnh ghi/xóa file Xorg qua `sudo`, tách `BuildRuntimeX11RotationCommand` (`TouchClass` / `libinput Calibration Matrix` / fallback tên thiết bị cảm ứng + `Coordinate Transformation Matrix`, chặn `Touchpad`/`Trackpad` và `Virtual core`, và fallback reset mọi output đang `connected` khi `ResetToDefault` với output trống/không hợp lệ).
  2. **`IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml` & `.axaml.cs`:**
     - Bố cục lại Tab 3 (`PART_TabDisplay`): đặt `PART_CmbDisplayRotation` và `PART_CmbTouchRotation` (`Tự động theo hướng màn hình`, `0° (Ngang chuẩn)`, `90° (Xoay phải)`, `180° (Lật ngược)`, `270° (Xoay trái)`) cạnh nhau ngang hàng (Rule R14), bật/tắt `PART_CmbTouchRotation` theo `PART_ChkRotateTouchscreen.IsChecked`, hiển thị góc chạm trong `PART_TxtDisplayPreview` (`BuildDisplayConfigPreview`), auto-select `PART_CmbTouchRotation` theo `ProbedTouchRotation` (`GetTouchRotationComboIndex`), thêm phím tắt `F5` nạp màn hình và guard `_closed` chống async race sau đóng cửa sổ.
  3. **`IPGS.RemoteControl.CcuUI/Resources/scripts/md_to_docx_kztek.py`:**
     - Đồng bộ bản cập nhật từ `scripts/md_to_docx_kztek.py` (đảm bảo `ScriptPackagingTests.BundledScripts_AreIdenticalToSourceScripts` pass 100%).
- **Unit Tests (Rule R16 — `IPGS.RemoteControl.Tests/WindowsKioskDeployTests.cs` & `docs/testing/TEST-CATALOG.md`):**
  - Bổ sung 8 test methods (`22` cases): `GetTouchTransformationMatrix_ReturnsStandardXorgMatrices`, `ParseTouchTransformationMatrix_HandlesFormattingAndRejectsCustomMatrices`, `BuildXorgMonitorConf_ValidatesOutputName_AndFormatsSection`, `BuildXorgTouchCalibrationConf_FormatsInputClassSection`, `ParseDisplayProbeOutput_ParsesOutputs_MonitorConf_AndTouchMatrix`, `TouchRotationComboMapping_SupportsAutoAndIndependentAngles`, `GetTouchRotationComboIndex_AndPreview_UseIndependentTouchAngleWhenDifferentFromDisplay`, `BuildRuntimeX11RotationCommand_UsesEffectiveTouchRotation_AndGuardsTouchpadAndReset`.
- **Kết quả kiểm thử & đóng gói:**
  - `dotnet test IPGS.RemoteControl.sln -c Release --filter "Cluster=C07-Kiosk&Status!=KnownDefect"`: **Passed: 82, Failed: 0, Skipped: 0, Total: 82** (`115 ms`).
  - `dotnet test IPGS.RemoteControl.sln -c Release --filter "Status!=KnownDefect"` (offline): **Passed: 1,170, Failed: 0, Skipped: 36 (`C13-E2E`), Total: 1,206** (`13 s`).
  - `.\build.bat` (Debug): **0 Error(s)** (`2` pre-existing `SYSLIB0057` warnings trên `Tests` net9.0).
  - `.\build-all.bat -Release`: **0 Warning(s), 0 Error(s)** (`59.28s`):
    - `win-x64`: **570 files / 350.5 MB** (`12` file bắt buộc, `11` script trùng nguồn, `0` file cấm).
    - `linux-x64`: **750 files / 316.2 MB** (`14` file bắt buộc, `12` script trùng nguồn, `0` file cấm).
