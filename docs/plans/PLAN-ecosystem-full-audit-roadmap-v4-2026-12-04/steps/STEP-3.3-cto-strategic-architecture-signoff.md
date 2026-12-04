---
step: 3.3
plan: ../PLAN-MASTER.md
agent: cto
status: done
completed_at: 2026-12-04 08:28
deps: ["3.2"]
---

# STEP 3.3 — Review chiến lược công nghệ & Phê duyệt Kiến trúc / Lộ trình v4.0 (Executive Sign-off)

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- Handoff Payload từ Bước `3.2` (`engineering-manager`)
- Toàn bộ 3 tài liệu cốt lõi: `01_Full_System_Audit_Report_v3.8.md`, `02_Architecture_And_UIUX_Blueprint_v4.0.md`, `03_Master_Execution_Roadmap_v4.0.md`

## Nhiệm vụ
Thẩm định độc lập cấp Điều hành Công nghệ (CTO — L1 Executive) đối với bản kiểm toán hiện trạng, kiến trúc thế hệ mới v4.0 và lộ trình thương mại hóa toàn hệ sinh thái Remote Control của KZTEK. Đưa ra các quyết định chốt kiến trúc chiến lược (Architecture Decision Records — ADRs) và ký phê duyệt (Executive Sign-off) trước khi chuyển qua cổng kiểm định tài liệu xuất bản.

## Definition of Done
- [x] Đánh giá tính đồng bộ chiến lược giữa hệ sinh thái Remote Control v4.0 với định hướng nền tảng phần cứng – phần mềm dài hạn của KZTEK (hệ sinh thái iPGS, iLocker, Access Control, Kiosk ARM64 Rockchip, Cloud CMS, chuẩn Design System `KztekComponentAvalonia`).
- [x] Chốt danh mục **Architecture Decision Records (ADRs)** trọng yếu trong `02_Architecture_And_UIUX_Blueprint_v4.0.md` và mục **CTO Executive Sign-off & Chỉ đạo Thực thi** trong `03_Master_Execution_Roadmap_v4.0.md` (xác định rõ các hạng mục P0 bảo mật cần thực thi ngay lập tức ở Sprint 1 như gỡ bỏ backdoor license `"ANHNV"`, khóa chặt quy chuẩn bảo mật Relay/Agent).
- [x] Yêu cầu chỉnh sửa ngay nếu phát hiện bất kỳ điểm thiết kế nào dư thừa phức tạp (over-engineering), thiếu an toàn bảo mật hoặc lệch định hướng thương mại của công ty.
- [x] Điền đầy đủ `Đã làm`, `Artifact`, `Handoff Payload` vào file step này.

## Đã làm
1. **Thẩm định Chiến lược Kiến trúc & Ghi nối Phụ lục A (`ADR-01` → `ADR-08` — CTO Architectural Decision Records) vào cuối `docs/architecture/02_Architecture_And_UIUX_Blueprint_v4.0.md` (nâng tổng quy mô lên `132.1 KB`, `591` dòng):**
   - Khóa chuẩn 08 quyết định kiến trúc cấp điều hành cho chu kỳ `2026–2029`: **`ADR-01`** (Tách lõi độc lập `IPGS.RemoteControl.Protocol` & bắt tay kép `"KZV2"` qua `ProtocolV1Adapter` tương thích ngược 100% với Agent `v3.8` trên cổng `17600`); **`ADR-02`** (Giải thuật lai `64×64 SimdTileDiffer Dirty-Rect WebP/Zstd` + `Hardware H.264 MPP/VAAPI/DXGI` Zero-Allocation `ArrayPool`, bác bỏ `libwebrtc` nặng RAM nhúng); **`ADR-03`** (`ZcuAgent.Embedded` `--self-contained` đọc trực tiếp `/dev/dri/card0` DRM/KMS + `Rockchip RGA/MPP` + `/dev/uinput` giữ `VmRSS ≤ 55 MB` cho bo mạch RV1126/RV1126B theo `G002/G003/G006/G007`); **`ADR-04`** (`WinAgent` tách đôi `Session 0 Service` + `DesktopWorker DXGI` qua `Named Pipe` ký HMAC xuyên `Winlogon` & `UAC`); **`ADR-05`** (`Outbound TLS 443 RelayServer` Zero-Copy E2EE + `RBAC 2FA` + `Ed25519 Ephemeral JWT 15m` + `Hash-Chained AuditVault` xóa bỏ chia sẻ mật khẩu `root` và phụ thuộc cổng `SSH 22`); **`ADR-06`** (Khai tử RSA XML & khóa cứng `"ANHNV"`, chuẩn hóa `LicenseEngine v2` ký số `Ed25519` `.kzlic` + `Composite Fuzzy HWID 3-of-4` + QR Offline); **`ADR-07`** (`CcuUI Unified Workspace Shell` 34 `UserControl < 250` dòng trên nền `KztekComponentAvalonia v2.0` dùng chung toàn tập đoàn); và **`ADR-08`** (Khóa cứng 5 ranh giới chống Over-Engineering bảo vệ đường găng `24 tuần / 360 MD`).
