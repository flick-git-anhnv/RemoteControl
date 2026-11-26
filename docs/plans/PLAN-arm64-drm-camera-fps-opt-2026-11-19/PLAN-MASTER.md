---
task: arm64-drm-camera-fps-opt
created: 2026-11-19
updated: 2026-11-19
status: done
workflow: WF-FEATURE
priority: P1
---

# PLAN MASTER: Tối ưu FPS luồng Camera-View cho `IPGS.RemoteControl.ArmDrmAgent` (`192.168.21.59`)

> File này CHỈ chứa tổng quan và trạng thái. Chi tiết thiết kế kỹ thuật, bài toán RAM/FD và Handoff Log nằm trong từng file `steps/STEP-*.md`.

## Bối cảnh & Benchmark thực chứng trên phần cứng (`192.168.21.59`)
- **Môi trường đích:** Rockchip RV1126B-P ARM64 (4× Cortex-A53), Debian GNU/Linux 13, RAM tổng `986.8 MiB` (~`309 MiB` trống, Swap `0`), màn hình `800×1280` (`DSI-1`), `appsettings.json` (`TargetFps: 30`, `JpegQuality: 70`, `CpuAdaptive: false`, `MaxConcurrentClients: 3`, `MaxFrameBytes: 8388608`).
- **Nguyên nhân tụt FPS từ `11.9–14.7 fps` (tắt camera) xuống `1.2 fps` (bật camera):**
  - Khi mở camera (`FaceIdentityViewModel` / `rkipc`), `DrmScreenCapturer` ghép 2 DRM planes: `Plane 74 NV12` (`800×1280`, `pitch=832`, `zpos=0`) + `Plane 59 AR24` (`800×1280`, `pitch=3200`, `zpos=1`, `PreMultiplied`).
  - Bộ nhớ `mmap` của DMA-BUF trên Rockchip RV1126B là **Uncached / Write-Combined**: vòng lặp đọc từng pixel trực tiếp từ `mapPtr` tốn `352.82–356.13 ms` cho `NV12` và `165.83–229.13 ms` cho `AR24` (~`522 ms/frame` chỉ riêng compositing → `1.2 fps`).
  - Benchmark trực tiếp trên board `192.168.21.59` chứng minh:
    - Chép tuần tự qua `Buffer.MemoryCopy` (`memcpy` NEON) vào staging buffer `byte[]` cached tái sử dụng rồi chạy vòng lặp trên RAM cached: `NV12 = 38.10–41.52 ms` (`copy=8–11 ms`, `conv=30 ms`, nhanh hơn **~9×**), `AR24 = 29.74–32.59 ms` (`copy=21.7–24.6 ms`, `blend=8 ms`, nhanh hơn **~5.5×**).
    - `SkiaSharp EncodeJpeg(70)` trên khung `800×1280`: `32.18–33.83 ms/frame`; `FrameChangeDetector` trên cached buffer: `< 1 ms`.
    - `libturbojpeg.so.0` **không** được cài trên Debian 13 (chỉ có `libjpeg.so.62` với `jpeg_CreateCompress`, không có `tjCompress2`) → giữ nguyên `SkiaSharp` để an toàn ABI.
- **Mục tiêu hiệu năng:** Kết hợp **Cached DMA-BUF Staging** (`DrmScreenCapturer`) + **1:1 Unscaled Fast-Paths** (`NV12`/`NV21` pairwise & `AR24`/`XR24` `ulong` 2-pixel block trong `DrmPixelConverter`) + tối ưu hoãn `ClearToOpaqueBlack` khi plane đáy phủ kín đục → đưa thời gian compositing xuống ~`45–55 ms` + `SkiaSharp` ~`33 ms` ≈ `78–88 ms/frame`, đạt **~9–11 FPS thực tế** khi bật camera (tăng **~8×** so với `1.2 fps`), giữ nguyên 0 leak FD/DMA-BUF (G003) và tăng RAM cố định tối đa ~`4.41 MiB` (G009).

## Phạm vi & Ràng buộc cô lập tuyệt đối
- **Workflow:** `WF-FEATURE` (tối ưu hiệu năng `WF-PERF`, Priority: P1).
- **CHỈ ĐƯỢC SỬA trong:** `IPGS.RemoteControl.ArmDrmAgent/` (`Capture/DrmPixelConverter.cs`, `Capture/DrmScreenCapturer.cs`), `IPGS.RemoteControl.Tests/` (`ArmDrmAgentTests.cs`), và tài liệu/kế hoạch (`docs/plans/...`, `code-graph/CODE-GRAPH.md`, `docs/testing/TEST-CATALOG.md`, `.gemini/shared/GOTCHAS.md` nếu có lỗi ngầm mới).
- **CẤM TUYỆT ĐỐI:** Không sửa bất kỳ file nào trong `IPGS.RemoteControl.WinAgent/`, `IPGS.RemoteControl.ZcuAgent/` (kể cả `ScreenCaptureBroadcaster.cs` được link vào `ArmDrmAgent.csproj`), hoặc `IPGS.RemoteControl.CcuClient/`. Không làm gián đoạn `ilocker-fb.service` trên `192.168.21.59`.

