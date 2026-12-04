---
step: 3.1
plan: ../PLAN-MASTER.md
agent: project-manager
status: done
completed_at: 2026-12-04 07:31
deps: ["2.1", "2.2"]
---

# STEP 3.1 — Lập Master Execution Plan & Roadmap chi tiết cho từng loại ứng dụng

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- Handoff Payload từ Bước `2.1` (`ui-ux-designer`) và Bước `2.2` (`tech-lead`)
- Hai tài liệu đầu vào: `docs/architecture/01_Full_System_Audit_Report_v3.8.md` và `docs/architecture/02_Architecture_And_UIUX_Blueprint_v4.0.md`

## Nhiệm vụ
Xây dựng **Kế hoạch Thực thi Tổng thể & Lộ trình Phát triển Chi tiết (`03_Master_Execution_Roadmap_v4.0.md`)** tách bạch rõ ràng cho **từng loại ứng dụng** trong cả 6 nhóm. Chuyển hóa toàn bộ thiết kế kiến trúc, tính năng mới và đại tu UI/UX thành các Giai đoạn (Releases/Milestones), Sprints, Epics, Work Packages và Tasks cụ thể có thể bắt tay vào triển khai ngay khi User duyệt.

## Definition of Done
- [x] Biên soạn `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` với lộ trình chi tiết **tách riêng cho từng loại ứng dụng**:
  1. Roadmap cho `IPGS.RemoteControl.CcuUI` (Tính năng, Đại tu UI Unified Shell, Chuẩn hóa UX/Hotkeys/R14, Tách `UserControl`).
  2. Roadmap cho `IPGS.RemoteControl.ZcuAgent` & biến thể Linux ARM64 DRM/Wayland (Tính năng, Security Banner/Tray UI, Hiệu năng & Độ bền).
  3. Roadmap cho `IPGS.RemoteControl.CcuClient` (Protocol v2 SDK, Multi-channel, Cross-platform Secret Store, Test Suite).
  4. Roadmap cho `KztekComponentAvalonia` (Chuẩn hóa Theme/Tokens, Fix lỗi hiển thị góc bo, Bổ sung bộ Controls chuyên dụng mới).
  5. Roadmap cho `KeyGen License Studio` & Hệ thống Bản quyền v2 (Xóa backdoor khẩn cấp, Thiết kế GUI Studio, Quota/Hardware-bound/Activation).
  6. Roadmap cho Nhóm Ứng dụng Mở rộng v4.0 (`WinAgent`, `RelayServer`, `Web HTML5 Viewer`, Multi-Viewer & Audit Vault, Fleet Auto-Updater).
- [x] Mỗi Epic/Task đều ghi rõ: Mã định danh, Hạng mục (Tính năng / UI / UX / Kiến trúc / Bảo mật), Ước lượng nỗ lực (Story Points / Man-days), Phụ thuộc (Dependencies), Tiêu chí nghiệm thu (DoD) và phân loại theo Ma trận Ưu tiên (**Quick-Wins ngắn hạn** vs **Core Foundation trung hạn** vs **Strategic Expansion dài hạn**).
- [x] Kèm biểu đồ lộ trình triển khai / phụ thuộc trực quan xuất ra ảnh `.png` (Rule R15 — không dùng sơ đồ chữ ASCII/Mermaid thô, không LaTeX).
- [x] Điền đầy đủ `Đã làm`, `Artifact`, `Handoff Payload` vào file step này.

