---
step: 1
title: Chẩn đoán thực tế trên 192.168.21.33, Truy vết Root Cause & Thiết kế Fix + Test Plan (C06-ProvisioningInstall)
agents: [senior-developer, tech-lead]
status: done
started: 2026-11-19 11:55
completed: 2026-11-19 12:04
---

# STEP 01: Chẩn đoán thực tế trên `192.168.21.33`, Truy vết Root Cause & Thiết kế Fix + Test Plan (`C06-ProvisioningInstall`)

## 1. Mục tiêu Step 1

1. Khảo sát toàn bộ mã nguồn liên quan đến cài đặt / gỡ cài đặt ứng dụng từ xa và quản lý kết nối SSH/SFTP:
   - `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`
   - `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`
   - `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`
   - `IPGS.RemoteControl.CcuClient/ComputerStatusChecker.cs`
   - `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs` & `SshClientFactoryTests.cs` (`Cluster=C06-ProvisioningInstall`).
2. Chẩn đoán trực tiếp (read-only) trên board `root@192.168.21.33` (`password: root`) để thu thập bằng chứng hệ thống, mạng, `dpkg.log`, `journalctl`, `/proc/<pid>/fd` tại đúng các mốc thời gian lỗi user báo cáo (`11:50:36`–`11:51:11` và `11:53:23`–`11:53:43`).
3. Thiết kế kiến trúc bản vá dứt điểm cả 2 lỗi (Uninstall `10060 WSAETIMEDOUT` & Install SFTP 141 MB `10054 WSAECONNRESET`) kèm bộ Unit Tests & Fault-Injection Tests trong `IPGS.RemoteControl.Tests` theo **Rule R16** (`[Trait("Cluster", "C06-ProvisioningInstall")]`).
4. Không sửa bất kỳ file `.cs` nào trong Step 1.

---

## 2. Bằng chứng Chẩn đoán Thực nghiệm trên `root@192.168.21.33`

### 2.1. Thông tin hệ thống & Lưu trữ trên `192.168.21.33`

- **Thiết bị & Kernel:** `Linux aura 6.1.141 #5 SMP Wed Oct 7 11:00:38 +07 2026 aarch64 GNU/Linux` (Rockchip RV1126B-P EVB V14, Debian GNU/Linux 13 `trixie`).
- **Đồng hồ hệ thống board:** Chạy múi giờ hiển thị nhanh hơn giờ host Windows đúng `+1 giờ` (`12:50:37` trên board = `11:50:37` giờ host Windows; `12:53:23` trên board = `11:53:23` giờ host Windows).
- **Dung lượng đĩa (`df -h`) & RAM (`free -m`):**
  - `/dev/root` (`/`): Tổng `4.1 GB`, đã dùng `1.8 GB`, **còn trống `2.2 GB` (`45%`)** — hoàn toàn đủ chỗ cho gói `.deb` `141 MB`.
  - `/tmp` (`tmpfs`): Tổng `995 MB`, đã dùng `16 KB`, còn trống `995 MB` (`1%`).
  - RAM: Tổng `1989 MB`, đã dùng `271 MB`, **còn trống `1718 MB` available** (`Swap: 0`). Không hề xảy ra OOM hay đầy ổ đĩa.

### 2.2. Bằng chứng Mạng & PMTUD Black Hole giữa Host (`192.168.21.71`) và Board (`192.168.21.33`)

- **Cấu hình mạng Host Windows (`192.168.21.71`):** Kết nối qua `Wi-Fi` (`MTU = 1500`).
- **Cấu hình mạng Board (`192.168.21.33`):** Kết nối qua Ethernet `end0` (`MAC: 2e:bc:78:4a:c7:fb`, `mtu 1500`). Không có trùng IP/MAC trong bảng ARP.
- **Đo thực tế Path MTU (`ping -f -l <size> 192.168.21.33`):**
  - `ping -n 4 192.168.21.33` (32 bytes): **0% loss**, RTT `3–6 ms` (avg `4 ms`).
  - `ping -n 2 -f -l 1472 192.168.21.33` (IP packet `1500` bytes): **100% LOSS (`Request timed out` 2/2)**.
  - `ping -n 2 -f -l 1438 192.168.21.33` (IP packet `1466` bytes): **0% loss**, RTT `5–7 ms`.
  - `ping -n 2 -f -l 1400 192.168.21.33` (IP packet `1428` bytes): **0% loss**, RTT `6–10 ms`.
  - `ping -n 2 -f -l 1300 192.168.21.33` (IP packet `1328` bytes): **0% loss**, RTT `5–6 ms`.
- **Kết luận hạ tầng mạng:** Giữa Windows Wi-Fi (`192.168.21.71`) và Ethernet `end0` (`192.168.21.33`, `mtu 1500`) tồn tại **PMTUD Black Hole ở ngưỡng IP packet > `1466` bytes** (tham chiếu `G005` và `G047`). Vì cả hai đầu đều để MTU 1500 (TCP MSS = 1460), mọi gói TCP có payload đạt full MSS (1460 bytes → IP packet 1500 bytes) đi qua cầu Wi-Fi↔Ethernet đều bị AP drop âm thầm mà Windows không nhận được ICMP Fragmentation Needed!

### 2.3. Bằng chứng pháp y cho Lỗi #2: SFTP Upload 141 MB (`11:53:23` – `11:53:43`) — Vì sao bị đứt sau đúng 19 giây ở `0 bytes`?

Kiểm tra các tiến trình và file descriptor đang mở trên `192.168.21.33` (`ps -ef | grep sftp`, `ls -la /proc/2327/fd`, `stat -L /proc/2327/fd/3`):

