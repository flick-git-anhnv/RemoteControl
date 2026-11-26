# PLAN-MASTER — Tạo & Tối Ưu Hóa Golden Image Siêu Nhẹ (Tối Thiểu Kích Thước ISO)

## 1. Mục tiêu
Xây dựng giải pháp hoàn chỉnh để tạo bản **Golden Image** từ máy Windows mẫu (Yanling / PC công nghiệp) với tiêu chí:
1. **Dung lượng file ISO nhỏ nhất có thể** (nén cực hạn ESD/WIM max, dọn dẹp sạch WinSxS, loại bỏ bloatware AppX, tắt hibernate, dọn cache).
2. **Triệt tiêu 100% rủi ro khi nhân bản**: Xóa SSH host key, xóa TLS cert `agent-tls.pfx` (G028), chống lỗi Sysprep AppX 0x80073cf2, tẩy sạch SID/Hostname, reset DHCP.
3. **Đóng gói ra file `.ISO` bootable chuẩn**: Hỗ trợ cả UEFI và Legacy BIOS, tích hợp sẵn unattend để cài đặt tự động Zero-Touch.

---

## 2. Danh sách các bước thực hiện

| Phase | Mã bước | Tên bước | Trạng thái |
|---|---|---|:---:|
| **Phase 1** | STEP-1.1 | Viết script tối ưu dung lượng & xử lý rủi ro Sysprep (`prepare-golden-image.ps1` + `sysprep-unattend.xml`) | ✅ Hoàn thành |
| **Phase 2** | STEP-2.1 | Xây dựng công cụ chụp DISM sang ESD/WIM & tạo file ISO bootable (`capture-golden-image.bat`, `build-golden-iso.ps1`) | ✅ Hoàn thành |
| **Phase 3** | STEP-3.1 | Đẩy lên máy mẫu Yanling qua SSH, thực thi kiểm thử và xuất báo cáo đo lường dung lượng ISO | 🔄 Đang triển khai |

---

## 3. Chi tiết kỹ thuật từng bước

### Phase 1 — Script dọn dẹp & Sysprep (`scripts/windows-agent/prepare-golden-image.ps1`)
- **Tối ưu dung lượng cực đại**:
  - `powercfg.exe -h off` (Xóa `hiberfil.sys`, giảm ngay 4–8 GB).
  - `Dism.exe /Online /Cleanup-Image /StartComponentCleanup /ResetBase` (Xóa bỏ toàn bộ bản vá cũ của WinSxS, giảm 3–5 GB).
  - Dọn sạch `C:\Windows\SoftwareDistribution\Download`, `Temp`, Crash Dumps, Recycle Bin.
  - Gỡ sạch Provisioned AppX Packages không cần thiết (Xbox, Solitaire, Bing News...).
- **Khử sạch rủi ro nhân bản**:
  - Xóa `C:\ProgramData\ssh\ssh_host_*` (để sshd tự sinh key mới trên máy đích).
  - Xóa `agent-tls.pfx` (để WinAgent tự cấp cert TLS mới).
  - Reset IP về DHCP.
  - Tạo `sysprep-unattend.xml` cấu hình sẵn AutoLogon `kztek`, Skip OOBE, BypassNRO.
  - Gọi `sysprep.exe /generalize /oobe /shutdown /unattend:sysprep-unattend.xml`.

### Phase 2 — Đóng gói Image & Tạo File ISO Siêu Nhẹ
- Công cụ chụp `capture-golden-image.bat`:
  - Dùng DISM chụp ổ `C:\` từ WinPE.
  - Tùy chọn nén:
    - `/Compress:max` (WIM dung lượng ~7–8 GB).
    - `/Compress:recovery` (chuyển đổi sang `install.esd` dung lượng chỉ ~5–6.5 GB).
- Công cụ build ISO `build-golden-iso.ps1`:
  - Lấy khung boot từ ISO Windows gốc / USB hiện tại (thư mục `boot`, `efi`, `boot.wim`).
  - Thay thế `sources\install.wim` hoặc `sources\install.esd` mới.
  - Dùng `oscdimg.exe` đóng gói thành file `.iso` bootable UEFI + BIOS.

### Phase 3 — Thao tác thực tế & Báo cáo kích thước
- Chạy trên máy Yanling qua SSH.
- Chụp ảnh hệ thống và đo đạc kích thước file thực tế.
