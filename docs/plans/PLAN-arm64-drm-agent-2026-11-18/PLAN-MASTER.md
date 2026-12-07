---
task: arm64-drm-agent
created: 2026-11-18
updated: 2026-11-18
status: done
workflow: WF-FEATURE
priority: P1
---

# PLAN MASTER: Xây dựng Agent ARM64 DRM/KMS (`IPGS.RemoteControl.ArmDrmAgent`) cho Rockchip RV1126B & Tích hợp "Cài remote" trên CCU

> File này CHỈ chứa tổng quan + trạng thái. Chi tiết từng bước (mô tả đầy đủ, tiêu chí nghiệm thu, Handoff Log) nằm ở `steps/STEP-*.md` tương ứng.

## Mô tả
Xây dựng một Remote Agent riêng biệt (`IPGS.RemoteControl.ArmDrmAgent`) dành cho board nhúng **Rockchip RV1126B-P EVB V14** (`aarch64` / `arm64`) chạy trực tiếp trên **DRM/KMS** (không X11, không Wayland), lập bộ test căn bản + kiểm thử thực tế trên thiết bị `192.168.21.59`, đồng thời tích hợp luồng cài đặt tự động qua nút **"Cài remote"** trên CCU (`ZcuRemoteInstallerService.cs`) mà **tuyệt đối không làm ảnh hưởng** đến `IPGS.RemoteControl.WinAgent` (Windows) và `IPGS.RemoteControl.ZcuAgent` (Ubuntu/Lubuntu X11).

### Thông số phần cứng & HĐH đã xác minh trên `192.168.21.59`
- **Thiết bị:** Rockchip RV1126B-P EVB V14 (`aarch64` / `arm64`, 4x Cortex-A53, RAM 986 MiB — trống ~463 MiB, phân vùng `/` 4.2 GB — trống 1.9 GB).
- **HĐH & Runtime:** Debian GNU/Linux 13 (`trixie`). Không có X11, không có Wayland, không có `ffmpeg`, không có `ufw`, không có `.NET 8 Runtime` (bắt buộc publish `--self-contained true` theo G006).
- **Ứng dụng đích & Đồ họa:** `/opt/ilocker/ILocker.App` chạy qua `ilocker-fb.service` trực tiếp trên DRM/KMS (`/dev/dri/card0`, cổng `DSI-1`, độ phân giải `800x1280`). Có `/usr/lib/aarch64-linux-gnu/libdrm.so.2` (`2.124.0`). `/dev/fb0` trên RV1126B là dummy buffer đen (G007), bắt buộc capture từ DRM/KMS plane/FB.
- **Input:** `# CONFIG_INPUT_UINPUT is not set` (không có `/dev/uinput`), có `/dev/input/event0` (`goodix-ts` touchscreen).

## Nguồn yêu cầu
- **Yêu cầu user:**
  1. Làm riêng 1 Agent (`IPGS.RemoteControl.ArmDrmAgent`) cho board ARM64 DRM/KMS, không ảnh hưởng `IPGS.RemoteControl.WinAgent` và `IPGS.RemoteControl.ZcuAgent`.
  2. Lập các test case căn bản (tham chiếu bộ test trong `IPGS.RemoteControl.Tests` và kiểm tra hiện trạng `IPGS.RemoteControl.Tests.Core`), hoàn tất kiểm thử (unit test + test thực tế trên `192.168.21.59` + regression toàn solution).
  3. Cho phép cài qua nút "Cài remote" trên CCU (tích hợp nhánh `arm64` + DRM cô lập trong `ZcuRemoteInstallerService.cs`, không đụng nhánh Windows / x86_64 X11).
- **Workflow:** `WF-FEATURE` (Priority: P1)
- **Agent chain:** `Tech Lead + QA Lead (Design & Test Plan)` → `Senior Developer (Implement ArmDrmAgent & Tests)` → `Senior Developer + Tech Lead (Installer Integration & Code Review)` → `QA Engineer + QA Lead + DevOps Engineer (E2E 192.168.21.59, Regression, Sign-off & Docs)`

## Phases & Steps

| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1 | Khảo sát & Thiết kế kiến trúc `IPGS.RemoteControl.ArmDrmAgent` + Lập Test Plan căn bản | tech-lead, qa-lead | ✅ Hoàn thành | `steps/STEP-01-design-and-test-plan.md` | 2026-11-18 |
| 2 | Xây dựng `IPGS.RemoteControl.ArmDrmAgent` (DRM/KMS capture, input, platform) + Unit Tests & E2E Tests | senior-developer | ✅ Hoàn thành | `steps/STEP-02-implement-arm64-drm-agent.md` | 2026-11-18 |
| 3 | Tích hợp nhánh `arm64` + DRM cô lập vào `ZcuRemoteInstallerService.cs` ("Cài remote") + Unit Tests + Tech Lead Review (`/verify-pr`) | senior-developer, tech-lead | ✅ Hoàn thành | `steps/STEP-03-installer-integration-and-review.md` | 2026-11-18 |
| 4 | Kiểm thử thực tế trên `192.168.21.59` (Cài remote + E2E) + Regression toàn solution + QA Sign-off + Cập nhật CODE-GRAPH/GOTCHAS | qa-engineer, qa-lead, devops-engineer | ✅ Hoàn thành | `steps/STEP-04-e2e-verify-and-regression.md` | 2026-11-18 |

