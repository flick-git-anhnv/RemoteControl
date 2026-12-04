# STEP 1.2 — Tech Lead Review, Unit Tests (R16) & Release Publish

**Agent:** Tech Lead (L3)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. Review diff của Bước 1.1 (kiểm tra layout OCD-clean, độ tương phản hover ở mọi màn hình, logic check trùng IP).
2. Bổ sung unit test cho `ComputerEditWindow.ValidateHostDuplicate` trong `MultiRemoteTests.cs` hoặc `ComputerProfileStoreTests.cs`.
3. Chạy `dotnet test IPGS.RemoteControl.sln -c Release --filter "Status!=KnownDefect"`.
4. Chạy `.\build.bat` và `.\build-all.bat -Release`.
5. Cập nhật `CODE-GRAPH.md` và `PLAN-MASTER.md` (`✅ Hoàn thành`).

## Handoff Log
- **Agent thực hiện:** Tech Lead (L3) — 2026-12-02
- **Review findings & các lỗi đã phát hiện + tự sửa ngay trong Bước 1.2:**
  1. **Dark-theme hover & selector specificity (`AppTheme.axaml`, `MultiRemoteWindow.axaml`, `SessionPickerWindow.axaml`, `ConnectionEntryWindow.axaml`, `BulkAddComputersWindow.axaml`):**
     - **Lỗi phát hiện (nghiêm trọng) bằng Avalonia Headless trên `MultiRemoteWindow` & `RemoteCommandWindow`:** `TabItem:pointerover` trong `FluentTheme` gán trực tiếp `TextElement.Foreground` (`#CC000000`) lên `/template/ ContentPresenter#PART_ContentPresenter`, đè mất `Foreground="White"` ở `TabItem` khiến chữ tab tối (`MultiRemoteWindow`) bị biến thành **chữ đen trên nền tím đậm `#2A2454`/`#31286B`** khi rê chuột (và tab sáng `RemoteCommandWindow` chuyển sang `#CC000000` thay vì `#251C53`). **Đã sửa:** thêm setter `TextElement.Foreground` cho `/template/ ContentPresenter#PART_ContentPresenter` ở `TabItem:pointerover` / `:selected` trong `AppTheme.axaml` (`navy.900`) và `TabControl#PART_TabControl TabItem*` trong `MultiRemoteWindow.axaml` (`White` cho hover/selected/selected+hover).
     - **Lỗi phát hiện trên `MultiRemoteWindow` & `SessionPickerWindow` `KzButton` (`StyleTrigger` vs `Style`):** Khi `KzButton` đặt `KzSize="Sm"` mà không đặt `Variant`, `KzButton.OnAttachedToVisualTree` tự gắn class `.kz-btn-primary` (`StyleTrigger` trong `KzButton.axaml`), đè lên `Border#PART_TopToolbar kz|KzButton` / `Border#PART_MachineSidebar kz|KzButton` (`Style` priority) và làm `SessionPickerWindow.PART_BtnCancel` bị thành nút navy tối trên nền tối `#1C1838`. **Đã sửa:** dùng `.kz-btn-primary` selector riêng cho toolbar/sidebar tối trong `MultiRemoteWindow.axaml` (trả lại `#262052`, `#2B1A2C`, `#111328`) và thêm `Classes="kz-outline"` cho `PART_BtnCancel` trong `SessionPickerWindow.axaml` (`White` / `#EEF0F8` hover) + rule `:selected:pointerover` cho `PART_ProfileList`, `PART_ComputerListBox`, `PART_RowList` và `ComboBoxItem`.
  2. **Kiểm toán chiều cao cột trái `BulkAddComputersWindow.axaml` tại `MinHeight="620"`:**
     - **Lỗi phát hiện bằng Avalonia Headless ở `1120×620`:** `KzTextBox` trong `KzTextBox.axaml` có mặc định `MinHeight="40"` nên đặt `Height="36"` đơn lẻ vẫn bị ép cao `40 px`, khiến `LeftPanel.DesiredSize.Height` = `478 px` (cắt `8 px` so với `470 px` vùng giữa; khi `PART_CreateMsg` xuống 2 dòng thành `493 px`, cắt **`23 px`** nút `Áp dụng cho các dòng`). **Đã sửa:** thêm style `StackPanel#PART_LeftPanel kz|KzTextBox` (`MinHeight="32" Height="32" FontSize="12.5" Padding="10,0"`), chỉnh segmented `Height="32"` (`28 px` inner buttons), `PART_BtnCreate`/`PART_BtnApplyAll` `Height="32"`, giảm padding/margin (`Padding="12,10"`, `Spacing="7"`/`"8"`, `Margin="16,10,16,0"` / `0,10,0,0`). Kiểm chứng lại ở `1120×620`: `Body=480.0 px`, `LeftDesired=453.0 px` (**dư +27.0 px** thường, **+12.0 px** khi `PART_CreateMsg` 2 dòng).
  3. **Re-entrancy & lifecycle guard (`ComputerEditWindow.axaml.cs`, `BulkAddComputersWindow.axaml.cs`, `BulkComputerRow.cs`):**
     - `ComputerEditWindow.OnSaveClick`: thêm `_saving` + khóa `PART_BtnSave.IsEnabled = false` trong `try/finally` khi `await KzMessageBox.ShowAsync(...)` tránh double-click mở 2 dialog; thêm `_closed` guard cho `OnTestSshClick`, `OnFetchTokenClick`, `OnSaveClick`.
     - `BulkAddComputersWindow.SaveRows`: thêm `_saving` + khóa `PART_BtnSaveSelected`/`PART_BtnSaveAll` trong `try/finally` (khôi phục đúng theo số dòng khi chưa đóng); thêm `BulkComputerRow.ClearMessage()` để xóa nhãn lỗi lưu cũ khi dòng đã được sửa hợp lệ.
  4. **Rule R14 & memory/event leak check:** Đã rà soát toàn bộ button/icon/text centering (`VerticalAlignment="Center"`), tooltip các control lặp lại/icon, và event unsubscriptions/CTS cancellation/Dispatcher.UIThread safety (`ComputerEditWindow`, `BulkAddComputersWindow` không rò rỉ event ngoại vi).