## Đã làm
1. **Thiết kế & Kết xuất 2 Biểu đồ Lộ trình Thực thi & Đường găng Phụ thuộc (`1550×1000`, chuẩn bảng màu KZTEK Navy `#251C53` / Cam `#F05922` / Deep Terracotta `#B43E18`, `0%` màu đỏ tươi FUTECH):**
   - `docs/architecture/assets/fig_plan_01_master_roadmap_waves_sprints.png`: Sơ đồ Gantt tổng thể **4 Waves • 12 Sprints (`24 tuần`)** chia theo 9 làn dự án và 4 mốc phát hành lớn (`v3.9-Hardened`, `v4.0-Core`, `v4.1-MultiOS`, `v4.2-CloudWeb`).
   - `docs/architecture/assets/fig_plan_02_app_effort_and_dependency_dag.png`: Biểu đồ kép thể hiện phân bổ **360 Man-days (`720 Story Points`, `120 Tasks`)** theo từng ứng dụng & 5 hạng mục công việc (`Kiến trúc/Sec 83d`, `Tính năng 124d`, `UI 57d`, `UX/R14 42d`, `QA Headless 54d`) cùng Đồ thị Đường găng Phụ thuộc Kỹ thuật (`Critical Path DAG`).
2. **Biên soạn hoàn chỉnh Chương 1 → Chương 7 của `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` (`145.7 KB`, `120` hạng mục WBS chi tiết):**
   - **Chương 1 — Tổng quan Lộ trình, Ma trận Ưu tiên 3 Tầng & Lịch trình 12 Sprints:** Khóa cứng 5 nguyên tắc đường găng (`Stage 0 Repo Hygiene` → `SEC-01..07 & LicenseEngine v2` + `KztekComponent v2.0` ở Wave 1 trước khi đại tu UI ở Wave 2), lịch trình bàn giao từng Sprint (`30 MD / 60 SP` mỗi Sprint) và bảng cân đối tổng hợp `360 MD / 720 SP`.
   - **Chương 2 — Plan Ứng dụng 1 (`KztekComponentAvalonia v2.0` — `KZC-01..16`, `40 MD / 80 SP`):** Tách rõ 4 trục `(a) Kiến trúc ThemeDictionaries Light/Dark 0% đỏ tươi & sạch 5 warnings`, `(b) Vá KZ-BUG-01..07 + Xây mới 12 Controls chuyên dụng`, `(c) Hệ lưới 32/36/42px & Component Gallery`, `(d) Rule R14 Built-in Defaults, Focus Trap & 65+ Headless UI Tests`.
   - **Chương 3 — Plan Ứng dụng 2 (`IPGS.RemoteControl.Protocol` & `CcuClient v4.0` — `SDK-01..18`, `48 MD / 96 SP`):** Tách project `Protocol` độc lập, vá `SEC-01`, `SEC-03..06`, `SEC-08..12`, `SEC-14`, bắt tay kép `"KZV2"` tương thích ngược 100% với Agent v3.8, ghép 9 kênh Multiplexed, đọc Zero-Alloc `ArrayPool` (`0 B/s` LOH), `1-Click VLAN Camera/Controller Proxy` (`Dahua/Hikvision/Milesight/Tiandy/E02-E32`), `CanaryRolloutEngine 60s` và `fMP4 / OpenDML AVI64`.
   - **Chương 4 — Plan Ứng dụng 3 (`KeyGen License Studio GUI` & `LicenseEngine v2` — `LIC-01..12`, `32 MD / 64 SP`):** Xóa vĩnh viễn backdoor `"ANHNV"` (`SEC-02`), ký số `Ed25519`, `Composite Fuzzy HWID 3-of-4` chống gãy khi bật VPN, 3 chốt chặn Runtime Gate, ứng dụng Desktop Studio 4 phân khu, 4 gói cước và xuất đồng thời `.kzlic` + QR Offline + Biên bản PDF.
   - **Chương 5 — Plan Ứng dụng 4 (`IPGS.RemoteControl.CcuUI v4.0` — `CCU-01..22`, `70 MD / 140 SP`):** Chuyển đổi 21 cửa sổ cũ sang `MainWorkspaceWindow` 5 vùng + **34 Modular `UserControl` (`< 250` dòng AXAML/tệp)** MVVM DI, cây 4 tầng, hợp nhất 3 màn hình SFTP thành 1 `SftpExplorerTabView` Dual-Pane, `DevicePortTunnelDrawerView`, `CanaryAppRolloutView`, `NOC Smart Wallboard` `4/9/16/36` ô, 100% Rule R14 (`30` phím tắt + `Host-Key Right-Ctrl` + `12` bảng cột `*`) và song ngữ `vi-VN`/`en-US` (`WithCulture="false"`).
   - **Chương 6 — Plan Ứng dụng 5 (`IPGS.RemoteControl.ZcuAgent v4.0` — `ZCU-01..14`, `42 MD / 84 SP`):** Đa phiên `Multi-Viewer`, `Adaptive Streaming v2` (`64×64 Dirty-Rect WebP/Zstd` + `VAAPI H.264`), Native X11 Clipboard (`0 xclip`), tiếng Việt Unicode động, Wayland PipeWire + `RestoreToken`, `Floating Security Banner`, **True Privacy Curtain + Dead-Man Switch `Fail-Open 15s`** (`SEC-07`), Chat 2 chiều, Laser và `CanaryWatchdogRunner 60s` cục bộ.
   - **Chương 7 — Plan Nhóm Ứng dụng Mở rộng & Test Gate (`ZcuAgent.Embedded` `EMB-01..08` `27 MD`, `WinAgent` `WIN-01..08` `28 MD`, `RelayServer` `RLY-01..08` `29 MD`, `WebPortal` `WEB-01..07` `25 MD`, `Solution LTS & 340+ Test Gate` `QA-01..07` `19 MD`):** Đầy đủ kế hoạch từ Kiến trúc/Bảo mật → Tính năng → UI → UX cho từng ứng dụng mới và lộ trình nâng bộ kiểm thử từ `117` lên **`≥ 340` ca kiểm thử tự động**.
