---
task: fix-remote-app-install-drop
created: 2026-11-19
updated: 2026-11-19
status: done
workflow: WF-BUGFIX
priority: P1
---

# PLAN MASTER: Sửa lỗi rớt kết nối SFTP (10054) khi tải bộ cài `.deb` 141 MB & Timeout (10060) khi gỡ cài đặt ứng dụng từ xa trên `192.168.21.33`

> File này CHỈ chứa tổng quan và trạng thái. Chi tiết bằng chứng chẩn đoán trực tiếp trên `192.168.21.33`, phân tích Root Cause mã nguồn, thiết kế kiến trúc bản vá, danh sách Test Case theo Defect Cluster `C06-ProvisioningInstall` (Rule R16) và Handoff Payload nằm trong từng file `steps/STEP-*.md`.

## 1. Mô tả yêu cầu & Root Cause đã xác thực trên `192.168.21.33`

- **Hiện tượng lỗi user báo cáo trên `root@192.168.21.33`:**
  1. **Lỗi Gỡ cài đặt (`11:50:36` – `11:51:11`):**
     - `dpkg -P ilocker` đã chạy xong hoàn toàn (`[11:50:37]` → `[11:50:52]`: `Removing ilocker... Purging configuration files for ilocker...`), nhưng tại bước dọn dẹp `[11:50:52] 🧹 Đang dọn dẹp các shortcut (.desktop) còn sót lại...`, sau đúng 19 giây (`[11:51:11]`), ứng dụng báo lỗi:
       `LỖI: A connection attempt failed because the connected party did not properly respond after a period of time, or established connection failed because connected host has failed to respond.` (Winsock `10060 WSAETIMEDOUT`).
  2. **Lỗi Cài đặt / Upload SFTP (`11:53:23` – `11:53:43`):**
     - Khi tải gói `ilocker_latest_arm64_1.deb` (`141 MB`) lên `/root/ilocker_latest_arm64_1.deb`, sau đúng 19 giây (`11:53:24` → `11:53:43`), ứng dụng báo lỗi:
       `LỖI: An existing connection was forcibly closed by the remote host.` (Winsock `10054 WSAECONNRESET`).
  3. **Yêu cầu bổ sung của User:** *"thêm cả test case liên quan đến cài đặt/gỡ cài đặt (htai bị các tbao log như trên)"* (tuân thủ **Rule R16** — Defect Cluster `C06-ProvisioningInstall`).

