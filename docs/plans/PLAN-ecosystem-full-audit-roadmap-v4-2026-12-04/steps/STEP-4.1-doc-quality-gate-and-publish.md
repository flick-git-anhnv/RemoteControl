---
step: 4.1
plan: ../PLAN-MASTER.md
agent: documentation-reviewer
status: todo
completed_at:
deps: ["3.3"]
---

# STEP 4.1 — Thẩm định Độc lập 5 Trục Chất lượng Tài liệu KZTEK & Xuất bản trọn bộ DOCX/PDF

## Input nhận
- `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/PLAN-MASTER.md`
- Handoff Payload từ Bước `3.3` (`cto`)
- Toàn bộ bộ tài liệu Markdown & sơ đồ `.png` đã biên soạn tại `docs/architecture/` và `docs/plans/PLAN-ecosystem-full-audit-roadmap-v4-2026-12-04/`
- Quy chuẩn bắt buộc: Rule R1, Rule R15 (11 tiêu chí tài liệu KZTEK) và `.gemini/commands/kztek-brand-info.md`

## Nhiệm vụ
Thực hiện kiểm định chất lượng tài liệu độc lập theo đúng **5 Trục Thẩm định KZTEK** (Two-Eyes Principle, đóng vai người nhận mới tinh đọc để hiểu và thực thi được ngay); khắc phục triệt để mọi lỗi định dạng/sơ đồ/ký hiệu toán học nếu có, lập biên bản thẩm định `04_DOC_REVIEW_Audit_Roadmap_v4.0.md` và chạy `scripts/md_to_docx_kztek.py` để xuất bản trọn bộ `.docx` + `.pdf` chuẩn thương hiệu KZTEK.

## Definition of Done
- [ ] Kiểm định khắt khe cả 5 trục trên toàn bộ tài liệu đầu ra (`01_Full_System_Audit_Report_v3.8.md`, `02_Architecture_And_UIUX_Blueprint_v4.0.md`, `03_Master_Execution_Roadmap_v4.0.md`, `PLAN-MASTER.md`):
  1. **Trục 1 — Độ chính xác & Chiều sâu Kỹ thuật (Reverse Code-to-Doc):** Không sơ sài, khớp 100% tên class/file/window/control thật trong repo, bao phủ đủ cả 6 nhóm ứng dụng từ Tính năng, UI, UX đến Kiến trúc.
  2. **Trục 2 — Cấu trúc & Nhận diện Thương hiệu KZTEK:** Đầy đủ phần mở đầu, phân tích, thiết kế, lộ trình, bảng biểu chuẩn (cột mô tả rộng cân đối).
  3. **Trục 3 — Định dạng, Chính tả & Khử sạch LaTeX:** 0% cú pháp LaTeX (`$...$`, `\ge`, `\to`...), chuyển 100% sang ký tự Unicode chuẩn (`≥`, `≤`, `→`, `×`).
  4. **Trục 4 — Bằng chứng Trực quan & Sơ đồ `.png` 100%:** Toàn bộ sơ đồ kiến trúc, luồng giao thức, wireframe, roadmap và ảnh chụp UI kiểm chứng đều là ảnh `.png` sắc nét nhúng đúng đường dẫn, kích thước vừa trang A4 (không quá 5.8" rộng × 5.5" cao), **cấm tuyệt đối** khối `mermaid` thô hoặc cây chữ ASCII.
  5. **Trục 5 — Xuất bản DOCX/PDF Chuẩn R1:** Chạy thành công `python scripts/md_to_docx_kztek.py` cho toàn bộ các file `.md` chính thức, sinh đủ cặp `.docx` và `.pdf` không lỗi render.
- [ ] Lập báo cáo thẩm định chính thức `docs/architecture/04_DOC_REVIEW_Audit_Roadmap_v4.0.md` (+ `.docx` / `.pdf`) đạt trạng thái **APPROVED**.
- [ ] Điền đầy đủ `Đã làm`, `Artifact`, `Handoff Payload` vào file step này và cập nhật `PLAN-MASTER.md`.

## Đã làm


## Artifact


## Quyết định quan trọng


## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo:
- watch_out:
- next_inputs:

## Commit
- Hash:
- Đã push:

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
