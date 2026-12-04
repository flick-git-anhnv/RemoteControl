---
task: ecosystem-full-audit-roadmap-v4
created: 2026-12-04
updated: 2026-12-04
status: done
workflow: WF-REVIEW-CRIT + WF-ARCH + WF-UI + WF-SPRINT
priority: P1
---

# PLAN MASTER: Phân Tích Toàn Diện Hiện Trạng & Lập Master Plan / Roadmap Phát Triển Hệ Sinh Thái Remote Control v4.0

> File này CHỈ chứa tổng quan + trạng thái. Chi tiết từng bước (mô tả đầy đủ, Handoff Log, artifact chi tiết) nằm ở `steps/STEP-[N.M]-[tên].md` tương ứng — xem cột "Step file" bên dưới.

## Mô tả
Thực hiện kiểm toán, đánh giá thực chứng toàn diện hiện trạng hệ thống Remote Control Tool hiện tại (kiến trúc, mã nguồn, giao thức, bảo mật OWASP/STRIDE, hiệu năng, tính năng và trải nghiệm UI/UX) để chỉ rõ **Ưu điểm / Nhược điểm** của từng phân hệ. Trên cơ sở đó, thiết kế kiến trúc thế hệ mới **v4.0** và lập **Bộ Master Execution Plan / Roadmap & Đặc tả Thực thi chi tiết** từ Tính năng → UI → UX → Kiến trúc cho toàn bộ **6 nhóm ứng dụng** trong hệ sinh thái (xuất bản chuẩn tài liệu KZTEK `.md` / `.docx` / `.pdf`, chờ User phê duyệt mới triển khai code ở giai đoạn sau):

1. **`IPGS.RemoteControl.CcuUI`** (Desktop Control Center — Avalonia 12, toàn bộ 21 cửa sổ/view quản trị & điều khiển từ xa).
2. **`IPGS.RemoteControl.ZcuAgent`** (Linux Target Daemon — Capture, Input, Zero-Alloc Streaming, Headless/xrdp, Desktop Tray/Banner UX phía máy đích).
3. **`IPGS.RemoteControl.CcuClient`** (Core SDK — Binary Protocol, TCP/TLS Pinning TOFU, SSH STDIN Sudo, SFTP, Discovery, Wake-on-LAN, DPAPI Profile Store).
4. **`KztekComponentAvalonia`** (Thư viện UI Design System dùng chung chuẩn thương hiệu KZTEK cho Avalonia).
5. **`KeyGen` & Hệ thống Bản quyền** (Nâng cấp từ CLI 20 dòng sinh RSA XML + `LicenseManagerService` còn backdoor cứng sang **KeyGen License Studio GUI**, ký số chuẩn hiện đại, Hardware-bound đa thành phần, Quota thiết bị/phiên, Expiry & Offline/Online Activation).
6. **Hệ sinh thái Mở rộng & Hạng mục Đột phá v4.0** (Linux ARM64 DRM/KMS `kmsgrab` & Wayland PipeWire Agent cho bo mạch nhúng Rockchip RV1126/RV1126B; Windows Target Agent DXGI; Relay/Rendezvous Server vượt NAT/Cloud; Web HTML5 Zero-Install Viewer tích hợp CMS; Multi-Viewer Collaboration & RBAC Audit Trail; Adaptive Dirty-Rect / WebP / H.264 Streaming + Audio/Virtual Display; Fleet Auto-Update Engine & chuẩn hóa vệ sinh Solution).

## Nguồn yêu cầu
- **Yêu cầu gốc:** "Phân tích toàn diện ứng dụng hiện tại, phân tích ưu điểm nhược điểm. Sau đó lên Plan chi tiết thực hiện cho việc phát triển, cải tiến cho từng loại ứng dụng từ tính năng, UI, UX"
- **Workflow:** `WF-REVIEW-CRIT` + `WF-ARCH` + `WF-UI` + `WF-SPRINT` — Tổ hợp Kiểm toán Toàn diện, Thiết kế Kiến trúc & UI/UX Hệ thống, Lập Master Roadmap đa phân hệ và Thẩm định Chất lượng Tài liệu Độc lập (Document Quality Gate)
- **Agent chain:** `(Senior Developer ∥ UX-UI Reflection ∥ Product Manager)` → `UI/UX Designer` → `Tech Lead` → `Project Manager` → `Engineering Manager` → `CTO` → `Documentation Reviewer`

## Phases & Steps