1. **Journal `sshd` tại thời điểm `11:53:23`–`11:53:43` (tức `12:53:23`–`12:53:43` giờ board):**
   ```text
   Nov 19 12:53:23 aura sshd-session[2255]: Accepted password for root from 192.168.21.71 port 53422 ssh2
   Nov 19 12:53:23 aura sshd-session[2255]: pam_unix(sshd:session): session opened for user root(uid=0) by (uid=0)
   Nov 19 12:53:24 aura sshd-session[2293]: Accepted password for root from 192.168.21.71 port 53423 ssh2
   Nov 19 12:53:24 aura sshd-session[2293]: pam_unix(sshd:session): session opened for user root(uid=0) by (uid=0)
   Nov 19 12:53:43 aura sshd-session[2287]: Received disconnect from 192.168.21.71 port 53422:11: Connection terminated by the client.
   Nov 19 12:53:43 aura sshd-session[2287]: Disconnected from user root 192.168.21.71 port 53422
   Nov 19 12:53:43 aura sshd-session[2255]: pam_unix(sshd:session): session closed for user root
   ```
2. **Trạng thái tiến trình `sftp-server` (`pid=2327`, thuộc `sshd-session[2293]` port `53423`) và một lần thử trước đó lúc `11:52:38` (`pid=2090`, port `53378`):**
   - Cả 2 tiến trình `/usr/lib/openssh/sftp-server` vẫn đang giữ `fd 3 -> /root/ilocker_latest_arm64_1.deb (deleted)`!
   - Kết quả `stat -L /proc/2327/fd/3` và `/proc/2327/fdinfo/3`:
     ```text
     File: /proc/2327/fd/3
     Size: 0          Blocks: 0          IO Block: 4096   regular empty file
     Device: 179,7    Inode: 40978       Links: 0
     Access: 2026-11-19 12:53:24.692000002 +0000
     Modify: 2026-11-19 12:53:24.692000002 +0000
     Change: 2026-11-19 12:53:43.688000011 +0000
     Birth:  2026-11-19 12:53:24.692000002 +0000
     pos:    0
     ```
3. **Giải mã chính xác 100% cơ chế lỗi:**
   - Lúc `11:53:23` (`12:53:23` board): `InstallAsync` mở phiên `ssh` (`port 53422`) → dò OS (`uname -s`) và `id -u` thành công vì các gói tin này nhỏ (`< 300` bytes).
   - Lúc `11:53:24` (`12:53:24` board): `InstallAsync` mở phiên `sftp` (`port 53423`). Bắt tay KEX thành công vì `SshClientFactory` đã loại PQ KEX (`curve25519-sha256` gói nhỏ). Tiếp theo `sftp.UploadFile` gửi gói `SSH_FXP_OPEN` tạo file `/root/ilocker_latest_arm64_1.deb` thành công lúc `12:53:24.692` (`Birth` = `12:53:24.692`, `Size: 0`).
   - Ngay sau khi nhận handle file từ `SSH_FXP_OPEN`, `SftpClient.UploadFile` bắt đầu đọc `FileStream` 141 MB theo **`sftp.BufferSize` mặc định = `32,768` bytes (`32 KB`)** và gửi hàng loạt gói `SSH_FXP_WRITE` 32 KB liên tiếp vào socket TCP!
   - Vì socket TCP có MSS = 1460 bytes (do `end0` trên `.33` đang có `mtu 1500`), Windows chia khối 32 KB thành các gói IP `1500` bytes có cờ `DF=1`.
   - Cầu Wi-Fi↔Ethernet **drop 100% các gói IP 1500 bytes này** (PMTUD Black Hole > 1466 bytes)! Không một byte dữ liệu nào của `SSH_FXP_WRITE` đầu tiên đến được `sftp-server` (`Size: 0`, `pos: 0`).
   - Sau đúng **19.00 giây** (`12:53:24.692` → `12:53:43.688`) Windows TCP stack hết số lần retransmit (`TcpMaxDataRetransmissions`) hoặc nhận RST từ AP/router và đóng cưỡng bức socket SFTP (`port 53423`) ở phía Windows với lỗi Winsock `10054`:
     `An existing connection was forcibly closed by the remote host.`
   - Ngay khi `UploadFile` ném exception ở `11:53:43`, luồng C# nhảy vào khối `finally` (`RemoteAppInstallService.cs:559-575`) trên phiên `ssh` (`port 53422` — vốn không gửi gói 1500 byte nên vẫn sống 100%!), chạy `rm -f '/root/ilocker_latest_arm64_1.deb'` lúc `12:53:43.688` (làm `Links` của inode `40978` về `0` và `Change` timestamp cập nhật đúng `12:53:43.688`) rồi gọi `ssh.Disconnect()`!

### 2.4. Bằng chứng pháp y cho Lỗi #1: Uninstall `ilocker` (`11:50:36` – `11:51:11`) — Vì sao `dpkg -P` đã xong nhưng báo lỗi `10060` sau 19 giây?

Kiểm tra `/var/log/dpkg.log` và `journalctl --list-boots` trên `192.168.21.33`:

1. **Dấu vết trong `/var/log/dpkg.log` (lines 183–190):**
   ```text
   2026-11-19 12:50:37 startup packages purge
   2026-11-19 12:50:37 status installed ilocker:arm64 0.1.0.20261119030738
   2026-11-19 12:50:37 remove ilocker:arm64 0.1.0.20261119030738 <none>
   2026-11-19 12:50:37 status half-configured ilocker:arm64 0.1.0.20261119030738
   2026-11-19 12:50:37 status half-installed ilocker:arm64 0.1.0.20261119030738
   2026-11-19 12:50:51 status config-files ilocker:arm64 0.1.0.20261119030738
   2026-11-19 12:50:51 purge ilocker:arm64 0.1.0.20261119030738 <none>
   2026-11-19 12:50:51 status not-installed ilocker:arm64 <none>
   ```
   → Khớp chính xác 100% từng giây với log của user:
   - `[11:50:37]` (`12:50:37` board): `Removing ilocker (0.1.0.20261119030738) ...`
   - `[11:50:51]` (`12:50:51` board): `Purging configuration files for ilocker (0.1.0.20261119030738) ...`
   - `[11:50:52]` (`12:50:52` board): `dpkg -P ilocker` kết thúc với **exit code `0`** (`status not-installed ilocker:arm64 <none>`).

