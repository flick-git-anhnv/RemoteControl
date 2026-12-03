---
step: 1.3
plan: ../PLAN-MASTER.md
agent: product-manager
status: done
completed_at: 2026-12-04 00:26
deps: []
---

# STEP 1.3 — Phân tích sản phẩm, đối sánh chuẩn thương mại & xác lập hệ sinh thái mở rộng v4.0

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- `_workspace/CONTEXT-HINTS.md`
- `code-graph/CODE-GRAPH.md` và bối cảnh các dòng sản phẩm thực địa của KZTEK (iPGS, iLocker, Access Control, Kiosk Rockchip RV1126/RV1126B, Trạm thu phí/Bãi xe phân tán)

## Nhiệm vụ
Đánh giá toàn diện danh mục tính năng hiện có của hệ thống Remote Control dưới góc độ Sản phẩm & Nghiệp vụ vận hành thực tế của KZTEK; đối sánh (benchmark) trực tiếp với các nền tảng điều khiển & quản trị thiết bị hàng đầu (RustDesk, MeshCentral, AnyDesk, TeamViewer Tensor). Xác lập bức tranh **Ưu/Nhược điểm sản phẩm** và đề xuất các nhóm ứng dụng mở rộng cùng các tính năng đột phá giá trị cao mà hệ thống hiện tại chưa có.

## Definition of Done
- [x] Lập ma trận đối sánh tính năng (Feature Parity & Competitive Matrix) giữa KZTEK Remote Control v3.8 với RustDesk / MeshCentral / AnyDesk / TeamViewer Tensor trên các nhóm: Remote Desktop, File Transfer, Terminal/Fleet Ops, NAT Traversal, Multi-OS/Embedded Support, Security/Compliance & Licensing.
- [x] Phân tích sâu nhu cầu đặc thù thực địa của KZTEK: hỗ trợ từ xa các bo mạch nhúng Linux ARM64 (Rockchip RV1126/RV1126B chạy Avalonia DRM/KMS không có X11), máy tính làn xe Windows, giám sát hàng trăm thiết bị qua mạng 4G/CGNAT không IP tĩnh, tích hợp nhúng trình xem trực tiếp trên nền Web CMS (Zero-Install).
- [x] Định hình rõ đặc tả sản phẩm cho **6 nhóm ứng dụng** (bao gồm nâng cấp `KeyGen License Studio` thương mại hóa và danh mục các ứng dụng/tính năng đột phá mới: Relay Server, Linux ARM64 DRM/Wayland Agent, Windows Agent, Web HTML5 Viewer, Multi-Viewer Co-browsing & Screen Annotation, RBAC Audit Vault, Smart Self-Healing Playbooks).
- [x] Phân tầng giá trị kinh doanh & mức độ cấp thiết (Must-have / Should-have / Differentiator) để chuyển giao cho `UI/UX Designer` (Bước 2.1) và `Tech Lead` (Bước 2.2).
- [x] Điền đầy đủ `Đã làm`, `Artifact`, `Handoff Payload` vào file step này.

## Đã làm
1. **Kiểm kê thực chứng 100% tính năng & đánh giá Ưu/Nhược điểm nghiệp vụ của 5 phân hệ hiện hữu (`CcuUI`, `ZcuAgent`, `CcuClient`, `KztekComponentAvalonia`, `KeyGen`/`LicenseManagerService` + `Tests`):**
   - Phát hiện **4 điểm mù sản phẩm/vận hành nghiêm trọng** trực tiếp từ mã nguồn đối chiếu tài liệu hướng dẫn:
     - **Ảo giác Riêng tư (`PrivacyMode` stub):** Nút `🕶️ Privacy` trên `CcuUI` bật sáng xanh và tài liệu hướng dẫn (mục 5.1.6) ghi màn hình ZCU bị che tối, nhưng thực tế `ClientSession.cs` (dòng 574–579) chỉ ghi log hệ thống, để lộ 100% thao tác gõ mật khẩu trước mặt khách hàng.
     - **0% hiệu lực Bản quyền & Backdoor cứng:** `App.axaml.cs` vào thẳng `ConnectionEntryWindow` không gọi `LicenseManagerService.ValidateAndLoadLicense()`; `LicenseWindow` không có lối mở trên giao diện; tồn tại khóa vạn năng `"ANHNV"`; `KeyGen` chỉ in cặp khóa RSA XML thô (không ký/cấp mã khách hàng); `HardwareId` lấy MAC đầu tiên dễ gãy khi bật/tắt VPN.
     - **Lỗ hổng kiểm tra 3 giây khi cập nhật hàng loạt (`sleep 3`):** `RemoteAppUpdateService` kết luận thành công chỉ sau 3 giây khởi động service, bỏ lọt hoàn toàn trường hợp ứng dụng Kiosk crash ở giây thứ 5–45 (DB migration, khởi tạo VPU/DRM) gây sập dây chuyền nhiều làn xe.
     - **Bẫy nghẽn mạng & trải nghiệm phân mảnh trên `CcuUI`:** Bấm `MultiRemoteWindow` nạp đồng loạt tất cả hồ sơ máy trong kho không giới hạn; xóa máy không có hộp thoại xác nhận; Chat 1 chiều qua `notify-send` bị chính tính năng tắt thông báo của `KioskDeploy` vô hiệu hóa; 21 cửa sổ popup rời rạc thiếu cây phân cấp `Dự án → Tòa nhà → Làn xe`.