2. **Thiết kế Bảng điểm Chiến lược `fig_plan_04_cto_ecosystem_roi_and_mandates.png` (`1560×1020`, `232.9 KB`) & Ghi nối Chương 9 vào cuối `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` (hoàn thiện trọn bộ 9 chương, `223.6 KB`, `813` dòng):**
   - **Mục 9.1 — Đánh giá Tính Đồng bộ Chiến lược Hệ sinh thái Phần cứng – Phần mềm KZTEK:** Chứng minh vai trò hạ tầng vận hành biên hợp nhất kết nối 5 trụ cột chủ lực (`iPGS Smart Parking` + 4 hãng Camera LPR cổng `10676`, `iLocker` ARM64 RV1126/RV1126B, `Access Control E02-E32`, `Cloud Web CMS`, và thư viện tập đoàn `KztekComponentAvalonia v2.0`).
   - **Mục 9.2 — Phân tích Hiệu quả Đầu tư Kỹ thuật & Mô hình Thương mại hóa (`3-Year TCO & ROI`):** Lượng hóa tổng chi phí sở hữu 3 năm của phương án tự chủ `KZTEK RemoteControl v4.0` (`~66,000 USD` / `~1.68 tỷ VNĐ` không giới hạn trạm biên) thấp hơn `2.5 lần` so với thuê `TeamViewer Tensor` (`~165,000 USD`), tiết kiệm hơn cả chi phí vận hành thủ công `v3.8` (`81,000+ USD`) lẫn `AnyDesk Enterprise` (`96,000 USD` nhưng mù trên `RV1126B DRM`); đồng bộ mô hình 4 gói bản quyền thương mại (`Lite/Starter`, `Standard/Professional`, `Enterprise/NOC`, `OEM/Internal`) đạt điểm hòa vốn sau **`9 – 11 tháng`** và **`Net ROI ≥ 250%`** (`≥ 165,000 USD` lợi ích ròng 3 năm).
   - **Mục 9.3 & 9.4 — Mười Chỉ thị Bất khả Xâm phạm của CTO (`MANDATE-01..10`) & Phê duyệt Cấp Điều hành (`CTO Executive Sign-off`):** Khóa cứng ngay từ `Sprint 1` các mệnh lệnh an ninh sinh tử (`SEC-01` Strict TLS, xóa `"ANHNV"`, `mkdtemp 0700` + `STDIN Sudo` + `O_NOFOLLOW`, `100% SSH Host Key TOFU`, `Fail-Open ≤ 15.5s`, `Canary 60s`) và ban hành quyết định **`APPROVED FOR EXECUTION (CHỜ USER DUYỆT TRIỂN KHAI CODE)`** (`CTO-SIGNOFF-RC-v4.0-20261204`).
