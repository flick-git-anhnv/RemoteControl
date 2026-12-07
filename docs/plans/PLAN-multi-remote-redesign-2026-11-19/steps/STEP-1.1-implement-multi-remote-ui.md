# STEP 1.1 — Implement nâng cấp UI/UX & Logic Remote nhiều máy

**Agent:** Senior Developer (L4)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. **`IPGS.RemoteControl.CcuUI/Views/ConnectionEntryWindow.axaml.cs` & `.axaml`:**
   - Cập nhật `OnMultiRemoteClick`: bỏ fallback tự động sang `AgentReachable == true`. Nếu `targets.Count == 0`, không mở `MultiRemoteWindow`, hiển thị dialog thông báo (dùng `KzMessageBox` hoặc dialog chuẩn Kztek trong project) yêu cầu chọn ít nhất 1 thiết bị.
   - Cập nhật `ToolTip.Tip` của `PART_BtnMultiRemote` cho khớp hành vi mới.
2. **`IPGS.RemoteControl.CcuUI/Views/MultiRemoteWindow.axaml` & `.axaml.cs`:**
   - Đặt `WindowState="Maximized"` mặc định; thêm nút `F11` Fullscreen + `KeyDown` handler (`F11` toggle ẩn/hiện top toolbar + borderless fullscreen).
   - Thêm chế độ `Tự động` (`PART_BtnGridAuto`, mặc định bật) tính `rows x cols` theo số session (`1→1×1`, `2→1×2`, `3–4→2×2`, `5–6→2×3`, `7–9→3×3`).
   - Sửa layout vùng Grid để không bị `ScrollViewer` phình chiều cao bất thường khi số hàng vừa màn hình (dùng `UniformGrid` fill viewport khi `neededRows <= 3`, chỉ scroll khi nhiều hơn).
   - Nâng cấp Cell Header: hiển thị chấm trạng thái, tên máy + IP, HUD `NetworkHudText`, nút `⛶` (zoom sang Tab), nút `↻` (reconnect khi faulted), nút `✕` (đóng), và viền cam khi đang focus.
   - Nâng cấp `TabControl` item header: hiển thị chấm trạng thái live (`StatusBrush`), tên máy, và nút `✕` đóng tab.
   - Thêm **Sidebar Danh sách máy** bên phải (`Width="310"`, nút `◧ Ẩn/Hiện danh sách`):
     - Đọc toàn bộ `ComputerProfileStore.Instance.GetAll()`.
     - Search box (`PART_SidebarSearch`) + Filter (`Tất cả | Đang remote | Chưa remote`).
     - Mỗi item hiển thị chấm trạng thái + badge (`Đang remote` / `Đang kết nối` / `Mất kết nối` / `Chưa remote`) + nút thao tác (`▶ Remote` / `■ Ngắt` / `↻ Thử lại`).
     - Tự động cập nhật trạng thái sidebar khi session connect/stream/fault/close (subscribe `PropertyChanged` của `RemoteScreenViewModel`).

## Handoff Log
- **Ngày hoàn thành:** 2026-11-19
- **Người thực hiện:** Senior Developer (L4)
- **Thay đổi đã thực hiện:**
  1. `IPGS.RemoteControl.CcuUI/Views/ConnectionEntryWindow.axaml` & `.axaml.cs`:
     - Bỏ fallback tự động mở `AgentReachable == true` trong `OnMultiRemoteClick`.
     - Khi `targets.Count == 0`, không mở `MultiRemoteWindow` mà hiển thị `KzMessageBox.ShowAsync(..., KzMessageBoxButtons.Ok, KzMessageBoxKind.Warning)` nhắc người dùng tick chọn ít nhất 1 thiết bị.
     - Cập nhật `ToolTip.Tip` của `PART_BtnMultiRemote`.
  2. `IPGS.RemoteControl.CcuUI/Views/MultiRemoteWindow.axaml` & `.axaml.cs`:
     - Đặt `WindowState="Maximized"` mặc định; thêm nút `PART_BtnFullscreen` + `KeyDown` Tunnel handler (`F11` / `Esc` thoát fullscreen, `Ctrl+B` ẩn/hiện sidebar) và pill thông báo `PART_FullscreenHint`.
     - Thêm chế độ `Tự động` (`PART_BtnGridAuto`, mặc định active): `1→1×1`, `2→1×2`, `3–4→2×2`, `5–6→2×3`, `7–9→3×3`, `>9→3/4 cột`.
     - Sửa `PART_GridScrollViewer`: tắt scroll dọc khi `effectiveRows <= 3` để `UniformGrid` fill đều 100% viewport (không bị lệch nửa màn hình khi mở 1 máy portrait); bật scroll dọc + `MinHeight=260` khi `effectiveRows > 3`; ép `RemoteDisplayMode.Uniform` (`Stretch.Uniform`).
     - Nâng cấp Cell Header: chấm trạng thái live (`StatusBrush`), tên máy + IP, `NetworkHudText`, nút `⛶` (zoom sang Tab), `↻` (reconnect), `✕` (đóng), viền cam `#F97316` khi đang focus.
     - Nâng cấp `TabControl`: custom `TabItem.Header` có chấm trạng thái live, tiêu đề và nút `✕` đóng tab; giữ nguyên `UpdateRenderPauseStates()`.
     - Thêm Sidebar phải `PART_MachineSidebar` (`Width="310"`): hiển thị toàn bộ máy trong `ComputerProfileStore` + ad-hoc sessions, search (`PART_SidebarSearch`), lọc (`Tất cả | Đang remote | Chưa remote`), badge 4 trạng thái, nút `▶ Remote` / `■ Ngắt` / `↻ Thử lại`, click card để focus, và subscribe/unsubscribe `vm.PropertyChanged` sạch sẽ khi đóng session.
- **Kết quả build:** `dotnet build IPGS.RemoteControl.CcuUI/IPGS.RemoteControl.CcuUI.csproj -c Release` → **0 Warnings, 0 Errors** (Lưu ý: Debug build bị lock `apphost.exe` do tiến trình `IPGS.RemoteControl.CcuUI (10876)` đang chạy sẵn trên máy).
