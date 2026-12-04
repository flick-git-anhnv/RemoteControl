# STEP 1.2 — Tech Lead Review, Regression Tests & Release Publish

**Agent:** Tech Lead (L3)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. Review diff của Bước 1.1.
2. Chạy `dotnet test IPGS.RemoteControl.sln -c Release --filter "Status!=KnownDefect"`.
3. Chạy `.\build.bat` và `.\build-all.bat -Release`.
4. Cập nhật `PLAN-MASTER.md` thành `✅ Hoàn thành`.

## Handoff Log
- **Agent:** Tech Lead (L3)
- **Ngày hoàn thành:** 2026-11-26
- **Kết quả Review & Edge Cases (đã kiểm tra & xử lý thêm):**
  1. **Kiểm tra child dialog (`VirtualKeyboardWindow`, `DualPaneFileWindow`, `KzMessageBox`, `ShowInfoDialog`) & Activate/Deactivate:**
     - `VirtualKeyboardWindow` và `DualPaneFileWindow` được mở qua `.Show(this)` nên có `HWND` riêng khác `RemoteScreenWindow` (`HostWindowHandle`). Khi các cửa sổ con được mở/focus hoặc khi cửa sổ remote mất active, `GetForegroundWindow() != HostWindowHandle` nên `WindowsSystemKeyHook.HookCallback` gọi `ResetHeldKeyState()` và nhường `CallNextHookEx(...)` (không chặn nhầm phím `Win`/gõ đường dẫn trên dialog con hay app ngoài).
     - Khi đóng dialog con hoặc click quay lại vùng remote (kể cả khi focus trước đó nằm ở `TextBox` như `PART_ChatInput` / `PART_SidebarSearch`), `OnHostWindowActivationChanged` và `OnPointerPressed` đều gọi `Focus()`, `UpdateSystemKeyCapture()` và `Dispatcher.UIThread.Post(UpdateSystemKeyCapture)` để khôi phục `IsCapturing` ngay.
     - Trong `MultiRemoteWindow`, `isControlActive = IsEffectivelyVisible && (isSingleWindow || IsKeyboardFocusWithin)` đảm bảo chỉ duy nhất ô remote đang có keyboard focus bật `IsCapturing`.
  2. **Sửa thêm 2 điểm phòng ngừa phát hiện khi review:**
     - `IPGS.RemoteControl.CcuUI/Views/RemoteScreenControl.axaml.cs`: Gộp logic huỷ đăng ký `vm.PropertyChanged`, `_hostWindow` events và dispose `_systemKeyHook` vào helper idempotent `CleanupHostAndHook()`, đăng ký thêm `_hostWindow.Closed += OnHostWindowClosed` (và gọi `CleanupHostAndHook()` đầu `OnAttachedToVisualTree`) để bảo đảm OS hook `WH_KEYBOARD_LL` luôn được gỡ ngay khi cửa sổ chủ đóng.
     - `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml`: Bổ sung `TextWrapping="Wrap"` cho `PART_TxtHideTopBar` (nhãn mới 69 ký tự cho Lubuntu vượt bề rộng cột `~424px` của lưới 2 cột `*,*`) và các `TextBlock` checkbox cùng nhóm để không bị cắt chữ ở cuối dòng (Rule R14).
  3. **Kiểm tra memory leak & `Dispatcher.UIThread`:**
     - Đã kiểm tra `OnAttachedToVisualTree` / `CleanupHostAndHook` / `OnHostWindowClosed` — 100% event (`Activated`, `Deactivated`, `Closed`, `GotFocus`, `LostFocus`, `vm.PropertyChanged`) đều được unsubscribe đầy đủ; `OnVmPropertyChanged` và `OnInterceptedSystemKey` đều dispatch an toàn qua `Dispatcher.UIThread`.
- **Kết quả Build & Publish:**
  - `dotnet build IPGS.RemoteControl.sln -c Release`: **Build succeeded — 0 Error(s)** (2 cảnh báo pre-existing `SYSLIB0057` ở `TlsCertificateProvider.cs`).
  - `.\build.bat` (Debug): **Thành công (50.35s)** — `0 Error(s)` (`IPGS.RemoteControl.CcuUI\bin\Debug\net8.0\IPGS.RemoteControl.CcuUI.exe`).
  - `.\build-all.bat -Release`: **Thành công (40.43s)** — Release build **0 Warning(s), 0 Error(s)**; gói bàn giao `IPGS.RemoteControl.CcuUI\bin\publish\win-x64` hợp lệ (`12` file bắt buộc, `11` script trùng nguồn, `0` file cấm, tổng `570` file / `350.3 MB`).
- **Kết quả Kiểm thử (`Release`):**
  - `dotnet test IPGS.RemoteControl.sln -c Release --filter "Status!=KnownDefect"`: **Passed! Failed: 0, Passed: 1076, Skipped: 36 (`C13-E2E`), Total: 1112, Duration: 13 s**.
  - `C09-CcuUI&Status!=KnownDefect`: **Passed! Failed: 0, Passed: 109, Skipped: 0, Total: 109, Duration: 82 ms**.
  - `C07-Kiosk&Status!=KnownDefect`: **Passed! Failed: 0, Passed: 60, Skipped: 0, Total: 60, Duration: 147 ms**.
- **Tài liệu đã cập nhật:** `code-graph/CODE-GRAPH.md` (v5.6), `docs/testing/TEST-CATALOG.md` (`RemoteScreenInteractionTests` 8 hàm / 17 case), `STEP-1.2-review-and-publish.md`, `PLAN-MASTER.md`.
