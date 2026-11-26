---
step: 3.3
plan: ../PLAN-MASTER.md
agent: qa-lead
status: done
completed_at: 2026-11-17 14:28
deps: ["3.2"]
---

# STEP 3.3 — QA Lead Sign-off P1

## Input nhận
- `do_not_redo`: Đã chạy `dotnet test -c Release` (370/370 PASS), publish & dọn G024 vào `IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64`, deploy và chạy đủ kiểm chứng thực tế trên `192.168.21.16` (LXQt `1920x1080` + `InstallZcuAgentAsync` idempotent + cold reboot recovery + TLS pinning + TLS stream).
- `watch_out`: Quan sát nhỏ mức Low: khi ZcuAgent vừa khởi động trên màn `1024x768` rồi `HeadlessResolutionAdapter` nâng lên `1920x1080`, frame đầu tiên của client đầu tiên sau boot là `1024x768` và tự đổi sang `1920x1080` ngay tại frame #2. Không có bug P0/P1/P2. Ngoài ra trên `192.168.21.16`, vì `video=eDP-1:d` đã có sẵn từ trước nên `InstallZcuAgentAsync` đi nhánh idempotent (`needsReboot=false`); hành vi reboot + khôi phục sau reboot đã được kiểm chứng qua reboot thật trên `192.168.21.16`.
- `next_inputs`: Bằng chứng trong `steps/STEP-3.2-qa-verify-real-device.md` và ảnh `C:\Users\tam01\.gemini\antigravity\brain\a42225b5-4a4d-46ea-ad44-a6cfecc0018b\scratch\qa_desktop_1920x1080_unlocked.png` cho Bước 3.3 (`qa-lead` sign-off P1).

## Nhiệm vụ
- Đối soát kết quả unit test và bằng chứng thực nghiệm trên `192.168.21.16`, kiểm tra trực tiếp ảnh bằng chứng, đánh giá exit criteria (`P0=0`, `P1=0`, Regression 100%) và phát hành quyết định QA Sign-off P1 bugfix.

## Definition of Done
- [x] Xác nhận không còn P0/P1 blocker, ký sign-off chuyển sang DevOps deploy.

## Đã làm
1. **Đối soát kết quả Regression & Build (`STEP-3.1` & `STEP-3.2`) — PASS:**
   - `dotnet test IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj -c Release`: `Passed! - Failed: 0, Passed: 370, Skipped: 0, Total: 370` (khớp 100% với xác minh độc lập của Tech Lead ở Bước 3.1).
   - Xác nhận artifact publish `IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64` đã dọn `libhost*.so` / `libclr*.so` theo quy chuẩn G024.
2. **Kiểm tra trực tiếp bằng chứng ảnh màn hình thật — PASS:**
   - Đọc và kiểm tra trực quan file `C:\Users\tam01\.gemini\antigravity\brain\a42225b5-4a4d-46ea-ad44-a6cfecc0018b\scratch\qa_desktop_1920x1080_unlocked.png` (`1920x1080`, PNG RGB):
     - `LXQt Panel` trải dài toàn bộ chiều rộng `1920px` sát cạnh dưới màn hình (menu LXQt + workspace 1–4 ở góc dưới-trái đến khay hệ thống + đồng hồ `14:19` ở góc dưới-phải), triệt tiêu hoàn toàn lỗi panel bị kẹt ở `1024x768` (`+0+736`).
     - Các icon desktop (`kztek`, `Network`, `Trash (Empty)`, `Computer`) hiển thị rõ nét trên `pcmanfm-desktop0` (`1920x1080+0+0`).
