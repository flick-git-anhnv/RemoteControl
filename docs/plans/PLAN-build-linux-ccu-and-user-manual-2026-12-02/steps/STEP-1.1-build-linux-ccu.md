# STEP 1.1 — Build & Package Linux CCU (`linux-x64`)

**Agent:** Senior Developer (L4)  
**Trạng thái:** DONE  

## Phạm vi công việc
1. Rà soát toàn bộ `IPGS.RemoteControl.CcuUI` và `IPGS.RemoteControl.CcuClient` xem có chỗ nào ghép chuỗi đường dẫn cứng bằng `\` (VD `"Resources\\..."`) làm lỗi trên Linux hay không → chuyển hết sang `Path.Combine(...)`.
2. Tạo script khởi chạy `scripts/run-ccu.sh` (LF-only, UTF-8 no BOM): tự `chmod +x` cho `IPGS.RemoteControl.CcuUI` trong cùng thư mục (phòng trường hợp copy qua USB/ZIP làm mất quyền thực thi) và khởi chạy ứng dụng.
3. Nâng cấp `build-all.ps1`:
   - Khi `-Release`: ngoài gói `IPGS.RemoteControl.CcuUI\bin\publish\win-x64`, tự động publish thêm **`IPGS.RemoteControl.CcuUI\bin\publish\linux-x64`** (`-c Release -r linux-x64 --self-contained true -p:PublishSingleFile=false`), nhúng đầy đủ `win-agent\win-x64`, `arm-drm-agent\linux-arm64`, `zcu-agent\linux-x64`, `scripts\*`, chép `run-ccu.sh` vào gốc gói `linux-x64`, và kiểm tra tính toàn vẹn gói `linux-x64` (đủ file bắt buộc, script khớp SHA256, 0 file cấm).
4. Cập nhật `docs/devops/BAN-GIAO.md` (+ xuất `BAN-GIAO.docx`) bổ sung hướng dẫn bàn giao & chạy gói **CCU cho Linux (`linux-x64`)**.
5. Chạy `.\build-all.bat -Release` và `dotnet test IPGS.RemoteControl.sln -c Release --no-build --filter "Status!=KnownDefect"` xác nhận PASS 100%.

## Handoff Log
**Trang thai: DONE (2026-12-02)** - Senior Developer.
- Audit CcuUI/CcuClient: tat ca duong dan Resources (ZcuSetupWizardWindow, KioskDeployService, ZcuRemoteInstallerService, RemoteMountService) da dung `Path.Combine`; cac chuoi `\\` con lai chi nam trong script PowerShell/bash gui sang may dich -> KHONG can sua code. ComputerProfileStore (ApplicationData + fallback BaseDirectory), SecretProtector (guard IsWindows), WindowsSystemKeyHook (guard IsWindows), LicenseManagerService (MAC hash, try/catch), SessionRecorder: khong crash tren linux-x64.
- Tao `scripts/run-ccu.sh` (LF-only, UTF-8 no BOM, 7 dong, chmod +x + exec).
- `build-all.ps1` (pure ASCII): voi -Release giu nguyen goi win-x64 + them publish `IPGS.RemoteControl.CcuUI\bin\publish\linux-x64` (self-contained, PublishSingleFile=false), nhung win-agent + arm-drm-agent, chep run-ccu.sh, kiem tra 14 file bat buoc / 12 script SHA256 / 0 file cam. Log `GOI BAN GIAO CCU LINUX`.
- `docs/devops/BAN-GIAO.md` them goi A2 (CCU Linux, `bash ./run-ccu.sh`) + xuat `BAN-GIAO.docx`.
- `.\build-all.bat -Release`: OK - win-x64 570 file/350.5 MB; linux-x64 750 file/316.1 MB.
- `dotnet test -c Release --filter "Status!=KnownDefect"`: Passed 1148, Failed 0, Skipped 36 (E2E), Total 1184.