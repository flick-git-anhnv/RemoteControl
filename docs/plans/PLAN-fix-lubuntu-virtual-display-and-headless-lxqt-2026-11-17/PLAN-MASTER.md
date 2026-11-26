---
task: fix-lubuntu-virtual-display-and-headless-lxqt
created: 2026-11-17
updated: 2026-11-17
status: done
workflow: WF-BUGFIX
priority: P1
---

# PLAN MASTER: Vá triệt để lỗi tắt màn ảo Lubuntu (SDDM/LXQt), tự ghim màn hình Ubuntu Headless & fix LXQt 1024x768 nền đen 1920x1080

> File này CHỈ chứa tổng quan + trạng thái. Chi tiết từng bước nằm ở `steps/STEP-[N.M]-[tên].md` tương ứng.

## Mô tả
Khắc phục triệt để các vấn đề hiển thị khi cài đặt Remote Agent (`ZcuRemoteInstallerService.cs`, `LinuxVirtualDisplayCleaner.cs`, `HeadlessResolutionAdapter.cs`) theo đúng kiến trúc tách biệt hai HĐH đã thống nhất với user:
1. **Lubuntu (SDDM + LXQt/Openbox):**
   - Sửa dò tìm `XAUTHORITY` hỗ trợ SDDM (`/tmp/xauth_*` và `systemctl --user show-environment` với `XDG_RUNTIME_DIR=/run/user/$uid`) để tắt nóng màn ảo ngay lần cài đầu tiên.
   - **Không** fake biến `video=HDMI-A-1:e` trong GRUB (Lubuntu chỉ tắt màn ảo `eDP-*`/`LVDS-*`/`Virtual-*`).
   - Sửa lỗi `HeadlessResolutionAdapter` trên **LXQt** (`pcmanfm-qt` / `lxqt-panel` kẹt `1024x768` trên nền đen `1920x1080` khi cổng ngoài `disconnected`) — **chỉ chạy khi phát hiện LXQt**, giữ nguyên 100% luồng GNOME.
2. **Ubuntu (GNOME / Mutter + GDM3):**
   - Tắt màn ảo nếu có (`video=<màn_ảo>:d` + `10-monitor-ignore-virtual.conf` + `WaylandEnable=false`).
   - Khi phát hiện cổng ngoài đang cắm màn thật (`connected` với `edid > 0`) lúc Cài remote ở xưởng → **tự thêm `video=<cổng_ngoài_drm>:e`** (VD: `video=HDMI-A-1:e`) vào `GRUB_CMDLINE_LINUX_DEFAULT` + `update-grub` (idempotent), để khi rút màn giao khách vẫn render được 1920x1080.
3. **Chung (Cả Ubuntu & Lubuntu):**
   - Bỏ nuốt lỗi giả thành công (`2>/dev/null || true`) ở bước tắt nóng; kiểm tra exit code/stderr thật.
   - Sửa fallback DRM → Xorg trong `AnalyzeDisplayProbe` tránh ghi nhầm tên DRM (`HDMI-A-1`) vào `10-monitor-ignore-virtual.conf` của Xorg (`HDMI-1`).
   - Bổ sung `export XDG_RUNTIME_DIR=/run/user/$(id -u)` cho các lệnh `systemctl --user` trong `InstallLinuxAgentCore`.
   - **Auto-reboot có điều kiện & chờ online lại:** Chỉ tự reboot khi bước persistent thực sự vừa làm thay đổi GRUB, `10-monitor-ignore-virtual.conf` hoặc `WaylandEnable=false`; đợi máy đích reboot xong + agent `active` trở lại trước khi `InstallZcuAgentAsync` kết thúc (để CCU ghim vân tay TLS thành công).

## Nguồn yêu cầu
- Yêu cầu gốc: Vá triệt để lỗi tắt màn ảo Lubuntu (SDDM/LXQt) khi Cài Remote + tự ghim màn ngoài `:e` cho Ubuntu khi cài có màn + fix lỗi LXQt `1024x768` nền đen `1920x1080` trên `192.168.21.16` + tự động reboot khi cần và kiểm chứng thực tế trên `192.168.21.16`.
- Workflow: `WF-BUGFIX` — Bug fix (Priority: P1)
- Agent chain: `Senior Developer (Triage)` → `Senior Developer (Fix Installer + Cleaner)` → `Senior Developer (Fix LXQt Headless + Unit Tests + /verify-pr)` → `Tech Lead (Review)` → `QA Engineer (Verify thật trên 192.168.21.16 + Regression)` → `QA Lead (Sign-off P1)` → `DevOps Engineer (Deploy + Docs/GOTCHAS)`

## Phases & Steps

### Phase 1: Triage & Xác nhận Root Cause
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1.1 | Triage live trên `192.168.21.16` & đối chiếu code, chốt thiết kế tách biệt Ubuntu (`video=<ext>:e`) vs Lubuntu (chỉ tắt màn ảo + fix LXQt `1024x768`) + auto-reboot chờ online | senior-developer | ✅ | `steps/STEP-1.1-triage-root-cause.md` | 2026-11-17 13:55 |

