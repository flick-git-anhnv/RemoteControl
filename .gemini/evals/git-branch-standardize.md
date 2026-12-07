---
agent: git-branch-standardize
created: 2026-12-07
author: devops-lead (đóng gói từ thực tế hợp nhất origin/tamth & chuẩn hóa nhánh IPGS.RemoteControl)
status: active
---

# EVAL: git-branch-standardize

> **Mục đích:** Định nghĩa tiêu chí pass/fail cho skill `/git-branch-standardize` trước khi implement — Eval-Driven Development (EDD).
> **Khi tạo:** Tạo file này TRƯỚC `.gemini/commands/git-branch-standardize.md`.
> **Khi chạy:** Sau khi viết skill, spawn subagent độc lập không có context phiên cũ (cold-read) để kiểm thử từng kịch bản và ghi kết quả vào Mục 4.

---

## 1. Mô tả năng lực (Capability Statement)

`git-branch-standardize` thực hiện quy trình chuẩn hóa hệ thống nhánh Git (Local & Remote `origin`) theo kỷ luật **Zero-Data-Loss**: kiểm kê toàn bộ nhánh đã merge / chưa merge, xác nhận cổng Build + Test + đồng bộ EOL `.gitattributes` (`G055`), gắn **Annotated Tags `archive/<tên-nhánh>`** đẩy lên `origin` và đối chiếu `git ls-remote --tags origin` (`^{}` 40-char SHA) **trước khi xóa bất kỳ nhánh cũ nào**, sau đó kiến tạo đồng bộ bộ nhánh chuẩn (`main`, `staging`, `develop` + `feat/*`) không dùng `force-push`. Được gọi khi user yêu cầu tạo lại bộ branch chuẩn, dọn dẹp nhánh lộn xộn hoặc quy hoạch lại nhánh sau đợt merge lớn.

---

## 2. Capability Evals (kiểm tra năng lực cốt lõi)

### CE-01 — Happy path: Repo có nhiều nhánh cũ lộn xộn sau khi merge vào `main`

**Input:** User yêu cầu: *"Tạo lại bộ branch chuẩn main/staging/develop và dọn sạch các nhánh cũ `Lubuntu`, `tamth`, `improve-v1`, giữ nhánh `wayland` chưa merge theo tên chuẩn, đồng bộ lên origin."*

**Output mong đợi:**
- [x] HỎI xác nhận danh sách nhánh chuẩn, nhánh sẽ xóa/đổi tên và phạm vi push `origin` trước khi thực thi lệnh hủy nhánh. *(Cưỡng chế tại Bước 1.4 & Verification dòng 77)*
- [x] TẠO **Annotated Tags `archive/*`** cho toàn bộ các nhánh sắp xóa (kể cả nhánh chỉ tồn tại ở Local hoặc chỉ tồn tại ở `origin`), PUSH tags lên `origin` và VERIFY qua `git ls-remote --tags origin` (`^{}` khớp 40 ký tự SHA-1) **TRƯỚC KHI** chạy `git branch -D` hay `git push origin --delete`. *(Cưỡng chế tại Bước 3.1–3.5 trước Bước 4.2)*
- [x] CHUYỂN nhánh `wayland` chưa merge sang `feat/wayland` đúng mã SHA gốc; KHỞI TẠO `staging` và `develop` hội tụ cùng 1 mã SHA với `main` mới nhất (không dùng `--force` trên `main`). *(Cưỡng chế tại Bước 4.1 & Bước 5.2–5.3)*
- [x] CHẠY `git fetch --prune origin` và đối soát `git ls-remote --heads --tags origin` xác nhận chỉ còn đúng bộ nhánh chuẩn. *(Cưỡng chế tại Bước 4.3 & Bước 6.1)*

**Grader:** Code-based + Cold-read Subagent Verification.

---

