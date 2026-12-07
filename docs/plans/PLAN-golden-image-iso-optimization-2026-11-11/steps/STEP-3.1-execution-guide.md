# STEP-3.1 — Hướng dẫn thực thi thực tế & Báo cáo quy trình

## 1. Quy trình thực thi toàn trình

### Bước 1: Chạy dọn dẹp trên máy mẫu qua SSH
1. Copy script `prepare-golden-image.ps1` sang máy Yanling (qua SFTP của CCU hoặc lệnh SCP).
2. Chạy script bằng PowerShell Administrator trên máy Yanling:
   ```powershell
   powershell.exe -ExecutionPolicy Bypass -File C:\Windows\Setup\Scripts\prepare-golden-image.ps1
   ```
   *(Hoặc nếu chỉ muốn dọn dẹp trước để xem dung lượng giảm bao nhiêu: thêm `-SkipSysprep`)*.
3. Khi chạy không có `-SkipSysprep`, script sẽ tự động dọn rác, khử rủi ro, gỡ AppX, tạo unattend và chạy `sysprep /generalize /oobe /shutdown`.
4. Máy Yanling sẽ tự động tắt nguồn hoàn toàn.

### Bước 2: Chụp ảnh Image bằng USB cài Win (WinPE)
1. Cắm USB cài Windows vào máy Yanling -> Bật máy và ấn phím Boot -> Chọn Boot USB.
2. Tại màn hình cài đặt đầu tiên (màn hình chọn ngôn ngữ):
   - Nhấn **`Shift + F10`** để mở cửa sổ CMD.
3. Chạy công cụ chụp ảnh đã chuẩn bị sẵn trên USB:
   ```cmd
   D:\sources\capture-golden-image.bat
   ```
   *(Thay D: bằng ổ USB của bạn)*.
4. Chọn `1` để nén sang **ESD siêu nhỏ** (`install.esd`).
5. Quá trình chạy mất khoảng 10–15 phút. Khi xong, bạn sẽ có file `install.esd` dung lượng chỉ khoảng **5.5 – 6.5 GB**.

### Bước 3: Đóng gói thành file .ISO hoàn chỉnh (Tùy chọn)
- Nếu muốn có ngay 1 file `.iso` duy nhất để lưu trữ hoặc nạp vào Ventoy / Rufus:
  - Trên máy tính, mở PowerShell và chạy:
    ```powershell
    .\scripts\windows-agent\build-golden-iso.ps1 -SourcePath "F:\" -OutputPath "E:\KZTEK_Win10_ZeroTouch.iso"
    ```
    *(Trong đó F:\ là ổ USB chứa các file cài đặt và file install.esd mới)*.
  - Script sẽ xuất ra file `KZTEK_Win10_ZeroTouch.iso` với dung lượng đo lường cụ thể.