3. **Kiểm chứng Tự động Chuẩn Rule R1 & R15:** Script kiểm tra xác nhận `0` ký tự đô la/LaTeX, `0` khối `mermaid`, `0` cây chữ ASCII, `0` mã màu đỏ tươi FUTECH, 100% ảnh `.png` vượt kiểm tra khung chữ không tràn viền và xuất bản thành công `.docx` qua `scripts/md_to_docx_kztek.py`.

## Artifact
- `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` (+ `.docx`) — Bản Master Execution Plan & Roadmap chi tiết theo từng loại ứng dụng (Chương 1 → Chương 7, `145.7 KB`, `120` Tasks WBS, sẵn sàng để Bước 3.2 EM và Bước 3.3 CTO nối tiếp Chương 8 & Chương 9).
- `docs/architecture/assets/fig_plan_01_master_roadmap_waves_sprints.png` (`1550×1000`, `152.3 KB`) — Biểu đồ Lộ trình Tổng thể 4 Waves / 12 Sprints & 4 Mốc Release.
- `docs/architecture/assets/fig_plan_02_app_effort_and_dependency_dag.png` (`1550×1000`, `180.9 KB`) — Biểu đồ Phân bổ 360 Man-days theo Ứng dụng/Nhóm việc & Đồ thị Đường găng Phụ thuộc (`Critical Path DAG`).

