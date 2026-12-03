---
step: 2.1
plan: ../PLAN-MASTER.md
agent: ui-ux-designer
status: done
completed_at: 2026-12-04 00:56
deps: ["1.2", "1.3"]
---

# STEP 2.1 — Thiết kế kiến trúc UI/UX nâng cấp toàn diện cho từng loại ứng dụng

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- Handoff Payload từ Bước `1.2` (`ux-ui-reflection` — kết quả kiểm toán thực nghiệm 21 cửa sổ `CcuUI`, `KztekComponentAvalonia`, Rule R14, §20.2, §20.4)
- Handoff Payload từ Bước `1.3` (`product-manager` — danh mục tính năng mới & hệ sinh thái 6 nhóm ứng dụng)
- Skill bắt buộc áp dụng: `.gemini/commands/kztek-brand-info.md` (Navy `#251C53`, Cam `#F05922`)

## Nhiệm vụ
Thiết kế đặc tả kiến trúc UI/UX thế hệ mới v4.0 chi tiết cho từng loại ứng dụng trong hệ sinh thái: đại tu `CcuUI` từ 21 cửa sổ rời rạc sang mô hình **Unified Workspace Shell** (Sidebar + Tabbed Multi-Session + Split/Dockable Tool Panes), nâng cấp thư viện `KztekComponentAvalonia`, thiết kế UX phía máy đích (`ZcuAgent` / `WinAgent` Security Overlay Banner & System Tray), thiết kế giao diện **KeyGen License Studio GUI**, và thiết kế giao diện **Web HTML5 Zero-Install Viewer**.

## Definition of Done
- [x] Đặc tả hoàn chỉnh kiến trúc điều hướng (Information Architecture) và bố cục `CcuUI v4.0 Unified Workspace Shell`: quy hoạch toàn bộ 21 cửa sổ cũ về các phân khu hợp nhất + cấu trúc tách nhỏ thành các `UserControl` độc lập theo GEMINI.md §20.4.
- [x] Lập bảng ánh xạ 100% thành phần giao diện sang `KztekComponentAvalonia` (bao gồm đặc tả API/Props/Theme Tokens Light & Dark cho các `Kz*` control mới cần xây thêm vào thư viện).
- [x] Đảm bảo thiết kế thỏa mãn 100% **Rule R14**: quy tắc căn giữa dọc (`VerticalAlignment="Center"`, `VerticalContentAlignment="Center"`), bảng hệ thống phím tắt toàn cục & ngữ cảnh (Command Palette `Ctrl+K`, Session Tabs, Quick Actions + Tooltip), và quy chuẩn cột `DataGrid` co giãn `*`.
- [x] Đặc tả chi tiết màn hình và luồng UX cho: (a) `ZcuAgent` / `WinAgent` (Floating Security Banner báo đang có người điều khiển, nút Ngắt khẩn cấp, Tray Status & Pairing Dialog); (b) `KeyGen License Studio GUI` (Quản lý khóa gốc, Hồ sơ khách hàng, Sinh/Gia hạn/Thu hồi License, Xuất file `.lic` / QR); (c) `Web HTML5 Viewer` nhúng CMS.
- [x] Kết xuất các sơ đồ bố cục wireframe / user flow trực quan thành tệp ảnh `.png` sắc nét (Rule R15 — cấm dùng sơ đồ cây chữ ASCII hoặc Mermaid thô trong tài liệu).
- [x] Điền đầy đủ `Đã làm`, `Artifact`, `Handoff Payload` vào file step này.

## Đã làm
1. **Thiết lập Hệ thống Semantic Design Tokens song hành `Light` & `Dark` (`ThemeDictionaries`) chuẩn thương hiệu KZTEK (`kztek-brand-info`):**
   - Chuẩn hóa 16+ khóa `DynamicResource` lấy **Navy `#251C53`** và **Cam `#F05922`** làm trục nhận diện xuyên suốt; loại bỏ 100% mã màu Hex cứng (`344` vị trí cũ) và **cấm tuyệt đối màu đỏ tươi FUTECH** (sử dụng sắc Deep Terracotta `#B43E18` ở Light / `#EB6B40` ở Dark kết hợp `KzDestructiveConfirmDialog` cho nhóm hành động nguy hiểm).
   - Thiết lập quy tắc kỹ thuật bắt buộc trên tầng UI chống tái phạm `G008` (xén góc `NumericUpDown`/`ComboBox`), `G012` (cấm bọc `KzDataGrid` trong `ScrollViewer`), `G020` (1 lớp `Border` bo góc duy nhất cho khung Video/OSD) và `G021` (`WithCulture="false"` cho từ điển JSON song ngữ `vi-VN` / `en-US`).