3. **Kiểm chứng Chuẩn Rule R1 & R15 và Xuất bản `.docx`:** Script Python xác nhận cả `02_Architecture_And_UIUX_Blueprint_v4.0.md` và `03_Master_Execution_Roadmap_v4.0.md` đạt tuyệt đối `0` ký tự đô la/LaTeX, `0` khối `mermaid` thô, `0` cây chữ ASCII, `0` mã màu đỏ tươi FUTECH; biên dịch thành công `.docx` qua `scripts/md_to_docx_kztek.py --no-pdf`.

## Artifact
- `docs/architecture/02_Architecture_And_UIUX_Blueprint_v4.0.md` (+ `.docx`) — Đã bổ sung hoàn chỉnh **Phụ lục A (`ADR-01` → `ADR-08` — CTO Architectural Decision Records)** (`132.1 KB`, `591` dòng, nhúng đủ `7` sơ đồ `.png`).
- `docs/architecture/03_Master_Execution_Roadmap_v4.0.md` (+ `.docx`) — Đã bổ sung hoàn chỉnh **Chương 9 (`Thẩm định Chiến lược Công nghệ, TCO/ROI, 10 Chỉ thị CTO & Executive Sign-off`)**, khép lại trọn vẹn bộ Master Execution Roadmap 9 chương (`223.6 KB`, `813` dòng, nhúng đủ `4` sơ đồ `.png`).
- `docs/architecture/assets/fig_plan_04_cto_ecosystem_roi_and_mandates.png` (`1560×1020`, `232.9 KB`) — Bảng điểm chiến lược CTO (Cộng hưởng hệ sinh thái 5 trụ cột KZTEK, đối sánh `3-Year TCO/ROI`, cơ cấu 4 gói bản quyền `.kzlic` và 10 chỉ thị kỹ thuật cưỡng chế).