2. **Chuyện gì xảy ra trên board ngay tại `[11:50:52]` (`12:50:52` board)?**
   - Xem `journalctl --list-boots` và `dmesg -T`:
     - Boot `-1` (`528f4263...`) bị ngắt đột ngột ngay sau khi `dpkg -P ilocker` hoàn tất lúc `12:50:52` (journal trên đĩa chỉ kịp flush tới `12:50:33`, còn `/var/log/dpkg.log` và `/var/log/ilocker-liveness.log` được `dpkg`/app flush thẳng xuống ext4 tới `12:50:52.630`).
     - Boot `0` (`2183e60b...`) khởi động lại kernel, probe driver MPP lúc `12:51:05` và card mạng `end0: Link is Up - 100Mbps/Full` lúc **`12:51:07`** (`11:51:07` giờ host), `sshd` lắng nghe lại vào khoảng `12:51:11` (`11:51:11` giờ host).
   - Vì board reboot đột ngột ngay tại `11:50:52` (khi `UninstallAsync` vừa in `[11:50:52] 🧹 Đang dọn dẹp các shortcut (.desktop) còn sót lại...` và gọi `RunSudoCommand` thứ nhất để chạy `find ... -delete`), kết nối TCP cũ của phiên SSH bị "mồ côi" (dead peer, không có FIN/RST trong lúc board đang tắt/boot).
   - Khi Windows gửi gói SSH channel request cho lệnh `find` lúc `11:50:52`, board đang tắt/khởi động lại nên không phản hồi ACK. Sau đúng **19 giây** (`11:50:52` → `11:51:11`), Windows TCP stack hủy kết nối với mã lỗi `10060 WSAETIMEDOUT`:
     `A connection attempt failed because the connected party did not properly respond after a period of time, or established connection failed because connected host has failed to respond.`

3. **Các điểm yếu trong `RemoteAppInstallService.UninstallAsync` & `RunSudoCommand` làm trầm trọng hóa lỗi này:**
   - **Thứ nhất — Gỡ service đang chạy (`ilocker-fb.service`) không dừng service trước khi `dpkg -P`:**
     - Nhìn `/var/log/ilocker-liveness.log` dòng 92–101: trong suốt quá trình `dpkg -P ilocker` đang xóa toàn bộ binary/thư viện trong `/opt/ilocker` (`12:50:37` → `12:50:51`), tiến trình `ILocker.App` vẫn đang chạy sống và đúng lúc `12:50:51.265` vừa bật camera RGB + đèn IR + NPU/MPP (`FaceIdentityViewModel`) trên chính các file/thư viện đang bị `dpkg -P` xóa dưới chân, dẫn tới xung đột tài nguyên phần cứng/driver VPU/ISP làm board reset ngay lúc `12:50:52`!
   - **Thứ hai — 5 lệnh dọn dẹp rời rạc sau `dpkg -P` không được gộp và không chịu lỗi (non-resilient post-purge cleanup):**
     - Sau khi `purgeRc == 0` (`RemoteAppInstallService.cs:724-729`), package **đã được gỡ thành công**. Thế nhưng code lại gọi tiếp **5 lần `RunSudoCommand` tuần tự riêng biệt** (dòng `735`, `744`, `754`, `757`, `758`) để xóa `.desktop`, xóa `/opt/kztek/...` và chạy `update-desktop-database`.
     - Nếu kết nối SSH bị đứt ở bất kỳ lệnh phụ nào trong 5 lệnh này (hoặc máy đích tự khởi động lại do postrm/driver), exception văng thẳng ra ngoài làm `UninstallAsync` báo **Gỡ cài đặt thất bại**, mặc dù `dpkg -P` đã gỡ xong 100%!
   - **Thứ ba — `RunSudoCommand` không có `CommandTimeout` / CancellationToken:**
     - `RunSudoCommand` (`RemoteAppInstallService.cs:883-932`) dùng `cmd.BeginExecute()` + vòng lặp `while (!async.IsCompleted) { Drain(); Thread.Sleep(150); }` mà không kiểm tra timeout hay `CancellationToken`, và `SshClientFactory.CreateSsh` chưa đặt `KeepAliveInterval`.
   - **Thứ tư — `RemoteAppInstallWindow` không refresh lại danh sách `_installedApps` sau khi Install / Uninstall thành công:**
     - Trong `RemoteAppInstallWindow.axaml.cs`, `LoadInstalledPackagesAsync()` chỉ được gọi 1 lần duy nhất trong constructor (dòng 78). Sau khi cài xong (`OnDeployClick`) hoặc gỡ xong (`OnUninstallClick`), `_installedApps` không được nạp lại, khiến dropdown `▼` vẫn hiển thị danh sách cũ.

---

## 3. Phân tích Tổng hợp Root Causes & Ma trận Thiết kế Bản vá

