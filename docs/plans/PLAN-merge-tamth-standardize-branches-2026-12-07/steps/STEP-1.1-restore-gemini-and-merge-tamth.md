---
step: 1.1
plan: ../PLAN-MASTER.md
agent: senior-developer
status: done
completed_at: "2026-12-07 14:52"
deps: []
---

# STEP 1.1 — Khôi phục `.gemini`, rà soát 17 commits của `origin/tamth` & thực hiện `git merge --no-ff` vào `main`

## Input nhận
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md`
- `_workspace/CONTEXT-HINTS.md`
- `.gemini/shared/CORE.md`, `.gemini/shared/GOTCHAS.md` và `code-graph/CODE-GRAPH.md`

## Nhiệm vụ
Xác nhận thư mục `.gemini` thật trên Git tree hoạt động nguyên vẹn (không còn Junction đứt đích), rà soát chi tiết toàn bộ 17 commits (`504 files changed`) của `origin/tamth` (`b96a208`) từ merge-base `38b3796`, thực hiện `git merge origin/tamth --no-ff` vào nhánh `main` và giải quyết xung đột tại `.gitignore` sao cho bảo toàn 100% mã nguồn mới của `origin/tamth` cùng toàn bộ tài liệu kiến trúc/plans trên `main`.

## Definition of Done
- [x] Xác minh `.gemini` là thư mục thật từ Git tree (`Attributes: Directory`, không còn `ReparsePoint`) và không phát sinh diff bất thường trong `git status`.
- [x] Rà soát đầy đủ danh sách 17 commits của `origin/tamth` (`38b3796..origin/tamth`, tip `b96a208`) và đối chiếu với 10 commits tài liệu/plan trên `main` (`38b3796..c2a0cc6`).
- [x] Thực thi `git merge origin/tamth --no-ff`, hợp nhất sạch `.gitignore` theo nguyên tắc Union Preserve, tạo Merge Commit `29ec333` (`Merge remote-tracking branch 'origin/tamth' into main`) trên `main` cục bộ (CHƯA push trước khi qua QA Gate ở Bước 2.1).
- [x] Kiểm tra cây thư mục & Solution sau merge: đầy đủ 7 projects trong `IPGS.RemoteControl.sln` (`ArmDrmAgent`, `WinAgent`, `CcuClient`, `CcuUI`, `ZcuAgent`, `KztekComponentAvalonia`, `Tests`), `TEST-CATALOG.md`, 12 tệp `docs/architecture/01..04_*.(md|docx|pdf)` + 15 ảnh `assets/*.png` và toàn bộ 504 tệp từ `origin/tamth`; build kiểm chứng toàn Solution đạt `0 Error(s)`.
- [x] Cập nhật mục `Đã làm`, `Artifact`, `Handoff Payload` trong file step này, xuất `.docx` và cập nhật dòng trạng thái `1.1` trong `PLAN-MASTER.md`.

## Đã làm
1. **Xác minh `.gemini` & làm sạch working tree trước merge:**
   - Kiểm tra `(Get-Item -Force .gemini).Attributes` = `Directory` (thư mục thật từ Git tree, không phải Junction).
   - Sao lưu tạm nội dung `_workspace/CONTEXT-HINTS.md` của Plan hiện tại, chạy `git checkout -- _workspace/CONTEXT-HINTS.md` để working tree sạch 100% trước khi gọi `git merge`, sau đó khôi phục lại `_workspace/CONTEXT-HINTS.md` sau khi hoàn tất Merge Commit.
2. **Thống kê chi tiết 17 commits từ `origin/tamth` (`38b3796..b96a208`, `504 files changed`) & đối chiếu với `main` (`38b3796..c2a0cc6`, `65 files changed`):**
   - **Điểm phân nhánh chung (`merge-base`):** `38b3796`. File giao nhau duy nhất giữa hai nhánh: `.gitignore`.
   - **`IPGS.RemoteControl.sln` (mở rộng từ 5 → 7 projects):**
     - **Project mới 1 — `IPGS.RemoteControl.WinAgent`** (`net8.0-windows`, `win-x64`, 16 tệp mới): Agent điều khiển từ xa trên Windows chạy dạng Windows Service (`LocalSystem`) vượt rào cản UAC/UIPI (`SessionWorkerBroker` + `InputDesktopSwitcher` / `SetThreadDesktop`), chụp màn hình `GdiScreenCapturer`, tiêm phím/chuột `Win32KeyboardInjector`/`Win32MouseInjector`, `Win32ClipboardService`, `Win32MonitorProvider`, `Win32PrivacyScreen`, link chung tầng giao thức/TLS/streaming từ `ZcuAgent` & `CcuClient`.
     - **Project mới 2 — `IPGS.RemoteControl.ArmDrmAgent`** (`net8.0`, `linux-arm64`, `SelfContained=true`, `InvariantGlobalization=true`, 16 tệp mới): Agent chuyên dụng cho bo mạch nhúng ARM64 Rockchip RV1126B chạy Avalonia DRM/KMS không qua X11; đọc trực tiếp DRM planes (`DrmScreenCapturer` + `DrmPixelConverter` kết hợp 2 plane NV12 camera + AR24 UI với tối ưu ARM NEON & cached staging buffer), nén SIMD 2 tầng (`ArmDrmTurboJpegEncoder` + `ArmDrmPipelinedBroadcaster`), tiêm cảm ứng/chuột qua `/dev/uinput` (`EvdevTouchMouseInjector`, `LibDrmInterop`, `LinuxInputInterop`).
     - *(Ngoài `.sln` còn có cập nhật 2 tệp ở tool phụ trợ `TestSsh/` và bổ sung bộ script build/test gốc: `build.bat`, `build-all.bat`, `build-all.ps1`, `build-app.ps1`, `run-tests.bat`, `e2e-targets.example.json`).*
   - **`IPGS.RemoteControl.ZcuAgent` (30 tệp thêm/sửa):** Kiến trúc broadcast nhiều CCU đồng thời (`ScreenCaptureBroadcaster` — 1 vòng chụp/nén phục vụ N phiên client), nén JPEG tăng tốc SIMD qua `libturbojpeg` (`TurboJpegEncoder` + `TurboJpegInterop`), phát hiện và bỏ qua khung hình tĩnh (`FrameChangeDetector`), điều tiết tốc độ khung hình thích ứng (`AdaptiveFpsController`, `AdaptiveRateController`, `MachineLoadSampler`, `StreamStats`), thích ứng độ phân giải headless (`HeadlessResolutionAdapter`), chế độ `--bench` (`EncoderBenchmark`), tách tầng trừu tượng nền tảng (`LinuxDesktopPlatformService`, `LinuxClipboardService`, `LinuxPrivacyScreen`, `XrandrMonitorProvider`) và sửa lệch ABI 64-bit `LP64` trong `XShmSegmentInfo` (`G020`).
   - **`IPGS.RemoteControl.CcuClient` (21 tệp thêm/sửa):** `SshClientFactory` (tương thích OpenSSH 10.0p2 / chống PMTUD black hole & tăng tốc truyền file lớn qua `ScpClient` 64KB + fallback SFTP), `BulkComputerPlanner` (lập danh sách máy hàng loạt theo dải IP), `KioskTargetDetector`, `LinuxVirtualDisplayCleaner` (tắt cổng ảo `eDP-1` trên IPC Intel i915), `LxqtShellRestorer` (khôi phục `pcmanfm-qt`/`lxqt-panel` độc lập cgroup trên Lubuntu), `RemoteNetworkConfigService`, `RemoteTextFileService`, `TopParser` (hỗ trợ dấu phẩy thập phân locale `vi_VN`), triển khai Kiosk đa nền tảng (Ubuntu GNOME, Lubuntu LXQt, Windows 10/11) kèm diff-deploy và cấu hình xoay màn hình Xorg (`10-monitor.conf`) + cảm ứng độc lập (`99-calibration.conf` / `xinput`) trong `KioskDeployService`, cùng zero-touch provisioning cho Windows & ARM64 DRM trong `ZcuRemoteInstallerService` / `RemoteAppInstallService` / `RemoteAppUpdateService`.
   - **`IPGS.RemoteControl.CcuUI` (83 tệp thêm/sửa/xóa):** Thiết kế lại `MultiRemoteWindow` v2 (Sidebar tìm kiếm/lọc thiết bị, Auto-Grid, kéo-thả hoán đổi ô hoặc gán máy, tự mở rộng lưới), `DualPaneFileWindow` v2 (quản lý file song song 2 ngăn), `BulkAddComputersWindow` (wizard 4 bước thêm máy theo dải IP, thay thế `NetworkScanWindow`), `RemoteTextEditorWindow`, `NetworkConfigWindow`, `RemoteFilePickerWindow`, `VirtualKeyboardWindow`, `ConfirmDialog`, nâng cấp `KioskDeployWindow` (3 HĐH + Tab 3 `PART_TabDisplay` xoay màn hình/cảm ứng), hook phím hệ thống Windows (`WindowsSystemKeyHook`), chuẩn hóa giao diện KzTokens/BeVietnamPro/JetBrainsMono/LucideIcon, nhúng gói offline `libturbojpeg_2.1.2-0ubuntu1_amd64.deb` + bộ script Windows/Linux/Lubuntu, và hỗ trợ build/chạy CCU trên Linux x64 (`scripts/run-ccu.sh`).
   - **`IPGS.RemoteControl.Tests` (44 tệp thêm/sửa) & `docs/testing/TEST-CATALOG.md`:** Mở rộng từ 117 lên **1.206 ca kiểm thử hồi quy** (`Status!=KnownDefect`: 1.170 Passed, 0 Failed, 36 E2E Skipped) tổ chức theo 14 cụm rủi ro/chức năng (`C01-Protocol` đến `C14-ArmDrm`), bổ sung `LoopbackAgentHost`, `RealDeviceE2ETests`, `ScriptPackagingTests` và tài liệu `docs/testing/TEST-CATALOG.md` (+ `.docx`), `docs/testing/E2E-MANUAL-CHECKLIST.md`.
   - **Tài liệu kỹ thuật & bàn giao:**
     - `code-graph/CODE-GRAPH.md` (+ `.pdf`): Nâng cấp từ `v3.8` lên **`v5.9`** (`2026-12-03`), phản ánh đầy đủ 7 projects và toàn bộ kiến trúc CCU ↔ ZCU / Windows / ARM64 DRM.
     - `.gemini/shared/GOTCHAS.md` (+ `.docx`): Bổ sung 36 mục kinh nghiệm thực chiến mới từ **`G019` đến `G054`** (XShm LP64 ABI, dconf GNOME, PMTUD RV1126B, DRM 2-plane NV12+AR24, NEON DMA-BUF staging, Windows Session 0 / UIPI UAC, OpenSSH Windows SFTP path, Lubuntu LXQt cgroup/XDG...).
     - `docs/user-manuals/MANUAL-ccu-zcu-remote-control.md` (+ `.docx` + 11 ảnh chụp v2 trong `screenshots/`) nâng cấp lên **Phiên bản 2.0**, và thêm bộ hồ sơ bàn giao `docs/devops/BAN-GIAO.(md|docx|pdf)` + `docs/reviews/REVIEW-full-audit-2026-11-30.md`.
3. **Thực thi Merge `--no-ff` & Kiểm chứng toàn vẹn / Build (Verification Gate):**
   - Chạy `git merge origin/tamth --no-ff`; giải quyết xung đột duy nhất tại `.gitignore` theo nguyên tắc **Union Preserve**: giữ nguyên `!IPGS.RemoteControl.CcuUI/Resources/libturbojpeg-deb/**/*.deb`, `scratch/`, `e2e-targets.json`, `.~lock.*#` từ `origin/tamth` VÀ giữ nguyên `_workspace/`, `_workspace_*/` từ `main`.
   - Tạo Merge Commit `29ec333` (`29ec33373c6c3175adb4fa46a3fbcf952fecc3a6`) với thông điệp chuẩn `Merge remote-tracking branch 'origin/tamth' into main`.
   - Đối soát `git diff --name-status origin/tamth..29ec333` và `git diff --name-only c2a0cc6..29ec333`: xác nhận 100% toàn bộ **12 tệp tài liệu kiến trúc** (`docs/architecture/01..04_*.(md|docx|pdf)`) + **15 tệp sơ đồ PNG** (`docs/architecture/assets/*.png`) + **30 tệp Plan v4.0** trên `main` cùng toàn bộ **504 tệp** từ `origin/tamth` đều hiện diện nguyên vẹn tuyệt đối.
   - Verification Gate:
     - `dotnet sln IPGS.RemoteControl.sln list` → liệt kê chuẩn xác đủ 7 projects.
     - `dotnet build IPGS.RemoteControl.sln -v minimal` → **Build succeeded: 0 Error(s), 7 Warning(s)** (thời gian `22.93s`).

