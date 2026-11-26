# STEP 1.2 — Tech Lead Code Review & Build/Test Verification

**Agent:** Tech Lead (L3)  
**Trạng thái:** ✅ Hoàn thành  

## Phạm vi công việc
1. Review diff của `ConnectionEntryWindow` và `MultiRemoteWindow` (memory leak check: hủy đăng ký `PropertyChanged` khi `RemoveSession` / `CloseAllSessions`, thread-safety với `Dispatcher.UIThread`, không phá vỡ `UpdateRenderPauseStates`).
2. Kiểm tra Rule R14 (center vertical, hotkey `F11`/`Ctrl+B` có tooltip) & Rule R16 (tìm & chạy toàn bộ test liên quan `MultiRemote` / `CcuUI` + regression).
3. Chạy `dotnet build` và `dotnet test` xác nhận PASS 100%.

## Handoff Log
- **Ngày hoàn thành:** 2026-11-19
- **Người thực hiện:** Tech Lead (L3)
- **Kết quả review & các lỗi đã phát hiện + sửa trực tiếp:**
  1. **[High — Lifecycle / Crash fix] `MultiRemoteWindow.ReconnectSession` (`async void` race):** Bổ sung cờ `_isClosed` trên `MultiRemoteWindow`, `IsDisposed` / `IsReconnecting` trên `RemoteSessionItem`; kiểm tra lại `!_isClosed && !session.IsDisposed && _sessions.Contains(session)` sau `await DisconnectAsync()` và bọc `ConnectAsync` trong `try/catch` (tránh `InvalidOperationException` khi bấm `↻` liên tiếp hoặc `ObjectDisposedException` / rò rỉ kết nối khi đóng phiên/cửa sổ đúng lúc đang reconnect).
  2. **[High — UI/Theme & Rule R14] Lỗi `KzButton` `.kz-btn-primary` vs `.kz-primary` trên Toolbar/Sidebar tối & `TabItem` Light-theme text trên nền tối:** `KzSize="Sm"` khiến `KzButton.UpdateStyleClasses()` tự gắn `.kz-btn-primary` (`#251C53`), trùng màu nền `PART_TopToolbar` nên nút active và inactive giống hệt nhau; đồng thời `AppTheme.axaml` gán chữ `TabItem:selected` màu `#251C53` lên nền tối `#1C1838`. Đã bổ sung `<Window.Styles>` scoped trong `MultiRemoteWindow.axaml`:
     - Nút toolbar inactive (`#262052`, viền `#3F3585`) vs active `.kz-primary` (`kz.brush.cta` `#CC4A1C`), `PART_BtnCloseAll` nổi bật (`#2B1A2C` / `#FCA5A5`), `PART_RowsInput` / `PART_ColsInput` căn giữa (`Classes="grid-dim"`), cập nhật `PART_BtnFullscreen` `.kz-primary` trong `ToggleFullscreen()`, hỗ trợ nhấn `Enter` áp dụng lưới tùy chỉnh và giới hạn `ParseGridDimension` (`1..10`).
     - Bộ lọc sidebar `PART_FilterAll` / `PART_FilterActive` / `PART_FilterIdle` phân tách rõ inactive (`#111328`) vs active (`#2E2663`).
     - `TabItem` theme tối (`#1E1A3D` / selected `#31286B`, chữ sáng `#CBD5E1` / `White`).
     - Chuẩn hóa class `cell-btn` (`cell-zoom`, `cell-retry`, `cell-close`) và `sidebar-action` (`sidebar-btn-connect`, `sidebar-btn-retry`, `sidebar-btn-stop`) với `HorizontalContentAlignment="Center"`, `VerticalContentAlignment="Center"` (Rule R14), hover theme tối đúng màu, bổ sung `ToolTip.Tip` cho input/nút còn thiếu, và `VerticalAlignment="Center"` cho pill `SSH`/`Remote` trong `ConnectionEntryWindow.axaml`.
  3. **[Medium — Tab Selection Sync] `RefreshLayout()` ghi đè `_focusedSession`:** Bổ sung `_suppressTabSelectionChanged` khi clear/rebuild `PART_TabControl.Items` (cùng với dọn `item.Header = null; item.Content = null;`) để Avalonia `TabControl` không tự chọn tab 0 và ghi đè `_focusedSession` khi thêm/xóa session ở Tab mode; đồng thời ẩn `ZoomButton` (`⛶`) khi đang ở Tab mode.
  4. **[Medium — Thread-Safety & Matching] Coalesce `RefreshSidebar()` + strict `(Host, Port)`:** Thêm `ScheduleSidebarRefresh()` dùng `Interlocked.CompareExchange(ref _sidebarRefreshQueued, 1, 0)` + guard `_isClosed` (gom 4 `PropertyChanged` từ `OnStateChanged` thành 1 lần rebuild UI thread-safe, không chạy sau khi cửa sổ đóng); sửa matching sidebar chỉ khớp đúng `(Host, Port)` tránh nhận nhầm 2 máy khác port trên cùng host; gộp `AddSessions` build layout/sidebar 1 lần; siết `OnWindowKeyDown` kiểm tra chính xác `KeyModifiers.None` (`F11`/`Esc`) và `KeyModifiers.Control` (`Ctrl+B`).
  5. **[Xác nhận các điểm đạt của STEP 1.1]:**
     - `ConnectionEntryWindow.OnMultiRemoteClick`: đã bỏ fallback `AgentReachable == true`, hiển thị `KzMessageBox` warning và không mở `MultiRemoteWindow` khi `targets.Count == 0`.
     - `MultiRemoteWindow`: đã hủy đăng ký `vm.PropertyChanged` trước `Dispose()` trong cả `RemoveSession` và `CloseAllSessions`; `PART_GridScrollViewer` tắt scroll dọc khi `effectiveRows <= 3` để `UniformGrid` stretch đều 100% viewport; `RemoteDisplayMode.Uniform` đồng bộ hoàn toàn với `RemoteScreenControl` (`ImageStretch = Stretch.Uniform` + `MapToZcuCoords`); `UpdateRenderPauseStates()` giữ nguyên pause tab ẩn.