2. **Đối sánh cạnh tranh chuyên sâu 10 trục** giữa **KZTEK Remote Control (v3.8 & mục tiêu v4.0)** với **RustDesk Pro**, **MeshCentral**, **AnyDesk Enterprise** và **TeamViewer Tensor**, chứng minh không có giải pháp thương mại/mã mở nào giải quyết trọn vẹn bài toán bo mạch nhúng ARM64 Rockchip RV1126/RV1126B chạy Avalonia DRM/KMS không X11 kết hợp quy trình chuyên ngành bãi xe iPGS / tủ đồ iLocker.
3. **Khai phá & đặc tả giá trị kinh doanh (ROI) cho 5 Phân hệ Mới + 6 Nhóm Tính năng Đột phá Thực địa KZTEK:**
   - **5 phân hệ mở rộng:** `ZcuAgent.Embedded` (Linux ARM64 DRM/KMS `/dev/dri/card0` + `uinput` & Wayland PipeWire), `WinAgent` (Windows Service Session 0 + DXGI xuyên UAC/Winlogon), `IPGS.RemoteControl.Server` (Outbound TLS Relay vượt NAT/4G + Danh bạ phân cấp + RBAC vé phiên ngắn hạn không lộ mật khẩu gốc), `IPGS.RemoteControl.Web` (HTML5 Zero-Install Viewer nhúng 1-click vào KZTEK Web CMS), `KeyGen License Studio` GUI & `LicenseEngine v2` (Ed25519/RSA-PSS, Composite Fuzzy HWID, 4 gói cước thương mại).
   - **6 nhóm tính năng đột phá hiện trường:** 1-Click TCP Port Tunneling / Local Web Proxy vào thẳng Camera IP Dahua/Hikvision/Milesight/Tiandy & Controller nội bộ sau ZCU; Canary Staged Rollout & 60s Self-Healing Watchdog; Multi-Technician Co-browsing + On-Screen Laser Pointer + NOC Smart Wallboard; Immutable Audit Vault & Mandatory Session Video Recording; Smart Telemetry Alerting & Self-Healing Playbooks; True Privacy Curtain (Fail-Open khi đứt mạng) + Headless Virtual Display + Rich Image Clipboard + Kênh quản trị hợp nhất không phụ thuộc cổng SSH 22.
4. **Thiết lập Ma trận Ưu tiên MoSCoW (`M-01..M-06`, `S-01..S-04`, `D-01..D-02`), Mô hình 4 gói cước thương mại (`Starter`, `Professional`, `Enterprise/NOC`, `KZTEK Internal`) và 8 chỉ số KPI nghiệm thu v4.0.**

## Artifact
- `_workspace/01_pm_product_benchmark_expansion.md` (+ bản xuất `.docx`)

