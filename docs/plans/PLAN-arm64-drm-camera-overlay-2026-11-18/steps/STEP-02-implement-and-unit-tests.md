---
step: 02
title: Triển khai Interop, Multi-Plane YUV Compositor & Unit Tests (TC-DRM-12..16)
agent: senior-developer, tech-lead
status: done
started: 2026-11-18
completed: 2026-11-18
---

# STEP 02: Triển khai Interop, Multi-Plane YUV Compositor & Unit Tests (`TC-DRM-12`..`16`)

## 1. Mục tiêu
1. Hiện thực hóa đầy đủ thiết kế Step 01 trong `IPGS.RemoteControl.ArmDrmAgent`:
   - `Interop/LibDrmInterop.cs`
   - `Capture/DrmPixelConverter.cs`
   - `Capture/DrmScreenCapturer.cs`
2. Bổ sung 5 unit test cases (`TC-DRM-12`..`TC-DRM-16`) vào `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs`.
3. Chạy build, toàn bộ unit tests, `dotnet publish -c Release -r linux-arm64 --self-contained true`, và hoàn tất Tech Lead code review (`/verify-pr`).

## 2. Đầu việc chi tiết

### 2.1. Cập nhật `Interop/LibDrmInterop.cs`
- Bổ sung constants: `DRM_CLIENT_CAP_ATOMIC = 3`, `DRM_MODE_OBJECT_PLANE = 0xEEEEEEEE`, `DRM_FORMAT_NV12 = 0x3231564E`, `DRM_FORMAT_NV21 = 0x3132564E`.
- Bổ sung structs `aarch64` LP64: `DrmModeObjProps` (`24` bytes), `DrmModePropRes` (`88` bytes), `DrmModePropEnum` (`40` bytes).
- Bổ sung P/Invoke `libdrm.so.2`: `DrmModeObjectGetProperties`, `DrmModeFreeObjectProperties`, `DrmModeGetProperty`, `DrmModeFreeProperty`.

### 2.2. Nâng cấp `Capture/DrmPixelConverter.cs`
- Bổ sung enums `DrmBlendMode` (`PreMultiplied = 0`, `Coverage = 1`, `None = 2`), `DrmYuvColorEncoding` (`Bt601 = 0`, `Bt709 = 1`), `DrmYuvColorRange` (`Limited = 0`, `Full = 1`).
- Giữ nguyên API fast-path `ConvertToBgra8888(...)` cũ cho RGB không scale (`TC-DRM-01`, `TC-DRM-02`).
- Bổ sung `ClearToOpaqueBlack`, `ConvertNv12ToBgra8888` / `CompositePlaneToBgra8888`:
  - Hỗ trợ `NV12`/`NV21` cả 1-buffer contiguous và 2-plane tách biệt có padding/offset bằng **integer fixed-point** (`× 1024 >> 10`) cho BT.601 (Limited/Full) và BT.709 (Limited/Full).
  - Hỗ trợ crop `SRC_X/Y/W/H` (16.16 fixed-point) + scale về `CRTC_X/Y/W/H` + clipping an toàn trong `[0..screenW, 0..screenH)` dùng `stackalloc` `xMap` (0 phép chia trong pixel loop, 0 heap allocation — G009).
  - Hỗ trợ blending `AR24`/`AB24` (và `planeAlpha < 65535` cho mọi format) theo `Pre-multiplied` (`0`), `Coverage` (`1`), `None` (`2`) dùng `Div255` integer với nhánh tối ưu `a == 255` (copy trực tiếp) và `a == 0` (bỏ qua).

