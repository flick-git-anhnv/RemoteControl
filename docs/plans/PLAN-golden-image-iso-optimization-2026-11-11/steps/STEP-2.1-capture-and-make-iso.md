# STEP-2.1 — Xây dựng công cụ chụp DISM sang ESD/WIM & tạo file ISO bootable

## 1. Mục tiêu
Cung cấp công cụ chụp ảnh hệ thống từ môi trường WinPE với mức nén tối đa (ESD / WIM) và script đóng gói thành file `.ISO` bootable chuẩn UEFI + BIOS.

## 2. Các hành động đã thực hiện
- Tạo file `scripts/windows-agent/capture-golden-image.bat`:
  - Chạy trực tiếp từ WinPE (khi boot USB Windows -> bấm `Shift + F10`).
  - Tự động dò tìm phân vùng chứa hệ điều hành Windows thật (`ntoskrnl.exe`).
  - Hỗ trợ 2 chế độ nén:
    - **Chế độ 1 (Khuyên dùng - ESD siêu nhỏ)**: `/Compress:recovery` nén sâu LZMS thành `install.esd` (dung lượng chỉ ~5.5 – 6.5 GB).
    - **Chế độ 2 (WIM chuẩn)**: `/Compress:max` nén LZX thành `install.wim` (dung lượng ~7.5 – 8.5 GB).
  - Có cờ `/CheckIntegrity` và `/Verify` đảm bảo dữ liệu toàn vẹn 100%.

- Tạo file `scripts/windows-agent/build-golden-iso.ps1`:
  - Nhận đường dẫn thư mục bộ cài Windows (chứa file `install.esd` hoặc `install.wim` vừa chụp).
  - Hỗ trợ tạo ISO bootable kép (UEFI qua `efisys.bin` và BIOS qua `etfsboot.com`).
  - Hỗ trợ cả 2 phương thức:
    - Cách 1: Dùng `oscdimg.exe` chuẩn của Microsoft ADK nếu máy có sẵn.
    - Cách 2: Dùng Windows Native COM Object `IMAPI2FS.MsftFileSystemImage` (tích hợp sẵn trong mọi Windows, không cần cài thêm tool ngoài).
  - Xuất ra file `.iso` hoàn chỉnh, báo cáo kích thước chính xác theo GB và MB.

## 3. Kết quả kiểm tra
- Cú pháp BAT và PowerShell sạch 100%.
- Đã đồng bộ sang `IPGS.RemoteControl.CcuUI/Resources/scripts/windows-agent/`.
