# PLAN-MASTER — Check trùng IP khi xác nhận, Cải thiện màu Hover toàn hệ thống & Bố cục lại Thêm nhiều máy

**Ngày tạo:** 2026-12-02  
**Workflow:** WF-FEATURE / WF-UI  
**Trạng thái:** ✅ Hoàn thành

---

## Mục tiêu
1. **Check IP trùng khi bấm xác nhận (không cho thêm & cảnh báo rõ):**
   - Trong [ComputerEditWindow.axaml.cs](file:///e:/Kztech/RemoteControl/IPGS.RemoteControl.CcuUI/Views/ComputerEditWindow.axaml.cs): khi bấm Lưu/Xác nhận (`OnSaveClick`), kiểm tra `host` có trùng với máy khác đã lưu trong `ComputerProfileStore` (trừ chính `Profile.Id` khi đang sửa) hay không; nếu trùng thì hiển thị cảnh báo (`KzMessageBox` + inline status) và **không cho lưu/đóng**.
   - Trong [BulkAddComputersWindow.axaml.cs](file:///e:/Kztech/RemoteControl/IPGS.RemoteControl.CcuUI/Views/BulkAddComputersWindow.axaml.cs): khi bấm `Thêm máy đã chọn` / `Thêm tất cả` (`SaveRows`), nếu có IP trùng với danh sách đã có (`knownHosts`) hoặc trùng giữa các dòng, hiển thị `KzMessageBox` cảnh báo rõ danh sách IP bị trùng (bên cạnh nhãn đỏ ở cột Trạng thái) và không cho thêm.
2. **Sửa màu Hover đồng bộ, dễ nhìn trên toàn hệ thống:**
   - Rà soát & cập nhật `:pointerover` trong [AppTheme.axaml](file:///e:/Kztech/RemoteControl/IPGS.RemoteControl.CcuUI/Styles/AppTheme.axaml), [KzButton.axaml](file:///e:/Kztech/RemoteControl/KztekComponentAvalonia/Themes/KzButton.axaml), [ConnectionEntryWindow.axaml](file:///e:/Kztech/RemoteControl/IPGS.RemoteControl.CcuUI/Views/ConnectionEntryWindow.axaml), [BulkAddComputersWindow.axaml](file:///e:/Kztech/RemoteControl/IPGS.RemoteControl.CcuUI/Views/BulkAddComputersWindow.axaml), [SessionPickerWindow.axaml](file:///e:/Kztech/RemoteControl/IPGS.RemoteControl.CcuUI/Views/SessionPickerWindow.axaml), [MultiRemoteWindow.axaml](file:///e:/Kztech/RemoteControl/IPGS.RemoteControl.CcuUI/Views/MultiRemoteWindow.axaml), [RemoteAppInstallWindow.axaml](file:///e:/Kztech/RemoteControl/IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml), [RemoteCommandWindow.axaml](file:///e:/Kztech/RemoteControl/IPGS.RemoteControl.CcuUI/Views/RemoteCommandWindow.axaml) để độ tương phản chữ/nền khi hover luôn rõ ràng ở cả nền sáng lẫn nền tối.
3. **Thiết kế lại cột trái `Dải IP` + `Đăng nhập chung` trong [BulkAddComputersWindow.axaml](file:///e:/Kztech/RemoteControl/IPGS.RemoteControl.CcuUI/Views/BulkAddComputersWindow.axaml):**
   - Bố trí gọn gàng, cân đối (ghép các cặp field ngang hàng hợp lý: `Tiền tố tên | IP bắt đầu`, `Đến IP / Số máy | Giá trị`, `SSH user | SSH password`, `Token | Cổng TCP`), vừa khít khung hình ở cả `MinHeight="600"` lẫn `Height="820"` mà **không cần thanh cuộn dọc** (`VerticalScrollBarVisibility="Disabled"` / bỏ `ScrollViewer` thừa).

---

## Danh sách bước
| Bước | Tên bước | Agent | Trạng thái | File |
|---|---|---|---|---|
| 1.1 | Implement Check trùng IP + Hover Theme + Redesign cột trái `BulkAddComputersWindow` | Senior Developer | ✅ Hoàn thành | [STEP-1.1-ip-hover-bulk-layout.md](steps/STEP-1.1-ip-hover-bulk-layout.md) |
| 1.2 | Tech Lead Review, Unit Tests (R16), UX Check & Build/Publish | Tech Lead | ✅ Hoàn thành | [STEP-1.2-review-and-publish.md](steps/STEP-1.2-review-and-publish.md) |
