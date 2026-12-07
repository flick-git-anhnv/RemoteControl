---
task: arm64-drm-camera-overlay
created: 2026-11-18
updated: 2026-11-18
status: done
workflow: WF-BUGFIX
priority: P1
---

# PLAN MASTER: Sửa lỗi màn hình remote bị đen khi bật camera trên thiết bị ARM64 DRM (`192.168.21.59`)

> File này CHỈ chứa tổng quan và trạng thái. Chi tiết thiết kế, tiêu chí nghiệm thu và Handoff Log nằm trong từng file `steps/STEP-*.md`.

## Mô tả lỗi & Root Cause
- **Hiện tượng:** Khi mở camera trên thiết bị ARM64 DRM Rockchip RV1126B (`192.168.21.59`, `/dev/dri/card0`, CRTC `73`, `800×1280`), màn hình remote xem từ CCU bị đen sì tại vùng camera (hoặc toàn màn hình camera).
- **Root Cause đã xác minh thực nghiệm:**
  1. `ILocker.App` dùng kiến trúc **2 DRM planes** trên CRTC `73`:
     - `Plane 59` (`type=1` Primary, `zpos=1`, `pixel blend mode=0` Pre-multiplied, `alpha=65535`): lớp Avalonia UI (`AR24`), đục vùng trong suốt (`alpha=0`) tại khung hiển thị camera.
     - `Plane 74` (`type=0` Overlay, `zpos=0`): lớp video camera do `ILocker.DrmOutput.dll` xuất trực tiếp ở định dạng **`NV12`** (`drmModeAddFB2`, `drmModeAtomicCommit`, `CRTC_X/Y/W/H`, `SRC_X/Y/W/H`, `zpos`).
  2. `DrmScreenCapturer` hiện tại chỉ bật `DRM_CLIENT_CAP_UNIVERSAL_PLANES=2` (chưa bật `DRM_CLIENT_CAP_ATOMIC=3`), chỉ đọc duy nhất `crtc.BufferId` (`Plane 59`), và `DrmPixelConverter` chưa hỗ trợ `NV12`/`NV21`, multi-plane buffer (`Handles[0..1]`, `Pitches[0..1]`, `Offsets[0..1]`), crop/scale `SRC_* → CRTC_*`, và alpha compositing nhiều plane theo `zpos` / `pixel blend mode` / `alpha`. Vì `JpegEncoder` mã hóa với `SKAlphaType.Opaque`, vùng `alpha=0` (`[0,0,0,0]`) trên `Plane 59` bị xuất thành màu đen thuần.

## Nguồn yêu cầu & Phạm vi
- **Workflow:** `WF-BUGFIX` (Priority: P1)
- **Phạm vi sửa code:** Chỉ trong `IPGS.RemoteControl.ArmDrmAgent/` (`LibDrmInterop.cs`, `DrmPixelConverter.cs`, `DrmScreenCapturer.cs`) và `IPGS.RemoteControl.Tests/` (`ArmDrmAgentTests.cs`, `RealDeviceE2ETests.cs` nếu cần).
- **CẤM TUYỆT ĐỐI:** Không chỉnh sửa `IPGS.RemoteControl.WinAgent/` hay `IPGS.RemoteControl.ZcuAgent/`. Không làm gián đoạn `ilocker-fb.service` trên `192.168.21.59`.

## Phases & Steps

| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1 | Phân tích Root Cause & Chốt thiết kế Multi-Plane DRM Compositor + YUV `NV12`/`NV21` | tech-lead, task-planner | ✅ Hoàn thành | `steps/STEP-01-multiplane-design.md` | 2026-11-18 |
| 2 | Triển khai Interop, Multi-Plane YUV Compositor & Unit Tests (`TC-DRM-12`..`16`) + `/verify-pr` | senior-developer, tech-lead | ✅ Hoàn thành | `steps/STEP-02-implement-and-unit-tests.md` | 2026-11-18 |
| 3 | Deploy lên `192.168.21.59`, E2E + Kiểm chứng 2 DRM Planes & Regression toàn solution + Docs | qa-engineer, devops-engineer, qa-lead | ✅ Hoàn thành | `steps/STEP-03-deploy-e2e-and-regression.md` | 2026-11-18 |

## Lịch sử cập nhật
| Ngày | Cập nhật | Agent |
|------|----------|-------|
| 2026-11-18 | Tạo plan `PLAN-arm64-drm-camera-overlay-2026-11-18` và hoàn thành Bước 1 (thiết kế chi tiết ABI, compositor, YUV fixed-point, test cases `TC-DRM-12`..`16`) | tech-lead, task-planner |
| 2026-11-18 | Hoàn thành Bước 2: triển khai multi-plane atomic DRM compositor + `NV12`/`NV21`, thêm `TC-DRM-12`..`17` (`17/17 PASS`, full suite `852/852 PASS`), Tech Lead review **APPROVED** | senior-developer, tech-lead |
| 2026-11-18 | Hoàn thành Bước 3: Deploy lên `192.168.21.59`, `ArmDrmE2ETests` **9/9 PASS**, xác thực 2 DRM planes (`Plane 74 NV12` + `Plane 59 AR24`) khi mở camera (`0` leak FD/DMA-BUF), regression **861/861 PASS** (`852` offline), QA Lead **APPROVED (0 P0/P1)**, cập nhật `CODE-GRAPH.md` (v4.6) & `GOTCHAS.md` (G045) | qa-engineer, devops-engineer, qa-lead |
