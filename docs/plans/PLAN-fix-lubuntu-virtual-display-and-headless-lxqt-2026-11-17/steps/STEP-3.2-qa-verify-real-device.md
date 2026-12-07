---
step: 3.2
plan: ../PLAN-MASTER.md
agent: qa-engineer
status: done
completed_at: 2026-11-17 14:23
deps: ["3.1"]
---

# STEP 3.2 — QA Verify Unit Tests & Thực nghiệm trực tiếp trên 192.168.21.16

## Input nhận
- `do_not_redo`: Tech Lead đã review xong toàn bộ diff Phase 2 (`LinuxVirtualDisplayCleaner.cs`, `ZcuRemoteInstallerService.cs`, `HeadlessResolutionAdapter.cs`, `LinuxVirtualDisplayCleanerTests.cs`, `ResolutionAdaptationTests.cs`) và xác minh độc lập `dotnet build -c Release` (0 error/0 warning) + `dotnet test -c Release --no-build` (370/370 PASS). Quyết định: APPROVED.
- `watch_out`: Build `Debug` vẫn có thể bị lock bởi tiến trình `IPGS.RemoteControl.CcuUI` — dùng `-c Release`. Trọng tâm Bước 3.2 là kiểm chứng thực tế trên máy Lubuntu `192.168.21.16` (SDDM `XAUTHORITY` đọc được `xrandr`, LXQt desktop/panel bung full `1920x1080` không còn kẹt góc `1024x768`, không thêm `video=HDMI-A-1:e` vào GRUB, ghim TLS & khôi phục sau reboot).
- `next_inputs`: Publish/deploy `ZcuAgent` + kiểm chứng thực tế trên `192.168.21.16`.

## Nhiệm vụ
- Chạy `dotnet test` toàn bộ test suite (`-c Release`).
- Publish `IPGS.RemoteControl.ZcuAgent` sang `IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64` (xóa `libhost*.so` / `libclr*.so` theo G024).
- Deploy & kiểm chứng thực tế luồng cài đặt, `LinuxVirtualDisplayCleaner`, `HeadlessResolutionAdapter`, LXQt geometry (`pcmanfm-desktop0`, `LXQt Panel`), GRUB/DRM, TLS pinning và hành vi sau reboot trên máy thật `192.168.21.16`.

## Definition of Done
- [x] 100% unit tests trong `IPGS.RemoteControl.Tests` pass (`370/370`).
- [x] Publish `ZcuAgent` (`linux-x64`, `--self-contained false`) và dọn `libhost*.so` / `libclr*.so` theo G024.
- [x] Kiểm chứng thực tế trên `192.168.21.16` đạt chuẩn và lưu bằng chứng log/geometry LXQt/ảnh màn hình/TLS.

## Đã làm
1. **Unit Tests (`dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj -c Release`) — PASS:**
   - Timestamp: `2026-11-17 14:16:20`
   - Kết quả: `Passed! - Failed: 0, Passed: 370, Skipped: 0, Total: 370, Duration: 1 s`.
2. **Publish `ZcuAgent` theo G024 — PASS:**
   - Lệnh: `dotnet publish IPGS.RemoteControl.ZcuAgent/IPGS.RemoteControl.ZcuAgent.csproj -c Release -r linux-x64 --self-contained false -o IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64`
   - Xóa `libhost*.so`, `libclr*.so` trong thư mục đích; xác nhận thư mục xuất sạch (`IPGS.RemoteControl.ZcuAgent`, `IPGS.RemoteControl.ZcuAgent.dll`, `libSkiaSharp.so`, v.v., không còn `libhost*`/`libclr*`).
3. **Baseline trước khi deploy trên `192.168.21.16` (`2026-11-17 14:16:57`) — Tái hiện đúng lỗi gốc:**
   - `xrandr --current`: `Screen 0: current 1920 x 1080`, `HDMI-1 disconnected primary 1920x1080+0+0`
   - `xwininfo -root -tree`:
     - `"LXQt Panel": ("lxqt-panel" "lxqt-panel") 1024x32+0+0 +0+736` (bị kẹt góc 1024x768)
     - `"pcmanfm-desktop0": ("pcmanfm-qt" "pcmanfm-qt") 1024x768+0+0 +0+0` (bị kẹt góc 1024x768)
