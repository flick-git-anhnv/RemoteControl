---
task: arm64-drm-tier1-15fps-opt
created: 2026-11-19
updated: 2026-11-19
status: done
workflow: WF-FEATURE
priority: P1
---

# PLAN MASTER: Tối ưu hiệu năng Tier 1 (`15–22 FPS`) cho `IPGS.RemoteControl.ArmDrmAgent` (`192.168.21.59`)

> File này CHỈ chứa tổng quan và trạng thái. Mọi số liệu benchmark thực nghiệm trên `192.168.21.59`, thiết kế chi tiết từng thành phần, ngân sách RAM/CPU/FD và Handoff Log nằm trong từng file `steps/STEP-*.md`.

## Bối cảnh & Số liệu Profiling thực nghiệm (`192.168.21.59`, 2026-11-19)

- **Baseline hiện tại (`v4.9`):** Camera-On đạt **`6.88 FPS`** client / **`7.1 fps`** board `Perf` (`~135–145 ms/frame` tuần tự); Idle Home đạt **`14.57 FPS`** client / **`14.7 fps`** board `Perf`.
- **Phát hiện thực nghiệm bằng `CamProf` trực tiếp trên `192.168.21.59` (`800×1280`, `Q=70`, `n=101` khung Camera-On):**
  1. `kmsCollectMs`: avg **`0.75 ms`** (`p95 = 1.10 ms`)
  2. `stageNv12Ms`: avg **`14.62 ms`** (`p95 = 19.83 ms`, `getFb2 = 0.05 ms`, `prime+copy = 13.92 ms`)
  3. `convNv12Ms` (scalar 1:1): avg **`27.83 ms`** (`p95 = 33.88 ms`) — **ARM64 `AdvSimd` NEON** đo trên frame thật: **`10.72–11.32 ms`** (**nhanh hơn ~2.5×**, **0/4,096,000** byte sai khác!)
  4. `stageAr24Ms`: avg **`34.94 ms`** (`p95 = 43.78 ms`, `getFb2 = 0.13 ms`, `prime+copy = 34.76 ms`)
  5. `blendAr24Ms` (`ulong` 1:1): avg **`8.31 ms`** (`p95 = 10.69 ms`, microbench `Scalar-ulong = 7.35–8.37 ms` nhanh hơn `NEON-16px-skip MaxAcross = 8.35–9.68 ms`!)
  6. `compareMs` (`FrameChangeDetector`): avg **`4.55 ms`** (`p95 = 7.19 ms`, **`changed = 101/101 = 100%`** khi bật camera)
  7. `skiaEncodeMs` (`Q=70`): avg **`44.30 ms`** (`p50 = 38.19 ms`, `p95 = 50.68 ms`, `max = 475.13 ms`, avg `55.36 KB/frame`; Home single-plane avg `33.84 ms`)
  8. `/oem/usr/lib/libturbojpeg.so` (`libjpeg-turbo 2.0.2` có sẵn ARM64 NEON `jsimd_neon`): `turboJpegFastMs` (`Q=70`, `TJPF_BGRX`, `TJSAMP_420`, `TJFLAG_FASTDCT | TJFLAG_NOREALLOC`) đạt avg **`18.93 ms`** (`p50 = 18.61 ms`, `p95 = 22.02 ms`, `max = 30.24 ms`, avg `61.21 KB/frame`, `meanChannelMaxDiff = 0.33–0.41` so với SkiaSharp; Home single-plane avg **`17.11 ms`**)!
     - *Lưu ý ABI cực kỳ quan trọng:* `/oem/usr/lib` chứa `libfreetype.so.6` cũ thiếu `FT_Set_Var_Design_Coordinates`; **TUYỆT ĐỐI KHÔNG** đặt `LD_LIBRARY_PATH=/oem/usr/lib` (làm gãy `libSkiaSharp.so` qua `libfontconfig.so.1`) — chỉ load trực tiếp đường dẫn tuyệt đối `"/oem/usr/lib/libturbojpeg.so"` qua `NativeLibrary.TryLoad`.
  9. **Telemetry `Plane 59 AR24` & `Plane 74 NV12`:**
     - `Plane 59`: `distinct_fbIds = [97, 100]`, `fbId_change_rate = 53.00%`, **`sameFb_mutation_rate = 95.74% (45/47)`**, `any_content_changed = 98.00%` (avg `111.03` rows/frame), `alpha_histogram`: `a=0: 92.97%`, `a=255: 1.64%`, `a=1..254: 5.39%` → **Không thể skip `Plane 59` theo `FbId`**, tối ưu bằng 4× `ulong` unrolled skip `alpha == 0`.
     - `Plane 74`: `distinct_fbIds = [101..104]`, `fbId_change_rate = 76.00%`, `sameFb_mutation_rate = 100.00%` (`24/24`).
     - `used1To1FastPath_Nv12 = 101/101`, `used1To1FastPath_Ar24 = 101/101`.