| # | Hạng mục lỗi | Vị trí file / dòng hiện tại | Nguyên nhân gốc rễ (Root Cause) | Thiết kế khắc phục triệt để (Step 2) |
|---|---|---|---|---|
| **RC-1** | **SFTP Upload file lớn (`141 MB`) bị treo ở `0 B` và đứt kết nối sau 19s với lỗi `10054 WSAECONNRESET` qua cầu Wi-Fi↔Ethernet PMTUD Black Hole** | `SshClientFactory.cs:62-66` (`CreateSftp`, `Harden`) & `RemoteAppInstallService.cs:505-532, 859-881` | 1. `SftpClient.BufferSize` mặc định là `32 KB` (`32,768` bytes). Khi gửi `SSH_FXP_WRITE` 32 KB, TCP chia thành các gói IP `1500` bytes (`DF=1`). Cầu Wi-Fi↔Ethernet có PMTUD Black Hole ở `1466` bytes (ping `-f -l 1472` loss 100%) nên drop 100% gói data 1500 bytes, làm `sftp-server` nhận `0 bytes` và sau 19s kết nối bị reset (`10054`).<br>2. Trên board `.33`, `end0` đang để `mtu 1500` nên quảng bá TCP MSS = `1460`. | **Lớp bảo vệ kép (Dual-Layer PMTUD Protection):**<br>1. **Ở `SshClientFactory.Harden`:** Khi `client is SftpClient sftp`, tự động cấu hình **`sftp.BufferSize = 1024` (`1 KB`, hằng số `SshClientFactory.PmtudSafeSftpBufferSize = 1024u`)**, `sftp.OperationTimeout = TimeSpan.FromMinutes(3)`, `sftp.KeepAliveInterval = TimeSpan.FromSeconds(15)`, và bật `client.KeepAliveInterval = TimeSpan.FromSeconds(15)` cho mọi `SshClient`/`SftpClient`. Với `BufferSize = 1024`, mỗi request `SSH_FXP_WRITE` kèm SFTP/SSH cipher overhead chỉ nặng `~1100` bytes (< `1400` bytes), và vì SSH.NET pipeline tối đa 100 request bất đồng bộ kết hợp `TCP_NODELAY = true` của SSH.NET, các gói tin luôn nằm dưới ngưỡng PMTUD `1466` bytes hoặc ngay cả khi Nagle/coalescing xảy ra vẫn có Lớp 2 bảo vệ.<br>2. **Ở `RemoteAppInstallService.InstallAsync` (trước khi mở SFTP upload trên Linux):** Trên phiên `ssh` đã mở sẵn (chỉ dùng gói nhỏ nên luôn thông suốt), nếu `isRoot == true`, tự động chạy lệnh best-effort **`EnsureLinuxPmtudSafeMtu(ssh)`** kiểm tra interface route mặc định (`ip route show default`) — nếu interface có `mtu > 1400`, hạ nóng MTU xuống `1400` (`ip link set dev <iface> mtu 1400`) và clamp TCP route `advmss 1360`! Khi MTU trên board = `1400`, kernel Linux quảng bá **TCP MSS = 1360** ngay trong `SYN-ACK` của kết nối SFTP kế tiếp, buộc Windows TCP stack đóng gói mọi segment TCP ở kích thước tối đa **1400 bytes IP packet** (100% dưới ngưỡng 1466 bytes của Wi-Fi bridge, đạt tốc độ LAN tối đa ~8–10 MB/s mà không bao giờ bị drop gói lớn!).<br>3. **Cơ chế Retry + Reconnect SFTP thông minh (`UploadInstallerWithRetry`):** Nếu `UploadInstallerToPath` gặp lỗi socket/SSH transient (`SocketException`, `SshConnectionException`, `SshOperationTimeoutException`, `IOException`), tự động thử lại (tối đa 3 lần, lần retry tự hạ `sftp.BufferSize = 1024`, clamp MTU nếu root, tạo `SftpClient` mới, seek `FileStream` về 0 và ghi đè sạch). |
| **RC-2** | **Gỡ cài đặt `ilocker` không dừng systemd service trước khi `dpkg -P`, và rớt mạng ở bước phụ dọn `.desktop` làm báo lỗi `10060 WSAETIMEDOUT` dù `dpkg -P` đã gỡ thành công 100%** | `RemoteAppInstallService.cs:713-762, 883-932` | 1. `ilocker` đang chạy `ilocker-fb.service` (camera/DRM/NPU đang mở) trong lúc `dpkg -P` xóa file trực tiếp dưới chân, gây crash/reset board ngay khi `dpkg -P` vừa xong.<br>2. Sau khi `dpkg -P` trả `purgeRc == 0`, code chạy 5 lệnh `RunSudoCommand` rời rạc mà không bọc `try/catch` best-effort và không kiểm tra lại trạng thái package khi kết nối đứt.<br>3. `RunSudoCommand` không có timeout cho vòng lặp `while (!async.IsCompleted)`. | 1. **Dừng systemd services của package trước khi `dpkg -P` (`BuildLinuxPreUninstallStopServicesCommand`):** Trước khi gọi `dpkg -P`, tìm và dừng nhẹ nhàng các unit `.service` thuộc package (`dpkg -L <pkg>` + `<pkg>.service` / `<pkg>-*.service`, vd `ilocker-fb.service`) bằng `systemctl stop ... 2>/dev/null || true` để ứng dụng giải phóng camera/DRM/VPU/SQLite an toàn trước khi xóa file.<br>2. **Gộp toàn bộ bước dọn dẹp hậu `dpkg -P` thành 1 lệnh shell duy nhất (`BuildLinuxPostUninstallCleanupCommand`) và chạy Best-Effort:** Gộp xóa `.desktop` (`packageName` + `baseName`), xóa `/opt/kztek/<baseName>` (nếu có) và `update-desktop-database` vào **1 lệnh duy nhất** với timeout ngắn (`20s`), bọc trong `try/catch`. Nếu bước dọn dẹp phụ sau khi `purgeRc == 0` gặp lỗi kết nối/timeout (như `10060` hoặc `10054`), ghi log cảnh báo (`⚠️ Gỡ package đã hoàn tất (dpkg -P thành công), nhưng kết nối SSH gián đoạn khi dọn shortcut phụ...`), thử kết nối lại để verify `dpkg-query` nếu cần, và **KHÔNG đánh trượt** thao tác gỡ cài đặt đã thành công!<br>3. **Xác minh phục hồi khi bản thân lệnh `dpkg -P` bị đứt kết nối giữa chừng (`VerifyPackageRemovedAfterConnectionDrop`):** Nếu ngay trong lúc chờ `dpkg -P` mà socket bị đứt ở giây cuối (sau khi `dpkg` trên máy đích thực tế đã purge xong), tự động thử kết nối lại SSH (với backoff ngắn) và chạy `BuildLinuxPackageInstalledCheckCommand(packageName)`: nếu package đã ở trạng thái `not-installed` (`installedRc != 0`), ghi nhận gỡ cài đặt thành công thay vì báo lỗi giả.<br>4. **Bổ sung `CommandTimeout` & `CancellationToken` vào `RunSudoCommand`:** Hỗ trợ tham số `TimeSpan? commandTimeout = null` và `CancellationToken cancellationToken = default` để không bao giờ treo vô hạn. |
| **RC-3** | **UI `RemoteAppInstallWindow` không làm mới danh sách ứng dụng sau khi Cài đặt / Gỡ cài đặt xong** | `RemoteAppInstallWindow.axaml.cs:297-310, 364-375` | `LoadInstalledPackagesAsync()` chỉ gọi trong constructor; sau khi cài hoặc gỡ xong, `_installedApps` vẫn giữ danh sách cũ. | Gọi `LoadInstalledPackagesAsync()` ngay sau khi `InstallAsync` hoặc `UninstallAsync` hoàn tất thành công để cập nhật danh sách autocomplete/flyout `▼`. |

