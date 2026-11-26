---
step: 2.1
plan: ../PLAN-MASTER.md
agent: senior-developer
status: done
completed_at: 2026-11-17 14:05
deps: ["1.1"]
---

# STEP 2.1 — Sửa LinuxVirtualDisplayCleaner.cs & ZcuRemoteInstallerService.cs

## Input nhận
- do_not_redo: Đã khảo sát xong `192.168.21.16` (SDDM XAUTHORITY `/tmp/xauth_*`) và call sites `ProbeTlsFingerprintAsync`.
- watch_out: Không có `git` CLI trong PATH Windows; fallback DRM `HDMI-A-1` sang Xorg `10-monitor-ignore-virtual.conf` là sai tên (`HDMI-1`); nếu auto-reboot mà không đợi máy online + agent active lại sẽ làm `ProbeTlsFingerprintAsync` thất bại.
- next_inputs: `IPGS.RemoteControl.CcuClient/LinuxVirtualDisplayCleaner.cs`, `IPGS.RemoteControl.CcuClient/ZcuRemoteInstallerService.cs`.

## Nhiệm vụ
1. Cập nhật `LinuxVirtualDisplayCleaner.cs`:
   - Dò `XAUTHORITY` chuẩn cho cả GDM, LightDM và SDDM (ưu tiên `systemctl --user show-environment` với `XDG_RUNTIME_DIR=/run/user/$uid`, tiếp theo `/home/<user>/.Xauthority`, `/run/user/$uid/gdm/Xauthority`, `/run/user/$uid/xauth_*`, `/tmp/xauth_*`, và fallback lấy `-auth` từ tiến trình `Xorg` nếu cần).
   - Chuẩn hóa mapping tên DRM → Xorg khi `xrandr` fail (VD: `HDMI-A-1` → `HDMI-1`, `DP-1` → `DP-1`) hoặc giữ an toàn để không ghi `HDMI-A-1` vào `10-monitor-ignore-virtual.conf` / `xrandr --output`.
   - Hỗ trợ **Ubuntu GNOME** tự động thêm `video=<external_drm>:e` vào GRUB khi phát hiện cổng ngoài đang cắm màn thật (`IsConnected && EdidBytes > 0`) để khi rút màn giao khách `mutter` vẫn vẽ; **Lubuntu** tuyệt đối KHÔNG thêm `video=<external_drm>:e` (chỉ tắt màn ảo nếu có).
   - Trả marker rõ ràng (VD: `NEEDS_REBOOT=1` / `NEEDS_REBOOT=0`) từ script persistent khi GRUB, `10-monitor-ignore-virtual.conf`, hoặc `WaylandEnable=false` thực sự có thay đổi mới (idempotent nếu lần cài lại không đổi gì).
2. Cập nhật `ZcuRemoteInstallerService.cs`:
   - Bổ sung `export XDG_RUNTIME_DIR=/run/user/$(id -u)` cho các lệnh `systemctl --user` trong `InstallLinuxAgentCore` (dòng ~525, ~591, ~603).
   - Kiểm tra kết quả thực tế (exit code / stderr) của lệnh tắt nóng `xrandr` thay vì nuốt lỗi rồi báo `✅ Đã tắt nóng` giả.
   - Khi script persistent báo cần reboot (`NEEDS_REBOOT=1`): kích hoạt reboot từ xa an toàn, thông báo rõ cho user trong `Report(...)`, đợi máy ngắt và boot lại thành công (poll SSH + kiểm tra `ipgs-remote-agent.service` đạt `active`) trước khi kết thúc `InstallZcuAgentAsync`.

## Definition of Done
- [x] `LinuxVirtualDisplayCleaner.cs` xử lý đầy đủ SDDM `XAUTHORITY`, mapping DRM↔Xorg, Ubuntu `:e` khi `edid > 0` (Lubuntu không thêm `:e`), idempotent `NEEDS_REBOOT`.
- [x] `ZcuRemoteInstallerService.cs` kiểm tra kết quả tắt nóng thật, có `XDG_RUNTIME_DIR` cho `systemctl --user`, và auto-reboot + đợi agent active lại khi `NEEDS_REBOOT=1`.
- [x] `dotnet build IPGS.RemoteControl.sln -c Release` pass 0 error & `LinuxVirtualDisplayCleanerTests` pass 7/7 (lưu ý: cấu hình `Debug` bị lock file bởi tiến trình `IPGS.RemoteControl.CcuUI` PID 19912 đang chạy từ trước).