- **Bằng chứng thực nghiệm từ `root@192.168.21.33` (`Linux aura 6.1.141 aarch64`, Rockchip RV1126B, Debian 13, `OpenSSH_10.0p2`):**
  1. **Cầu Wi-Fi ↔ Ethernet có PMTUD Black Hole ở ngưỡng `1438` byte ICMP payload (`1466` byte IP MTU):**
     - Máy host Windows (`192.168.21.71`, Wi-Fi MTU 1500) đi qua AP sang board `192.168.21.33` (`end0` MTU 1500): `ping -f -l 1472 192.168.21.33` mất **100% gói (2/2 timeout)**, trong khi `ping -f -l 1438`, `1400`, `1300` đạt **0% loss (3–7 ms)**.
  2. **Root Cause #1 — Lỗi SFTP Upload `141 MB` bị treo ở `0 bytes` và đứt kết nối sau 19s (`10054 WSAECONNRESET`):**
     - Kiểm tra trực tiếp `/proc/2090/fd/3` (phiên SFTP `12:52:38`) và `/proc/2327/fd/3` (phiên SFTP `12:53:24` tương ứng `11:53:24` giờ host) trên `.33`: cả 2 tiến trình `/usr/lib/openssh/sftp-server` vẫn còn treo trên board, giữ file `/root/ilocker_latest_arm64_1.deb (deleted)` với **`Size: 0`, `Blocks: 0`, `pos: 0`**, và `Modify = 12:53:24.692` → `Change = 12:53:43.688` (đúng **19.00 giây**!).
     - Nguyên nhân: `SshClientFactory.CreateSftp` tạo `SftpClient` với `BufferSize` mặc định của SSH.NET là **`32 KB` (`32,768` bytes)** và pipelining tới 100 gói `SSH_FXP_WRITE` đồng thời. Ngay khi `sftp.UploadFile` gửi xong `SSH_FXP_OPEN` (tạo file 0 byte lúc `.692s`) và bắt đầu bơm gói `SSH_FXP_WRITE` 32 KB đầu tiên, Windows TCP stack chia thành các TCP segment `1460` bytes (IP packet `1500` bytes > `1466` bytes). Cầu Wi-Fi↔Ethernet drop sạch 100% gói data 1500 bytes (PMTUD Black Hole — G005). Sau ~19 giây TCP retransmission timeout trên Windows, trong khối `finally` của `InstallAsync` (`RemoteAppInstallService.cs:561-574`), kết nối `ssh` (port `53422`, mở từ `11:53:23`) vẫn sống vì chỉ gửi gói nhỏ, nên đã chạy `rm -f '/root/ilocker_latest_arm64_1.deb'` lúc `12:53:43.688` (làm file chuyển sang trạng thái `(deleted)` ở `Size: 0`) rồi đóng `ssh` (`12:53:43`), trong khi socket SFTP (`port 53423`) bị hủy/reset với lỗi `10054`!
     - Đồng thời, `SshClientFactory.CreateSftp` chưa cấu hình `BufferSize` nhỏ (`<= 1200` bytes để mỗi gói `SSH_FXP_WRITE` + SSH framing + TCP/IP header luôn `< 1400` bytes, đi lọt 100% qua mọi cầu Wi-Fi↔Ethernet PMTUD Black Hole mà không bao giờ tạo IP packet 1500 bytes), chưa bật `KeepAliveInterval`, và chưa có cơ chế retry/resume hoặc tự hạ MTU/MSS khi upload file lớn.
  3. **Root Cause #2 — Lỗi Timeout `10060` sau 19s ở bước dọn shortcut `.desktop` trong `UninstallAsync` (`11:50:52` → `11:51:11`):**
     - Kiểm tra `/var/log/dpkg.log` và `journalctl --list-boots` trên `.33`:
       - Lúc `12:50:37` (board UTC+8, tức `11:50:37` giờ host UTC+7), `dpkg -P ilocker` bắt đầu chạy và lúc **`12:50:51`** đã ghi `status not-installed ilocker:arm64 <none>` (**gỡ cài đặt package đã thành công 100% trên đĩa**).
       - Tuy nhiên, ngay lúc `12:50:51`–`12:50:52`, board `.33` xảy ra **hard reboot/power cycle** (Boot `-1` kết thúc ở journal flushed `12:50:33`, Boot `0` khởi động kernel và lên mạng `end0: Link is Up` lúc `12:51:07`). Khi board tắt đột ngột giữa lúc `UninstallAsync` vừa bắt đầu bước `🧹 Đang dọn dẹp các shortcut (.desktop) còn sót lại...` (`11:50:52`), không có gói TCP FIN/RST nào gửi về PC.
       - Ở `RemoteAppInstallService.cs:732-759`, `UninstallAsync` thực hiện **5 lệnh `RunSudoCommand` rời rạc tuần tự** sau `dpkg -P`, và mỗi `RunSudoCommand` (`line 888-928`) dùng `cmd.BeginExecute()` + vòng lặp `while (!async.IsCompleted) { Drain(); Thread.Sleep(150); }` **KHÔNG CÓ `CommandTimeout`**, đồng thời `SshClientFactory.CreateSsh` **KHÔNG bật `KeepAliveInterval`**. Phiên SSH bị treo đợi TCP retransmission của Windows suốt 19 giây (`11:50:52` → `11:51:11`) rồi ném `SocketException (10060): A connection attempt failed because the connected party did not properly respond after a period of time, or established connection failed because connected host has failed to respond`.
       - Nghiêm trọng hơn: dù `dpkg -P ilocker` **đã gỡ xong 100% package (exit code 0)** ở bước trước, việc rớt mạng ở bước phụ dọn `.desktop` phía sau lại không được bọc best-effort / verify lại trạng thái package, làm toàn bộ `UninstallAsync` ném exception báo gỡ thất bại và UI không làm mới lại danh sách package đã cài!

## 2. Phạm vi & Ràng buộc

