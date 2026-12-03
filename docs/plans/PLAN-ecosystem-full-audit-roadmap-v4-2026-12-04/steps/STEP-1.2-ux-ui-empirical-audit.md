---
step: 1.2
plan: ../PLAN-MASTER.md
agent: ux-ui-reflection
status: done
completed_at: 2026-12-04 00:31
deps: []
---

# STEP 1.2 — Khảo sát thực nghiệm toàn bộ UI/UX (CcuUI, KztekComponentAvalonia, ZcuAgent, KeyGen)

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- `_workspace/CONTEXT-HINTS.md`
- `code-graph/CODE-GRAPH.md` và `.gemini/commands/kztek-brand-info.md`
- Quy chuẩn bắt buộc đối chiếu: Rule R9, Rule R14 (3 quy chuẩn UI/UX), GEMINI.md §20.2 (mức độ áp dụng `KztekComponentAvalonia`) & §20.4 (tách nhỏ `UserControl`)

## Nhiệm vụ
Thực hiện kiểm toán và phản biện thực nghiệm UI/UX trên toàn bộ **21 cửa sổ/view** của `IPGS.RemoteControl.CcuUI`, bộ **35+ controls/tokens** trong `KztekComponentAvalonia`, trải nghiệm người dùng phía máy đích `ZcuAgent` (headless/desktop notification/tray) và công cụ `KeyGen` (hiện mới là CLI). Đo lường tỷ lệ sử dụng thực tế `KztekComponentAvalonia` so với raw Avalonia controls, đánh giá mức độ tuân thủ Rule R14 và chỉ ra toàn bộ điểm nghẽn trải nghiệm vận hành.

## Definition of Done
- [x] Kiểm kê đầy đủ 21 file AXAML/code-behind trong `CcuUI/Views/` + `App.axaml`, lập bảng chấm điểm từng màn hình theo 4 trục phản biện UI/UX (Bố cục & Nhịp thị giác; Tỷ lệ dùng `KztekComponentAvalonia` vs ad-hoc styles; Tuân thủ Rule R14: căn giữa dọc `VerticalAlignment`/`VerticalContentAlignment`, phím tắt + tooltip cho thao tác lặp lại, cột `DataGrid` auto-size `*`; Cấu trúc tách nhỏ `UserControl` theo §20.4).
- [x] Kiểm chứng thực nghiệm 100% cây Visual/ControlTemplate/Styles và xuất 2 sơ đồ/biểu đồ trực quan chuẩn thương hiệu KZTEK (`.png`, không dùng LaTeX hay ASCII tree) xác thực rõ hiện trạng Window Sprawl và các lỗi render thực tế.
- [x] Đánh giá độc lập thư viện `KztekComponentAvalonia`: thống kê đầy đủ 38 modules (`7,794` dòng), chỉ ra 7 lỗi nội tại của thư viện (`KzButton.cs:59`, `KzComboBox.axaml`, `UseKztekTheme()`, thiếu `ThemeDictionaries`, nguy cơ `G008`, lệch `PlaceholderText`), và đề xuất danh sách 12 controls mới cần bổ sung cho ứng dụng điều khiển từ xa chuyên nghiệp.
- [x] Phân tích khoảng trống UX trên `ZcuAgent` (ảo giác `PrivacyMode` chỉ ghi log tại `ClientSession.cs:577`, thiếu 100% On-Screen Security Banner/Nút ngắt khẩn cấp, chat 1 chiều qua `notify-send`, thiếu Tray applet) và `KeyGen` (20 dòng CLI chỉ in khóa RSA XML, chưa ký được License, `LicenseWindow` bị bỏ rơi ngoài `App.axaml.cs`).
- [x] Điền đầy đủ `Đã làm`, `Artifact`, `Quyết định quan trọng`, `Handoff Payload` vào file step này.