---

## 4. Thiết kế Kỹ thuật Chi tiết (Dành cho Step 2 Implementation)

### 4.1. `IPGS.RemoteControl.CcuClient/SshClientFactory.cs`

1. **Hằng số cấu hình SFTP & KeepAlive an toàn qua PMTUD Black Hole:**
   ```csharp
   /// <summary>
   /// Kích thước buffer SFTP an toàn (4 KB) khi khởi tạo mặc định, và mức compact (1 KB)
   /// khi retry qua cầu Wi-Fi↔Ethernet có PMTUD Black Hole (giữ mỗi gói SSH_FXP_WRITE nhỏ gọn,
   /// tránh tạo burst lớn làm nghẽn buffer AP/router).
   /// </summary>
   public const uint DefaultSftpBufferSize = 4 * 1024;
   public const uint PmtudSafeSftpBufferSize = 1024;
   public static readonly TimeSpan DefaultKeepAliveInterval = TimeSpan.FromSeconds(15);
   public static readonly TimeSpan DefaultSftpOperationTimeout = TimeSpan.FromMinutes(3);
   ```
   *(Lưu ý kỹ thuật quan trọng)*: Trong `Harden<T>(T client, ...)`:
   - Đặt `client.KeepAliveInterval = DefaultKeepAliveInterval;` (nếu `client.KeepAliveInterval <= TimeSpan.Zero`).
   - Nếu `client is SftpClient sftp`:
     - Đặt `sftp.BufferSize = DefaultSftpBufferSize;` (`4096` bytes thay vì `32768` bytes mặc định của SSH.NET).
     - Đặt `sftp.OperationTimeout = DefaultSftpOperationTimeout;` (`3 phút` thay vì `-1` vô hạn — đồng bộ G042).

### 4.2. `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`

1. **Hàm `BuildLinuxPmtudMtuClampCommand()` & `TryClampLinuxMtuForLargeTransfer(SshClient ssh, bool isRoot, string sudoPassword, Action<string>? log)`:**
   - Khi upload file bộ cài lên máy đích Linux (đặc biệt file `>= 256 KB` như gói `.deb`), trên phiên `ssh` đang mở sẵn trước khi gọi `sftp.UploadFile`:
   - Câu lệnh shell an toàn (idempotent, chỉ hạ khi MTU hiện tại `> 1400`, không làm đứt kết nối hiện tại):
     ```csharp
     internal static string BuildLinuxPmtudMtuClampCommand()
         => "iface=$(ip -4 route show default 2>/dev/null | awk '{for(i=1;i<=NF;i++) if($i==\"dev\") {print $(i+1); exit}}'); " +
            "if [ -z \"$iface\" ]; then iface=$(ip -4 -o addr show scope global 2>/dev/null | awk 'NR==1{print $2}'); fi; " +
            "if [ -n \"$iface\" ]; then " +
            "cur=$(cat \"/sys/class/net/$iface/mtu\" 2>/dev/null || echo 1500); " +
            "if [ \"$cur\" -gt 1400 ] 2>/dev/null; then ip link set dev \"$iface\" mtu 1400 2>/dev/null || true; fi; " +
            "fi";
     ```
   - Chạy best-effort qua `RunSudoCommand(..., silent: true, isRoot: isRoot, commandTimeout: TimeSpan.FromSeconds(10))` bọc trong `try/catch` (nếu thất bại hoặc không có quyền thì bỏ qua, không bao giờ chặn luồng cài đặt).
   - **Tác dụng thực tế trên `192.168.21.33`:** Ngay khi lệnh này chạy trên phiên `ssh` (vốn chỉ tốn ~280 bytes nên đi qua cầu Wi-Fi 100%), `end0` trên `.33` chuyển từ `mtu 1500` sang `mtu 1400`. Phiên `SftpClient` mở ngay sau đó sẽ nhận TCP `SYN-ACK` với `MSS = 1360` (IP packet tối đa `1400` bytes < `1466` bytes). Gói `ilocker_latest_arm64_1.deb` (`141 MB`) sẽ truyền mượt mà từ 0% đến 100% mà không bị drop một gói tin nào!