## Quyết định quan trọng
- **Khóa Cứng 08 Quyết định Kiến trúc Chiến lược (`ADR-01..08`) & Kỷ luật Chống Over-Engineering:** Bác bỏ dứt khoát các hướng thiết kế rườm rà dễ làm vỡ tiến độ `24 tuần` (cấm viết Native iOS/Android App riêng khi đã có HTML5 Slide-Over Portal, cấm làm UDP STUN/ICE Hole-Punching khi Outbound TLS 443 Zero-Copy Relay đã giải quyết `≥ 99.5%` mạng 4G CGNAT với độ trễ `< 25 ms`, cấm giải mã RTSP trên ZCU, cấm chia nhỏ RelayServer thành Microservices phức tạp).
- **Định vị `RemoteControl v4.0` Là Tài sản Thương mại & Rào cản Công nghệ Cốt lõi (`Net ROI ≥ 250%`):** Chuyển đổi từ công cụ nội bộ sang nền tảng hạ tầng biên tạo doanh thu với 4 bậc giấy phép (`Lite/Starter`, `Standard/Professional`, `Enterprise/NOC`, `OEM/Internal`), khai thác lợi thế độc quyền đọc trực tiếp DRM/KMS trên bo mạch ARM64 Rockchip RV1126/RV1126B (`VmRSS ≤ 55 MB`) và cầu nối 1-Click vào VLAN 4 hãng Camera LPR.
- **Ban hành Phán quyết `APPROVED FOR EXECUTION (CHỜ USER DUYỆT TRIỂN KHAI CODE)` Kèm 10 Chỉ thị Cưỡng chế (`MANDATE-01..10`):** Chỉ cho phép mở nhánh viết code sau khi vượt qua Cổng Thẩm định Tài liệu Độc lập 5 Trục ở Bước `4.1` và có xác nhận của User; ép thực thi ngay tại `Sprint 1` việc xóa backdoor `"ANHNV"`, khóa `Strict TLS Pinning`, `SSH Host Key TOFU`, `STDIN Sudo` và vệ sinh kho Git.

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: Đã hoàn thiện 100% nội dung chuyên môn, kiến trúc, kế hoạch thực thi và phê duyệt cấp điều hành trên toàn bộ 3 siêu tài liệu cốt lõi trong `docs/architecture/`: (1) `01_Full_System_Audit_Report_v3.8.md` (`105.3 KB`, `3` ảnh `.png`), (2) `02_Architecture_And_UIUX_Blueprint_v4.0.md` (`132.1 KB`, `591` dòng, đã kèm `ADR-01..08` và `7` ảnh `.png`), và (3) `03_Master_Execution_Roadmap_v4.0.md` (`223.6 KB`, `813` dòng, đủ trọn vẹn Chương 1 → Chương 9 kèm `CTO Executive Sign-off` và `4` ảnh `.png`), tổng cộng **14 sơ đồ `.png`** sắc nét trong `docs/architecture/assets/`. Bước 4.1 (`documentation-reviewer`) KHÔNG viết lại nội dung kiến trúc/kế hoạch mà thực hiện **thẩm định độc lập 5 trục chuẩn KZTEK (`Rule R1, R13, R15`, Two-Eyes Principle)**, lập biên bản thẩm định chính thức `docs/architecture/04_DOC_REVIEW_Audit_Roadmap_v4.0.md`, sửa dứt điểm nếu còn bất kỳ lỗi định dạng/chính tả nhỏ nào, và xuất bản trọn bộ `.docx` / `.pdf` cuối cùng.
- watch_out: (1) **TUYỆT ĐỐI KHÔNG gọi `read_file` lên bất kỳ tệp ảnh `.png` nào** (dùng script Python `PIL.Image.open()` để đo kích thước pixel/aspect ratio của 14 ảnh `.png` nhằm kiểm chứng chuẩn Rule R15 `≤ 5.8" × 5.5"` mà không làm tràn bộ đệm ngữ cảnh); (2) Giữ nguyên tuyệt đối tính nhất quán định lượng xuyên suốt cả bộ hồ sơ: **`4 Waves / 12 Sprints (24 tuần)`**, **`10 dự án .NET LTS`**, **`120 WBS Tasks`**, **`360 Man-days (720 Story Points)`**, đội hình **`3.0–3.5 FTE` (`30 MD / Sprint`)**, 4 mốc phát hành **`v3.9-Hardened`, `v4.0-Core`, `v4.1-MultiOS`, `v4.2-CloudWeb`**, vá **`14/14` lỗ hổng `SEC-01..14`**, **`≥ 340` ca kiểm thử** (`370` ca thiết kế), **5 Cổng `G1..G5`**, **17 tài liệu SDLC `01_VS → 17_Admin_Guide`**, **`ADR-01..08`** và **`MANDATE-01..10`**; (3) Trong biên bản `04_DOC_REVIEW_Audit_Roadmap_v4.0.md` cũng phải giữ tuyệt đối `0%` ký tự đô la/LaTeX, `0%` khối `mermaid` thô, `0%` cây chữ ASCII và `0%` mã màu đỏ tươi FUTECH; khi xuất bản tài liệu trên môi trường hiện tại ưu tiên kiểm tra `scripts/md_to_docx_kztek.py` (lưu ý `G001` nếu LibreOffice headless không xuất PDF trong sandbox).
- next_inputs: Toàn bộ 3 tài liệu đích cần thẩm định (`docs/architecture/01_Full_System_Audit_Report_v3.8.md`, `docs/architecture/02_Architecture_And_UIUX_Blueprint_v4.0.md`, `docs/architecture/03_Master_Execution_Roadmap_v4.0.md`), thư mục `docs/architecture/assets/` (`14` tệp `.png`), `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md` và `steps/STEP-4.1-doc-quality-gate-and-publish.md`.

## Commit
- Hash: Ghi nhận trong commit cục bộ ngay khi hoàn tất Bước 3.3
- Đã push: Chưa (chỉ commit cục bộ theo chỉ thị điều phối)

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