## Quyết định quan trọng
- **Cố định Đường găng Wave 1 (`Sprints 1–3` → Mốc `v3.9-Hardened`):** Xếp toàn bộ việc vệ sinh kho mã (`QA-01`), khóa chặt lỗ hổng `SEC-01..07`, xây dựng `LicenseEngine v2` xóa backdoor `"ANHNV"` (`LIC-01..03`), tách lõi `IPGS.RemoteControl.Protocol` (`SDK-01..06`) và đại tu `KztekComponentAvalonia v2.0` (`KZC-01..16`) vào `Wave 1` làm điều kiện tiên quyết bắt buộc trước khi refactor 34 `UserControl` của `CcuUI` ở `Wave 2`.
- **Chuẩn hóa Nhịp độ Thực thi 12 Sprints (`360 Man-days` / `720 Story Points`):** Định mức đồng đều `30 Man-days (60 SP) / Sprint 2 tuần` khớp với biên chế đội hình chuẩn `3.0–3.5 FTE` (để Engineering Manager lập ma trận phân bổ nhân sự, quản trị rủi ro và chiến lược Zero-Regression ở Bước 3.2).
- **Cam kết Vượt chuẩn Kiểm thử Tự động (`117 → ≥ 340` ca, thiết kế chi tiết tới `370` ca):** Tích hợp `Avalonia.Headless.XUnit` và bài test quét tĩnh kiến trúc/Rule R14 (`QA-04`) ngay từ đầu Wave 2 để chặn tự động mọi vi phạm `< 250` dòng AXAML, mã màu Hex cứng hay thiếu `ToolTip.Tip`.

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: Đã biên soạn hoàn chỉnh **Chương 1 đến hết Chương 7** (`145.7 KB`, `542` dòng, `120` hạng mục WBS tổng cộng `360 Man-days` / `720 Story Points` trải đều trên `4 Waves / 12 Sprints`) trong tệp `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` cùng 2 biểu đồ lộ trình `.png` (`fig_plan_01_master_roadmap_waves_sprints.png` và `fig_plan_02_app_effort_and_dependency_dag.png`). Bước 3.2 (`engineering-manager`) KHÔNG viết lại Chương 1–7 mà **đọc lướt số liệu tổng hợp ở Mục 1.4–1.5 và ghi nối tiếp (`Append=True`) Chương 8** vào cuối tệp `03_Master_Execution_Roadmap_v4.0.md`.
- watch_out: (1) Giữ đồng bộ tuyệt đối các con số định lượng đã chốt trong Chương 1–7 khi lập kế hoạch nguồn lực ở Chương 8: **`4 Waves / 12 Sprints (24 tuần)`**, **`120 WBS Tasks`**, **`360 Man-days (720 Story Points)`**, nhịp độ **`30 MD (60 SP) / Sprint`**, 4 mốc phát hành **`v3.9-Hardened` (cuối S3)**, **`v4.0-Core` (cuối S6)**, **`v4.1-MultiOS` (cuối S9)**, **`v4.2-CloudWeb` (cuối S12)** và cam kết nâng bộ kiểm thử từ `117` lên **`≥ 340` ca**; (2) Tuyệt đối KHÔNG gọi `read_file` lên bất kỳ tệp `.png` nào trong `docs/architecture/assets/`; (3) Tuân thủ nghiêm ngặt Rule R15 khi ghi nối Chương 8: `0%` ký tự đô la/LaTeX (ghi `USD`/`VNĐ`), `0%` khối `mermaid`, `0%` cây chữ ASCII, `0%` mã màu đỏ tươi FUTECH (chỉ dùng Navy `#251C53`, Cam `#F05922`, Deep Terracotta `#B43E18` / `#EB6B40`).
- next_inputs: `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` (Mục 1.4: Lịch trình 12 Sprints; Mục 1.5: Bảng tổng hợp `360 MD` theo 10 dự án & 5 nhóm chuyên môn; Chương 2–7: 10 bảng WBS `KZC`, `SDK`, `LIC`, `CCU`, `ZCU`, `EMB`, `WIN`, `RLY`, `WEB`, `QA`) và `docs/architecture/02_Architecture_And_UIUX_Blueprint_v4.0.md` (Mục 3.6: 12 chỉ số `Quality Gate` để EM thiết lập cổng kiểm soát Zero-Regression ở Chương 8).

## Commit
- Hash: Ghi nhận trong commit cục bộ ngay khi hoàn tất Bước 3.1
- Đã push: Chưa (chỉ commit cục bộ theo chỉ thị điều phối)

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
