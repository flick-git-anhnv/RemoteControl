---
step: 1.1
plan: ../PLAN-MASTER.md
agent: senior-developer
status: done
completed_at: 2026-11-17 13:55
deps: []
---

# STEP 1.1 — Triage live trên 192.168.21.16 & chốt thiết kế Ubuntu vs Lubuntu

## Input nhận
- Yêu cầu user kiểm tra nguyên nhân lỗi màn hình ảo trên Lubuntu (`192.168.21.16`) và ảnh chụp CCU `1920x1080` có góc desktop `1024x768` + nền đen.

## Nhiệm vụ
- Xác minh code (`LinuxVirtualDisplayCleaner.cs`, `ZcuRemoteInstallerService.cs`, `HeadlessResolutionAdapter.cs`) và chạy kiểm tra thực tế qua SSH trên `192.168.21.16`.

## Definition of Done
- [x] Xác minh nguyên nhân lỗi `XAUTHORITY` trên SDDM và lỗi LXQt `1024x768` nền đen `1920x1080`.
- [x] Chốt phương án tách biệt Ubuntu (`video=<ext_drm>:e`) vs Lubuntu (chỉ tắt màn ảo + fix LXQt headless) và auto-reboot chờ online lại.

## Đã làm
1. Kiểm tra qua SSH trên `192.168.21.16` (Lubuntu 24.04.5 LTS, SDDM + LXQt/Openbox):
   - SDDM lưu `XAUTHORITY` tại `/tmp/xauth_*` (và `systemctl --user show-environment`), không có `/run/user/1000/xauth_*` hay `gdm/Xauthority`.
   - `eDP-1` đã tắt qua `/proc/cmdline` (`video=eDP-1:d`) + `10-monitor-ignore-virtual.conf`; `xrandr --listmonitors` chỉ còn 1 màn `HDMI-1` (`disconnected`, `1920x1080`).
   - `/var/log/Xorg.0.log` & `xwininfo -root -tree`: khi boot headless, Xorg tạo framebuffer `1024x768`, `pcmanfm-desktop0` (`1024x768+0+0`) và `lxqt-panel` (`1024x32+0+736`) mở ở `1024x768`; sau đó `HeadlessResolutionAdapter` chuyển `HDMI-1` (đang `disconnected`) lên `1920x1080_60.00`, nhưng `pcmanfm-qt` và `lxqt-panel` không tự resize theo output `disconnected`, tạo vùng đen phần còn lại.
2. Kiểm tra `GOTCHAS.md` (G019, G031), `ZcuSetupWizardWindow.axaml.cs`, `BulkActionWindow.axaml.cs` để chốt thiết kế an toàn cho cả Ubuntu lẫn Lubuntu và TLS fingerprint pinning sau auto-reboot.

## Artifact
- `docs/plans/PLAN-fix-lubuntu-virtual-display-and-headless-lxqt-2026-11-17/PLAN-MASTER.md`

## Quyết định quan trọng
- Lubuntu KHÔNG thêm `video=HDMI-A-1:e` vào GRUB; chỉ tắt màn ảo + xử lý refresh/resize LXQt ngay trong `HeadlessResolutionAdapter` (chỉ khi phát hiện đang chạy LXQt).
- Ubuntu GNOME tự thêm `video=<ext_drm>:e` khi cài lúc đang cắm màn ngoài thật (`connected` + `edid > 0`).
- Auto-reboot chỉ kích hoạt khi có thay đổi GRUB/Xorg/GDM và phải đợi máy + agent lên `active` trước khi return khỏi `InstallZcuAgentAsync`.

## Handoff Payload — bước sau đọc phần này
- do_not_redo: Đã khảo sát xong `192.168.21.16` (Xorg log, xwininfo, xrandr, SDDM XAUTHORITY `/tmp/xauth_*`) và kiểm tra call sites `ProbeTlsFingerprintAsync` trong `ZcuSetupWizardWindow.axaml.cs` + `BulkActionWindow.axaml.cs`.
- watch_out: Không có `git` CLI trong PATH Windows (không chạy git commit); `AnalyzeDisplayProbe` fallback DRM `HDMI-A-1` sang Xorg là sai tên (`HDMI-1`); `ZcuSetupWizardWindow` và `BulkActionWindow` gọi `ProbeTlsFingerprintAsync` ngay sau `InstallZcuAgentAsync` nên nếu auto-reboot mà không đợi máy online lại sẽ làm gãy TLS pinning.
- next_inputs: Sửa `LinuxVirtualDisplayCleaner.cs` và `ZcuRemoteInstallerService.cs` theo thiết kế đã chốt trong `PLAN-MASTER.md`.

## Commit
- Hash: N/A (không sửa source code ở bước triage)
- Đã push: không