> **Session isolation (GEMINI.md §16.5):** Mỗi bước ⬜/🔄 PHẢI chạy tách session — LOCAL dùng `Agent` subagent, WEB dùng `RemoteTrigger`. Agent/trigger tự tạo/cập nhật step file riêng, commit+push, rồi cập nhật đúng 1 dòng status ở bảng dưới đây.
>
> **Song song hoá hợp lệ (`∥` — RULES.md §3.4):** Ba bước khảo sát ở Phase 1 (`1.1 ∥ 1.2 ∥ 1.3`) hoàn toàn độc lập về góc nhìn chuyên môn (Code/Security vs Thực nghiệm UI/UX vs Sản phẩm/Thị trường), cùng đọc codebase gốc và không có quan hệ review/approve lẫn nhau — được phép fan-out song song để tối ưu thời gian mà vẫn bảo toàn tuyệt đối Two-Eyes Principle ở Phase 2, 3, 4.

### Phase 1: Khảo sát & Phân tích Toàn diện Hiện trạng (Ưu/Nhược điểm Đa chiều — `1.1 ∥ 1.2 ∥ 1.3`)
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1.1 | Kiểm toán sâu mã nguồn, kiến trúc, giao thức TCP/TLS/SSH, hiệu năng, test coverage (117 tests) & bảo mật STRIDE trên cả 5 project + `KeyGen` + `Test*` | senior-developer | ✅ | `steps/STEP-1.1-deep-code-arch-security-audit.md` | 2026-12-04 00:30 |
| 1.2 | `[∥ 1.1]` Khảo sát thực nghiệm toàn bộ 21 cửa sổ/view `CcuUI`, 35+ controls `KztekComponentAvalonia`, UX `ZcuAgent` & `KeyGen` (đối chiếu Rule R14, §20.2 mức dùng `KztekComponentAvalonia`, §20.4 tách `UserControl`, chụp/kiểm chứng UI) | ux-ui-reflection | ✅ | `steps/STEP-1.2-ux-ui-empirical-audit.md` | 2026-12-04 00:31 |
| 1.3 | `[∥ 1.1]` Phân tích danh mục tính năng hiện tại, đối sánh chuẩn thương mại (RustDesk/MeshCentral/AnyDesk) & hệ sinh thái KZTEK iPGS/iLocker; xác lập tính năng đột phá & nhóm ứng dụng mở rộng mới | product-manager | ✅ | `steps/STEP-1.3-product-benchmark-expansion-discovery.md` | 2026-12-04 00:26 |

### Phase 2: Thiết kế Kiến trúc Thế hệ mới (v4.0) & Đặc tả Đại tu UI/UX cho Từng Loại Ứng dụng
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 2.1 | Thiết kế kiến trúc UI/UX nâng cấp toàn diện cho từng ứng dụng (`CcuUI` Unified Workspace Shell thay cho 21 cửa sổ rời rạc, chuẩn hóa `KztekComponentAvalonia`, UX `ZcuAgent` Banner/Tray, `KeyGen License Studio` GUI, `Web Viewer` UI) | ui-ux-designer | ✅ | `steps/STEP-2.1-nextgen-ui-ux-specification.md` | 2026-12-04 00:56 |
| 2.2 | Tổng hợp Báo cáo Phân tích Toàn diện Hiện trạng (Ưu điểm / Nhược điểm từng loại ứng dụng) + Thiết kế Kiến trúc Kỹ thuật Nâng cấp v4.0 (Protocol v2 tương thích ngược, Dirty-Rect/WebP/H.264, Multi-session, Linux ARM64 DRM/Wayland & Windows Agent, Relay Server, License v2) | tech-lead | ✅ | `steps/STEP-2.2-full-audit-synthesis-and-v4-architecture.md` | 2026-12-04 07:03 |

### Phase 3: Lập Master Plan Thực thi Chi tiết, Phân bổ Nguồn lực & Phê duyệt Cấp cao
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 3.1 | Lập Master Execution Plan & Roadmap chi tiết cho TỪNG loại ứng dụng (chia Phase/Sprint, danh sách Epics/Tasks từ Tính năng → UI → UX → Kiến trúc, Effort, Dependencies, Ma trận Ưu tiên Quick-Wins vs Strategic, Definition of Done) | project-manager | ✅ | `steps/STEP-3.1-master-execution-roadmap-per-app.md` | 2026-12-04 07:31 |
| 3.2 | Thẩm định kế hoạch nguồn lực, quản trị rủi ro kỹ thuật, chiến lược di chuyển Zero-Regression & thiết lập Quality Gates | engineering-manager | ✅ | `steps/STEP-3.2-resource-risk-quality-gates-review.md` | 2026-12-04 08:15 |
| 3.3 | Review chiến lược công nghệ và phê duyệt kiến trúc & lộ trình phát triển sản phẩm thương mại v4.0 (Executive Sign-off) | cto | ✅ | `steps/STEP-3.3-cto-strategic-architecture-signoff.md` | 2026-12-04 08:28 |

