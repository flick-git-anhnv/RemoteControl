# STEP-1.1 — Viết script tối ưu dung lượng & xử lý rủi ro Sysprep (`prepare-golden-image.ps1`)

## 1. Mục tiêu
Tạo bộ script chuẩn bị Golden Image trên máy Windows mẫu để:
1. Ép dung lượng hệ thống xuống mức nhỏ nhất trước khi chụp.
2. Triệt tiêu 100% rủi ro đụng độ khi nhân bản máy (SSH keys, TLS cert, AppX sysprep error, Network IP, SID).

## 2. Các hành động đã thực hiện
- Tạo file `scripts/windows-agent/prepare-golden-image.ps1`:
  - Gỡ bỏ Bloatware AppX và Deprovisioning các gói store không cần thiết để ngăn lỗi Sysprep `0x80073cf2`.
  - Tắt tính năng Hibernate (`powercfg -h off`) để xóa file `hiberfil.sys`, tiết kiệm ngay 4–8 GB dung lượng.
  - Chạy `Dism.exe /Online /Cleanup-Image /StartComponentCleanup /ResetBase` để xóa sạch bản vá thừa trong WinSxS.
  - Xóa sạch cache `SoftwareDistribution\Download`, `Temp`, Crash Dumps, Recycle Bin.
  - Xóa SSH Host Keys cũ (`ssh_host_*`) tại `C:\ProgramData\ssh\` để máy mới tự sinh key riêng.
  - Xóa chứng chỉ TLS `agent-tls.pfx` tránh lỗi G028.
  - Đưa tất cả card mạng về DHCP.
  - Xóa sạch Windows Event Logs.
  - Sinh file `sysprep-unattend.xml` cấu hình tự động vượt qua OOBE, tạo/kích hoạt user `kztek` / `123456`, tự động gọi `SetupComplete.cmd` tại lần logon đầu tiên.
  - Kích hoạt `sysprep.exe /generalize /oobe /shutdown /unattend:...`

## 3. Kết quả kiểm tra
- Cú pháp PowerShell: Parse 0 errors, mã hóa UTF-8 BOM chuẩn.
- Đã đồng bộ sang thư mục Resources của UI.
- Unit Tests: 267/267 passed.