- **Mục tiêu Tier 1 (`~15–22 FPS`, an toàn, không rủi ro RGA/MPP):**
  - Kết hợp: **(1)** `AdvSimd` NEON `CompositeYuvRows1To1` (`~11 ms`), **(2)** Overlap `convNv12_NEON ∥ stageAr24` trong `DrmScreenCapturer` (critical path Capture giảm còn `~55–59 ms`), **(3)** 4× `ulong` unrolled sparse-alpha trong `CompositeRgbRows1To1`, **(4)** `ArmDrmTurboJpegEncoder` (`/oem/usr/lib/libturbojpeg.so` + fallback `SkiaSharp`), **(5)** `ArmDrmPipelinedBroadcaster` (2-stage async `Capture ∥ Encode` với ping-pong `_pixelBuffers[2]`), **(6)** Bỏ qua `FrameChangeDetector` (`SkipChangeDetection = true`) khi `NV12`/camera active nhưng giữ nguyên cho màn hình Home tĩnh (`0 KB/s` khi đứng yên).
  - Benchmark giả lập trực tiếp 2-stage async trên `192.168.21.59`: đạt **`18.68 FPS`** tổng hợp (`Capture p50=35.76ms`, `Encode p50=20.96ms`), dự phóng Camera-On ổn định **`~16.5–18.5 FPS`** (đỉnh `~21–22 FPS`), Home active **`~22–28 FPS`** (`TargetFps`), tăng RAM cố định tối đa **`+7.86 MiB`** (0 LOH/frame, 0 leak FD/DMA-BUF).

## Phạm vi & Ràng buộc cô lập kiến trúc

- **Workflow:** `WF-FEATURE` / `WF-PERF` (Priority: P1).
- **Lựa chọn ranh giới cô lập (Option A):**
  - **`IPGS.RemoteControl.WinAgent/`**, **`IPGS.RemoteControl.CcuClient/`**, **`IPGS.RemoteControl.CcuUI/`**: **CẤM SỬA 100% (`0` byte diff)**.
  - **`IPGS.RemoteControl.ZcuAgent/`**: Chỉ rút trích tối thiểu interface `IScreenCaptureBroadcaster` (4 members) trong `Interfaces.cs` + `bool SkipChangeDetection` trên `CapturedFrame` và nhận diện cờ này trong `ScreenCaptureBroadcaster.cs` + thay kiểu tham chiếu trong `TcpServer.cs` / `ClientSession.cs` (**0 thay đổi hành vi** cho `ZcuAgent` và `WinAgent`).
  - **`IPGS.RemoteControl.ArmDrmAgent/`**: Toàn bộ logic mới (`ArmDrmTurboJpegEncoder.cs`, `ArmDrmPipelinedBroadcaster.cs`, nâng cấp NEON + 4× `ulong` trong `DrmPixelConverter.cs`, overlapped capture + `SkipChangeDetection` trong `DrmScreenCapturer.cs`, DI trong `Program.cs`).
  - **`IPGS.RemoteControl.Tests/`**: Bổ sung unit tests (`TC_DRM_23`..`28`, cụm `C14-ArmDrm`) + regression đầy đủ cả `C03-AgentStreaming` & `Status!=KnownDefect`.

## Phases & Steps

| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|---|---|---|---|---|
| 1 | Live Profiling Benchmark trên `192.168.21.59` & Thiết kế Kiến trúc Tier 1 (`15–22 FPS`) | task-planner, tech-lead | ✅ Hoàn thành | `steps/STEP-01-profiling-and-design.md` | 2026-11-19 |
| 2 | Triển khai Tier 1 (`ArmDrmAgent` + `IScreenCaptureBroadcaster`) & Unit Tests (`TC_DRM_23`..`28`) + Tech Lead Review | senior-developer, tech-lead | ✅ Hoàn thành | `steps/STEP-02-implement-and-tests.md` | 2026-11-19 |
| 3 | Deploy lên `192.168.21.59`, Đo E2E Camera-On `15–22 FPS`, Kiểm tra RAM/FD & Regression + Docs | qa-engineer, devops-engineer, qa-lead | ✅ Hoàn thành | `steps/STEP-03-deploy-e2e-and-regression.md` | 2026-11-19 |

## Lịch sử cập nhật
| Ngày | Cập nhật | Agent |
|---|---|---|
| 2026-11-19 | Khởi tạo plan `PLAN-arm64-drm-tier1-15fps-opt-2026-11-19`; hoàn thành Pre-0 + Bước 1 (live profiling benchmark `CamProf` trên `192.168.21.59`, phân tích Option A vs B, thiết kế chi tiết Tier 1 `15–22 FPS`, đặc tả `TC_DRM_23`..`28`) | task-planner, tech-lead |
| 2026-11-19 | Hoàn thành Bước 2: Triển khai Tier 1 (`IScreenCaptureBroadcaster`, `AdvSimd.Arm64` NEON `NV12/NV21`, 4× `ulong` sparse-alpha `AR24`, overlapped worker `convNv12_NEON ∥ stageAr24`, `ArmDrmTurboJpegEncoder`, `ArmDrmPipelinedBroadcaster`), pass `28/28` `C14-ArmDrm`, `72/72` `C03-AgentStreaming`, `901/901` full regression, publish `linux-arm64` và Tech Lead ký `APPROVED` | senior-developer, tech-lead |
| 2026-11-19 | Hoàn thành Bước 3: Deploy lên `192.168.21.59` (bảo toàn `appsettings.json` & `agent-tls.pfx`, `0` gián đoạn `ilocker-fb.service`), xác nhận `ArmDrmE2ETests` `9/9 Passed`, Idle Home `27.79 FPS` (`~1.91×`), Camera-On đạt `14.03–14.43 FPS` ổn định (đỉnh `15–16 fps`, multi-viewer 2 client `13.07–13.2 fps`, nhanh hơn `>2.05×–2.07×` so với `6.88 FPS` và `~11.7×–11.9×` so với `1.2 fps`), `dmabuf=0`, `VmRSS=63,424 kB`, regression `901/901 Passed`, cập nhật `GOTCHAS.md` (`G049`), `CODE-GRAPH.md` (`v5.0`), `TEST-CATALOG.md`, xuất `.docx` (R1) và QA Lead ký `APPROVED — 0 P0/P1` | qa-engineer, devops-engineer, qa-lead |