2. **Thiết kế Kiến trúc Điều hướng 5 Phân vùng `CcuUI v4.0 Unified Workspace Shell` & Quy hoạch Toàn bộ 21 Cửa sổ Cũ sang 34 Modular `UserControl` (`< 250` dòng AXAML/file theo §20.4):**
   - Tổ chức lại toàn bộ ứng dụng vào 1 `MainWorkspaceWindow` gồm: `Top Global Command Header` (`48px`), `KzSidebar` 6 phân khu (`220px ↔ 60px`), `DeviceTreeExplorerView` 4 tầng (`Dự án → Tòa nhà → Hầm/Khu vực → Thiết bị`), `KzSessionTabControl` hỗ trợ Pop-out đa màn hình và `Context Inspector Drawer` (`340px`).
   - Hợp nhất 3 trình truyền file SFTP chồng chéo (`FileManagerWindow` thiếu nút Download, `RemoteCommandWindow` Tab 2 và `FileTransferWindow`) thành **duy nhất 1 `SftpExplorerTabView` Dual-Pane** có `KzTransferQueuePanel` (hỗ trợ Pause/Resume/Checksum SHA-256).
   - Bổ sung 3 module UX đột phá: `KzSecurityFingerprintDialog` chặn cứng lỗi lệch vân tay TLS/SSH (`SEC-01`, `SEC-04`), `DevicePortTunnelDrawerView` (1-Click Web Proxy vào thẳng Camera Dahua/Hikvision/Milesight/Tiandy & Controller E02-E32 sau ZCU) và `CanaryAppRolloutView` (`Canary 1 máy → 60s Deep Health Watchdog → Rolling Wave`).
3. **Đặc tả Đại tu Thư viện `KztekComponentAvalonia v2.0`:**
   - Đặc tả chi tiết giải pháp khắc phục triệt để **7 lỗi gốc nội tại** (`KZ-BUG-01` đến `KZ-BUG-07`, đặc biệt lỗi rỗng style `KzButton.cs:59`, thiếu `PART_EditableTextBox` ở `KzComboBox.axaml`, thiếu 4 `StyleInclude` trong `UseKztekTheme()`, thiếu `ThemeDictionaries` và lỗi `AcceptsReturn` treo chữ giữa ô).
   - Đặc tả đầy đủ hợp đồng API (`StyledProperty`, `ICommand`, `PseudoClasses`, States & A11y) cho **12 Controls chuyên dụng mới** (`KzWorkspaceShell`, `KzSessionTabControl`, `KzSplitPane`, `KzTerminalControl`, `KzBreadcrumbBar`, `KzFloatingOsdBar`, `KzCommandPalette`, `KzTransferQueuePanel`, `KzMetricSparklineCard`, `KzCronSchedulePicker`, `KzPropertyList`, `KzDestructiveConfirmDialog`).
4. **Bảo đảm Tuân thủ Tuyệt đối 100% Rule R14:**
   - **R14.1:** Chuẩn hóa ma trận căn giữa dọc 3 cấp chiều cao `Sm = 32px`, `Md = 36px`, `Lg = 42px` (`48px` cho cảm ứng Kiosk RV1126) và neo `Top` có kiểm soát cho ô đa dòng.
   - **R14.2:** Thiết lập bảng **30 Phím tắt Toàn cục & Ngữ cảnh** kèm cơ chế **`Host-Key Capture Toggle` (`Right-Ctrl` / `Ctrl+Alt+Break`)** giải quyết triệt để xung đột bàn phím giữa Host CCU và Target OS, cùng công thức `ToolTip.Tip` bắt buộc 100%.
   - **R14.3:** Quy hoạch cấu hình tỷ lệ cột co giãn `*` (`DataGrid Classes="kz-grid"`) cho toàn bộ **12 bảng dữ liệu** trên cả 6 nhóm ứng dụng.