## Artifact
- Merge Commit `29ec333` (`29ec33373c6c3175adb4fa46a3fbcf952fecc3a6`) trên nhánh `main` cục bộ
- `.gitignore` (hợp nhất Union Preserve sạch 100% không mất rule của nhánh nào)
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/steps/STEP-1.1-restore-gemini-and-merge-tamth.md` (+ `.docx`)
- `docs/plans/PLAN-merge-tamth-standardize-branches-2026-12-07/PLAN-MASTER.md` (+ `.docx`)

## Quyết định quan trọng
- **Union Preserve cho `.gitignore`:** Bảo toàn đồng thời nhóm ignore bảo mật của `origin/tamth` (`scratch/`, `e2e-targets.json`, `.~lock.*#` và ngoại lệ `!IPGS.RemoteControl.CcuUI/Resources/libturbojpeg-deb/**/*.deb`) lẫn nhóm ignore thư mục nháp `_workspace/`, `_workspace_*/` của `main`.
- **Khôi phục và commit đồng bộ `_workspace/CONTEXT-HINTS.md` trong commit cập nhật hồ sơ Plan Bước 1.1:** Do `_workspace/CONTEXT-HINTS.md` đã được Git track từ trước trên cả hai nhánh, việc ghi lại nội dung `CONTEXT-HINTS` của kế hoạch hiện tại vào commit hồ sơ Plan giúp working tree sạch tuyệt đối (`git status` = clean) trước khi chuyển sang Bước 1.2 (Tech Lead) và Bước 2.1 (QA).