### Phase 4: Thẩm định Chất lượng Tài liệu Độc lập (5 Trục KZTEK) & Xuất bản DOCX/PDF
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 4.1 | Thẩm định độc lập 5 trục chuẩn KZTEK (Rule R1, R15: độ chi tiết thực chứng từ code, 100% sơ đồ `.png` trực quan không ASCII/code block thô, khử sạch LaTeX sang Unicode, bảng biểu chuẩn) và xuất bản trọn bộ `.docx` + `.pdf` qua `scripts/md_to_docx_kztek.py` | documentation-reviewer | ✅ | `steps/STEP-4.1-doc-quality-gate-and-publish.md` | 2026-12-04 08:47 |

## Artifacts dự kiến (tổng)
- [x] `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md` (+ `.docx` / `.pdf`) và bộ 9 tệp `steps/STEP-*.md`
- [x] `docs/architecture/01_Full_System_Audit_Report_v3.8.md` (+ `.docx` / `.pdf`) — Báo cáo Kiểm toán Toàn diện Hiện trạng & Phân tích Ưu/Nhược điểm từng loại ứng dụng (Code, Giao thức, Hiệu năng, STRIDE Security, UI/UX thực nghiệm, Benchmark sản phẩm)
- [x] `docs/architecture/02_Architecture_And_UIUX_Blueprint_v4.0.md` (+ `.docx` / `.pdf`) — Đặc tả Kiến trúc Kỹ thuật Thế hệ mới v4.0 & Thiết kế Đại tu UI/UX chuẩn `KztekComponentAvalonia` cho cả 6 nhóm ứng dụng (kèm trọn bộ sơ đồ kiến trúc/luồng dữ liệu/wireframe `.png`)
- [x] `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` (+ `.docx` / `.pdf`) — Kế hoạch Thực thi Tổng thể & Lộ trình Phát triển Chi tiết theo từng loại ứng dụng (Epics, Tasks, Sprints, Effort, Risk Matrix, Quality Gates & CTO Sign-off)
- [x] `docs/architecture/04_DOC_REVIEW_Audit_Roadmap_v4.0.md` (+ `.docx` / `.pdf`) — Biên bản Thẩm định Độc lập 5 Trục Chất lượng Tài liệu KZTEK (Document Quality Gate)

## Blockers
Không có

## Quyết định / Ghi chú tổng
- **Chốt phạm vi Deliverable giai đoạn này:** Tập trung 100% vào khảo sát thực chứng từ mã nguồn/giao diện thật và xuất bản bộ Phân tích + Kiến trúc + Master Plan/Roadmap hoàn chỉnh chuẩn KZTEK; **KHÔNG tự ý sửa code sản phẩm** trước khi User duyệt Master Roadmap sau Phase 4.
- **Chuẩn hóa UI/UX bắt buộc cho mọi đề xuất cải tiến:**
  - Tối đa hóa tái sử dụng và mở rộng `KztekComponentAvalonia` (Rule R9, §20.2) theo đúng nhận diện thương hiệu `kztek-brand-info` (Navy `#251C53`, Cam `#F05922`).
  - Quy hoạch lại 21 cửa sổ rời rạc của `CcuUI` thành **Unified Workspace Shell** (Sidebar + Tabbed Multi-Session + Dockable Drawers) và tách nhỏ các màn hình phức tạp thành các `UserControl` độc lập (§20.4).
  - Tuân thủ tuyệt đối **Rule R14**: (1) Mọi nút, text, icon+text căn giữa dọc (`VerticalAlignment="Center"`, `VerticalContentAlignment="Center"`); (2) Mọi tác vụ lặp lại có phím tắt (hotkey + tooltip); (3) Toàn bộ bảng/DataGrid dùng cột co giãn `*` lấp đầy khung hình.
- **Định hướng Kiến trúc & Bảo mật trọng tâm cần giải quyết trong Plan:**
  - Giao thức nhị phân **Protocol v2** hỗ trợ capability negotiation tương thích ngược với Agent v3.x hiện hành.
  - Khắc phục triệt để lỗ hổng bản quyền (`LicenseManagerService` đang có backdoor cứng `"ANHNV"` và `HardwareId` phụ thuộc MAC đầu tiên) bằng **KeyGen License Studio GUI** + chữ ký bất đối xứng chuẩn mới + quota/feature flags.
  - Mở rộng khả năng phủ phần cứng thực địa của KZTEK (bo mạch Linux ARM64 Rockchip RV1126/RV1126B chạy DRM/KMS không qua X11 theo G007, Wayland PipeWire, Windows Agent, Relay Server vượt NAT và Web HTML5 Viewer).
  - Chuẩn hóa vệ sinh repository: phương án quy hoạch/dọn dẹp `TestAva`, `TestDeploy`, `TestSsh`, các file `.cs` nháp ở thư mục gốc và đồng bộ `TargetFramework` toàn solution.