4. **Deploy bản mới & kiểm chứng `HeadlessResolutionAdapter` trên `192.168.21.16` (`2026-11-17 14:17:56`) — PASS:**
   - Giữ nguyên `agent-tls.pfx` (`sha256: d00a281b742f761b9296ece233ffd9f354735b213e5663357dea38f129508984`) và `appsettings.json` (`sha256: b67b78ab69bcfe2f27d5148b3a2216c27a560d16a461460718d7036c1b8c7ed9`, Port `17600`, Token `401a536aabf8f4280e8c3160d0db5437`, AllowedClientIPs `["0.0.0.0/0"]`).
   - `systemctl --user is-active ipgs-remote-agent.service`: `active`.
   - `journalctl --user -u ipgs-remote-agent` (`14:17:53–14:17:54`):
     - `[ResolutionAdapter] Phát hiện LXQt desktop/panel nhỏ hơn kích thước màn hình 1920x1080 trong chế độ headless — đang làm mới pcmanfm-qt và lxqt-panel...`
     - `[ResolutionAdapter] Đã làm mới pcmanfm-qt và lxqt-panel theo độ phân giải headless 1920x1080.`
     - `TcpServer: listening on port 17600 (max clients: 3)`
   - Sau 35s (`14:18:28`): `RunHeadlessWatchLoopAsync` không lặp lại restart `pcmanfm-qt`/`lxqt-panel` (0 nhấp nháy).
   - `xwininfo -root -tree`:
     - `0x1c00008 "LXQt Panel": ("lxqt-panel" "lxqt-panel") 1920x32+0+0 +0+1048`
     - `0xe00006 "pcmanfm-desktop0": ("pcmanfm-qt" "pcmanfm-qt") 1920x1080+0+0 +0+0`
   - Ảnh chụp màn hình (`scrot`, `1920x1080` PNG, kiểm tra trực quan sau khi deactivate `xscreensaver`): `LXQt Panel` trải dài full chiều rộng `1920px` sát đáy màn hình (`y=1048..1080`), desktop icons & `pcmanfm-desktop0` phủ toàn bộ `1920x1080`.
5. **Kiểm chứng `BuildDisplayProbeCommand("kztek")`, `InstallZcuAgentAsync` & GRUB/DRM (`2026-11-17 14:21:20–14:21:36`) — PASS:**
   - `BuildDisplayProbeCommand("kztek")` đọc từ `systemctl --user show-environment`: `XAUTHORITY=/tmp/xauth_IOBtdo`, `DISPLAY=:0`, trả về `DRM:card1-eDP-1:disconnected:0`, `DRM:card1-HDMI-A-1:disconnected:0`, `XRANDR:HDMI-1:disconnected:1`, `XRANDR:DP-1:disconnected:0`. Thử giả lập `sysenv=''` fallback sang `/home/kztek/.Xauthority` vẫn đọc chuẩn `XRANDR:HDMI-1:disconnected:1`.
   - `InstallZcuAgentAsync` chạy thật qua SSH/SFTP lên `192.168.21.16` (giữ nguyên port/token/allowedIPs): nhận diện `Ubuntu 24.04.5 LTS — đang chạy LXQt`, `100% ✅ CÀI ĐẶT THÀNH CÔNG! Remote Agent đang HOẠT ĐỘNG trên cổng 17600`.
   - `grep GRUB_CMDLINE_LINUX_DEFAULT /etc/default/grub`: `GRUB_CMDLINE_LINUX_DEFAULT="quiet splash video=eDP-1:d"` — **KHÔNG** có `video=HDMI-A-1:e` trên Lubuntu.
   - `xrandr --listmonitors`: chỉ còn `0: +*HDMI-1 1920/508x1080/286+0+0 HDMI-1`; `/sys/class/drm/card1-eDP-1/status`: `disconnected`.
   - *Ghi chú phạm vi:* Vì `192.168.21.16` đã có sẵn `video=eDP-1:d` và `10-monitor-ignore-virtual.conf` (`eDP-1` đang `disconnected`), lần chạy `InstallZcuAgentAsync` đi qua nhánh idempotent (`needsReboot = false`). Đường dẫn cold-boot + khôi phục màn hình + TLS sau reboot được kiểm chứng trực tiếp ở mục 6 dưới đây.