## Handoff Payload — bước sau đọc phần này (chỉ phần này, không cần đọc "Đã làm")
- do_not_redo: Đã xác minh `.gemini` là thư mục thật (`Directory`), đã hoàn tất `git merge origin/tamth --no-ff` vào `main` tại commit `29ec333` (`29ec33373c6c3175adb4fa46a3fbcf952fecc3a6`), đã giải quyết sạch xung đột duy nhất ở `.gitignore`, đã đối soát đủ 12 tệp `docs/architecture/01..04_*` + 15 ảnh PNG + 504 tệp từ `origin/tamth`, và đã chạy sơ bộ `dotnet sln list` (7 projects) + `dotnet build` (`0 Error(s)`).
- watch_out:
  1. `ScriptPackagingTests.BundledScripts_AreIdenticalToSourceScripts` kiểm tra nghiêm ngặt `scripts/md_to_docx_kztek.py` phải khớp byte-for-byte với `IPGS.RemoteControl.CcuUI/Resources/scripts/md_to_docx_kztek.py` — tuyệt đối KHÔNG sửa lẻ `scripts/md_to_docx_kztek.py` nếu không đồng bộ bản trong `Resources/scripts/`.
  2. Trong `.gemini/shared/GOTCHAS.md` từ `origin/tamth`, bảng mục lục có đánh trùng mã số `G041` (2 dòng) và `G043` (2 dòng), khuyết `G031`–`G032` (lỗi đánh số lịch sử từ `tamth`, không ảnh hưởng build/code nhưng Tech Lead có thể ghi nhận khi review).
  3. Bộ test có 2 nhóm theo `TEST-CATALOG.md`: các test đánh dấu `[Trait("Status", "KnownDefect")]` là test gài bắt lỗi tồn đọng có chủ đích (chạy regression chuẩn dùng filter `Status!=KnownDefect` hoặc `run-tests.bat regression`, còn `C13-E2E` tự động Skip 36 case khi chưa có `e2e-targets.json`).
  4. CHƯA `git push` lên `origin` cho tới khi hoàn tất Bước 1.2 (Tech Lead Review) và Bước 2.1 (QA Gate) rồi thực hiện quy hoạch nhánh/tags ở Bước 3.1.
- next_inputs:
  - Merge Commit cần review: `29ec333` (`git show 29ec333`, `git diff c2a0cc6..29ec333`, `git diff origin/tamth..29ec333`).
  - Solution 7 projects: `IPGS.RemoteControl.sln` (`ArmDrmAgent` `net8.0/linux-arm64`, `WinAgent` `net8.0-windows/win-x64`, `ZcuAgent` `net8.0/linux-x64`, `CcuClient` `net8.0`, `CcuUI` `net8.0`, `KztekComponentAvalonia` `net8.0`, `Tests` `net9.0`).
  - Tài liệu đối chiếu: `code-graph/CODE-GRAPH.md` (v5.9), `.gemini/shared/GOTCHAS.md` (`G001`..`G054`), `docs/testing/TEST-CATALOG.md`, và `docs/architecture/01..04_*`.

## Commit
- Hash: `29ec333` (Merge Commit `origin/tamth` → `main`)
- Đã push: Chưa (chờ Tech Lead Review Bước 1.2, QA Gate Bước 2.1 và DevOps Bước 3.1).

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