5. **Đặc tả Chi tiết Màn hình & Luồng UX cho `Target-side UX`, `KeyGen License Studio GUI`, `Web HTML5 Portal` & `NOC Smart Wallboard`:**
   - Phía máy đích (`ZcuAgent` X11/Wayland, `ZcuAgent.Embedded` Kiosk DRM RV1126 `800×1280` & `WinAgent`): `Floating Security Banner` (ẩn/hiện nút Ngắt khẩn cấp theo Policy Kiosk vs Workstation), **True Privacy Curtain** có phản hồi xác nhận 2 chiều kèm **Dead-Man Switch `Fail-Open 15 giây`** tự mở khóa cảm ứng khi đứt mạng, hộp thoại `2-Way Floating Chat` độc lập (kèm `KzKeyboard` Telex) và lớp phủ `On-Screen Laser Pointer` tự mờ 3 giây.
   - `KeyGen License Studio GUI` (`IPGS.RemoteControl.LicenseStudio`): 4 phân khu (`MasterKeyVaultView`, `CustomerRegistryView`, `LicenseIssuerView`, `LicenseAuditLedgerView`) ký số `Ed25519`/`RSA-PSS`, Composite Fuzzy HWID, xuất `.kzlic` + QR Offline + Biên bản PDF và nối khép kín với cổng `LicenseActivationGateView` trên `CcuUI`.
   - `IPGS.RemoteControl.Web` & `NOC Smart Wallboard`: Ngăn kéo trượt `CMS Slide-Over Remote Drawer` nhúng 1-click vào Web iPGS/iLocker CMS và Tường giám sát `4/9/16/36` ô tốc độ khung hình thích ứng (`0.5–1 FPS` Thumbnail → `30 FPS` Event-Driven Spotlight viền Cam `#F05922`).

## Artifact
- `_workspace/02_uiux_designer_v4_blueprint.md` (+ `.docx`) — Bản đặc tả kiến trúc đại tu UI/UX & Design System v4.0 đầy đủ bảng biểu cho toàn bộ 6 nhóm ứng dụng (`93.4 KB`, `0` ký hiệu LaTeX, `0` cây ASCII/Mermaid thô).
- Bộ 4 sơ đồ Wireframe & Kiến trúc Giao diện độ phân giải cao (`1600×1100`) chuẩn thương hiệu KZTEK tại `docs/architecture/assets/`:
  - `docs/architecture/assets/fig_ui_01_ccu_unified_workspace_wireframe.png` — Wireframe bố cục 5 phân vùng `CcuUI v4.0 Unified Workspace Shell`.
  - `docs/architecture/assets/fig_ui_02_21_windows_consolidation_map.png` — Sơ đồ quy hoạch chuyển đổi 21 cửa sổ rời rạc sang hệ thống 34 Modular `UserControl` hợp nhất.
  - `docs/architecture/assets/fig_ui_03_target_ux_and_privacy_curtain.png` — Đặc tả trực quan `Target-side UX` (Floating Security Banner, True Privacy Curtain Fail-Open 15s, 2-Way Chat & Laser Pointer).
  - `docs/architecture/assets/fig_ui_04_keygen_studio_and_web_portal.png` — Wireframe `KeyGen License Studio GUI` 4 phân khu, `CMS Slide-Over Web Viewer` & `NOC Smart Wallboard`.