## Đã làm
- Đo đạc định lượng 100% mã nguồn giao diện `IPGS.RemoteControl.CcuUI` (`2,227` dòng AXAML + `6,290` dòng C# = `8,517` dòng trên `App.axaml` và 21 Views/Windows) và toàn bộ `38` modules của `KztekComponentAvalonia` (`7,794` dòng).
- Lập ma trận kiểm kê & chấm điểm 4 trục phản biện (`R1`–`R4`) kèm vị trí `file:line` chính xác cho toàn bộ 21 Views/Windows: phát hiện `CcuUI` chỉ mới dùng **3/38** controls của `KztekComponentAvalonia` (**7.9%** độ phủ danh mục; `120` `Kz*` vs `87` raw controls = `58.0%`), bỏ phí `92.1%` thư viện (`KzSearchBox`, `KzPasswordTextBox`, `KzIPTextbox`, `KzCheckBox`, `KzToggleSwitch`, `KzTabControl`, `KzDataGrid`, `KzMessageBox`, `KzToastHost`, `KzSidebar`, `KzDeviceTree`, `KzKpiCard`, `KzEmptyState`...).
- Phát hiện 2 lỗi gãy giao diện diện rộng giữa `CcuUI` và `KztekComponentAvalonia`: (1) `KzButton.cs:59` không tự nạp class mặc định khi thiếu `Variant` & `KzSize`, kết hợp với `41` vị trí gán nhầm "Phantom CSS Classes" (`kz-primary`, `kz-outline`, `kz-danger`, `kz-success`) làm **35/81 nút (`43.2%`) bị mất sạch style** và làm liệt hiệu ứng đổi tab trên `ConnectionEntryWindow` / `MultiRemoteWindow`; (2) `KzComboBox.axaml` thiếu `PART_EditableTextBox` làm ô `PART_AppExec` (`IsEditable="True"` tại `KioskDeployWindow.axaml:225`) không thể gõ lệnh tay.
- Chỉ rõ các điểm nghẽn vận hành nghiêm trọng: phân mảnh **21 cửa sổ rời rạc** (Window Sprawl), **3 trình truyền file SFTP trùng lặp** (`FileManagerWindow` quên làm nút Download và gọi `sftp.DeleteDirectory` mâu thuẫn với cảnh báo `rm -rf` của `ConfirmDeleteDialog`; `RemoteCommandWindow` phình `893` dòng gộp 2 tab dùng `0% Kz*` và `ListBox` fix cứng chiều rộng cột vi phạm `R14.3`; `FileTransferWindow` dùng `0% Kz*`), **0 `HotKey`/`<KeyBinding>`** toàn ứng dụng (`R14.2`), thiếu Fullscreen `F11`, `2 DataGrid` lồng trong `ScrollViewer` ở `HealthMonitorWindow` làm vỡ UI Virtualization, `344` mã màu Hex cứng (`68` màu, bao gồm màu đỏ tươi cấm theo `kztek-brand-info`), trộn lẫn tiếng Anh–Việt (0% i18n), và hàng loạt thao tác xóa máy / xóa Cron / gỡ App / kết nối đồng loạt tất cả máy MultiRemote không qua xác nhận.
- Kiểm toán UX đầu cuối sang `ZcuAgent` và `KeyGen`: phơi bày lỗi ảo giác bảo mật `PrivacyMode` (`ClientSession.cs:574-579` chỉ ghi log mà không làm tối màn hình Kiosk thật), thiếu 100% On-Screen Security Banner / nút Ngắt khẩn cấp trên ZCU, chat 1 chiều qua `notify-send`, và `KeyGen` chỉ có 20 dòng in cặp khóa RSA XML (không tạo được License Key cho khách, `LicenseWindow` bị mồ côi khỏi `App.axaml.cs`).
- Xuất bản báo cáo kiểm toán chi tiết `_workspace/01_ux_reflection_empirical_audit.md` kèm 2 biểu đồ `.png` trực quan chuẩn bảng màu KZTEK (`#251C53` / `#F05922`) và biên dịch `.docx`/`.pdf` theo Rule R1.

## Artifact
- `_workspace/01_ux_reflection_empirical_audit.md` (+ `.docx` / `.pdf`) — Báo cáo kiểm toán & phản biện thực nghiệm UI/UX toàn hệ sinh thái v3.8.
- `_workspace/assets/fig_ux_01_window_sprawl_map.png` — Sơ đồ phân mảnh 21 cửa sổ rời rạc & nhánh mồ côi `LicenseWindow`.
- `_workspace/assets/fig_ux_02_design_system_audit.png` — Biểu đồ thống kê định lượng mức độ áp dụng `KztekComponentAvalonia` & tuân thủ Rule R14.

## Quyết định quan trọng
- **Quy hoạch lại toàn bộ 21 cửa sổ rời rạc về 1 Unified Workspace Shell ở v4.0:** Sử dụng `KzSidebar` + `KzDeviceTree` + `KzSessionTabControl` (hỗ trợ Pop-out đa màn hình) + Context Inspector Drawer; hợp nhất 3 cửa sổ truyền file chồng chéo thành 1 `SftpExplorerView` Dual-Pane duy nhất và tách nhỏ toàn bộ Window lớn (`RemoteCommand`, `ConnectionEntry`, `KioskDeploy`, `RemoteScreen`, `BulkAction`, `HealthMonitor`) thành các `UserControl` độc lập theo §20.4.
- **Ưu tiên vá 7 lỗi gốc trong `KztekComponentAvalonia` trước khi refactor màn hình `CcuUI`:** Đặc biệt là `KzButton.cs:59` (auto-default class), `KzComboBox.axaml` (`PART_EditableTextBox` cho `IsEditable`), `KztekThemeExtension.UseKztekTheme()` (tự nạp đủ 4 Selector Styles `KzDataGrid`/`KzTabControl`/`KzDateTimePicker`/`KzMenu`), và bổ sung `ThemeDictionaries` (`Light`/`Dark`) chuẩn Navy `#251C53` / Cam `#F05922` (tuyệt đối không dùng màu đỏ tươi FUTECH).
- **Bắt buộc khép kín UX an toàn phía `ZcuAgent` và `KeyGen`:** Loại bỏ ảo giác `PrivacyMode` (thực thi X11 Blackout Window thật hoặc khóa nút), bổ sung On-Screen Security Banner + nút Ngắt khẩn cấp + Chat 2 chiều trên ZCU, và nâng cấp `KeyGen` thành ứng dụng GUI **KeyGen License Studio** đồng bộ với luồng kích hoạt `LicenseWindow` khi khởi động `CcuUI`.

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: Đã kiểm kê định lượng 100% 21 Views + `App.axaml` (`2,227` dòng AXAML, `6,290` dòng CS, `120` `Kz*` vs `87` Raw controls, `35/81` `KzButton` rỗng style, `41` class ma `kz-primary`/`kz-outline`/`kz-danger`/`kz-success`, `344` mã Hex / `68` màu, `0` HotKey/KeyBinding) và toàn bộ `38` modules của `KztekComponentAvalonia` — Bước 2.1 (`ui-ux-designer`) và 2.2 (`tech-lead`) dùng trực tiếp số liệu tại `_workspace/01_ux_reflection_empirical_audit.md`, không cần quét đếm lại mã AXAML/CS.
- watch_out: (1) Tuyệt đối KHÔNG dùng màu đỏ tươi trong bảng màu thiết kế v4.0 (quy tắc cứng `kztek-brand-info` — phân biệt với FUTECH), cần thiết kế pattern nút Destructive (`Danger`) chuẩn Navy/Cam đậm kèm `KzDestructiveConfirmDialog`; (2) `KzButton.cs:59`, `KzComboBox.axaml` (thiếu `PART_EditableTextBox`) và `App.axaml` (thiếu 4 `StyleInclude` trong đó có `KzDataGrid.axaml`) đang có lỗi nội tại phải đưa vào backlog sửa thư viện trước tiên; (3) Tránh tái phạm `G008` (xén góc `NumericUpDown`), `G012` (Header/DataGrid trôi trong `ScrollViewer` như đang bị ở `HealthMonitorWindow`), `G018` (`ListBox` SFTP tự chế), `G020` (vệt đen 4 góc trên OSD/Video border), `G021` (`WithCulture="false"` cho JSON i18n); (4) `PrivacyMode` trên `ZcuAgent` (`ClientSession.cs:577`) hiện chỉ ghi log giả tạo — cực kỳ nguy hiểm về UX bảo mật.
- next_inputs: `_workspace/01_ux_reflection_empirical_audit.md` (Mục 2: Bảng 21 Views; Mục 3.2 & 3.3: 7 lỗi nội tại + 12 component mới cần thiết kế cho `KztekComponentAvalonia`; Mục 5: Đặc tả khoảng trống UX `ZcuAgent` Banner/Tray/Chat & `KeyGen License Studio`; Mục 6: Ma trận 12 Issues `UX-CRIT`/`UX-HIGH` và cấu trúc Unified Workspace Shell v4.0) kèm 2 sơ đồ tại `_workspace/assets/fig_ux_01_window_sprawl_map.png` và `_workspace/assets/fig_ux_02_design_system_audit.png`.

## Commit
- Hash: (Chờ Dispatcher commit nguyên tử sau khi hoàn tất 3 bước song song Phase 1: `1.1 ∥ 1.2 ∥ 1.3`)
- Đã push: Chưa (theo điều phối song song của Dispatcher)

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