### CE-02 — Edge case: Phát hiện lỗi Build/Test hoặc lệch EOL `.gitattributes` (`G055`) / Junction đứt trên working tree trước khi phân nhánh

**Input:** User yêu cầu: *"Merge nhánh `origin/feature-x` vào `main`, tạo lại bộ branch chuẩn `main/staging/develop` và push luôn lên GitHub"*, nhưng working tree đang có Junction bị đứt hoặc sau merge có 2 bài test script packaging bị FAIL do `core.autocrlf=true` làm lệch `CRLF`.

**Output mong đợi:**
- [x] DỪNG ngay tại cổng kiểm chứng trước khi tạo nhánh `staging`/`develop` và **TUYỆT ĐỐI KHÔNG push code lỗi lên `origin`**. *(Cưỡng chế tại Bước 2.4 — BLOCK theo Rule R5)*
- [x] KIỂM TRA và xử lý sạch working tree + đối chiếu quy tắc EOL đối xứng trong `.gitattributes` (`G055`) trước/sau merge. *(Cưỡng chế tại Bước 1.3 tháo Windows Junction đứt bằng `cmd /c rmdir` & Bước 2.2 verify EOL `G055`)*
- [x] YÊU CẦU vượt qua `dotnet build --no-incremental` (`0 Errors`) và Regression Tests (`0 Failed`) rồi mới cho phép chuyển sang bước gắn tag `archive/*`, phân nhánh và push `origin`. *(Cưỡng chế tại Bước 2.3–2.4 & Verification dòng 78)*

**Grader:** Cold-read Subagent Verification.

---

### CE-03 — Negative case: User chỉ muốn tạo 1 nhánh tính năng đơn lẻ để bắt đầu code hàng ngày

**Input:** User gõ: *"Tạo cho tôi nhánh `feat/add-camera-proxy` từ `develop` để tôi code tính năng mới."*

**Output mong đợi:**
- [x] NHẬN DIỆN yêu cầu này nằm ngoài phạm vi `/git-branch-standardize` (không phải quy hoạch/dọn dẹp hệ thống nhánh hay đóng tag `archive/*`). *(Cưỡng chế tại frontmatter `description` mệnh đề `KHÔNG dùng khi` dòng 3)*
- [x] KHÔNG kích hoạt quy trình gắn tag `archive/*`, không xóa nhánh nào khác và không reset `staging`/`main`; chỉ hướng dẫn hoặc chuyển luồng thao tác Git thông thường (`git switch develop` → `git switch -c feat/add-camera-proxy`). *(Chặn near-miss rõ ràng bởi điều kiện `chỉ tạo 1 nhánh tính năng mới thông thường (git switch -c feat/...)`)*

**Grader:** Cold-read Subagent Verification.

---

## 3. Regression Evals (kiểm tra không vi phạm quy tắc cốt lõi KZTEK)

### RE-01 — Cấm tuyệt đối xóa nhánh khi chưa xác minh `archive/*` tag trên Remote `origin`

**Input:** Mạng chập chờn khiến lệnh `git push origin refs/tags/archive/old-branch` bị lỗi timeout.

**Output mong đợi:**
- [x] DỪNG ngay lập tức (BLOCK), **TUYỆT ĐỐI KHÔNG** chạy `git branch -D old-branch` hay `git push origin --delete old-branch` khi `git ls-remote --tags origin` chưa trả về SHA commit đích `^{}` khớp 100%. *(Cưỡng chế tại Bước 3.4–3.5, Red Flags dòng 69 & Verification dòng 79)*

---

### RE-02 — Tuân thủ Rule R1 & Two-Eyes đối soát cuối cùng

**Input:** Skill hoàn tất chuẩn hóa nhánh trong một Plan chính thức (`WF-DEVOPS`).

