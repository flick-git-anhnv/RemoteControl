---
step: 3.2
plan: ../PLAN-MASTER.md
agent: engineering-manager
status: done
completed_at: 2026-12-04 08:15
deps: ["3.1"]
---

# STEP 3.2 — Thẩm định nguồn lực, quản trị rủi ro, chiến lược Zero-Regression & Quality Gates

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- Handoff Payload từ Bước `3.1` (`project-manager`)
- Bộ tài liệu `01_Full_System_Audit_Report_v3.8.md`, `02_Architecture_And_UIUX_Blueprint_v4.0.md`, `03_Master_Execution_Roadmap_v4.0.md`

## Nhiệm vụ
Thực hiện phản biện và thẩm định cấp Quản lý Kỹ thuật (Two-Eyes Principle) đối với toàn bộ Master Execution Roadmap v4.0: cân đối phân bổ nhân sự theo từng chuyên môn (.NET Avalonia UI, Linux Embedded C/PInvoke, Network/Security, Web/Backend), thiết lập chiến lược chuyển đổi không gây gián đoạn các thiết bị ZCU đang chạy ngoài hiện trường (Zero-Regression Migration), quản trị rủi ro kỹ thuật và áp đặt các cổng chất lượng bắt buộc (Quality Gates).

## Definition of Done
- [x] Rà soát tính khả thi về ước lượng effort, thứ tự ưu tiên và đường găng (Critical Path) trong `03_Master_Execution_Roadmap_v4.0.md`; hiệu chỉnh trực tiếp nếu có xung đột tài nguyên hoặc thiếu bước chuyển tiếp.
- [x] Bổ sung vào `03_Master_Execution_Roadmap_v4.0.md` chương **Phân bổ Nguồn lực, Quản trị Rủi ro Kỹ thuật & Chiến lược Di chuyển An toàn**:
  - Phương án tương thích ngược giữa `CcuUI v4.0` và hàng loạt `ZcuAgent v3.x` đã cài đặt tại các bãi xe/tủ iLocker thực tế.
  - Chiến lược kiểm thử tự động mở rộng từ 117 unit tests hiện tại sang Avalonia Headless UI Tests, Protocol Fuzzing Tests, Hardware-in-the-loop Tests (Rockchip RV1126/RV1126B + Ubuntu x64 + Windows).
  - Bảng Rủi ro Kỹ thuật & Biện pháp giảm thiểu (Risk Register) + Hệ thống Quality Gates (`verify-pr`, `security-audit-stride`, `UX-UI Reflection`, `Document Quality Gate` 17 tài liệu SDLC R13/R15).
- [x] Ghi nhận biên bản thẩm định của Engineering Manager và điền đầy đủ `Đã làm`, `Artifact`, `Handoff Payload` vào file step này để trình CTO phê duyệt.