## Quyết định quan trọng
- **Định vị sản phẩm v4.0:** Chuyển đổi từ "Công cụ điều khiển Linux X11 nội bộ mạng LAN" thành **"Nền tảng Điều khiển & Quản trị Đội Thiết bị Công nghiệp Hợp nhất (Unified Industrial Remote & Fleet Platform)"** mang thương hiệu thương mại độc lập của KZTEK, kết hợp ưu điểm kiến trúc Outbound Relay/Web/Router của *MeshCentral* và Multi-Codec/Input của *RustDesk* trên nền .NET + Avalonia 12 + `KztekComponentAvalonia`.
- **Thứ tự ưu tiên triển khai 4 chặng (Phased Value Delivery):**
  - *Phase A (Foundation P0):* Khóa lỗ hổng bản quyền (`LicenseStudio` + `LicenseEngine v2`), sửa ngay các tính năng nguy hiểm (`True Privacy Curtain`, Canary 60s Rollback, Confirm Delete, giới hạn luồng `MultiRemote`), đại tu `CcuUI` sang `Unified Workspace Shell` có cây phân cấp dự án và nâng cấp `Protocol v2` tương thích ngược.
  - *Phase B (Hardware & OS Coverage P0/P1):* Ra mắt `ZcuAgent.Embedded` (ARM64 RV1126/RV1126B DRM/KMS + Wayland), `WinAgent` (PC thu ngân Windows) và `1-Click Camera/Controller TCP Port Tunneling`.
  - *Phase C (Cloud & Compliance P1):* Triển khai `Relay & Rendezvous Server` vượt NAT/4G, phân quyền RBAC không lộ mật khẩu gốc, Multi-viewer Collaboration và Hộp đen Kiểm toán Bất biến (`Audit Vault`).
  - *Phase D (Ecosystem Differentiators P2):* Triển khai `Web HTML5 Zero-Install Portal` nhúng vào Web CMS iPGS/iLocker, Laser Pointer hướng dẫn tại chỗ, NOC Smart Wallboard và kịch bản tự chữa lành `Self-Healing Playbooks`.

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: Đã hoàn tất kiểm kê tính năng thực tế toàn bộ 5 project + `KeyGen`, đối sánh 10 trục với RustDesk Pro / MeshCentral / AnyDesk / TeamViewer Tensor, định hình chi tiết 6 nhóm ứng dụng v4.0, mô hình 4 gói cước thương mại (`Starter`/`Pro`/`Enterprise`/`Internal`) và bảng phân tầng ưu tiên MoSCoW trong `_workspace/01_pm_product_benchmark_expansion.md`.
- watch_out: (1) `PrivacyMode` hiện tại ở `ClientSession.cs:574` chỉ ghi log mà KHÔNG che màn hình thật — thiết kế v4.0 bắt buộc có **True Privacy Curtain** kèm cơ chế **Fail-Open tự mở lại sau 15s nếu đứt mạng** để không làm treo Kiosk; (2) `App.axaml.cs` hiện bỏ qua hoàn toàn kiểm tra license và `LicenseManagerService.cs` có backdoor `"ANHNV"` + `HardwareId` lấy MAC đầu tiên dễ gãy khi bật VPN; (3) `Chat` hiện dùng `notify-send` 1 chiều bị tắt bởi `KioskDeploy`, cần thiết kế **Chat nổi 2 chiều + Banner phiên** phía máy đích; (4) `MultiRemoteWindow` hiện mở stream tới TẤT CẢ máy trong kho cùng lúc và `RemoteAppUpdateService` chỉ `sleep 3` chưa bắt được lỗi crash sau khởi tạo; (5) Bo mạch iLocker RV1126/RV1126B chạy Avalonia DRM `/dev/dri/card0` không có X11 và `/dev/fb0` đen kịt (G007), cần kiến trúc DRM/KMS + `uinput` RAM ≤ 55 MB.
- next_inputs: Đọc `_workspace/01_pm_product_benchmark_expansion.md` (đặc biệt Mục 4, Mục 5 và Mục 6) để `UI/UX Designer` (Bước 2.1) thiết kế `Unified Workspace Shell`, `Target-side UX` (Privacy Curtain, Chat 2 chiều, Laser Pointer), `KeyGen License Studio GUI`, `NOC Wallboard` và `Web HTML5 Portal`; đồng thời để `Tech Lead` (Bước 2.2) thiết kế `Protocol v2` tương thích ngược, Stream Multiplexing (gồm 1-Click Camera TCP Tunnel & SSH-less Ops), `ZcuAgent.Embedded` (DRM/Wayland), `WinAgent` (Session 0/DXGI), `Relay Server` (RBAC + Audit Vault), `LicenseEngine v2` và `Canary 60s Watchdog Rollback`.

## Commit
- Hash: (chờ Dispatcher commit nguyên tử sau khi hoàn tất song song 1.1 ∥ 1.2 ∥ 1.3)
- Đã push: chưa (theo chỉ thị đồng bộ song song của Dispatcher)

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
