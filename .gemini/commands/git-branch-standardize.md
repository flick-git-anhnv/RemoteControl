---
name: git-branch-standardize
description: "PHẢI dùng khi: user yêu cầu 'tạo lại bộ branch chuẩn', 'quy hoạch/chuẩn hóa lại nhánh Git', 'dọn dẹp các nhánh cũ lộn xộn ở Local/Remote', hoặc 'hợp nhất nhánh lớn vào main rồi thiết lập lại main/staging/develop'. Đảm bảo lưu vết Zero-Data-Loss bằng Annotated Tags `archive/*` trên `origin` trước khi xóa nhánh, kiểm tra đồng bộ EOL `.gitattributes` (G055) + Build/Test Gate trước khi push. KHÔNG dùng khi: chỉ tạo 1 nhánh tính năng mới thông thường (`git switch -c feat/...`), chỉ cherry-pick/fix bug nhỏ trên 1 nhánh đơn lẻ, hoặc nghiên cứu repo GitHub ngoài (dùng `WF-GITHUB-RESEARCH`)."
---

# Skill: git-branch-standardize — Quy hoạch Bộ Nhánh Chuẩn & Lưu Vết Zero-Data-Loss

## Quy trình bắt buộc (6 bước tuần tự — cấm nhảy bước)

### Bước 1 — Khảo sát Hiện trạng & Chốt Phạm vi với User
1. **CHẠY** `git fetch --all --prune`, `git branch -a -vv`, `git status --short` và `git show-ref` để thu thập đầy đủ nhánh Local, nhánh Remote `origin`, và trạng thái working tree.
2. **KIỂM TRA** nhánh đã merge và chưa merge vào `main` bằng `git branch -a --merged main` và `git branch -a --no-merged main`.
3. **PHÁT HIỆN** sớm điểm bất thường trên working tree: nếu thư mục cấu hình (như `.gemini`) là Windows Junction bị đứt đích (`Attributes: ReparsePoint` báo `D` hàng loạt), **PHẢI** tháo điểm nối an toàn bằng `cmd /c rmdir <junction>` (tuyệt đối không xóa đệ quy dữ liệu đích) rồi khôi phục từ Git index trước khi merge.
4. **HỎI** user xác nhận rõ 3 quyết định trước khi chạm vào nhánh:
   - Danh sách bộ nhánh chuẩn đích (mặc định khuyến nghị KZTEK: `main` + `staging` + `develop` + các nhánh đang làm dở chuẩn hóa tên sang `feat/*`).
   - Danh sách chính xác các nhánh cũ sẽ đóng tag `archive/*` và xóa.
   - Phạm vi thực thi: chỉ Local hay đồng bộ Push luôn lên Remote `origin`.

### Bước 2 — Hợp nhất (nếu có) & Cổng Kiểm chứng Chất lượng Trước Phân Nhánh
1. **CHẠY** `git merge <nhánh-nguồn> --no-ff` vào `main` cục bộ nếu nhiệm vụ bao gồm hợp nhất nhánh phát triển; giải quyết xung đột `.gitignore` theo nguyên tắc **Union Preserve** (bảo toàn quy tắc của cả hai nhánh).
2. **VERIFY** quy tắc EOL đối xứng trong `.gitattributes` (theo `G055` tại `.gemini/shared/GOTCHAS.md`): trên Windows `core.autocrlf=true`, mọi cặp script nguồn (`scripts/**`) và bản nhúng đóng gói (`*/Resources/scripts/**`) phải có cùng rule EOL tường minh (`*.sh`, `*.desktop`, `*.service`, `*.py` → `text eol=lf`; `*.ps1`, `*.bat`, `*.cmd`, `*.ini`, `*.xml` → `text eol=crlf`).
3. **CHẠY** cổng kiểm chứng bắt buộc trên `main` cục bộ:
   - Build sạch không cache: `dotnet build <Solution.sln> --no-incremental` (Debug & Release → `0 Error(s)`).
   - Kiểm thử hồi quy: `dotnet test` (`0 Failed` trên toàn bộ tập Regression).
4. **DỪNG** ngay lập tức (BLOCK theo Rule R5) nếu còn bất kỳ lỗi Build hoặc Regression Test FAIL nào — **KHÔNG** tạo nhánh `staging`/`develop` và **KHÔNG** push code lỗi lên `origin`.

### Bước 3 — Đóng Tag Lưu Vết `archive/*` Zero-Data-Loss (BẮT BUỘC TRƯỚC KHI XÓA NHÁNH)
1. **GHI** lại mã Commit SHA-1 đủ **40 ký tự** của từng nhánh cũ sắp xóa (bao gồm cả nhánh chỉ có ở Local lẫn nhánh chỉ có trên `origin/*`).
2. **CHẠY** tạo **Annotated Tag** cho từng nhánh cũ:
   ```powershell
   git tag -a "archive/<ten-nhanh-cu>" <commit-sha-40> -m "Archive branch <ten-nhanh-cu> (<commit-sha-40>) before branch standardization"
   ```
3. **CHẠY** đẩy toàn bộ tags `archive/*` lên `origin` (nếu phạm vi có đồng bộ Remote):
   ```powershell
   git push origin --tags
   ```
4. **VERIFY** bằng `git ls-remote --tags origin`: đối chiếu dòng `refs/tags/archive/<ten>^{}` phải hiện diện trên Remote và khớp 100% cả 40 ký tự Commit SHA-1.
5. **DỪNG** ngay lập tức nếu bất kỳ tag `archive/*` nào chưa lên `origin` — **TUYỆT ĐỐI KHÔNG** chạy lệnh xóa nhánh khi bước verify này chưa đạt 100%.