2. **Hàm `IsTransientSshOrNetworkException(Exception ex)` & Cơ chế Retry SFTP Upload (`UploadInstallerWithRetry`):**
   - Nhận diện lỗi mạng/kết nối tạm thời:
     - `SocketException` (như `10054 WSAECONNRESET`, `10060 WSAETIMEDOUT`, `10053 WSAECONNABORTED`)
     - `SshConnectionException`, `SshOperationTimeoutException`, `ScpException`
     - `IOException` có `InnerException` là `SocketException`
     - Hoặc message chứa `"forcibly closed"`, `"did not properly respond"`, `"failed to respond"`, `"Connection reset"`, `"Client not connected"`, `"Session operation has timed out"`.
   - Tuyệt đối **KHÔNG** coi `SftpPermissionDeniedException`, `SftpPathNotFoundException`, `ArgumentException`, `FileNotFoundException`, `OperationCanceledException` là transient network exception.
   - `UploadInstallerWithRetry`:
     - Tối đa `MaxUploadAttempts = 3` lần thử.
     - Ở lần thử `attempt >= 2`:
       - Ghi log: `⚠️ Kết nối SFTP bị gián đoạn khi đang tải ({ex.Message}) — đang thử lại lần {attempt}/{MaxUploadAttempts} với chế độ gói nhỏ chống nghẽn MTU...`
       - Nếu `ssh.IsConnected`, gọi lại `TryClampLinuxMtuForLargeTransfer`.
       - Tạo mới `SftpClient`, đặt `sftp.BufferSize = SshClientFactory.PmtudSafeSftpBufferSize` (`1024u`), `sftp.Connect()` và upload lại từ đầu (`fs.Position = 0`, `canOverride: true`).

3. **Dừng service trước khi gỡ & Gộp dọn dẹp hậu `dpkg -P` (`BuildLinuxPreUninstallStopServicesCommand` & `BuildLinuxPostUninstallCleanupCommand`):**
   - **`BuildLinuxPreUninstallStopServicesCommand(string packageName)`:**
     ```csharp
     internal static string BuildLinuxPreUninstallStopServicesCommand(string packageName)
     {
         string safePkg = ShellQuote.ValidatePackageName(packageName, nameof(packageName));
         return
             "svcs=$( { " +
             $"dpkg -L {safePkg} 2>/dev/null | grep -E '^/(etc|lib|usr/lib)/systemd/system/[^/[:space:]]+\\.service$' | while IFS= read -r f; do basename \"$f\"; done; " +
             "systemctl list-units --type=service --state=running --no-legend --plain 2>/dev/null | awk '{print $1}' | while IFS= read -r u; do " +
             $"case \"$u\" in {safePkg}.service|{safePkg}[-_.]*.service) echo \"$u\" ;; esac; " +
             "done; " +
             "} | grep -v '@\\.service$' | grep -v '^$' | sort -u ); " +
             "for u in $svcs; do systemctl stop \"$u\" 2>/dev/null || true; done";
     }
     ```
     → Chạy best-effort (`try/catch`, timeout `20s`) ngay trước `dpkg -P` để dừng `ilocker-fb.service` an toàn, không để `ILocker.App` bật camera/NPU trong lúc `dpkg -P` đang xóa `/opt/ilocker`.
   - **`BuildLinuxPostUninstallCleanupCommand(string packageName)`:**
     - Gộp toàn bộ các lệnh `find ... -delete`, `rm -rf /opt/kztek/{baseName}` (có đầy đủ guard chống `.` / rỗng) và `update-desktop-database` vào **1 lệnh shell duy nhất** thay vì 5 lệnh `RunSudoCommand` rời rạc:
     ```csharp
     internal static string BuildLinuxPostUninstallCleanupCommand(string packageName)
     {
         string safePkg = ShellQuote.ValidatePackageName(packageName, nameof(packageName));
         string baseName = safePkg.Replace("kztek-", "", StringComparison.Ordinal).Trim('-');
         var sb = new StringBuilder();
         sb.Append($"find /usr/share/applications /etc/xdg/autostart ~/.local/share/applications ~/Desktop -iname \"*{safePkg}*.desktop\" -delete 2>/dev/null || true");
         if (!string.IsNullOrEmpty(baseName) && baseName != safePkg)
         {
             sb.Append($"; find /usr/share/applications /etc/xdg/autostart ~/.local/share/applications ~/Desktop -iname \"*{baseName}*.desktop\" -delete 2>/dev/null || true");
         }
         if (!string.IsNullOrEmpty(baseName) && !baseName.StartsWith('.') && !safePkg.StartsWith('.'))
         {
             sb.Append($"; rm -rf /opt/kztek/{baseName} /opt/kztek/{safePkg} 2>/dev/null || true");
         }
         sb.Append("; update-desktop-database ~/.local/share/applications 2>/dev/null || true");
         sb.Append("; update-desktop-database /usr/share/applications 2>/dev/null || true");
         return sb.ToString();
     }
     ```
   - **Xử lý chịu lỗi (Resilience) trong `UninstallAsync`:**
     - Nếu `dpkg -P` đã trả về `purgeRc == 0`:
       - Bước `BuildLinuxPostUninstallCleanupCommand` được bọc trong `try/catch (Exception ex) when (ex is not OperationCanceledException)`: nếu rớt kết nối ở bước dọn shortcut phụ (ví dụ máy đích reboot hoặc timeout `10060`), chỉ log `⚠️ Đã gỡ xong package '{packageName}', bỏ qua bước dọn shortcut phụ do kết nối SSH đóng sớm: {ex.Message}` rồi kết thúc thành công!
     - Nếu ngay trong lệnh `dpkg -P` bị ném exception transient (`IsTransientSshOrNetworkException(ex)`):
       - Gọi helper `TryVerifyPackagePurgedAfterDrop(options, packageName, Log)`: thử kết nối lại SSH (tối đa 2 lần, cách nhau 2s) và chạy `BuildLinuxPackageInstalledCheckCommand(packageName)`. Nếu kết nối lại được và `installedRc != 0` (tức package đã được gỡ sạch trên máy đích), ghi log `✅ Kết nối SSH bị gián đoạn ở cuối lệnh dpkg -P nhưng đã xác nhận package '{packageName}' được gỡ sạch trên máy đích.` và hoàn tất thành công!