## Quyết định quan trọng
- **Chuẩn hóa sắc thái Destructive / Danger không vi phạm quy tắc thương hiệu KZTEK:** Tuyệt đối không sử dụng màu đỏ tươi (`#EF4444`/`#DC2626` thuộc nhận diện FUTECH); chuẩn hóa token `kz.brush.status.danger` bằng sắc **Deep Terracotta `#B43E18` (Light) / `#EB6B40` (Dark)** đi đôi với `KzDestructiveConfirmDialog` (tự động bắt gõ từ khóa xác nhận khi tác động ≥ 5 thiết bị).
- **Cơ chế `Host-Key Capture Toggle` (`Right-Ctrl` / `Ctrl+Alt+Break`) và Tiền tố Phiên `Ctrl+Alt+Shift+*`:** Phân tách dứt khoát ngữ cảnh bàn phím khi đang đặt tiêu điểm trong `RemoteViewportControl` để vừa truyền trọn vẹn tổ hợp phím nghiệp vụ sang máy đích, vừa giữ toàn quyền điều khiển thanh OSD/Toàn màn hình/Màn che riêng tư tại máy trạm CCU.
- **Thiết kế An toàn Sinh tử `Fail-Open 15s` & Xác nhận 2 Chiều cho `True Privacy Curtain`:** Nút che màn hình trên `CcuUI` chỉ chuyển sang trạng thái Đã che sau khi nhận gói `PrivacyCurtainAck` từ Agent máy đích; nếu đứt kết nối/mất nhịp tim 3s quá 15 giây, Agent tự động gỡ bỏ lớp phủ và mở lại cảm ứng để Kiosk không bao giờ bị treo biển bảo trì ngoài công trường.

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: Đã hoàn tất đặc tả chi tiết toàn bộ kiến trúc UI/UX v4.0 cho cả 6 nhóm ứng dụng tại `_workspace/02_uiux_designer_v4_blueprint.md` (quy hoạch 21 cửa sổ cũ → 34 Modular `UserControl` `< 250` dòng/file, vá 7 lỗi gốc + API 12 controls mới của `KztekComponentAvalonia v2.0`, Semantic Tokens `Light`/`Dark` 0 màu đỏ tươi, 30 phím tắt + `Host-Key Right-Ctrl`, 12 bảng `KzDataGrid` cột `*`, `Target-side UX` Fail-Open 15s, `KeyGen License Studio` 4 phân khu, `Web Slide-Over Viewer` & `NOC Smart Wallboard`) kèm 4 ảnh `.png` tại `docs/architecture/assets/fig_ui_01..04_*.png`. Bước 2.2 (`tech-lead`) và Bước 3.1 (`project-manager`) kế thừa trực tiếp, không thiết kế lại bố cục hay bảng ánh xạ component.
- watch_out: (1) Khi `Tech Lead` thiết kế `Protocol v2` ở Bước 2.2, bắt buộc bổ sung các bản tin hỗ trợ trực tiếp cho UX mới: `PrivacyCurtainReq` / `PrivacyCurtainAck(Active|Unsupported)` + `PrivacyHeartbeat` mỗi 3s (để Agent thực thi Dead-Man Switch `Fail-Open 15s`), gói tin `ChatMessage` 2 chiều có ACK, gói tọa độ `LaserPointerOverlay` nhẹ (tự mờ 3s), luồng `ThumbnailStream` (`0.5–1 FPS`) cho `NOC Wallboard` 16–36 ô, và kênh Multiplex cho `DevicePortTunnelDrawerView` + `SftpExplorerTabView` không phụ thuộc cổng SSH 22; (2) Tuyệt đối KHÔNG gọi `read_file` lên các tệp `.png` độ phân giải cao trong `docs/architecture/assets/` để tránh tràn bộ nhớ multimodal server — chỉ nhúng đường dẫn Markdown `assets/fig_ui_01..04_*.png` vào tài liệu chính thức `docs/architecture/02_Architecture_And_UIUX_Blueprint_v4.0.md`; (3) Tuân thủ nghiêm ngặt 0% màu đỏ tươi FUTECH và 0 ký hiệu LaTeX trong mọi bảng kiến trúc.
- next_inputs: `_workspace/02_uiux_designer_v4_blueprint.md` (Mục 1–8 đầy đủ bảng quy hoạch 34 `UserControl`, 7 bản vá + 12 control mới `KztekComponentAvalonia v2.0`, 30 phím tắt, 12 bảng `KzDataGrid`, luồng máy đích, `LicenseStudio`, `Web` & `NOC Wallboard` + 10 chỉ số Design Quality Gate) và 4 tệp ảnh sẵn sàng tại `docs/architecture/assets/fig_ui_01_ccu_unified_workspace_wireframe.png` đến `fig_ui_04_keygen_studio_and_web_portal.png`.

## Commit
- Hash: (Đang ghi nhận sau git commit Bước 2.1)
- Đã push: Chưa (commit cục bộ theo chỉ thị điều phối)

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