3. **Đối soát bằng chứng thực nghiệm trên `192.168.21.16` (`STEP-3.2`) — PASS:**
   - **Baseline → Post-fix:** Đã tái hiện lỗi gốc (`LXQt Panel 1024x32+0+0 +0+736`, `pcmanfm-desktop0 1024x768+0+0 +0+0`) trước deploy và xác nhận sau deploy đạt `1920x32+0+0 +0+1048` & `1920x1080+0+0 +0+0`; vòng theo dõi `RunHeadlessWatchLoopAsync` ổn định 35s không lặp restart.
   - **SDDM `XAUTHORITY` & Lubuntu GRUB/DRM:** `BuildDisplayProbeCommand("kztek")` đọc đúng `XAUTHORITY=/tmp/xauth_IOBtdo` và fallback `~/.Xauthority`; `InstallZcuAgentAsync` nhận diện đúng `Ubuntu 24.04.5 LTS — đang chạy LXQt`; `GRUB_CMDLINE_LINUX_DEFAULT="quiet splash video=eDP-1:d"` (không thêm `video=HDMI-A-1:e` trên Lubuntu); `eDP-1` `disconnected`, chỉ còn `HDMI-1 1920x1080`.
   - **Cold Reboot & TLS Pinning:** `systemctl reboot` đổi `boot_id` (`f8a8ebd3-...` → `8556e5ee-...`), `ipgs-remote-agent.service` tự lên `active`, `HeadlessResolutionAdapter` tự nâng `:0` từ `1024x768` → `1920x1080_60.00` và làm mới `pcmanfm-qt`/`lxqt-panel`; TLS fingerprint giữ nguyên `1A148B30A0F1D69A7BF79C9FA947689B02BADBF87F083664C4F2A035C07ABB7D` qua install & reboot; `RemoteControlClient` stream `1920x1080` qua TLS thành công.
4. **Đánh giá Exit Criteria & Rủi ro còn lại:**
   - **P0:** `0` | **P1:** `0` | **P2:** `0` | **Low:** `1` (quan sát không chặn: frame #1 ngay sau boot có thể là `1024x768` và tự nâng lên `1920x1080` tại frame #2).
   - **UI/UX 3 chuẩn (§20.5):** N/A (bugfix không sửa giao diện XAML của `CcuUI`).
   - **Ghi nhận phạm vi:** Nhánh `UbuntuGnome` (`video=<ext_drm>:e` khi `edid > 0` + `gnome-shell` guard) đã được verify qua Tech Lead review + unit tests (chưa chạy trên máy thật Ubuntu GNOME trong đợt verify Lubuntu này); nhánh `needsReboot=true` được kiểm chứng logic ở unit test + hành vi sau reboot thật trên `192.168.21.16`.

## Artifact
- Báo cáo kiểm định & ký duyệt: `steps/STEP-3.3-qa-lead-signoff.md`
- Cập nhật trạng thái plan: `PLAN-MASTER.md`

## Quyết định quan trọng
- **FORMAL QA SIGN-OFF — APPROVED (P1 Bugfix):**
  - Exit criteria đạt 100%: `P0 = 0`, `P1 = 0`, Regression `370/370 PASS`, bằng chứng chạy thật trên `192.168.21.16` + ảnh `qa_desktop_1920x1080_unlocked.png` (`1920x1080`) đã được QA Lead kiểm tra trực tiếp.
  - Không thực thi quyền VETO; phê duyệt chuyển sang Bước 3.4 (`devops-engineer`) build/publish đồng bộ, kiểm tra cuối và cập nhật `CODE-GRAPH.md` + `GOTCHAS.md`.
  - Ký duyệt: `QA Lead (L3)` — `2026-11-17 14:28`.

## Handoff Payload — bước sau đọc phần này
- do_not_redo: QA Lead đã đối soát và ký Sign-off P1 (`P0=0`, `P1=0`, `370/370 PASS`, ảnh & log máy thật `192.168.21.16` đạt chuẩn). Không cần chạy lại Bước 3.2/3.3.
- watch_out: Lưu ý `git` CLI không có sẵn trên host; khi build/publish `IPGS.RemoteControl.CcuUI` dùng `-c Release` (hoặc đóng `CcuUI` trước để tránh lock file `Debug`). Đảm bảo `Resources/zcu-agent/linux-x64` đồng bộ sạch G024 (không có `libhost*.so`/`libclr*.so`) và bổ sung entry vào `.gemini/shared/GOTCHAS.md` + cập nhật `code-graph/CODE-GRAPH.md`.
- next_inputs: Toàn bộ thay đổi Phase 2 đã được QA Lead sign-off tại `steps/STEP-3.3-qa-lead-signoff.md` và artifact publish tại `IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64` cho Bước 3.4 (`devops-engineer`).

## Commit
- Hash: N/A (git CLI không có sẵn trong PATH trên host này)
- Đã push: không