6. **Kiểm chứng Reboot thật & TLS Pinning sau Reboot (`2026-11-17 14:22:14–14:23:27`) — PASS:**
   - Gửi `systemctl reboot`: `boot_id` đổi từ `f8a8ebd3-a1f3-48dd-a391-92388d1d2d42` → `8556e5ee-186d-4525-80fa-ef22a0b6bfb6`, hệ thống `running`, `ipgs-remote-agent.service` tự lên `active`.
   - `journalctl --user -u ipgs-remote-agent -b` sau boot (`14:22:14–14:22:16`):
     - Khởi động `:0` ban đầu ở `1024x768` → `[ResolutionAdapter]` tự nâng `HDMI-1` lên `1920x1080_60.00` → phát hiện LXQt nhỏ hơn `1920x1080` → tự làm mới `pcmanfm-qt` & `lxqt-panel` đạt `1920x1080`.
   - `xwininfo -root -tree` sau reboot (`XAUTHORITY=/tmp/xauth_hgannK`):
     - `0xe00008 "LXQt Panel": ("lxqt-panel" "lxqt-panel") 1920x32+0+0 +0+1048`
     - `0xc00006 "pcmanfm-desktop0": ("pcmanfm-qt" "pcmanfm-qt") 1920x1080+0+0 +0+0`
   - `ZcuAgentDiscoveryService.ProbeTlsFingerprintAsync("192.168.21.16", 17600)` (trước install, sau install, sau reboot): khớp 100% `1A148B30A0F1D69A7BF79C9FA947689B02BADBF87F083664C4F2A035C07ABB7D`.
   - `RemoteControlClient.ConnectAsync` (TLS + `ExpectedCertFingerprint`): `State=Streaming`, `ValidatedHash=1A148B30A0F1D69A7BF79C9FA947689B02BADBF87F083664C4F2A035C07ABB7D`, nhận frame `1920x1080` (`40112B JPEG`) ở frame #2 (`FirstFrame=1024x768` do warm-up frame đầu trước chu kỳ `XGetGeometry`, tự chuyển sang `1920x1080` ngay frame #2 — ghi nhận mức Low, không chặn release).

## Verification Run (Bắt buộc)
```
Verification run: 2026-11-17 14:23 — Lubuntu real device 192.168.21.16 (Ubuntu 24.04.5 LTS / LXQt / SDDM) + Release test suite
Test case cuối đã chạy: Unit tests (370/370) + SDDM XAUTHORITY Probe + InstallZcuAgentAsync + Post-Reboot LXQt 1920x1080 + TLS Pinning & Stream
Kết quả: Pass — dotnet test 370/370 PASS; pcmanfm-desktop0=1920x1080+0+0, LXQt Panel=1920x32+0+1048; GRUB="quiet splash video=eDP-1:d"; TLS fingerprint=1A148B30A0F1D69A7BF79C9FA947689B02BADBF87F083664C4F2A035C07ABB7D; RemoteControlClient TLS stream=1920x1080
```

## Artifact
- Binary publish sạch theo G024: `IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64/`
- Bằng chứng ảnh màn hình (scratch session): `C:\Users\tam01\.gemini\antigravity\brain\a42225b5-4a4d-46ea-ad44-a6cfecc0018b\scratch\qa_desktop_1920x1080_unlocked.png`
- Step file & Plan Master: `steps/STEP-3.2-qa-verify-real-device.md`, `PLAN-MASTER.md`

## Quyết định quan trọng
- **PASS — Đủ điều kiện chuyển QA Lead sign-off P1 (Bước 3.3):** Toàn bộ 370/370 unit tests pass; kiểm chứng thực nghiệm trên `192.168.21.16` xác nhận SDDM `XAUTHORITY` probe chính xác, `pcmanfm-desktop0` & `lxqt-panel` đạt `1920x1080` ổn định cả khi restart lẫn sau cold reboot, GRUB chỉ có `video=eDP-1:d` (không thêm `video=HDMI-A-1:e`), TLS fingerprint giữ nguyên `1A148B30...` và `RemoteControlClient` stream `1920x1080` qua TLS thành công.

## Handoff Payload — bước sau đọc phần này
- do_not_redo: Đã chạy `dotnet test -c Release` (370/370 PASS), publish & dọn G024 vào `IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64`, deploy và chạy đủ kiểm chứng thực tế trên `192.168.21.16` (LXQt `1920x1080` + `InstallZcuAgentAsync` idempotent + cold reboot recovery + TLS pinning + TLS stream).
- watch_out: Quan sát nhỏ mức Low: khi ZcuAgent vừa khởi động trên màn `1024x768` rồi `HeadlessResolutionAdapter` nâng lên `1920x1080`, frame đầu tiên của client đầu tiên sau boot là `1024x768` và tự đổi sang `1920x1080` ngay tại frame #2 (do `X11ScreenCapturer` lấy kích thước ban đầu khi `Initialize()` trước khi `HeadlessResolutionAdapter` chạy). Không có bug P0/P1/P2. Ngoài ra trên `192.168.21.16`, vì `video=eDP-1:d` đã có sẵn từ trước nên `InstallZcuAgentAsync` thực tế đi nhánh idempotent (`needsReboot=false`); hành vi reboot + khôi phục sau reboot đã được kiểm chứng qua reboot thật trên `192.168.21.16`.
- next_inputs: Bằng chứng trong `steps/STEP-3.2-qa-verify-real-device.md` cho Bước 3.3 (`qa-lead` sign-off P1).

## Commit
- Hash: N/A (git CLI không có sẵn trong PATH trên host này)
- Đã push: không
