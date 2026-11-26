---
step: 3.2
task: fix-windows-system-key-interception
agent: tech-lead
status: done
completed_at: 2026-11-18 10:41:00
---

# STEP 3.2: Review Kỹ Thuật, Thẩm Định & Kiểm Thử QA

## 1. Tech Lead Review
- **`WindowsSystemKeyHook.cs`:**
  - `SetWindowsHookEx` truyền `GetModuleHandle(curModule.ModuleName)` chuẩn Win32 thay vì `IntPtr.Zero`.
  - Theo dõi trạng thái `_lWinDown` / `_rWinDown` và `_interceptedComboVks`, chặn cả phím `Win` đơn lẻ lẫn mọi phím bấm trong khi giữ `Win` (`Win+R`, `Win+E`, `Win+D`, `Win+Tab`...), và khớp cặp key-up ngay cả khi người dùng nhả `Win` trước phím chữ.
  - Reset sạch trạng thái khi `IsCapturing = false`.
- **`RemoteScreenControl.axaml.cs`:**
  - `ShouldCaptureSystemKeys(isStreaming, winActive, IsTextInputFocused())`: kích hoạt hook mọi lúc khi cửa sổ remote đang active và streaming, chỉ nhả hook khi người dùng click vào ô nhập text (`PART_ChatInput` / `TextBox`) hoặc chuyển ra ngoài cửa sổ.
  - `OnInterceptedSystemKey` đẩy qua `Dispatcher.UIThread.Post(...)` để Win32 hook callback không bao giờ bị nghẽn quá timeout của Windows.
- **Đánh giá:** Sạch, an toàn, không ảnh hưởng Linux hay cơ chế gõ tiếng Việt/chat cục bộ. **APPROVED**.

## 2. QA Engineer Test Report
- **Targeted Tests (`RemoteScreenInteractionTests | WinAgentKeyboardTests`):**
  - `Passed! - Failed: 0, Passed: 272, Skipped: 0, Total: 272, Duration: 170 ms`
  - Bao gồm các ca mới: `ShouldCaptureSystemKeys_OnlyWhenStreamingActiveAndNotTypingInChat` (4 cases), `SystemKeyHook_InterceptsWinPlusR_AndOtherWinCombos_ButPassesPlainKeys`, `SystemKeyHook_DisablingCapture_ClearsHeldWinState`.
- **Full Test Suite (`IPGS.RemoteControl.Tests.csproj`):**
  - `Passed: 820, Skipped: 27 (E2E live device), Failed: 23` (23 ca fail là các test audit có sẵn từ trước trong `LogicDefectTests.cs` và `AgentSessionTests.cs`, không liên quan đến bàn phím/hook).