### Bước 4 — Chuẩn Hóa Nhánh Đang Phát Triển & Dọn Sạch Nhánh Cũ
1. **CHẠY** tạo nhánh chuẩn mới cho các nhánh tính năng chưa merge cần giữ lại (VD: `git branch feat/<ten> <sha-goc>`) và push thiết lập upstream `git push -u origin feat/<ten>`.
2. **CHẠY** xóa các nhánh cũ đã lưu vết `archive/*` tại Local (`git branch -D <nhanh-cu>`) và trên Remote (`git push origin --delete <nhanh-cu>`).
3. **CHẠY** `git fetch --prune origin` để dọn sạch toàn bộ remote-tracking refs mồ côi.

### Bước 5 — Hoàn Tất Hồ Sơ, Hội Tụ `main == staging == develop` & Push Đồng Bộ
1. **GHI** đầy đủ bảng ánh xạ `Nhánh cũ → Commit SHA (40 ký tự) → Archive Tag` + hướng dẫn Rollback vào hồ sơ Plan/DevOps, chạy `python scripts/md_to_docx_kztek.py <file.md> --no-pdf` (Rule R1) và commit lên `main` **TRƯỚC KHI** phân nhánh `staging`/`develop` (để 3 nhánh không bị lệch commit hồ sơ).
2. **CHẠY** hội tụ `staging` và `develop` trỏ đúng `HEAD` mới nhất của `main`:
   ```powershell
   git branch -f staging main
   git branch -f develop main
   git push -u origin main staging develop
   ```
3. **KHÔNG** sử dụng `--force` khi push `main` (chỉ fast-forward push).

### Bước 6 — Đối Soát Độc Lập Two-Eyes (`git ls-remote`)
1. **VERIFY** độc lập bằng `git ls-remote --heads origin`, `git ls-remote --tags origin`, `git branch -a -vv` và `git status`:
   - Remote `origin` chỉ còn đúng các nhánh chuẩn đã duyệt.
   - `main`, `staging`, `develop` trên cả Local và `origin` hội tụ tại **cùng 1 mã SHA-1 duy nhất**.
   - Đủ 100% tags `archive/*` (`^{}`) trên `origin` và working tree sạch tuyệt đối (`working tree clean`).
2. **BÁO CÁO** bảng tổng hợp nhánh chuẩn, danh sách tags `archive/*` và lệnh khôi phục nhanh khi cần.

---

## Red Flags (lý do hay bỏ qua — dừng lại nhìn nhận khi thấy)

| Thought (Suy nghĩ chủ quan) | Reality (Thực tế & Hậu quả) |
|---|---|
| "Nhánh đó merge vào `main` rồi, xóa luôn cần gì gắn tag `archive/*`" | Merge squashed hoặc cần tra lại mốc cuối của nhánh riêng sau vài tháng sẽ không biết chính xác tip cũ ở đâu; nhánh chưa merge (`feat/to-do-app`, spike) xóa không tag sẽ mất vĩnh viễn khi GC chạy. |
| "Tạo tag ở Local là đủ rồi, xóa nhánh trên `origin` luôn cho nhanh" | Nếu máy local hỏng ổ cứng hoặc xóa nhầm clone trước khi push tags, lịch sử nhánh trên GitHub mất trắng. Bắt buộc `git ls-remote --tags origin` thấy `^{}` rồi mới xóa. |
| "Phân nhánh `staging`/`develop` và push trước đi, cập nhật file `PLAN-MASTER.md` sau" | Commit hồ sơ sau khi phân nhánh làm `main` đi trước `staging`/`develop` 1–2 commits ngay lúc bàn giao, phá vỡ trạng thái đồng bộ `main == staging == develop`. |
| "Build hôm qua trên nhánh kia chạy rồi, merge không conflict code thì push luôn" | Trên Windows `core.autocrlf=true`, merge không conflict vẫn có thể checkout file `.sh` thành `CRLF` nếu `.gitattributes` thiếu rule đối xứng (`G055`), làm hỏng bộ cài Linux đóng gói trong app. |

---

## Verification (done gate)

- [ ] Đã xác nhận danh sách nhánh chuẩn & chính sách xóa/push với user trước khi thực thi.
- [ ] Build `--no-incremental` (`0 Errors`) & Regression Tests (`0 Failed`) đã PASS trên `main` trước khi phân nhánh/push.
- [ ] 100% nhánh bị xóa đều có Annotated Tag `archive/*` đã verify `^{}` 40-char SHA trên `git ls-remote --tags origin` trước lúc xóa.
- [ ] `git ls-remote --heads origin` và `git branch -a -vv` khớp tuyệt đối; `main == staging == develop` hội tụ cùng 1 SHA; `git status` sạch 100%.
- [ ] Mọi file `.md` hồ sơ cập nhật đều đã xuất `.docx` theo Rule R1.

---

## References

- Công thức Rollback nhánh cũ bất kỳ từ tag lưu vết: `git push origin refs/tags/archive/<ten-nhanh>^{commit}:refs/heads/<ten-nhanh>`
- Quy tắc EOL đối xứng `.gitattributes` trên Windows: xem `.gemini/shared/GOTCHAS.md` mục `G055`.
- Quy trình Workflow & Two-Eyes DevOps: xem `GEMINI.md` §4 (`WF-DEVOPS`) và `.gemini/shared/CORE.md` §6 (Rules `R1`, `R4`, `R5`, `R7`).
