# STEP 1.1 — Implement Duplicate IP Check, Hover Contrast & BulkAdd Left Panel Redesign

**Agent:** Senior Developer (L4)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. **Check trùng IP khi bấm xác nhận:**
   - `IPGS.RemoteControl.CcuUI/Views/ComputerEditWindow.axaml.cs`: Thêm helper `internal static string? ValidateHostDuplicate(string host, string currentId, IEnumerable<ComputerProfile> existing)` (bỏ qua `host` rỗng, kiểm tra trùng `OrdinalIgnoreCase` với profile có `Id != currentId`). Trong `OnSaveClick`: nếu trùng → hiện `KzMessageBox.ShowAsync(..., KzMessageBoxButtons.Ok, KzMessageBoxKind.Warning)` + `Show(err, false)` và `return` (không đóng, không lưu).
   - `IPGS.RemoteControl.CcuUI/Views/BulkAddComputersWindow.axaml.cs`: Trong `SaveRows`, nếu phát hiện IP trùng (`knownHosts.Contains(host)` hoặc `!seen.Add(host)`), ngoài `ShowFooter(...)` và nhãn đỏ từng dòng, hiển thị thêm `KzMessageBox` cảnh báo rõ các IP bị trùng để người dùng không bị lỡ thông báo.
2. **Sửa màu Hover toàn hệ thống:**
   - `IPGS.RemoteControl.CcuUI/Styles/AppTheme.axaml`: Chuẩn hóa `:pointerover` cho `KzButton` (outline/default `#EEF2FF` + viền `#94A3B8` + chữ `navy.900`; `kz-primary` `#342872` + chữ `White`; `on-dark` `#26FFFFFF` + viền `#99FFFFFF` + chữ `White`; `kz-accent` `#D94B18` + chữ `White`), `TabItem:pointerover`, `ListBoxItem:pointerover`, `ComboBoxItem:pointerover`.
   - `IPGS.RemoteControl.CcuUI/Views/SessionPickerWindow.axaml`: Thêm style `ListBox#PART_ProfileList ListBoxItem:pointerover` (`#2E2952`) & `:selected` (`#3B336B`) để chữ trắng luôn rõ nét khi hover.
   - `IPGS.RemoteControl.CcuUI/Views/ConnectionEntryWindow.axaml` & `BulkAddComputersWindow.axaml`: Sửa `Border.seg kz|KzButton:pointerover` (`#DDE2F0` cho nút chưa chọn + chữ `navy.900`; giữ nguyên nền `White` + bóng nhẹ cho nút đang chọn `.kz-primary`).
   - Kiểm tra `RemoteAppInstallWindow.axaml` & `RemoteCommandWindow.axaml` để đảm bảo hover nhất quán, chữ luôn tương phản tốt.
3. **Bố cục lại cột trái `Dải IP` + `Đăng nhập chung` trong `BulkAddComputersWindow.axaml`:**
   - Mở rộng cột trái `300` → `336`, bỏ `ScrollViewer` (hoặc đặt vừa khít không bao giờ tràn ở `MinHeight="620"` / `Height="820"`), căn thẳng hàng từng cặp field với `Spacing="8"`, `Padding="12"`:
     - Card `Dải IP`:
       - Hàng 1 (`104,*` spacing `8`): `Tiền tố tên` | `IP bắt đầu`
       - Hàng 2 (`136,*` spacing `8`, label riêng hoặc thẳng hàng): Segmented `Đến IP | Số máy` | Ô nhập `PART_EndIp` / `PART_Count`
       - Hint gọn + nút `+ Tạo danh sách` (`Height="34"`)
     - Card `Đăng nhập chung`:
       - Hàng 1 (`*,*` spacing `8`): `SSH user` | `SSH password`
       - Hàng 2 (`*,86` spacing `8`): `Token` | `Cổng TCP`
       - Hint gọn + nút `Áp dụng cho các dòng` (`Height="34"`)

