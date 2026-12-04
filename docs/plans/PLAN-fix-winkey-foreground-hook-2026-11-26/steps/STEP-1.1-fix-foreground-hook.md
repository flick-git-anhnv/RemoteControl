# STEP 1.1 — Fix WindowsSystemKeyHook Foreground Check & Kiosk Panel Hint

**Agent:** Senior Developer (L4)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. `IPGS.RemoteControl.CcuUI/Input/WindowsSystemKeyHook.cs`:
   - Thêm P/Invoke `GetForegroundWindow()` (`user32.dll`) và thuộc tính `public IntPtr HostWindowHandle { get; set; }`.
   - Thêm helper `internal static bool IsForegroundWindowMatch(IntPtr hostHwnd, IntPtr foregroundHwnd)` (`hostHwnd == IntPtr.Zero || hostHwnd == foregroundHwnd`).
   - Trong `HookCallback`: nếu `HostWindowHandle != IntPtr.Zero && GetForegroundWindow() != HostWindowHandle`, KHÔNG chặn phím (gọi `CallNextHookEx` và reset `_lWinDown = false; _rWinDown = false; _interceptedComboVks.Clear();` để tránh kẹt trạng thái).
2. `IPGS.RemoteControl.CcuUI/Views/RemoteScreenControl.axaml.cs`:
   - Trong `OnAttachedToVisualTree`, gán `_systemKeyHook.HostWindowHandle = _hostWindow?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;` (và xóa về `IntPtr.Zero` trong `OnDetachedFromVisualTree`).
   - Trong `OnPointerPressed`: sau `Focus()`, gọi `UpdateSystemKeyCapture()` ngay lập tức (hoặc `Dispatcher.UIThread.Post(UpdateSystemKeyCapture)` để sau khi `Focus()` cập nhật `FocusManager`).
   - Trong `OnHostWindowActivationChanged`: giữ `Focus()` cho `RemoteScreenWindow` và cập nhật `HostWindowHandle` nếu chưa có.
3. `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml.cs`:
   - Trong `ApplyOsUiAdaptation(KioskTargetOs.Lubuntu)`, cập nhật text `PART_TxtHideTopBar` thành `"Ẩn thanh panel LXQt (cũng ẩn Start Menu nên phím Win không mở menu)"`.
4. Unit test trong `RemoteScreenInteractionTests.cs`: test `IsForegroundWindowMatch`.

## Handoff Log
- **Ngày hoàn thành:** 2026-11-26
- **Agent thực hiện:** Senior Developer (L4)
- **Thay đổi đã thực hiện:**
  1. `IPGS.RemoteControl.CcuUI/Input/WindowsSystemKeyHook.cs`:
     - Thêm P/Invoke `GetForegroundWindow()` (`user32.dll`), thuộc tính `public IntPtr HostWindowHandle { get; set; }`, và helper `internal static bool IsForegroundWindowMatch(IntPtr hostHwnd, IntPtr foregroundHwnd)`.
     - Trích helper `ResetHeldKeyState()` dùng chung giữa `IsCapturing = false` và `HookCallback`.
     - Trong `HookCallback`: khi `HostWindowHandle != IntPtr.Zero && !IsForegroundWindowMatch(HostWindowHandle, GetForegroundWindow())`, gọi `ResetHeldKeyState()` và trả về `CallNextHookEx(_hookId, nCode, wParam, lParam)` (không chặn phím).
  2. `IPGS.RemoteControl.CcuUI/Views/RemoteScreenControl.axaml.cs`:
     - `OnAttachedToVisualTree`: gán `_systemKeyHook.HostWindowHandle = _hostWindow?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero`.
     - `UpdateSystemKeyCapture`: tự động refresh `HostWindowHandle` nếu đang bằng `IntPtr.Zero` và `_hostWindow is not null`.
     - `OnDetachedFromVisualTree`: reset `_systemKeyHook.HostWindowHandle = IntPtr.Zero` trước khi `Dispose()`.
     - `OnPointerPressed`: gọi `UpdateSystemKeyCapture()` và `Dispatcher.UIThread.Post(UpdateSystemKeyCapture)` ngay sau `Focus()`.
     - `OnHostWindowActivationChanged`: giữ `Focus()` + `Dispatcher.UIThread.Post(UpdateSystemKeyCapture)` cho `RemoteScreenWindow` khi active và `!IsTextInputFocused()`, đồng thời gọi `UpdateSystemKeyCapture()`.
  3. `IPGS.RemoteControl.CcuUI/Views/KioskDeployWindow.axaml.cs`:
     - Trong `ApplyOsUiAdaptation(KioskTargetOs.Lubuntu)`, cập nhật `PART_TxtHideTopBar.Text = "Ẩn thanh panel LXQt (cũng ẩn Start Menu nên phím Win không mở menu)"`.
  4. `IPGS.RemoteControl.Tests/RemoteScreenInteractionTests.cs`:
     - Thêm unit test `IsForegroundWindowMatch_BlocksCaptureOnlyWhenHostDiffersFromForeground`.
- **Kết quả kiểm thử:**
  - `dotnet build IPGS.RemoteControl.sln -c Release --no-restore`: **0 Error(s)** (2 cảnh báo SYSLIB0057 có sẵn từ `TlsCertificateProvider.cs`).
  - `dotnet test IPGS.RemoteControl.sln -c Release --no-build --filter "Cluster=C09-CcuUI&Status!=KnownDefect"`: **Passed! Failed: 0, Passed: 109, Skipped: 0, Total: 109**.