- **Quy chuẩn Tài liệu (Rule R1 & R15):** Toàn bộ sơ đồ kiến trúc, sequence, state, layout bắt buộc kết xuất ra ảnh `.png` sắc nét (cấm ASCII tree / Mermaid thô trong bản xuất), khử sạch 100% ký hiệu LaTeX sang Unicode, biên dịch `.docx` / `.pdf` qua `scripts/md_to_docx_kztek.py`.

## Lịch sử cập nhật
| Ngày | Cập nhật | Agent |
|------|----------|-------|
| 2026-12-04 | Khởi tạo và kích hoạt (`status: active`) PLAN-MASTER sau khi User xác nhận "ok" | task-planner |
| 2026-12-04 | Hoàn thành Phase 1 song song (`1.1 ∥ 1.2 ∥ 1.3`): kiểm toán mã nguồn/STRIDE, thực nghiệm UI/UX và đối sánh sản phẩm | senior-developer, ux-ui-reflection, product-manager |
| 2026-12-04 | Hoàn thành Bước 2.1: đặc tả kiến trúc UI/UX v4.0 cho cả 6 nhóm ứng dụng (`Unified Workspace Shell` 34 `UserControl`, `KztekComponentAvalonia v2.0`, Rule R14, `Target-side UX`, `LicenseStudio`, `Web` & `NOC Wallboard` + 4 ảnh wireframe `.png`) | ui-ux-designer |
| 2026-12-04 | Hoàn thành Bước 2.2 (kết thúc Phase 2): xuất bản trọn vẹn `01_Full_System_Audit_Report_v3.8.md` (`105.3 KB`) và `02_Architecture_And_UIUX_Blueprint_v4.0.md` (`103.1 KB`) nhúng đủ 10 sơ đồ `.png` chuẩn Rule R15 | tech-lead |
| 2026-12-04 | Hoàn thành Bước 3.1: biên soạn Chương 1–7 của `03_Master_Execution_Roadmap_v4.0.md` (`145.7 KB`, 4 Waves / 12 Sprints, 120 WBS Tasks = 360 Man-days tách riêng từng ứng dụng từ Kiến trúc/Bảo mật → Tính năng → UI → UX + lộ trình ≥ 340 tests) và 2 biểu đồ lộ trình `.png` | project-manager |
| 2026-12-04 | Hoàn thành Bước 3.2: thẩm định nguồn lực `3.0–3.5 FTE` (`360 MD`), chiến lược di chuyển `Zero-Regression` (`Dual-Protocol KZV2 ↔ v3.8` + `4-Stage Canary 60s`), hạ tầng 4 cụm Lab `HIL`, danh mục rủi ro `RISK-01..12` & 5 Cổng chất lượng `G1..G5` (17 tài liệu SDLC) — ghi nối Chương 8 vào `03_Master_Execution_Roadmap_v4.0.md` (`201.4 KB`, `725` dòng) kèm sơ đồ `fig_plan_03` | engineering-manager |
| 2026-12-04 | Hoàn thành Bước 3.3 (kết thúc Phase 3): chốt Phụ lục A `ADR-01..08` vào `02_Architecture_And_UIUX_Blueprint_v4.0.md` (`132.1 KB`, `591` dòng) và ghi nối Chương 9 (Đồng bộ hệ sinh thái KZTEK, phân tích `3-Year TCO/ROI ≥ 250%`, 4 gói bản quyền, `10 CTO Mandates` & `CTO Executive Sign-off: APPROVED FOR EXECUTION`) vào `03_Master_Execution_Roadmap_v4.0.md` (`223.6 KB`, `813` dòng) kèm sơ đồ `fig_plan_04` | cto |
| 2026-12-04 | Hoàn thành Bước 4.1 (kết thúc Phase 4 — đóng kế hoạch `status: done`): thẩm định độc lập 5 trục chuẩn KZTEK (`FIX-01..04` chuẩn hóa bảng DOCX, khử sạch `<br>` và cân chỉnh `120 WBS Tasks = đúng 360.0 MD / 720 SP`), cấp chứng nhận `04_DOC_REVIEW_Audit_Roadmap_v4.0.md` (`APPROVED — ZERO DEFECTS`) kèm `fig_review_01` và xuất bản trọn bộ `14/14` cặp `.docx` + `.pdf` (`174` trang A4 kiến trúc + `42` trang kế hoạch) | documentation-reviewer |

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
**Cách đọc nhanh:** đọc MASTER trước → nếu cần chi tiết bước cụ thể mới mở step file tương ứng.