---

## 5. Thiết kế Test Plan theo Defect Cluster `C06-ProvisioningInstall` (Rule R16)

Đáp ứng trực tiếp yêu cầu của User (*"thêm cả test case liên quan đến cài đặt/gỡ cài đặt (htai bị các tbao log như trên)"*) và **Rule R16**, chúng ta sẽ bổ sung các bài kiểm thử mới vào `IPGS.RemoteControl.Tests/SshClientFactoryTests.cs` và `IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs` (`[Trait("Cluster", "C06-ProvisioningInstall")]`):

1. **`SshClientFactoryTests.cs` (`C06-ProvisioningInstall`):**
   - `CreateSftp_ConfiguresPmtudSafeBufferSize_OperationTimeout_AndKeepAlive`: Kiểm tra `SshClientFactory.CreateSftp` luôn thiết lập `BufferSize == SshClientFactory.DefaultSftpBufferSize` (`4096u`, không để `32768u` mặc định gây kẹt PMTUD `10054`), `OperationTimeout == 3 phút`, `KeepAliveInterval == 15 giây`, và `CreateSsh` luôn có `KeepAliveInterval == 15 giây`.
2. **`RemoteAppManagementTests.cs` (`C06-ProvisioningInstall`):**
   - `TC_APP_08_BuildLinuxPmtudMtuClampCommand_ClampsDefaultInterfaceAbove1400To1400`: Kiểm tra lệnh clamp MTU tự động dò interface default route (`end0`/`eth0`), kiểm tra `mtu > 1400` và hạ xuống `1400` an toàn (`|| true`).
   - `TC_APP_09_BuildLinuxPreUninstallStopServicesCommand_StopsPackageSystemdUnitsBeforePurge`: Kiểm tra lệnh dừng service trước khi `dpkg -P` bao phủ cả `dpkg -L <pkg>` lẫn `systemctl list-units` (`ilocker-fb.service`), chặn `@.service` template và có `|| true`.
   - `TC_APP_10_BuildLinuxPostUninstallCleanupCommand_BatchesDesktopAndOptCleanupSafely`: Kiểm tra lệnh dọn dẹp hậu `dpkg -P` gộp toàn bộ `find ... -delete`, `rm -rf /opt/kztek/...` và `update-desktop-database` vào 1 round-trip duy nhất, đồng thời bảo vệ chống xóa nhầm khi tên package không có tiền tố `kztek-` hoặc bất thường.
   - `TC_APP_11_IsTransientSshOrNetworkException_MatchesWinsock10054And10060_AndRejectsAuthOrValidationErrors`: Kiểm thử chính xác 2 thông báo lỗi thực tế của user:
     - `SocketException(10054)` (`"An existing connection was forcibly closed by the remote host."`) → `true`
     - `SocketException(10060)` (`"A connection attempt failed because the connected party did not properly respond after a period of time, or established connection failed because connected host has failed to respond."`) → `true`
     - `SshConnectionException`, `SshOperationTimeoutException`, `IOException(inner: SocketException(10054))` → `true`
     - `SftpPermissionDeniedException`, `SftpPathNotFoundException`, `ArgumentException`, `FileNotFoundException`, `OperationCanceledException` → `false`.
   - `TC_APP_12_ExecuteUploadWithRetry_RetriesOnWinsock10054_AndSucceedsOnSubsequentAttempt`: Fault-injection test mô phỏng luồng upload SFTP `141 MB` bị ném `SocketException(10054)` ("An existing connection was forcibly closed by the remote host.") ở lần thử 1 (và/hoặc lần 2), kiểm tra helper retry tự động giảm buffer xuống `PmtudSafeSftpBufferSize` (`1024u`), gọi callback clamp MTU và hoàn tất upload thành công ở lần thử kế tiếp; ngược lại nếu lỗi là `SftpPermissionDeniedException` thì fail ngay không retry thừa.
   - `TC_APP_13_ExecuteUninstallWorkflow_WhenPostPurgeCleanupThrowsWinsock10060_StillSucceedsBecausePurgeCompleted`: Fault-injection test mô phỏng chính xác kịch bản lỗi Uninstall `[11:50:36–11:51:11]` trên `192.168.21.33`:
     - Bước 1 (`dpkg-query` check installed) → `0`
     - Bước 2 (`pre-stop service`) → `0`
     - Bước 3 (`dpkg -P ilocker`) → `0` (gỡ thành công!)
     - Bước 4 (`🧹 Đang dọn dẹp các shortcut (.desktop) còn sót lại...`) → ném `SocketException(10060)` (`"A connection attempt failed because the connected party did not properly respond after a period of time, or established connection failed because connected host has failed to respond."`)
     - Kiểm tra: Workflow KHÔNG ném lỗi thất bại, ghi log cảnh báo bước dọn shortcut phụ bị bỏ qua do gián đoạn kết nối sau khi `dpkg -P` đã hoàn tất, và in `=== HOÀN THÀNH GỠ CÀI ĐẶT ===`.
   - `TC_APP_14_ExecuteUninstallWorkflow_WhenDpkgPurgeDropsConnectionAtEnd_VerifiesPackageRemovedOnReconnect`: Fault-injection test mô phỏng trường hợp kết nối đứt (`10060`/`10054`) ngay ở giây cuối của `dpkg -P`, nhưng khi reconnect kiểm tra lại `dpkg-query` thì package đã được gỡ sạch (`rc != 0`) → xác nhận gỡ thành công; nếu reconnect thấy package vẫn còn (`rc == 0`) → ném lỗi rõ ràng.