- **Workflow:** `WF-BUGFIX` (Priority: P1)
- **File code dự kiến sửa (Step 2):**
  - `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
  - `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`
  - `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`
  - `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs` (`[Trait("Cluster", "C06-ProvisioningInstall")]`)
  - `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs` (`[Trait("Cluster", "C06-ProvisioningInstall")]`)
- **Ràng buộc Step 1:** KHÔNG sửa bất kỳ file `.cs` nào trong Step 1; chỉ khảo sát, chẩn đoán `.33`, lập kế hoạch + thiết kế chi tiết và xuất `.docx`.

## 3. Phases & Steps

| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1 | Chẩn đoán thực tế trên `192.168.21.33`, Truy vết Root Cause (`RemoteAppInstallService` & `SshClientFactory`) & Thiết kế Fix + Test Plan (`C06-ProvisioningInstall`) | senior-developer, tech-lead | ✅ Hoàn thành | `steps/STEP-01-triage-and-design.md` | 2026-11-19 12:04 |
| 2 | Triển khai Fix C# (`SshClientFactory.cs`, `RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`), Bổ sung Unit & Fault-Injection Tests (`C06-ProvisioningInstall`, Rule R16) & Tech Lead Review (`/verify-pr`) | senior-developer, tech-lead | ✅ Hoàn thành | `steps/STEP-02-implement-and-tests.md` | 2026-11-19 12:22 |
| 3 | Kiểm thử thực tế Cài đặt / Gỡ cài đặt trên `192.168.21.33`, Full Regression (`Status!=KnownDefect`), cập nhật `CODE-GRAPH`/`GOTCHAS`/`TEST-CATALOG` & QA Sign-off | qa-engineer, qa-lead, devops-engineer | ✅ Hoàn thành | `steps/STEP-03-verify-and-regression.md` | 2026-11-19 |

## 4. Artifacts dự kiến (tổng)

- [x] `docs/plans/PLAN-fix-remote-app-install-drop-2026-11-19/PLAN-MASTER.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fix-remote-app-install-drop-2026-11-19/steps/STEP-01-triage-and-design.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fix-remote-app-install-drop-2026-11-19/steps/STEP-02-implement-and-tests.md` (+ `.docx`)
- [x] `docs/plans/PLAN-fix-remote-app-install-drop-2026-11-19/steps/STEP-03-verify-and-regression.md` (+ `.docx`)
- [x] `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
- [x] `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`
- [x] `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`
- [x] `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs`
- [x] `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs`
- [x] `code-graph/CODE-GRAPH.md`, `.gemini/shared/GOTCHAS.md`, `docs/testing/TEST-CATALOG.md` (+ `.docx`)

## 5. Lịch sử cập nhật

| Ngày | Cập nhật | Agent |
|------|----------|-------|
| 2026-11-19 | Khởi tạo plan `PLAN-fix-remote-app-install-drop-2026-11-19` và hoàn thành Bước 1: chẩn đoán read-only trên `root@192.168.21.33`, xác định chính xác nguyên nhân lỗi SFTP 141 MB (`10054` ở `Size: 0` do `BufferSize = 32 KB` đụng PMTUD Black Hole `1438` byte) và lỗi Uninstall (`10060` ở bước dọn `.desktop` sau khi `dpkg -P` đã hoàn tất 100%), thiết kế giải pháp toàn diện và bộ test `C06-ProvisioningInstall` (Rule R16) | senior-developer, tech-lead |
| 2026-11-19 | Hoàn thành Bước 2: triển khai fix trong `SshClientFactory.cs`, `RemoteAppInstallService.cs`, `RemoteAppInstallWindow.axaml.cs`; bổ sung 8 unit & fault-injection tests mới trong `SshClientFactoryTests.cs` và `RemoteAppManagementTests.cs` (`C06-ProvisioningInstall`: 209/209 PASS, full regression: 909/909 PASS); Tech Lead review & APPROVED | senior-developer, tech-lead |
| 2026-11-19 | Hoàn thành Bước 3: kiểm thử E2E thực tế trên `root@192.168.21.33` với gói thật `ilocker_latest_arm64_1.deb` (`148,862,548` bytes = `141.97 MB`) — tự động hạ `end0` MTU `1500`→`1400`, upload & cài đặt `141.97 MB` (`0` lỗi `10054`), `UninstallAsync("ilocker")` hoàn tất trong `34.22 s` (`0` lỗi `10060`, `0` reboot board), cài lại & `LaunchAsync("ilocker")` (`SVC_ACTIVE=active`, `UPLOADS_LEFT=NONE`, `PS_SFTP=NONE`); chạy Release build (`0 Warning(s), 0 Error(s)`), `Cluster=C06-ProvisioningInstall` (`209/209 Passed`), `Status!=KnownDefect` (`909 Passed, 0 Failed, 36 Skipped, 945 Total`); cập nhật `GOTCHAS.md` (`G050`), `CODE-GRAPH.md` (`v5.1`), `TEST-CATALOG.md`, xuất `.docx` (Rule R1) và QA Lead ký duyệt **APPROVED — 0 P0/P1** | qa-engineer, qa-lead, devops-engineer |

---
**Status icons:** ⬜ Pending | 🔄 In Progress | ✅ Hoàn thành | 🛑 Blocked | ⏭️ Skipped