### Phase 2: Triển khai Fix & Unit Tests
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 2.1 | Sửa `LinuxVirtualDisplayCleaner.cs` & `ZcuRemoteInstallerService.cs` (SDDM `/tmp/xauth_*`, mapping DRM/Xorg, Ubuntu `video=<ext>:e` khi có `edid > 0`, kiểm tra kết quả tắt nóng thật, `XDG_RUNTIME_DIR`, auto-reboot khi đổi GRUB/Xorg/GDM + chờ agent active lại) | senior-developer | ✅ | `steps/STEP-2.1-fix-virtual-display-and-installer.md` | 2026-11-17 14:05 |
| 2.2 | Sửa `HeadlessResolutionAdapter.cs` fix dứt điểm lỗi LXQt (`pcmanfm-qt` / `lxqt-panel`) kẹt `1024x768` nền đen `1920x1080` khi headless (chỉ kích hoạt trên LXQt, không ảnh hưởng GNOME) + bổ sung unit tests (`LinuxVirtualDisplayCleanerTests.cs`, `ResolutionAdaptationTests.cs`) & `/verify-pr` | senior-developer | ✅ | `steps/STEP-2.2-fix-headless-lxqt-and-tests.md` | 2026-11-17 14:10 |

### Phase 3: Review, Kiểm thử thực tế trên 192.168.21.16 & Deploy
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 3.1 | Code review diff & VERIFICATION REPORT (`/verify-pr`), kiểm tra an toàn Ubuntu GNOME & cơ chế auto-reboot | tech-lead | ✅ | `steps/STEP-3.1-tech-lead-review.md` | 2026-11-17 14:14 |
| 3.2 | Chạy full `dotnet test` + Build/Deploy & **Test chạy app thật** trên `192.168.21.16` (kiểm chứng LXQt bung full `1920x1080`, tắt nóng màn ảo, auto-reboot khi đổi GRUB/Xorg, ghim TLS ok) | qa-engineer | ✅ | `steps/STEP-3.2-qa-verify-real-device.md` | 2026-11-17 14:23 |
| 3.3 | QA Lead kiểm tra bằng chứng test thực tế trên `192.168.21.16` & sign-off P1 | qa-lead | ✅ | `steps/STEP-3.3-qa-lead-signoff.md` | 2026-11-17 14:28 |
| 3.4 | Build/publish bản sửa cuối (`ZcuAgent` + `CcuUI`), deploy xác minh trên `192.168.21.16`, cập nhật `code-graph/CODE-GRAPH.md` & `.gemini/shared/GOTCHAS.md` | devops-engineer | ✅ | `steps/STEP-3.4-devops-deploy-and-docs.md` | 2026-11-17 14:31 |

## Artifacts dự kiến (tổng)
- [x] `IPGS.RemoteControl.CcuClient/LinuxVirtualDisplayCleaner.cs`
- [x] `IPGS.RemoteControl.CcuClient/ZcuRemoteInstallerService.cs`
- [x] `IPGS.RemoteControl.ZcuAgent/Capture/HeadlessResolutionAdapter.cs`
- [x] `IPGS.RemoteControl.Tests/LinuxVirtualDisplayCleanerTests.cs`
- [x] `IPGS.RemoteControl.Tests/ResolutionAdaptationTests.cs`
- [x] `code-graph/CODE-GRAPH.md` & `.gemini/shared/GOTCHAS.md`

## Blockers
Không có

## Quyết định / Ghi chú tổng
- **Tách biệt Ubuntu vs Lubuntu:** Lubuntu chỉ tắt màn ảo (`video=<virt>:d`), KHÔNG thêm `video=HDMI-A-1:e`. Ubuntu GNOME tự thêm `video=<ext_drm>:e` khi phát hiện màn ngoài đang cắm thật (`connected` + `edid > 0`) lúc cài ở xưởng.
- **Auto-reboot an toàn:** Chỉ reboot khi script trả marker thay đổi GRUB/Xorg/GDM (`NEEDS_REBOOT=1`); đợi máy reboot xong & `ipgs-remote-agent.service` lên `active` trước khi return khỏi `InstallZcuAgentAsync` để bước ghim TLS không fail.
- **Lưu ý môi trường:** `git` không có trong PATH trên máy hiện tại (không commit/push được bằng git CLI — ghi rõ trong step file).

## Lịch sử cập nhật
| Ngày | Cập nhật | Agent |
|------|----------|-------|
| 2026-11-17 | Plan tạo mới & hoàn thành Bước 1.1 (Triage live trên 192.168.21.16) | task-planner |
| 2026-11-17 | Hoàn thành Bước 3.1 (Tech Lead Code Review: APPROVED, 370/370 tests PASS) | tech-lead |
| 2026-11-17 | Hoàn thành Bước 3.2 (QA Verify thật trên 192.168.21.16: 370/370 tests PASS, LXQt 1920x1080 & TLS OK sau reboot) | qa-engineer |
| 2026-11-17 | Hoàn thành Bước 3.3 (QA Lead Sign-off P1: APPROVED — P0=0, P1=0, 370/370 PASS, ảnh & log 192.168.21.16 đạt chuẩn) | qa-lead |
| 2026-11-17 | Hoàn thành Bước 3.4 (DevOps Build Release CcuUI + đồng bộ zcu-agent sạch G024 + xác nhận 192.168.21.16 active + CODE-GRAPH v4.4 & GOTCHAS G041 + DOCX) | devops-engineer |