### 2.3. Nâng cấp `Capture/DrmScreenCapturer.cs`
- Trong `Initialize()` / `TryBindActiveOutput`: bật `DRM_CLIENT_CAP_UNIVERSAL_PLANES=2` và `DRM_CLIENT_CAP_ATOMIC=3`; cache danh sách `_planeIds` và map `propId → (PropKind, enumValues)` 1 lần duy nhất (`DrmModeFreeProperty` / `DrmModeFreeObjectProperties` luôn trong `finally`).
- Trong `Capture()`:
  - Thu thập toàn bộ active planes thuộc `_crtcId` (`FB_ID != 0`), sắp xếp tăng dần theo `(Zpos, PlaneId)` không cấp phát heap.
  - Giữ **Fast Path** (~2.74 ms/frame) khi chỉ có 1 plane RGB full-screen không crop/scale và `planeAlpha == 65535`.
  - Khi nhiều plane / scaled / cropped / `NV12` / `NV21`: xóa `_pixelBuffer` về `(0, 0, 0, 255)`, duyệt từng plane từ dưới lên trên; hỗ trợ cả `Handles[0] == Handles[1]` (1 GEM buffer) và `Handles[0] != Handles[1]` (2 GEM buffers) với `mmap`, `DMA_BUF_IOCTL_SYNC`, `munmap`, `close`, `DrmCloseBufferHandle`, `DrmModeFreeFB2` đầy đủ trong `finally` (0 leak — G003).

### 2.4. Unit Tests (`ArmDrmAgentTests.cs`) & Verification
- Thêm `TC_DRM_12`..`TC_DRM_16` vào `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs`.
- Chạy `dotnet build IPGS.RemoteControl.sln`, `dotnet test` (`C14-ArmDrm` và toàn bộ `Status!=KnownDefect`), `dotnet publish` (`linux-arm64 --self-contained true`).
- Kiểm tra không có bất kỳ thay đổi nào trong `IPGS.RemoteControl.WinAgent/` và `IPGS.RemoteControl.ZcuAgent/`.
- Tech Lead thực hiện code review độc lập & `/verify-pr`.

## 3. Tiêu chí hoàn thành
- Tất cả test cũ + `TC-DRM-12`..`16` PASS 100%, 0 error build, publish `linux-arm64` thành công.
- `WinAgent` & `ZcuAgent` hoàn toàn không bị sửa đổi.
- Tech Lead ký `APPROVED`.

## 4. Handoff Log

**Thực hiện bởi:** Senior Developer (L4) | **Code Review & Phê duyệt bởi:** Tech Lead (L3) | **Ngày:** 2026-11-18  
**Trạng thái:** ✅ **APPROVED**

### 4.1. Files đã triển khai & kiểm tra
- `IPGS.RemoteControl.ArmDrmAgent/Interop/LibDrmInterop.cs`: Bổ sung `DRM_CLIENT_CAP_ATOMIC = 3`, `DRM_MODE_OBJECT_PLANE = 0xEEEEEEEE`, `DRM_FORMAT_NV12`, `DRM_FORMAT_NV21`, structs `DrmModeObjProps` (`24B`), `DrmModePropRes` (`88B`), `DrmModePropEnum` (`40B`), và P/Invoke `drmModeObjectGetProperties` / `drmModeFreeObjectProperties` / `drmModeGetProperty` / `drmModeFreeProperty`.
- `IPGS.RemoteControl.ArmDrmAgent/Capture/DrmPixelConverter.cs`: Bổ sung `DrmBlendMode`, `DrmYuvColorEncoding`, `DrmYuvColorRange`, `ClearToOpaqueBlack`, `ConvertNv12ToBgra8888`, `CompositePlaneToBgra8888` (YUV fixed-point BT.601/BT.709 Limited/Full, crop 16.16 + scale + safe clipping, blending `PreMultiplied`/`Coverage`/`None` với `planeAlpha` và fast-branch `a == 0` / `a == 255`).
- `IPGS.RemoteControl.ArmDrmAgent/Capture/DrmScreenCapturer.cs`: Bật `DRM_CLIENT_CAP_ATOMIC`, cache metadata thuộc tính plane 1 lần ở `Initialize()`, thu thập và sắp xếp active planes theo `(Zpos, PlaneId)`, giữ Fast Path 1 plane RGB full-screen (`ShouldUseSinglePlaneFastPath`), và xử lý multi-plane / scaled / `NV12` / `NV21` (cả 1 GEM handle lẫn 2 GEM handles) với cleanup đầy đủ trong `try/finally` (0 leak FD/GEM — G003).
- `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs`: Bổ sung `TC_DRM_12`..`TC_DRM_17` trong cụm `C14-ArmDrm`.