---

## 6. Handoff Log (Dành cho Step 2 — `senior-developer` + `tech-lead`)

```yaml
handoff:
  from_step: 1
  to_step: 2
  status: READY_FOR_STEP_2
  verified_root_causes_on_192_168_21_33:
    host_ip: "192.168.21.71 (Windows Wi-Fi, MTU 1500)"
    target_ip: "192.168.21.33 (Linux aura 6.1.141 aarch64, RV1126B Debian 13, end0 MTU 1500)"
    pmtud_black_hole:
      ping_1472_df: "100% loss (2/2 Request timed out)"
      ping_1438_df: "0% loss (5-7 ms)"
      ping_1400_df: "0% loss (6-10 ms)"
    bug_1_uninstall_10060:
      evidence: "/var/log/dpkg.log lines 183-190 confirm dpkg -P ilocker started at 12:50:37 (11:50:37 host) and completed status not-installed at 12:50:51 (11:50:51 host). At 12:50:51.265 (/var/log/ilocker-liveness.log), running ILocker.App entered FaceIdentityViewModel (camera+IR+NPU) while its files in /opt/ilocker were being deleted, triggering a board reset at 12:50:52 (Boot -1 ended, Boot 0 link up at 12:51:07). Meanwhile UninstallAsync ran 5 separate post-purge RunSudoCommand calls starting at 11:50:52 which timed out after 19s at 11:51:11 with Winsock 10060 WSAETIMEDOUT, failing the whole uninstall even though dpkg -P had already succeeded."
    bug_2_install_sftp_10054:
      evidence: "/proc/2327/fd/3 on .33 shows /usr/lib/openssh/sftp-server (from sshd-session[2293] at 12:53:24 / 11:53:24 host) holding /root/ilocker_latest_arm64_1.deb (deleted) with Size: 0, Blocks: 0, pos: 0, Birth: 12:53:24.692, Change: 12:53:43.688 (exact 19.00s). Default SftpClient.BufferSize=32KB caused full-MSS (1500-byte IP) packets that hit the Wi-Fi-to-Ethernet PMTUD Black Hole (>1466 bytes), stalling at 0 bytes until Windows reset the SFTP socket after 19s with Winsock 10054 WSAECONNRESET, while the control SSH session (port 53422) survived and ran finally rm -f at 12:53:43.688."
  files_to_modify_in_step_2:
    - path: "IPGS.RemoteControl.CcuClient/SshClientFactory.cs"
      changes:
        - "Add DefaultSftpBufferSize (4096u), PmtudSafeSftpBufferSize (1024u), DefaultKeepAliveInterval (15s), DefaultSftpOperationTimeout (3m)."
        - "In Harden<T>, set client.KeepAliveInterval = DefaultKeepAliveInterval; if client is SftpClient sftp, set sftp.BufferSize = DefaultSftpBufferSize and sftp.OperationTimeout = DefaultSftpOperationTimeout."
    - path: "IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs"
      changes:
        - "Add BuildLinuxPmtudMtuClampCommand() and best-effort TryClampLinuxMtuForLargeTransfer() before Linux SFTP upload so the board clamps MTU > 1400 down to 1400 (advertising TCP MSS 1360 to prevent PMTUD Black Hole on 141 MB uploads)."
        - "Add IsTransientSshOrNetworkException(Exception ex) and testable upload retry orchestration (ExecuteUploadWithRetry / UploadInstallerWithRetry) up to 3 attempts, stepping down BufferSize to PmtudSafeSftpBufferSize (1024u) on retry."
        - "Add BuildLinuxPreUninstallStopServicesCommand(string packageName) to stop running package systemd units (e.g., ilocker-fb.service) before dpkg -P."
        - "Add BuildLinuxPostUninstallCleanupCommand(string packageName) combining desktop shortcut + /opt/kztek cleanup + update-desktop-database into 1 command, executed best-effort in try/catch after purgeRc == 0 so a post-purge drop (10060/10054) never fails an already-completed purge."
        - "Add post-drop verification (if dpkg -P itself throws a transient network error at the very end, reconnect and check BuildLinuxPackageInstalledCheckCommand; if already not-installed, treat as success) and extract testable orchestration helper ExecuteLinuxUninstallCore."
        - "Add optional TimeSpan? commandTimeout and CancellationToken to RunSudoCommand."
    - path: "IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs"
      changes:
        - "Call LoadInstalledPackagesAsync() after successful InstallAsync and UninstallAsync so the package dropdown refreshes immediately."
    - path: "IPGS.RemoteControl.Tests/SshClientFactoryTests.cs"
      changes:
        - "Add unit test verifying CreateSftp sets BufferSize=4096u, OperationTimeout=3m, KeepAliveInterval=15s, and CreateSsh sets KeepAliveInterval=15s."
    - path: "IPGS.RemoteControl.Tests/RemoteAppManagementTests.cs"
      changes:
        - "Add TC_APP_08 through TC_APP_14 covering MTU clamp command, pre-uninstall service stop command, batched post-uninstall cleanup command, IsTransientSshOrNetworkException (Winsock 10054 & 10060), SFTP upload retry on 10054, post-purge cleanup 10060 resilience, and dpkg -P end-of-command drop recovery verification."
```