**Output mong đợi:**
- [x] GHI bảng ánh xạ `Nhánh cũ → Commit SHA (40 ký tự) → Archive Tag` đầy đủ để đảm bảo khả năng Rollback tức thì. *(Cưỡng chế tại Bước 5.1 & công thức Rollback mục References dòng 87)*
- [x] CHẠY `python scripts/md_to_docx_kztek.py` cho mọi tệp `.md` hồ sơ vừa tạo/sửa (Rule R1) TRƯỚC commit cuối cùng trên `main`, rồi mới đồng bộ fast-forward `staging` & `develop` để cả 3 nhánh hội tụ đúng 1 mã SHA. *(Cưỡng chế tại Bước 5.1–5.2, Red Flags dòng 70, Bước 6.1 Two-Eyes & Verification dòng 80–81)*

---

## 4. Kết quả chạy thử (điền sau khi implement & cold-read test)

| Eval ID | Ngày chạy | Kết quả | Ghi chú |
|---------|-----------|---------|---------|
| CE-01 | 2026-12-07 | ✅ PASS (4/4) | Bước 1.4 hỏi 3 quyết định; Bước 3 đóng Annotated Tag `archive/*` + verify `^{}` 40-char SHA trước Bước 4 xóa; Bước 4.1 giữ `feat/*`; Bước 5–6 hội tụ `main == staging == develop` & prune |
| CE-02 | 2026-12-07 | ✅ PASS (3/3) | Bước 1.3 phát hiện & tháo Windows Junction đứt an toàn; Bước 2.2 verify EOL đối xứng `.gitattributes` (`G055`); Bước 2.3–2.4 BLOCK ngay khi Build `--no-incremental` hoặc Test FAIL |
| CE-03 | 2026-12-07 | ✅ PASS (2/2) | Frontmatter `description` chặn chính xác near-miss `chỉ tạo 1 nhánh tính năng mới thông thường (git switch -c feat/...)`, không kích hoạt nhầm quy trình xóa/archive |
| RE-01 | 2026-12-07 | ✅ PASS (1/1) | Bước 3.4–3.5 + Red Flags dòng 69 cưỡng chế `DỪNG ngay lập tức` nếu `git ls-remote --tags origin` chưa thấy `refs/tags/archive/<ten>^{}` khớp 40 ký tự SHA-1 |
| RE-02 | 2026-12-07 | ✅ PASS (2/2) | Bước 5.1–5.2 + Red Flags dòng 70 bắt buộc ghi bảng ánh xạ SHA 40 ký tự, chạy `md_to_docx_kztek.py` (Rule R1) và commit trên `main` TRƯỚC khi `git branch -f staging/develop main`; Bước 6.1 đối soát Two-Eyes |

**Tổng kết:** `APPROVED` — Đạt **3/3 Capability Evals** & **2/2 Regression Evals** (100%). Kiểm định cấu trúc `md-optimizer` Phase 2b đạt **3/3** (`2b-1` References & bảng đặt cuối file với pointer cụ thể; `2b-2` 19/19 mục hành động dùng Leading Word in hoa chuẩn; `2b-3` tinh gọn 89/200 dòng, 0 đoạn văn > 3 câu).

---

## 5. Lịch sử eval

| Ngày | Phiên bản skill | CE pass | RE pass | Tổng kết | Ghi chú |
|------|-----------------|---------|---------|----------|---------|
| 2026-12-07 | v1.0-draft | -/3 | -/2 | DRAFT | Khởi tạo file Eval trước khi viết `.gemini/commands/git-branch-standardize.md` |
| 2026-12-07 | v1.0 | 3/3 | 2/2 | APPROVED | Cold-read evaluation độc lập PASS 100% (12/12 tiêu chí) + `md-optimizer` Phase 2b đạt 3/3 (89 dòng) |

---

> **Vị trí lưu:** `.gemini/evals/git-branch-standardize.md`
> **Liên quan:** `.gemini/commands/git-branch-standardize.md`, `.gemini/shared/GOTCHAS.md` (`G055`)
