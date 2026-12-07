# Quy trình BÀN GIAO bản build sang máy khác — IPGS Remote Control

> Áp dụng MỖI KHI đưa phần mềm sang máy/người khác dùng. Cập nhật: 2026-11-25.
> Nguyên tắc: chỉ bàn giao thư mục do `build-all.bat -Release` tạo ra — **copy NGUYÊN thư mục, xoá bản cũ trước khi chép (không chép đè)**.

Có 2 gói bàn giao:

| Gói | Dùng ở đâu | Thư mục bàn giao | Dung lượng |
|---|---|---|---|
| **A. Bản PC điều khiển (CCU)** | Máy Windows của người vận hành (remote, cài remote, thiết lập kiosk, cấu hình mạng…) | `IPGS.RemoteControl.CcuUI\bin\publish\win-x64\` | ~340–350 MB |
| **A2. Bản PC điều khiển cho Linux (CCU linux-x64)** | Máy Ubuntu/Lubuntu x64 của người vận hành (cùng chức năng gói A) | `IPGS.RemoteControl.CcuUI\bin\publish\linux-x64\` | ~310–320 MB |
| **B. Bộ cài máy đích Windows (KztekWinSetup)** | Chạy 1 lần trên máy Windows cần được remote (cài SSH + WinAgent) — chép USB | `publish\KztekWinSetup\` | ~85–90 MB |

Máy đích **Ubuntu / Lubuntu (x64)** và **board ARM64 DRM** KHÔNG có gói riêng: cài từ bản PC (nút "Cài remote" / "Thiết lập Kiosk") bằng tài nguyên nhúng trong `Resources\` của gói A.

---

## A. Bản PC điều khiển (CCU)

### A1. Build — 1 lệnh duy nhất (máy dev, thư mục gốc repo, PowerShell)

```
.\build-all.bat -Release
```

Script tự làm đủ 7 bước, lỗi bước nào là dừng và in `BUILD THAT BAI`:

| Bước | Việc |
|---|---|
| 1/7 | Đồng bộ `scripts\linux-kiosk`, `scripts\lubuntu-kiosk` → `CcuUI\Resources\scripts\` (mirror); `windows-agent` chỉ chép `install-win-agent.ps1` |
| 2/7, 3/7 | Xoá sạch → publish ZcuAgent linux-x64 → chép vào `CcuUI\Resources\zcu-agent\linux-x64` (loại `libhost*`/`libclr*` — G024) |
| 4/7 | Xoá sạch → publish WinAgent win-x64 self-contained → `IPGS.RemoteControl.WinAgent\publish\win-x64-sc` |
| 5/7 | Xoá sạch → publish ArmDrmAgent linux-arm64 self-contained → `IPGS.RemoteControl.ArmDrmAgent\publish\linux-arm64` |
| 6/7 | Build solution + xoá sạch → publish CCU → `IPGS.RemoteControl.CcuUI\bin\publish\win-x64` |
| 7/7 | Nhúng WinAgent + ArmDrmAgent vào `...\win-x64\Resources\{win-agent\win-x64, arm-drm-agent\linux-arm64}` (bỏ `*.pdb`, `agent-tls.pfx`, `agent.log`) rồi **tự kiểm tra gói**: đủ file bắt buộc · script trong gói trùng từng byte với `scripts\` nguồn · không có `libhost*`/`libclr*`, `*.pfx`, `agent.log` |

Thành công khi cuối log có dòng `GOI BAN GIAO: ...\bin\publish\win-x64`.

> ⚠️ `build.bat -Release` (chỉ build CCU) **KHÔNG dùng để bàn giao** — thiếu agent Windows/ARM64, script có thể chưa đồng bộ. Script sẽ in cảnh báo vàng.
> Agent **không** được chép vào thư mục nguồn `CcuUI\Resources\` (tránh phình build Debug/test ~160 MB và commit nhầm binary) — chỉ nhúng vào thư mục publish ở bước 7/7.

### A2. Kiểm tra trước khi bàn giao

1. `.\run-tests.bat regression` → phải báo `TAT CA TEST DAT`.
2. Log `bin\last-build.log` có dòng `[7/7] Goi ban giao hop le: ...` và `GOI BAN GIAO: ...`.

Nội dung gói (bước 7/7 đã tự kiểm tra):

| Đường dẫn trong thư mục win-x64 | Dùng cho |
|---|---|
| `IPGS.RemoteControl.CcuUI.exe` + các `.dll` | App |
| `Resources\scripts\linux-kiosk\`, `Resources\scripts\lubuntu-kiosk\` | Thiết lập Kiosk (2 tab Config máy tính / Config phần mềm) |
| `Resources\scripts\windows-agent\install-win-agent.ps1` | Cài remote máy Windows |
| `Resources\zcu-agent\linux-x64\` | Cài remote Ubuntu/Lubuntu |
| `Resources\dotnet-runtime\dotnet-runtime-8.0-linux-x64.tar.gz`, `Resources\*-deb\` | Cài offline trên Linux |
| `Resources\win-agent\win-x64\` (`IPGS.RemoteControl.WinAgent.exe`, `coreclr.dll`…) | Cài remote máy Windows |
| `Resources\arm-drm-agent\linux-arm64\` (`IPGS.RemoteControl.ArmDrmAgent`, `libcoreclr.so`…) | Cài remote board ARM64 DRM |

### A3. Chép sang máy nhận

1. **Xoá (hoặc đổi tên) thư mục bản cũ** trên máy nhận, rồi chép **nguyên** thư mục `win-x64\` sang (đổi tên tuỳ ý, VD `C:\KZTEK\RemoteControl\`). Không chép đè lên bản cũ — file thừa của bản cũ sẽ còn lại.
2. Không để kèm thư mục `scripts\`, `publish\` hay bản repo cũ ở thư mục cha của nơi đặt app (từ 2026-11-25 app đã ưu tiên bản nhúng, đây là lớp phòng thủ thứ hai).
3. Máy nhận cần **.NET 8 Runtime x64** (bản publish là framework-dependent). Kiểm tra: `dotnet --list-runtimes` → phải có dòng `Microsoft.NETCore.App 8.`. Chưa có → cài ".NET Runtime 8.0 (x64)" hoặc ".NET Desktop Runtime 8.0 (x64)".
4. Nếu chép qua Zalo/trình duyệt: chạy trong thư mục app `Get-ChildItem -Recurse | Unblock-File` (hoặc chuột phải `.exe` → Properties → Unblock).

### A4. KHÔNG bàn giao

- **Danh sách máy** (`%APPDATA%\iPGS\RemoteControl\profiles.json`): mật khẩu SSH và token mã hoá DPAPI theo **user Windows của máy cũ** → sang máy khác giải mã ra rỗng. Người nhận tự thêm máy / quét mạng / bấm "Lấy token của máy đích" và nhập lại mật khẩu.
- Thư mục `TestResults\`, `bin\last-build.log`, các thư mục `publish\` riêng của từng agent (đã nằm sẵn trong gói).

### A5. Xác nhận trên máy nhận

1. Mở app → danh sách máy (trống là bình thường) → thêm 1 máy → Remote được.
2. Thiết lập Kiosk → Deploy: nhật ký phải có dòng `📁 Bộ script: ...\Resources\scripts\linux-kiosk` (hoặc `lubuntu-kiosk`) **nằm trong thư mục app vừa chép**.
3. "Cài remote" thử 1 máy đích mỗi loại sẽ dùng (Ubuntu/Lubuntu, Windows, ARM64).

---

## A2. Bản PC điều khiển cho Linux (CCU `linux-x64`)

`.\build-all.bat -Release` (A1) **tự tạo thêm** gói Linux sau gói Windows (cùng bước 7/7), gói Windows `win-x64` giữ nguyên:

- Publish `CcuUI` `linux-x64` **self-contained** (`PublishSingleFile=false`) → `IPGS.RemoteControl.CcuUI\bin\publish\linux-x64\` — máy Linux **không cần cài .NET**.
- Nhúng `Resources\win-agent\win-x64` + `Resources\arm-drm-agent\linux-arm64` (bỏ `*.pdb`, `agent-tls.pfx`, `agent.log`), chép `scripts\run-ccu.sh` vào gốc gói.
- Tự kiểm tra: đủ file bắt buộc (`IPGS.RemoteControl.CcuUI`, `libcoreclr.so`, `run-ccu.sh`, script kiosk/windows-agent, `zcu-agent`, 3 agent, `dotnet-runtime-8.0-linux-x64.tar.gz`) · script trùng SHA256 với nguồn · không có `libhost*`/`libclr*` trong `zcu-agent`, không có `*.pfx`, `agent.log`.

Thành công khi cuối log có dòng `GOI BAN GIAO CCU LINUX: ...\bin\publish\linux-x64`.

### Chép và chạy trên máy Linux

1. Xoá bản cũ, chép **nguyên** thư mục `linux-x64\` sang máy Linux (USB/scp/ZIP, VD `~/KZTEK/RemoteControl/`).
2. Mở terminal trong thư mục đó và chạy:
   ```
   bash ./run-ccu.sh
   ```
   `run-ccu.sh` tự `chmod +x` cho `IPGS.RemoteControl.CcuUI` (phòng khi USB/ZIP làm mất quyền thực thi) rồi khởi chạy app.
3. Cần môi trường đồ hoạ (X11/Wayland). Danh sách máy lưu ở `~/.config/iPGS/RemoteControl/profiles.json`; mật khẩu SSH/token **không** mang từ máy Windows sang (DPAPI chỉ có trên Windows) — nhập lại trên máy Linux.

---

## B. Bộ cài máy đích Windows (KztekWinSetup)

1. Build (máy dev, cần dotnet SDK):
   ```
   .\scripts\windows-agent\win-setup\build-win-setup.bat
   ```
   → `publish\KztekWinSetup\` (WinAgent self-contained, OpenSSH, `run.bat`, `setup-windows.ps1`, `config.ini`). Script tự ghi đè `WinAgent\appsettings.json` bằng bản gốc trong source (token placeholder → mỗi máy đích tự sinh token riêng, không mang token/cấu hình test của máy dev).
2. Sửa `publish\KztekWinSetup\config.ini` theo nơi lắp đặt — **mỗi lần build lại file này bị ghi đè về mặc định**:
   - **đổi `SshPassword`** (mặc định `123456`),
   - `AllowedClientIPs` → dải mạng của máy điều khiển (VD `192.168.21.0/24`), không để `0.0.0.0/0`,
   - `AutoLogon`, `Token` (để trống = tự sinh).
3. Chép **nguyên** thư mục `KztekWinSetup\` vào USB → trên máy đích Windows 10/11 x64 chạy `run.bat` (tự xin quyền Administrator) → xem `ket-qua.txt`.
4. Bàn giao kèm cho người nhận: IP máy đích, `SshUser`/`SshPassword` đã đặt, cổng (SSH 22, agent 17600) để thêm máy trên bản PC.

---

## C. Ghi chú

- Mỗi lần sửa code agent / script: chạy lại `build-all.bat -Release` (A1→A2) trước khi bàn giao, rồi trên từng máy đích bấm "Cài lại remote" để nhận agent mới.
- Sau khi `build-all` đồng bộ, `CcuUI\Resources\scripts\windows-agent\` chỉ còn `install-win-agent.ps1` — các file USB/golden-image (OpenSSH-Win64.zip, autounattend.xml, win-setup\…) chỉ nằm ở `scripts\windows-agent\` nguồn và trong gói B.
- "Cài remote" máy Windows tải WinAgent self-contained (~82 MB, ~220 file) qua SFTP từng file → trên mạng chậm sẽ lâu hơn Linux/ARM (gói .tar.gz).
