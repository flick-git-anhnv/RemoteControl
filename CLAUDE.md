@C:/Users/nguye/Desktop/Claude-Git/claude/CLAUDE.md
@C:/Users/nguye/Desktop/Claude-Git/claude/RULES.md
@C:/Users/nguye/Desktop/Claude-Git/claude/WORKFLOW.md

## Nguyên tắc code (Karpathy Guidelines — github.com/multica-ai/andrej-karpathy-skills)
Mọi agent khi viết/sửa/review code trong repo này PHẢI áp dụng (có skill `karpathy-guidelines` thì nạp skill đó):
1. Nghĩ trước khi code — nêu rõ giả định, có nhiều cách hiểu thì hỏi, không tự chọn im lặng.
2. Đơn giản trước — code tối thiểu giải quyết đúng yêu cầu, không thêm tính năng/abstraction/cấu hình không được yêu cầu.
3. Sửa đúng chỗ — chỉ đụng dòng cần thiết, giữ style + line ending sẵn có, không refactor/dọn code không liên quan (thấy thì báo).
4. Chạy theo mục tiêu kiểm chứng được — đặt tiêu chí (test/build/log), lặp đến khi xác minh xong mới báo hoàn thành.

## Build lại app CCU (Windows) sau khi sửa code
Sau MỌI thay đổi code CcuUI / CcuClient / KztekComponentAvalonia, phải build lại bằng script ở thư mục gốc repo:
- `build.bat` — gọi `build-app.ps1`: tự đóng app CcuUI đang chạy (tránh khoá file) → `dotnet build IPGS.RemoteControl.sln -c Debug`.
  EXE: `IPGS.RemoteControl.CcuUI\bin\Debug\net8.0\IPGS.RemoteControl.CcuUI.exe`
- `build.bat -Run` — build xong tự mở app để kiểm tra.
- `build.bat -Release` — build Release + `dotnet publish` win-x64 (framework-dependent) ra `IPGS.RemoteControl.CcuUI\bin\publish\win-x64\`. Chỉ để thử nhanh — bản bàn giao dùng `build-all.bat -Release` (xem mục Bàn giao).
- Lỗi build → script trả mã lỗi ≠ 0, in "BUILD THAT BAI". Chỉ báo "xong" khi build thành công.
- Lưu ý: tham số `-SkipTests` có khai báo nhưng script hiện KHÔNG chạy test; muốn chạy test: `dotnet test IPGS.RemoteControl.sln`.
- Agent chạy trong môi trường Linux/cloud (không có dotnet/PowerShell, NuGet bị chặn) KHÔNG tự build được — phải nhờ người dùng chạy `build.bat` (hoặc điều khiển máy Windows) rồi đọc lỗi build.

## Bàn giao bản build sang máy khác (BẮT BUỘC mỗi lần bàn giao)
Làm đúng checklist `docs/devops/BAN-GIAO.md`. Tóm tắt:
- **Bản PC điều khiển (CCU):** chỉ 1 lệnh `build-all.bat -Release` (đồng bộ `scripts\` → `CcuUI\Resources\scripts`, xoá sạch + publish ZcuAgent/WinAgent/ArmDrmAgent/CCU, nhúng WinAgent + ArmDrmAgent vào `bin\publish\win-x64\Resources`, tự kiểm tra gói). Thành công khi log có `GOI BAN GIAO:` → chạy `run-tests.bat regression` → bàn giao **nguyên thư mục** `IPGS.RemoteControl.CcuUI\bin\publish\win-x64\` (~350 MB).
- `build.bat -Release` chỉ để thử nhanh EXE — **KHÔNG dùng bàn giao** (thiếu agent Windows/ARM64). Không chép agent vào thư mục nguồn `CcuUI\Resources\`.
- Trên máy nhận: xoá bản cũ rồi mới chép (không chép đè), không để thư mục `scripts\`/repo cũ ở thư mục cha, cần .NET 8 Runtime x64.
- **KHÔNG** bàn giao `%APPDATA%\iPGS\RemoteControl\profiles.json` (mật khẩu/token mã hoá DPAPI theo user máy cũ → sang máy khác thành rỗng).
- **Bộ cài máy đích Windows:** `scripts\windows-agent\win-setup\build-win-setup.bat` (tự ghi đè `appsettings.json` gốc) → sửa `publish\KztekWinSetup\config.ini` (đổi `SshPassword` mặc định, giới hạn `AllowedClientIPs`; mỗi lần build bị ghi đè về mặc định) → chép nguyên thư mục `KztekWinSetup\` vào USB, chạy `run.bat` trên máy đích.
- Xác nhận trên máy nhận: log Thiết lập Kiosk có `📁 Bộ script:` trỏ vào `Resources\scripts\...` của chính thư mục app.
