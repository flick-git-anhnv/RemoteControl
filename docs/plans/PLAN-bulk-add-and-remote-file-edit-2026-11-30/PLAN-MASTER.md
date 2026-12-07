# PLAN-MASTER — Thêm nhiều máy (gộp Quét mạng) & Đọc/sửa file trên máy đích

**Ngày tạo:** 2026-11-30  
**Workflow:** WF-FEATURE  
**Trạng thái:** 🟡 Đang làm (thiết kế lại cửa sổ Thêm nhiều máy)

---

## Yêu cầu (đã chốt với người dùng)

### 1. Thêm nhiều máy — cửa sổ mới `BulkAddComputersWindow`
- Vào bằng nút riêng **"Thêm nhiều máy"** ở màn hình chính (nút "Thêm máy" cũ giữ nguyên).
- **B1 — Tạo danh sách:** Tiền tố tên (VD `PC`), IP bắt đầu, IP kết thúc **hoặc** số máy → nút **Tạo danh sách**.
  - Số máy có giá trị thì dùng số máy (IP kết thúc bị bỏ qua); bỏ trống cả 2 → chỉ 1 máy.
  - Tối đa 254 máy/lần; bỏ qua IP đuôi `.0` / `.255`.
  - Tên = tiền tố + số thứ tự, **nối tiếp** số lớn nhất đang có cùng tiền tố (đã có PC1–PC5 → bắt đầu PC6). Tiền tố trống → tên trống.
  - Nút **Quét** cạnh "Tạo danh sách": chỉ sáng sau khi đã có danh sách. Quét mọi dòng theo **cả 2 cổng**: SSH (đọc banner `SSH-`) và Remote Agent (bắt tay HELLO thật, lấy luôn vân tay TLS). Kết quả ghi rõ ở từng dòng + tổng hợp ở khối Thông số chung.
- **B2 — Thông số chung:** SSH user, SSH pass, Token, Cổng TCP → **Áp dụng cho tất cả** (chỉ chép ô có giá trị), **Kiểm tra SSH tất cả**, **Lấy token tất cả**.
- **Bảng:** Tên | IP | SSH user | SSH pass | Token | Cổng TCP | Chức năng (Kiểm tra SSH, Lấy token + dòng kết quả) | ✕ bỏ dòng. Ô sửa được từng dòng.
- IP đã có trong danh sách → dòng mờ, ghi "Đã có … — sẽ bỏ qua". Lưu: chỉ thêm hồ sơ (không cài gì).
- **Gộp Quét mạng:** bỏ nút "Quét mạng" + `NetworkScanWindow`/`NetworkScanFoundItem`; `ZcuAgentDiscoveryService.ScanAsync` (quét cả /24) thay bằng quét theo danh sách host.

### 2. Đọc/sửa file trên máy đích — `RemoteTextEditorWindow`
- Mở từ tab **Quản lý File (SFTP)** (nút "Mở/Sửa", bấm đúp/Enter vào file) và cửa sổ **Duyệt file** (khung máy đích: bấm đúp file, nút "Mở/Sửa").
- File ≤ 2 MB, từ chối file nhị phân / không phải UTF-8/UTF-16. Giữ nguyên BOM và kiểu xuống dòng (LF/CRLF) khi lưu.
- Trước khi ghi: so kích thước + thời gian sửa với lúc mở → khác thì hỏi ghi đè.
- Linux: không có quyền đọc/ghi → dùng `sudo` (SSH password qua stdin); ghi bằng `cat tmp > file` để giữ chủ sở hữu/quyền. Windows: SFTP trực tiếp.

### 3. Rà soát toàn bộ code sau khi làm xong
- Ưu tiên: cài remote, cấu hình thiết bị, copy/paste. Bỏ qua defect đã biết (`Status=KnownDefect`, TEST-CATALOG §3).
- **Báo danh sách lỗi trước**, người dùng duyệt rồi mới sửa.

---

## Danh sách bước
| Bước | Tên bước | Trạng thái |
|---|---|---|
| 1 | `BulkComputerPlanner` (sinh IP/tên, CcuClient) + quét theo danh sách host + test | ✅ code xong |
| 2 | `BulkAddComputersWindow` + nút "Thêm nhiều máy", bỏ Quét mạng cũ | ✅ code xong |
| 3 | `RemoteTextFileService` (đọc/ghi + sudo, EOL/BOM, xung đột) + test | ✅ code xong |
| 4 | `RemoteTextEditorWindow` + gắn vào tab SFTP và Duyệt file | ✅ code xong |
| 5 | Build (`build.bat`) + `run-tests.bat regression` trên máy Windows | ✅ build OK; regression 1160 case: 1124 đạt, 36 bỏ qua (E2E), 0 trượt (sau khi thêm "quét bỏ máy không phản hồi") |
| 6 | Cập nhật TEST-CATALOG (xong), CODE-GRAPH, MANUAL | 🟡 |
| 7 | Rà soát toàn bộ code → báo cáo `docs/reviews/REVIEW-full-audit-2026-11-30.md` | ✅ chờ duyệt danh sách sửa |
| 8 | Bổ sung: Quét xong bỏ máy không phản hồi + đánh số lại tên tự sinh | ✅ build + test đạt |
| 9 | Bổ sung: cột Chọn + 2 nút "Thêm N máy đã chọn" / "Thêm tất cả" | ✅ build + test đạt (1171 case: 1135 đạt, 36 bỏ qua, 0 trượt) |
| 10 | Bổ sung: Xoá hàng loạt ở màn hình chính (`DeleteMany`) | ✅ build + test đạt (1171 case: 1135 đạt, 36 bỏ qua, 0 trượt) |
| 11 | Bổ sung: "Gỡ remote" (menu "…" từng máy + Thao tác hàng loạt; Linux x64 / ARM64 / Windows; gỡ service, thư mục, firewall, CPU service; giữ autologon/linger/khoá màn hình/.NET/cấu hình màn hình; giữ máy trong danh sách, xoá token + vân tay TLS) | ✅ build + test đạt (1171 case: 1135 đạt, 36 bỏ qua, 0 trượt) |
| 12 | Thiết kế lại cửa sổ Thêm nhiều máy (theo UI UX Pro Max: cột trái cấu hình, thanh bước, chip lọc có đếm Tất cả / SSH được / Đã cài remote, bảng khung bo góc + nhãn trạng thái, khung riêng máy đã có); gộp "Kiểm tra SSH" + "Lấy token" thành 1 lần SSH (`CheckSshAndReadAgentConfigAsync`) | 🟡 build + 1175 test qua (0 lỗi), chờ duyệt giao diện thật |

## Tiêu chí hoàn thành
- `build.bat` thành công, `run-tests.bat regression` 0 trượt (cụm C08-DeviceMgmt, C05-FileTransfer, C09-CcuUI).
- Test mới khoá: sinh IP (dải, số lượng, đảo ngược, vượt 254, bỏ .0/.255, sai định dạng), đánh số nối tiếp, mã hoá/giải mã văn bản (BOM, CRLF/LF, UTF-16, nhị phân), lệnh sudo (quote an toàn).