## Quyết định kiến trúc & Ràng buộc chính
1. **Cô lập tuyệt đối:** Tạo project mới `IPGS.RemoteControl.ArmDrmAgent/` theo đúng pattern của `IPGS.RemoteControl.WinAgent.csproj`: dùng `<Compile Include="..." Link="..." />` chia sẻ `Protocol/*` (`CcuClient`) và các phần platform-agnostic của `ZcuAgent` (`Interfaces.cs`, `AgentOptions.cs`, `RemoteControlHostedService.cs`, `Auth/*`, `Net/*`, `Capture/MonitorInfo.cs`, `FrameChangeDetector.cs`, `JpegEncoder.cs`, `ScreenCaptureBroadcaster.cs`, `HeadlessResolutionAdapter.cs` với `AutoHeadlessResolution=false`). Không sửa logic X11 của `ZcuAgent` hay Win32 của `WinAgent`.
2. **Capture qua `libdrm.so.2`:** Không đọc `/dev/fb0` (dummy đen — G007) và không dùng `ffmpeg` (không có trên board). Dùng P/Invoke `libdrm.so.2` (DRM/KMS plane/FB/prime dmabuf hoặc dumb mmap) để chụp chính xác framebuffer `800x1280` từ `/dev/dri/card0`.
3. **Input khi thiếu `/dev/uinput`:** Kernel board tắt `CONFIG_INPUT_UINPUT`; Step 1 phải xác minh thực tế quyền và cơ chế hoạt động của `/dev/input/event0` (`goodix-ts`) khi tiêm event touch/chuột và chốt phương án cho keyboard (no-op an toàn kèm log rõ hoặc cơ chế hỗ trợ nếu khả thi) để không crash phiên remote.
4. **Ràng buộc bộ nhớ & runtime nhúng:** Publish `linux-arm64 --self-contained true` (G006), thiết lập `DOTNET_GCConserveMemory=5`, `MALLOC_ARENA_MAX=2` và `malloc_trim(0)` (G002/G009) để chạy ổn định trong giới hạn RAM trống ~463 MiB.
5. **Tích hợp "Cài remote" an toàn:** `ZcuRemoteInstallerService` nhận diện `uname -m` (`aarch64`/`arm64`) + thiếu X11/Wayland + có `/dev/dri/card*` để rẽ nhánh riêng `InstallArmDrmAgentCore(...)` (dùng systemd system unit khi SSH user là `root`, không gọi `apt`/`xclip`/`xrandr`/`ufw`/`gsettings`, bảo toàn `appsettings.json` & `agent-tls.pfx` theo G028). Lưu ý xử lý `ZcuSetupWizardWindow` / `BulkActionWindow` khi `PublishSourceDir` đang trỏ sẵn về `linux-x64` ZcuAgent.

## Artifacts dự kiến (tổng)
- [x] `IPGS.RemoteControl.ArmDrmAgent/IPGS.RemoteControl.ArmDrmAgent.csproj` (+ `Program.cs`, `appsettings.json`, `Interop/*`, `Capture/*`, `Input/*`, `Platform/*`)
- [x] `IPGS.RemoteControl.sln` (thêm project `IPGS.RemoteControl.ArmDrmAgent` hoặc cấu hình build chuẩn)
- [x] `IPGS.RemoteControl.CcuClient/ZcuRemoteInstallerService.cs` (bổ sung nhánh `arm64` DRM cô lập, cập nhật `ReadAgentConfigAsync`/`RestartAgentAsync` hỗ trợ ARM64 DRM)
- [x] `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs`, `IPGS.RemoteControl.Tests/ArmDrmInstallerTests.cs` & `IPGS.RemoteControl.Tests/RealDeviceE2ETests.cs` (+ `e2e-targets.example.json`)
- [x] `code-graph/CODE-GRAPH.md` & `.gemini/shared/GOTCHAS.md` (G043, G044 & v4.5)

## Ghi chú hiện trạng Test projects
- `IPGS.RemoteControl.Tests/` là project xUnit chính của solution (đã có các cụm test cho `ZcuAgent`, `WinAgent`, `CcuClient`, `CcuUI`, `RealDeviceE2ETests`).
- `IPGS.RemoteControl.Tests.Core/` hiện trong workspace chỉ còn thư mục `bin/` và `obj/` (không còn `.csproj` hay `.cs` nguồn) — Step 1 sẽ xác minh lại lần cuối và tập trung toàn bộ bộ test mới vào `IPGS.RemoteControl.Tests` theo chuẩn hiện hành của solution.

## Lịch sử cập nhật
| Ngày | Cập nhật | Agent |
|------|----------|-------|
| 2026-11-18 | Tạo plan mới theo yêu cầu user & thông số phần cứng xác minh trên `192.168.21.59` | task-planner |
| 2026-11-18 | Hoàn thành Step 01: khảo sát read-only `192.168.21.59`, chốt thiết kế DRM/evdev/installer & test plan | tech-lead, qa-lead |
| 2026-11-18 | Hoàn thành Step 02: triển khai `IPGS.RemoteControl.ArmDrmAgent`, `ArmDrmAgentTests` (`TC-DRM-01`..`10`), `ArmDrmE2ETests`, build/test/publish `linux-arm64` pass | senior-developer |
| 2026-11-18 | Hoàn thành Step 03: tích hợp nhánh ARM64 DRM cô lập vào `ZcuRemoteInstallerService.cs`, thêm `ArmDrmInstallerTests` (18 tests), Tech Lead review **APPROVED** (`845 Passed, 0 Failed`) | senior-developer, tech-lead |
| 2026-11-18 | Hoàn thành Step 04: fix `InvariantGlobalization` (G043) + `drmModeFB2.Flags` (G044), cài đặt & E2E thực tế `192.168.21.59` (`9/9 PASS` x2), regression `882` tests (`855/846 Passed, 0 Failed`), QA Lead **APPROVED**, cập nhật `CODE-GRAPH.md` & `GOTCHAS.md` | qa-engineer, qa-lead, devops-engineer |