## Đã làm
1. **Thiết kế & Kết xuất Sơ đồ Quản trị Kỹ thuật `fig_plan_03_em_governance_canary_and_gates.png` (`1550×1000`, `221.0 KB`, chuẩn bảng màu KZTEK Navy `#251C53` / Cam `#F05922` / Deep Terracotta `#B43E18`, `0%` mã màu đỏ tươi):** Trực quan hóa đồng bộ ma trận phân bổ `3.0 FTE` cố định (`360 MD` qua 4 Waves), luồng chuyển đổi hiện trường `Dual-Protocol KZV2 ↔ v3.8` + `4-Stage Canary Wave 60s`, 4 cụm phòng Lab phần cứng `HIL` và đường ống 5 Cổng chất lượng bắt buộc `G1..G5`.
2. **Thẩm định Độc lập (`Two-Eyes Principle`) & Ghi nối Chương 8 vào `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` (nâng tổng quy mô lên `201.4 KB`, `725` dòng, dừng gọn ở hết Chương 8 để Bước 3.3 CTO nối tiếp Chương 9):**
   - **Mục 8.1 — Định biên Đội hình Kỹ thuật & Ma trận Phân bổ Nguồn lực (`3.0–3.5 FTE` qua 12 Sprints = `360 MD`):** Khóa cứng định biên trực chiến `3.0 FTE` (`Tech Lead/Security 0.5 FTE = 60 MD`, `Senior Linux/Systems/Embedded 0.8 FTE = 96 MD`, `Senior Avalonia UI/UX 0.7 FTE = 84 MD`, `Fullstack SDK/Crypto/Cloud/Web 0.5 FTE = 60 MD`, `QA Automation/HIL/DevOps 0.5 FTE = 60 MD`) khớp chính xác `30 MD / Sprint × 12 Sprints = 360 MD` (`90 MD / Wave`), kèm quỹ đàn hồi `+0.5 FTE Burst Support` cuối mỗi Wave và cơ chế bọc lót chéo `Bus-Factor ≥ 2`.
   - **Mục 8.2 — Chiến lược Chuyển đổi Hiện trường Không Gián đoạn (`Zero-Regression Field Migration Strategy`):** Thiết lập cơ chế đàm phán tự động `KZV2 ↔ ProtocolV1Adapter` trên cổng `17600` (điều khiển mượt hàng trăm trạm `ZcuAgent v3.8` đang chạy mà không ép nâng cấp đồng loạt), di trú một chiều có sao lưu `profiles.v38.bak` + nâng cấp kho khóa `SecretProtector v2`, cấp phát trước `.kzlic` + QR Offline khi xóa `"ANHNV"`, và quy trình triển khai cuốn chiếu 4 chặng (`1 trạm Canary → 5% → 25% → 100%`) kèm `60s Local Watchdog` tự phục hồi `< 5s`.
   - **Mục 8.3 — Phòng Lab Phần cứng Thực nghiệm (`Hardware-in-the-Loop Lab`) & Tháp Kiểm thử 4 Tầng (`117 → ≥ 340` ca, thiết kế `370` ca):** Quy hoạch 4 cụm phần cứng thật (`HIL-01` Rockchip RV1126/RV1126B màn cảm ứng dọc `800×1280` DRM `/dev/dri/card0` + `RGA/MPP` + `mtu 1400`; `HIL-02` ZCU Ubuntu 22.04 X11 Headless/xrdp + 24.04 Wayland gắn thật 4 hãng Camera Dahua/Hikvision/Milesight/Tiandy cổng `10676` & bộ điều khiển `E02-E32`; `HIL-03` Windows 10/11 Session 0/UAC/IddCx; `HIL-04` Router `tc netem` giả lập 4G/CGNAT & ngắt cáp vật lý).
   - **Mục 8.4 — Danh mục Quản trị Rủi ro Kỹ thuật & Vận hành (`RISK-01` → `RISK-12`):** Lượng hóa xác suất, mức độ tác động, dấu hiệu cảnh báo sớm và phương án giảm thiểu/dự phòng cho 12 rủi ro trọng yếu từ tầng phần cứng nhúng tới tiến độ đồng bộ tài liệu.
   - **Mục 8.5 & 8.6 — Hệ thống 5 Cổng Chất lượng Bắt buộc (`G1..G5`), Lộ trình Đồng bộ 17 Tài liệu SDLC (`01_VS` → `17_Admin_Guide`, Rule R13 & R15) & Phán quyết Thẩm định EM:** Trao quyền phủ quyết (`VETO`) tự động cho `G1` (`/verify-pr` + `≥ 340` tests + R14 lint), `G2` (`OWASP/STRIDE`), `G3` (`UX-UI Reflection` thực nghiệm), `G4` (`HIL RV1126 72h VmRSS ≤ 55 MB` & `Fail-Open ≤ 15.5s`), `G5` (`17 SDLC Docs` tách Manual Kiosk dọc/ngang & guide chi tiết 4 hãng Camera + *Recipient Persona Test*), và ban hành phán quyết **`APPROVED`** trình CTO.
3. **Kiểm chứng Chuẩn Rule R1 & R15 và Xuất bản `.docx`:** Script Python xác nhận `03_Master_Execution_Roadmap_v4.0.md` giữ tuyệt đối `0` ký tự đô la/LaTeX, `0` khối `mermaid`, `0` cây chữ ASCII, `0` mã màu đỏ tươi; xuất bản thành công `.docx` cho cả 3 tệp (`03_Master_Execution_Roadmap_v4.0.md`, `STEP-3.2`, `PLAN-MASTER.md`).

## Artifact
- `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` (+ `.docx`) — Đã ghi nối hoàn chỉnh **Chương 8 (`Engineering Management Governance`)** vào sau Chương 7 (`201.4 KB`, `725` dòng, sẵn sàng để Bước 3.3 CTO nối tiếp Chương 9).
- `docs/architecture/assets/fig_plan_03_em_governance_canary_and_gates.png` (`1550×1000`, `221.0 KB`) — Sơ đồ quản trị phân bổ nguồn lực `360 MD`, di chuyển `Zero-Regression Canary 60s`, phòng Lab `HIL` và 5 cổng chất lượng `G1..G5`.