## Handoff Log
- **Agent thực hiện:** Senior Developer (L4) — 2026-12-02
- **Những gì đã làm:**
  1. **Check trùng IP khi bấm xác nhận:**
     - `IPGS.RemoteControl.CcuUI/Views/ComputerEditWindow.axaml.cs`:
       - Thêm `internal static string? ValidateHostDuplicate(string host, string currentId, IEnumerable<ComputerProfile> existing)` (bỏ qua `host` rỗng để giữ hành vi lưu MAC-only, so sánh `OrdinalIgnoreCase` và loại trừ `p.Id == currentId`).
       - Tách helper `ShowStatus(string text, bool ok)` dùng chung cho `OnTestSshClick`, `OnFetchTokenClick`, `OnSaveClick`.
       - Đổi `OnSaveClick` thành `async void`: kiểm tra `ValidateHostDuplicate(host, Profile.Id, ComputerProfileStore.Instance.GetAll())`; nếu trùng thì gọi `ShowStatus(dupError, false)` + `await KzMessageBox.ShowAsync(this, "Trùng địa chỉ IP", dupError, KzMessageBoxButtons.Ok, KzMessageBoxKind.Warning)` và `return` (không lưu, không đóng).
     - `IPGS.RemoteControl.CcuUI/Views/BulkAddComputersWindow.axaml.cs`:
       - Đổi `SaveRows(bool onlyChecked)` thành `async void`. Khi `invalid > 0` và có lỗi trùng IP (`"IP đã có trong danh sách"` hoặc `"Trùng IP với dòng khác"`), ngoài `ShowFooter(...)` và nhãn đỏ từng dòng, hiển thị thêm `KzMessageBox.ShowAsync(this, "Trùng địa chỉ IP", ..., KzMessageBoxButtons.Ok, KzMessageBoxKind.Warning)` liệt kê tối đa 5 IP bị trùng + số IP trùng còn lại.
  2. **Sửa màu Hover toàn hệ thống:**
     - `IPGS.RemoteControl.CcuUI/Styles/AppTheme.axaml`:
       - Chuẩn hóa `:pointerover` và giữ `Foreground` rõ ràng cho `KzButton` mặc định / `.kz-outline` (`#EEF0F8` / viền `#9E96C7` / chữ `navy.900`), `.kz-primary` (`#372B7A` / chữ `White`), `.on-dark` (`#29FFFFFF` / viền `#99FFFFFF` / chữ `White`), `.icon` (`#EEF0F8` / viền `#9E96C7` / chữ `navy.900`), `.kz-accent`, `.kz-danger`, `.kz-success`.
       - Bổ sung `TabItem:pointerover` (`navy.900`), `ListBoxItem:pointerover` (`#EEF0F8`), `ComboBoxItem:pointerover` (`#EEF0F8` / chữ `navy.900`).
     - `IPGS.RemoteControl.CcuUI/Views/SessionPickerWindow.axaml`:
       - Thêm `ListBox#PART_ProfileList ListBoxItem:pointerover` (`#2A2454`) và `:selected` (`#3B336B`) để chữ trắng trên nền tối luôn tương phản rõ.
     - `IPGS.RemoteControl.CcuUI/Views/ConnectionEntryWindow.axaml` & `BulkAddComputersWindow.axaml`:
       - Sửa `Border.seg kz|KzButton:not(.kz-primary):pointerover` (`#DDE0EE` / chữ `navy.900`) và `.kz-primary:pointerover` (giữ nền `White` + bóng nhẹ / chữ `navy.900`).
     - Kiểm tra `RemoteAppInstallWindow.axaml` & `RemoteCommandWindow.axaml`: `TextBox.log-console:pointerover` đã ghim nền `#14112A` / chữ `#DCD8F0`, các nút và tab kế thừa `AppTheme.axaml`.
  3. **Bố cục lại cột trái `BulkAddComputersWindow.axaml`:**
     - Mở rộng cột trái `300` → `340` (`ColumnDefinitions="340,*"`), bỏ `ScrollViewer` thừa, chỉnh `MinHeight="620"`, `Border.card` `Padding="12"`, `StackPanel Spacing="8"`.
     - Card `Dải IP`: cặp `Tiền tố tên` (`96`) | `IP bắt đầu` (`*`), cặp segmented `Đến IP | Số máy` (`134`, `Height="36"`) | `PART_EndIp`/`PART_Count` (`*`, `Height="36"`), hint gọn + `PART_BtnCreate` (`Height="34"`).
     - Card `Đăng nhập chung`: cặp `SSH user` | `SSH password` (`*,*`), cặp `Token` | `Cổng TCP` (`*,88`), hint gọn + `PART_BtnApplyAll` (`Height="34"`).
- **Build & Verify:** `dotnet build IPGS.RemoteControl.sln -c Release --no-restore` → `Build succeeded. 0 Error(s), 2 Warning(s)` (warning `SYSLIB0057` có sẵn ở `TlsCertificateProvider.cs`).
- **Lưu ý cho bước 1.2:** Cần viết unit test cho `ComputerEditWindow.ValidateHostDuplicate` (rỗng cho qua, trùng `OrdinalIgnoreCase`, loại trừ `currentId`) và kiểm tra build/test toàn bộ suite.