## Phases & Steps

| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|---|---|---|---|---|
| 1 | Phân tích Benchmark, Kiến trúc Staging + 1:1 Fast-Paths, Ngân sách RAM/FD & Đặc tả `TC_DRM_18`..`22` | task-planner, tech-lead | ✅ Hoàn thành | `steps/STEP-01-design.md` | 2026-11-19 |
| 2 | Triển khai Cached DMA-BUF Staging, 1:1 Fast-Paths & Unit Tests (`TC_DRM_18`..`22`) + `/verify-pr` | senior-developer, tech-lead | ✅ Hoàn thành | `steps/STEP-02-implement-and-tests.md` | 2026-11-19 |
| 3 | Deploy lên `192.168.21.59`, Đo Benchmark FPS Camera-On, E2E & Regression + Docs | qa-engineer, devops-engineer, qa-lead | ✅ Hoàn thành | `steps/STEP-03-deploy-e2e-and-regression.md` | 2026-11-19 |

## Kết quả KPI thực chứng cuối cùng (`192.168.21.59`, 2026-11-19)
- **Deploy & Bảo toàn hệ thống:** `IPGS.RemoteControl.ArmDrmAgent.dll` MD5 `f5961a7d6436729e338ccef446a71a4f` → `b863a0d29bf534d97a141b69e679e0f8`; giữ nguyên `agent-tls.pfx` & `appsettings.json` (`TargetFps=30, JpegQuality=70, CpuAdaptive=false`); `ipgs-remote-agent` `active` (PID `725`), `ilocker-fb` `active` (PID `537`).
- **Hiệu năng Stream thực tế:**
  - **Idle Home (`12.01 s`):** **`14.57 FPS`** client (`175` frames, `68.8 KB/frame`, `RTT = 3.8 ms`), **`14.7 fps`** board `Perf`.
  - **Camera-On (`Plane 74 NV12` + `Plane 59 AR24`):** **`6.88 FPS`** client / **`7.1 fps`** board `Perf` (phiên sạch `12.07 s`; `6.15 FPS` / `6.5 fps` khi kèm SSH DRM probe `12.03 s`) — cải thiện **~5.7×–5.9×** so với `1.2 fps` baseline (chênh nhẹ so với kỳ vọng `≥ 8 FPS` do tải nền `ILocker.App ~54.5%` CPU + `rkipc ~27.3%` CPU + scalar `NV12->BGRA` + `SkiaSharp EncodeJpeg(70)`). Hình ảnh BT.601 + UI overlay chính xác (`camera-opt-verify.jpg`).
- **Tài nguyên & Kiểm thử:** `fd_count` `144 -> 144`, `dmabuf = 0`, `VmRSS` `79800 -> 60856 kB`, `0` lỗi `journalctl`; `ArmDrmE2ETests` **9/9 PASS**; `C14-ArmDrm` **22/22 PASS**; `Status!=KnownDefect` (offline) **893/929 PASS (36 Skipped, 0 Failed)**; `Release` build **0 Warning(s), 0 Error(s)**; **QA Lead ký `APPROVED — 0 P0/P1`**.

## Lịch sử cập nhật
| Ngày | Cập nhật | Agent |
|---|---|---|
| 2026-11-19 | Khởi tạo plan `PLAN-arm64-drm-camera-fps-opt-2026-11-19` và hoàn thành Bước 1 (thiết kế chi tiết Cached DMA-BUF Staging, 1:1 Pairwise `NV12`/`NV21`, 1:1 `ulong` `AR24`/`XR24`, đánh giá INCLUDE/DEFER pipeline, đặc tả `TC_DRM_18`..`22`) | task-planner, tech-lead |
| 2026-11-19 | Hoàn thành Bước 2: Senior Dev triển khai `DrmPixelConverter.cs`, `DrmScreenCapturer.cs`, `TC_DRM_18`..`22`; Tech Lead (L3) thẩm định độc lập (0 defect, `C14-ArmDrm` 22/22 PASS, `Status!=KnownDefect` 893/893 PASS, `linux-arm64` publish OK) và ký `APPROVED` | senior-developer, tech-lead |
| 2026-11-19 | Hoàn thành Bước 3: Deploy lên `192.168.21.59`, verify Camera-On **`6.88 FPS`** client / **`7.1 fps`** board (**~5.7×–5.9×** vs `1.2 fps`), `0` FD/DMABUF leak, `ArmDrmE2ETests` **9/9**, `C14-ArmDrm` **22/22**, `Status!=KnownDefect` **893/929**; cập nhật `GOTCHAS.md` (`G048`), `CODE-GRAPH.md` (`v4.9`), `TEST-CATALOG.md`, xuất `.docx` & QA Lead (L3) ký **`APPROVED`** | qa-engineer, devops-engineer, qa-lead |