- **Unit Tests (Rule R16):**
  - `IPGS.RemoteControl.Tests/MultiRemoteTests.cs`: Bổ sung 3 test methods (8 cases) cho `ComputerEditWindow.ValidateHostDuplicate` (`ValidateHostDuplicate_EmptyOrWhitespaceHost_ReturnsNull`, `ValidateHostDuplicate_MatchesExistingHostIgnoringCaseAndWhitespace`, `ValidateHostDuplicate_AllowsOwnProfileId_BlocksDifferentId`).
  - `IPGS.RemoteControl.Tests/BulkAddComputersWindowTests.cs`: Bổ sung `ClearMessage_ClearsSaveValidationError_RestoringCheckPill`.
  - Cập nhật `docs/testing/TEST-CATALOG.md` (cụm `C09-CcuUI` = **127** case, regression = **1,184** case).
- **Kết quả kiểm thử & build chính xác (sau chỉnh sửa cuối cùng):**
  - `dotnet test IPGS.RemoteControl.sln -c Release --no-build --filter "Cluster=C09-CcuUI&Status!=KnownDefect"`: **Passed! Failed: 0, Passed: 127, Skipped: 0, Total: 127 (98 ms)**.
  - `dotnet test IPGS.RemoteControl.sln -c Release --filter "Status!=KnownDefect"`: **Passed! Failed: 0, Passed: 1148, Skipped: 36 (`C13-E2E`), Total: 1184 (12 s)**.
  - `.\build.bat` (Debug): **Build succeeded. 0 Error(s), 2 Warning(s)** (`SYSLIB0057` có sẵn ở `TlsCertificateProvider.cs` trong `Tests`).
  - `.\build-all.bat -Release`: **Build Solution (Release): 0 Warning(s), 0 Error(s)**; gói bàn giao `IPGS.RemoteControl.CcuUI\bin\publish\win-x64` hợp lệ (`12` file bắt buộc, `11` script trùng nguồn, `0` file cấm, tổng **570 file / 350.5 MB** trong `36.47s`).
- **Tài liệu đã đồng bộ:** `code-graph/CODE-GRAPH.md` (v5.8) + `docs/testing/TEST-CATALOG.md` (kèm xuất DOCX theo Rule R1/R3), `PLAN-MASTER.md` (`✅ Hoàn thành`).