### 4.2. Các điểm hardening đã phát hiện & sửa trong quá trình Tech Lead Review
1. `DrmPixelConverter.cs`: Ngăn tràn số `int` ở phép tính `minSrcRow`, `dstRowBytes` (`ConvertToBgra8888`) và `minSrcRow`, `minChromaRow`, `chromaH` (`CompositePlaneToBgra8888`) khi nhận `width`/`fbWidth`/`fbHeight` cực lớn; chuyển phép trừ `dx - crtcX`, `dy - crtcY` sang `long` trước khi nhân `srcW16`/`srcH16`.
2. `DrmScreenCapturer.cs`:
   - Siết điều kiện `anyAtomicPropsRead` trong `TryCollectActivePlanes` — chỉ xác nhận driver hỗ trợ atomic plane properties khi thấy đủ `FB_ID` và `CRTC_ID` trên ít nhất 1 plane, đảm bảo fallback sạch về `CaptureSingleFramebufferLegacy()` trên kernel cũ.
   - Bổ sung kiểm tra `offset < 0` ngay đầu `ReadPrimeFramebuffer` trước khi gọi `DrmPrimeHandleToFD`/`Mmap`.
   - Loại bỏ boxing `(TEnum)(object)` trong `ResolveEnum` bằng `Unsafe.As<int, TEnum>` (0 allocation trong vòng capture).
   - Dùng `((long)fbH + 1) / 2` khi tính `chromaH` trong `CompositeFb2Plane`.
3. `ArmDrmAgentTests.cs`: Bổ sung `TC_DRM_17_PixelConverter_BoundsChecks_OddDimensions_AndOutOfRangeSrcClamping` kiểm chứng chặn buffer thiếu byte, pitch/offset sai, width tràn `int`, ảnh lẻ `5x3` BT.709 Full, clamp `SRC_*` vượt biên và `CRTC_*` ngoài màn hình.

### 4.3. Kết quả kiểm tra (sau chỉnh sửa cuối cùng)
- **Build:** `dotnet build IPGS.RemoteControl.sln -v minimal` → **0 Error(s)** (2 cảnh báo `SYSLIB0057` có sẵn ở `TlsCertificateProvider.cs` trên `net9.0` test project; `ArmDrmAgent` 0 warning).
- **Publish ARM64:** `dotnet publish IPGS.RemoteControl.ArmDrmAgent\IPGS.RemoteControl.ArmDrmAgent.csproj -c Release -r linux-arm64 --self-contained true -v minimal` → **Thành công**.
- **Unit Test cụm `C14-ArmDrm`:** `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Cluster=C14-ArmDrm"` → **17/17 Passed** (0 Failed, 0 Skipped, 630 ms).
- **Regression toàn bộ suite:** `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"` → **852 Passed, 0 Failed, 36 Skipped** (36 test E2E thiết bị thật cần `RC_E2E_TARGETS`, Total 888, 11 s).
- **Cô lập:** Không có bất kỳ thay đổi mã nguồn nào trong `IPGS.RemoteControl.WinAgent/` và `IPGS.RemoteControl.ZcuAgent/`.

### 4.4. Bàn giao cho Step 03 (`qa-engineer`, `devops-engineer`, `qa-lead`)
- Deploy bản publish `IPGS.RemoteControl.ArmDrmAgent` (`bin/Release/net8.0/linux-arm64/publish/`) lên `192.168.21.59` mà không làm gián đoạn `ilocker-fb.service`, giữ nguyên `appsettings.json` & `agent-tls.pfx`.
- Chạy `ArmDrmE2ETests` (`E2E01`..`09`), kiểm chứng thực tế kịch bản 2 DRM planes (`NV12` `zpos=0` + `AR24` UI `alpha=0` `zpos=1`), theo dõi `/proc/<pid>/fd` (0 FD/DMA-BUF leak) và `VmRSS`, cập nhật `code-graph/CODE-GRAPH.md` (R3).