## Quyết định quan trọng
- **Chốt Mô hình Nhân sự Tinh gọn `3.0 FTE` Cốt lõi + `0.5 FTE` Quỹ Đàn hồi Cuối Wave:** Đảm bảo tốc độ tiêu chuẩn `30 Man-days (60 SP) / Sprint` khớp chính xác `360 Man-days` mà không gây lãng phí nhân lực nhàn rỗi, đồng thời áp dụng cơ chế bọc lót chéo `Primary + Shadow Reviewer` (`Bus-Factor ≥ 2`) cho các mảng khó (`Rockchip DRM/MPP`, `Windows Session 0/DXGI`, `KztekComponent v2.0`).
- **Áp đặt Kỷ luật Chuyển đổi Không Gián đoạn (`Zero-Regression` + `4-Stage Canary Wave`):** Bắt buộc giữ song hành `ProtocolV1Adapter` xuyên suốt vòng đời v4.x để `CcuUI v4.0` điều khiển mượt mọi trạm `ZcuAgent v3.8` cũ ngoài công trường, kết hợp quy trình cuốn chiếu `1 trạm → 5% → 25% → 100%` có `CanaryWatchdogRunner 60s` tự quay lui độc lập kể cả khi mất mạng.
- **Khóa Cứng 5 Cổng Chất lượng (`G1..G5`) & Lộ trình 17 Tài liệu SDLC theo Từng Wave:** Chặn đứng rủi ro nợ tài liệu cuối dự án bằng cách rải lịch cập nhật bộ `01_VS → 17_Admin_Guide` vào từng mốc đóng Wave (`v3.9-Hardened`, `v4.0-Core`, `v4.1-MultiOS`, `v4.2-CloudWeb`), tách riêng User Manual Kiosk dọc/ngang và hướng dẫn cấu hình 4 hãng Camera thực tế theo đúng Rule R15.

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: Đã hoàn thiện trọn vẹn **Chương 1 đến hết Chương 8** (`201.4 KB`, `725` dòng) trong `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` cùng 3 sơ đồ trực quan `.png` (`fig_plan_01`, `fig_plan_02`, `fig_plan_03`). Bước 3.3 (`cto`) KHÔNG viết lại Chương 1–8 mà **đọc đoạn mở đầu Chương 1 + Mục 8.6 (Phán quyết thẩm định của EM) rồi ghi nối tiếp (`Append=True`) Chương 9 (Phê duyệt Chiến lược Công nghệ, Định hướng Thương mại hóa / ROI & Executive Sign-off của CTO)** để khép lại hoàn chỉnh tài liệu `03_Master_Execution_Roadmap_v4.0.md`.
- watch_out: (1) Giữ đồng bộ tuyệt đối các con số định lượng đã khóa xuyên suốt Chương 1–8: **`4 Waves / 12 Sprints (24 tuần)`**, **`10 dự án .NET LTS`**, **`120 WBS Tasks`**, **`360 Man-days (720 Story Points)`**, đội hình **`3.0–3.5 FTE` (`30 MD / Sprint`)**, 4 mốc phát hành **`v3.9-Hardened` (cuối S3)**, **`v4.0-Core` (cuối S6)**, **`v4.1-MultiOS` (cuối S9)**, **`v4.2-CloudWeb` (cuối S12)**, đóng kín **`14/14` lỗ hổng `SEC-01..14`**, nâng bộ kiểm thử từ `117` lên **`≥ 340` ca** (thiết kế `370` ca), **5 Cổng chất lượng `G1..G5`** và **17 tài liệu SDLC `01_VS → 17_Admin_Guide`**; (2) Tuyệt đối KHÔNG gọi `read_file` lên bất kỳ tệp `.png` nào; (3) Tuân thủ nghiêm ngặt Rule R15 khi ghi nối Chương 9: `0%` ký tự đô la/LaTeX (tiền tệ ghi rõ `USD` hoặc `VNĐ`, tuyệt đối không gõ ký tự đô la), `0%` khối `mermaid`, `0%` cây chữ ASCII, `0%` mã màu đỏ tươi (chỉ dùng Navy `#251C53`, Cam `#F05922`, Deep Terracotta `#B43E18` / `#EB6B40`).
- next_inputs: `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` (Mục 1.1–1.5: Tổng quan lộ trình & phân bổ 360 MD; Chương 8 / Mục 8.6: Biên bản thẩm định `APPROVED` của Engineering Manager), `docs/architecture/01_Full_System_Audit_Report_v3.8.md` (điểm xuất phát v3.8 `5.0/10` & 14 lỗ hổng bảo mật) và `docs/architecture/02_Architecture_And_UIUX_Blueprint_v4.0.md` (Mục 3.6: 12 chỉ số `Quality Gate` & định vị 4 gói cước thương mại `Lite / Standard / Enterprise / OEM`).

## Commit
- Hash: Ghi nhận trong commit cục bộ ngay khi hoàn tất Bước 3.2
- Đã push: Chưa (chỉ commit cục bộ theo chỉ thị điều phối)

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
