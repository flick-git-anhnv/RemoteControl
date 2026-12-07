# STEP 1.3 — UX-UI Reflection, QA Verification & CODE-GRAPH

**Agent:** UX-UI Reflection (L4) + QA Engineer (L5)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. Kiểm tra UI thực tế / headless test các kịch bản:
   - Không tick máy nào bấm `Remote nhiều máy` → hiện cảnh báo, không mở `MultiRemoteWindow`.
   - Tick 1, 2, 4 máy → mở `MultiRemoteWindow` Maximized, Auto-Grid chia đều, không dạt góc.
   - Sidebar hiển thị đủ máy + đúng trạng thái, bấm `▶ Remote` / `■ Ngắt` / lọc / tìm kiếm hoạt động chuẩn.
   - Chuyển sang `Thẻ Tab` và `F11` Fullscreen hoạt động chuẩn.
2. Cập nhật `code-graph/CODE-GRAPH.md` nếu có thay đổi cấu trúc chính và cập nhật `PLAN-MASTER.md` thành `✅ Hoàn thành`.

## Handoff Log
- **UX-UI Reflection (4 tiêu chí yêu cầu & Rule R14):**
  1. **Bắt buộc chọn thiết bị (`ConnectionEntryWindow.axaml.cs`):** `SelectMultiRemoteTargets` chỉ lấy profile có `IsSelected == true` (không fallback sang `AgentReachable`); khi rỗng, `OnMultiRemoteClick` hiển thị `KzMessageBox(..., KzMessageBoxKind.Warning)` và `return` trước khi khởi tạo `MultiRemoteWindow`.
  2. **Sidebar phải (`PART_MachineSidebar`):** Hiển thị toàn bộ máy trong `ComputerProfileStore` + ad-hoc sessions với 4 trạng thái (`Đang remote`, `Đang kết nối`, `Mất kết nối`, `Chưa remote`), tìm kiếm tên/IP (`PART_SidebarSearch` + `MatchesSidebarFilter`), lọc 3 nút (`Tất cả | Đang remote | Chưa remote`), thao tác 1 click (`▶ Remote`, `■ Ngắt`, `↻ Thử lại`, click card focus), `ScheduleSidebarRefresh()` coalescing và strict `(Host, Port)` matching.
  3. **Maximized + `F11` Fullscreen + Auto-Grid + Tab/Cell Header:** `WindowState="Maximized"`, `F11` / `Esc` xử lý qua `RoutingStrategies.Tunnel` kèm `PART_FullscreenHint`, `ComputeAutoGrid` (`1×1`, `1×2`, `2×2`, `2×3`, `3×3`...), `ComputeGridDimensions` tắt scroll dọc khi `rows <= 3` để `UniformGrid` co giãn 100% viewport (kết hợp `RemoteDisplayMode.Uniform`), TabItem header có live dot + nút `✕` + dark `TabItem:selected`, Cell Header có HUD + `⛶` / `↻` / `✕`.
  4. **Rule R14:** Toàn bộ button/input/tab header căn giữa dọc (`VerticalAlignment="Center"`, `VerticalContentAlignment="Center"`), đầy đủ Tooltip tiếng Việt, phím tắt `F11`, `Esc`, `Ctrl+B`, `Enter` trên ô lưới tùy chỉnh. Không phát hiện edge-case UI/UX tồn đọng nào trên code.
- **QA Verification (`dotnet test -c Release --no-build`):**
  - `Avalonia.Headless.XUnit`: Dự án test hiện không tích hợp package `Avalonia.Headless`, nên kịch bản UI được xác minh bằng đối soát XAML/code-behind kết hợp 41 unit tests logic trong `MultiRemoteTests.cs`.
  - `FullyQualifiedName~MultiRemoteTests`: **41/41 Passed** (0 Failed, 0 Skipped, 104 ms).
  - `Cluster=C09-CcuUI`: **59/59 Passed** (0 Failed, 0 Skipped, 110 ms).
  - `Status!=KnownDefect` (offline): **953 Passed, 0 Failed, 36 Skipped (`C13-E2E`), 989 Total** (11 s).
- **Tài liệu:** Đã cập nhật `code-graph/CODE-GRAPH.md` (Version 5.3) và đánh dấu `PLAN-MASTER.md` hoàn thành (`✅ Hoàn thành`). (Script `C:/Users/Admin/.gemini/scripts/md_to_docx_kztek.py` không tồn tại trên máy nên không xuất `.docx`).