- **Rule R16 & Kiểm thử (`IPGS.RemoteControl.Tests`, `-c Release`):**
  - Không có test `MultiRemote` sẵn trước đó trong cụm `C09-CcuUI` (chỉ có `RemoteScreenInteractionTests` 13 cases và `SessionRecorderTests` 5 cases).
  - Đã tách helper `internal static` thuần logic (`ConnectionEntryWindow.SelectMultiRemoteTargets`, `MultiRemoteWindow.ComputeAutoGrid`, `ComputeGridDimensions`, `ParseGridDimension`, `MatchesSidebarFilter`) và bổ sung `IPGS.RemoteControl.Tests/MultiRemoteTests.cs` (**8 hàm / 41 cases**, `[Trait("Cluster", "C09-CcuUI")]`), đồng bộ `docs/testing/TEST-CATALOG.md`.
  - **`dotnet build IPGS.RemoteControl.CcuUI/IPGS.RemoteControl.CcuUI.csproj -c Release --no-incremental`:** **Succeeded — 0 errors, 0 warnings** trên `CcuClient` và `CcuUI` (5 warnings pre-existing từ `KztekComponentAvalonia`). *(Debug build của `CcuUI` không ghi đè được `apphost.exe` do tiến trình `IPGS.RemoteControl.CcuUI.exe` PID `10876` đang mở sẵn trên máy).*
  - **`dotnet build IPGS.RemoteControl.sln -c Release`:** **Succeeded — 0 errors** (2 warnings `SYSLIB0057` pre-existing từ `TlsCertificateProvider.cs` trong `Tests`).
  - **`C09-CcuUI` (`--filter "Cluster=C09-CcuUI"`):** **59/59 Passed, 0 Failed, 0 Skipped** (`3.16s`).
  - **Regression (`--filter "Status!=KnownDefect"`):** **953 Passed, 0 Failed, 36 Skipped** (`C13-E2E` máy thật chưa cấu hình), **989 Total** (`12s`).
  - **`KnownDefect` (`--filter "Status=KnownDefect"`):** **28 Total** (23 Failed đúng defect mở, 5 Passed). Tổng toàn assembly: **1.017 tests**.
- **Handoff Payload cho STEP 1.3 (UX-UI Reflection / QA / CODE-GRAPH):**
  - **do_not_redo:** Không sửa lại selection guard (`SelectMultiRemoteTargets`), Auto-Grid/scroll logic (`ComputeGridDimensions`), lifecycle unsubscribe/reconnect guard hay dark styles Toolbar/Sidebar/TabItem đã review & verify ở STEP 1.2.
  - **watch_out:** Kiểm tra thực tế bằng Avalonia GUI / headless trên `MultiRemoteWindow` khi chạy app (`IPGS.RemoteControl.CcuUI.exe` PID `10876` đang chạy bản build cũ trước sửa — cần tắt PID `10876` nếu muốn build/chạy bản `Debug` mới, hoặc chạy bản `Release` từ `IPGS.RemoteControl.CcuUI/bin/Release/net8.0/`).
  - **next_inputs:** Thực thi `STEP-1.3-ux-qa-and-docs.md` (UX-UI Reflection + QA verify kịch bản UI + cập nhật `code-graph/CODE-GRAPH.md` & `.docx` + chốt `PLAN-MASTER.md`).