## Đã làm
1. Cập nhật `IPGS.RemoteControl.CcuClient/LinuxVirtualDisplayCleaner.cs`:
   - Tách helper `BuildX11EnvSnippet` dùng chung cho `BuildDisplayProbeCommand` và `BuildRuntimeDisableCommand`: dò `uid`, ưu tiên `XDG_RUNTIME_DIR=/run/user/$uid systemctl --user show-environment` (`XAUTHORITY` & `DISPLAY`), fallback `ls /home/<user>/.Xauthority /run/user/$uid/gdm/Xauthority /run/user/$uid/xauth_* /tmp/xauth_*`, cuối cùng fallback `-auth` của tiến trình `Xorg`.
   - Thêm `MapDrmToXrandrName` (`HDMI-A-*` → `HDMI-*`, giữ nguyên `DP-*`, `VGA-*`, `eDP-*`, `LVDS-*`) trong `AnalyzeDisplayProbe` (và phòng thủ ở `BuildRuntimeDisableCommand` / `BuildXorgIgnoreConfig`).
   - Mở rộng `VirtualDisplayAnalysis` với `ExternalDrmWithEdid` (giữ nguyên constructor 5 tham số cũ tương thích ngược).
   - Cập nhật `BuildPersistentDisableSudoScript`: `10-monitor-ignore-virtual.conf` chỉ đặt `changed=1` khi nội dung khác (`cmp -s`); GRUB `video=<virt>:d` idempotent; riêng `UbuntuGnome` thêm `video=<ext_drm>:e` khi có `ExternalDrmWithEdid` và đặt `WaylandEnable=false` trong `/etc/gdm3/custom.conf` (chỉ đặt `changed=1` khi giá trị đổi); `Lubuntu` tuyệt đối không thêm `:e`; xuất `HAS_GRUB_FORCE_ENABLE=0|1` và `NEEDS_REBOOT=0|1`. Thêm helper `HasOutputMarker`.
   - Cập nhật `BuildRuntimeDisableCommand`: bỏ `2>/dev/null || true` nuốt lỗi ở lệnh `xrandr --output ... --off`, thu thập exit code `$rc` để caller biết kết quả thật.
2. Cập nhật `IPGS.RemoteControl.CcuClient/ZcuRemoteInstallerService.cs` (`InstallLinuxAgentCore` & helpers):
   - Bổ sung `export XDG_RUNTIME_DIR=/run/user/$(id -u); ` cho toàn bộ lệnh `systemctl --user` (stop, daemon-reload/enable, restart, is-active).
   - Dùng `ExecuteCommandDetailed` kiểm tra `ExitStatus == 0` cho bước tắt nóng `xrandr`.
   - Thêm `ExecuteSudoCommandDetailed` (`sudo -S -p ''` / `sudo -n`) để đọc output và exit status thật của script persistent; cảnh báo `⚠️` trên Ubuntu GNOME nếu chưa có `ExternalDrmWithEdid` và GRUB chưa có `video=.*:e`.
   - Khi `NEEDS_REBOOT=1`: gửi reboot nền an toàn (`nohup sh -c "sleep 2; systemctl reboot || reboot" >/dev/null 2>&1 </dev/null &`), tách `WaitForRebootAndAgentActive` ngủ 5s rồi poll SSH mới tối đa 90s tới khi `ipgs-remote-agent.service` đạt `active` trước khi return khỏi `InstallZcuAgentAsync`.
3. Xác minh build & test:
   - `dotnet build IPGS.RemoteControl.sln -c Release`: `Build succeeded. 0 Error(s)`.
   - `dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj -c Release --filter LinuxVirtualDisplayCleanerTests --no-build`: `Passed! - Failed: 0, Passed: 7, Skipped: 0, Total: 7`.

## Artifact
- `IPGS.RemoteControl.CcuClient/LinuxVirtualDisplayCleaner.cs`
- `IPGS.RemoteControl.CcuClient/ZcuRemoteInstallerService.cs`

## Quyết định quan trọng
- Giữ constructor 5 tham số cho `VirtualDisplayAnalysis` chaining sang 6 tham số (`ExternalDrmWithEdid = Array.Empty<string>()`) để tương thích 100% với code/test hiện hữu.
- Khi `NEEDS_REBOOT=1`, bỏ qua bước `systemctl --user restart` trước reboot và chỉ kết luận thành công sau khi `WaitForRebootAndAgentActive` thấy `systemctl is-system-running != stopping` và `systemctl --user is-active ipgs-remote-agent.service == active`. Nếu quá 90s chưa phản hồi thì log `⚠️` (không throw) để UI vẫn lưu được profile vừa cài.

## Handoff Payload — bước sau đọc phần này
- do_not_redo: Đã hoàn tất sửa `LinuxVirtualDisplayCleaner.cs` (SDDM XAUTHORITY, `MapDrmToXrandrName`, `ExternalDrmWithEdid`, Ubuntu `:e` vs Lubuntu, `NEEDS_REBOOT`) và `ZcuRemoteInstallerService.cs` (`XDG_RUNTIME_DIR`, kiểm tra exit code `xrandr` & sudo persistent, auto-reboot + `WaitForRebootAndAgentActive`).
- watch_out: Tiến trình `IPGS.RemoteControl.CcuUI` (PID 19912) đang chạy từ 11:09 AM lock `IPGS.RemoteControl.CcuUI\bin\Debug\net8.0\IPGS.RemoteControl.CcuClient.dll` (khiến build Debug lỗi MSB3027/CS2012; build Release pass 0 error). Chưa viết unit test mới cho các nhánh mới trong `LinuxVirtualDisplayCleanerTests.cs` — cần bổ sung ở Bước 2.2 cùng với sửa `HeadlessResolutionAdapter.cs`. Không có `git` CLI trong PATH.
- next_inputs: `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`, `IPGS.RemoteControl.Tests/LinuxVirtualDisplayCleanerTests.cs`, `IPGS.RemoteControl.Tests/ResolutionAdaptationTests.cs`.

## Commit
- Hash: N/A (git CLI unavailable)
- Đã push: không
