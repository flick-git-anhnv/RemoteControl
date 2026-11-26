---
step: 02
title: Triển khai Cached DMA-BUF Staging, 1:1 Fast-Paths & Unit Tests (TC_DRM_18..22)
agent: senior-developer, tech-lead
status: done
started: 2026-11-19
completed: 2026-11-19
---

# STEP 02: Triển khai Cached DMA-BUF Staging, 1:1 Fast-Paths & Unit Tests (`TC_DRM_18`..`22`)

## 1. Mục tiêu
1. Hiện thực hóa đầy đủ thiết kế Step 01 trong `IPGS.RemoteControl.ArmDrmAgent/`:
   - `Capture/DrmPixelConverter.cs`
   - `Capture/DrmScreenCapturer.cs`
2. Bổ sung 5 unit test cases (`TC_DRM_18`..`TC_DRM_22`) vào `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs` (`[Trait("Cluster", "C14-ArmDrm")]`) theo **Rule R16**.
3. Chạy build toàn solution, test cụm `C14-ArmDrm`, full regression `Status!=KnownDefect`, publish `linux-arm64 --self-contained true`, xác nhận cô lập 0 diff ngoài `ArmDrmAgent` & `Tests`, và hoàn tất Tech Lead review (`/verify-pr`).

## 2. Đầu việc chi tiết

### 2.1. Nâng cấp `IPGS.RemoteControl.ArmDrmAgent/Capture/DrmPixelConverter.cs`
- Bổ sung `TryComputeDestinationClipAndSourceRowRange`, `CopyMappedRowsToStaging`, `ScalePlaneAlpha`, `CoversScreenOpaquely`, `GetYuvCoefficients`.
- Tách `CompositePlaneToBgra8888Core(..., bool allowFastPath = true)` giữ nguyên API công khai `CompositePlaneToBgra8888` (`allowFastPath: true`).
- Khi `isUnscaled1To1 && plA == 255`: bỏ qua cấp phát/tính `xMap`, rẽ nhánh `CompositeYuvRows1To1` (pairwise 2 pixel ngang, xử lý sạch pixel lẻ đầu/cuối, bit-for-bit identical với `CompositeYuvRows`) và `CompositeRgbRows1To1` (`AR24` `PreMultiplied`/`Coverage` dùng `ulong` mask `0xFF000000_FF000000UL` với `Unsafe.ReadUnaligned`/`WriteUnaligned`; `XR24` & `AR24 None` dùng `| AlphaMask2`).

### 2.2. Nâng cấp `IPGS.RemoteControl.ArmDrmAgent/Capture/DrmScreenCapturer.cs`
- Bổ sung `_stagingBuffer0`, `_stagingBuffer1` tái sử dụng (giải phóng trong `Dispose()`).
- Hợp nhất logic `DrmPrimeHandleToFD` → `Mmap` → `DMA_BUF_IOCTL_SYNC` → `CopyMappedRowsToStaging` → `finally` đóng ngay tài nguyên kernel trước khi compositing trên cached buffer (hỗ trợ cả RGB, 1-GEM YUV `h0 == h1`, 2-GEM YUV `h0 != h1`, và `ReadPrimeFramebuffer` cho `AB24`/`XB24`/`RG16` trong khi giữ 1-pass `Buffer.MemoryCopy` cho `AR24`/`XR24`).
- Áp dụng hoãn `ClearToOpaqueBlack` trong `CaptureMultiPlane` / `CaptureSinglePlane` nếu plane đầu tiên phủ kín đục toàn màn hình (`CoversScreenOpaquely`) và staging+composite thành công (bảo đảm invariant pixel buffer luôn khởi tạo sạch trước khi trả `CapturedFrame`).

### 2.3. Unit Tests (`ArmDrmAgentTests.cs`) & Verification
- Kiểm tra lại `TC_DRM_01`..`17`, bổ sung `TC_DRM_18`..`22` kiểm chứng bit-for-bit parity 1:1 `NV12`/`NV21`, bit-for-bit parity 1:1 `AR24`/`XR24` `ulong`, staging bounds/padding/crop/reuse, clipping & `CoversScreenOpaquely`, và mô phỏng full frame `800×1280` 2 planes.
- Chạy `/verify-pr` và kiểm tra độc lập bởi Tech Lead (L3).

## 3. Tiêu chí hoàn thành
- Build solution 0 error, `C14-ArmDrm` **22/22 Passed**, `Status!=KnownDefect` 0 failed, `dotnet publish -r linux-arm64 --self-contained true` thành công.
- `git diff` xác nhận **0 thay đổi** trong `WinAgent/`, `ZcuAgent/`, `CcuClient/`.
- Tech Lead ký `APPROVED`.

## 4. Handoff Log

**Thực hiện bởi:** Senior Developer (L4) & Tech Lead (L3) | **Ngày:** 2026-11-19 | **Trạng thái:** ✅ Hoàn thành — Tech Lead ký **`APPROVED`**

### 4.1. Thay đổi mã nguồn (cô lập 100% trong `ArmDrmAgent/` & `Tests/`)
1. `IPGS.RemoteControl.ArmDrmAgent/Capture/DrmPixelConverter.cs`:
   - Bổ sung `ScalePlaneAlpha`, `CoversScreenOpaquely`, `TryComputeDestinationClipAndSourceRowRange`, `CopyMappedRowsToStaging`, `ComputeSourceY`, `GetYuvCoefficients`, `ConvertYuvSinglePixel`.
   - Tách `CompositePlaneToBgra8888Core(..., bool allowFastPath = true)` (cả 2 overload `ReadOnlySpan<byte>` và `byte*`), giữ nguyên chữ ký công khai `CompositePlaneToBgra8888` (`allowFastPath: true`).
   - Triển khai `CompositeYuvRows1To1` (pairwise 2 pixel ngang `NV12`/`NV21`, căn lề lẻ đầu/cuối, không cấp phát `xMap`, dùng chung `GetYuvCoefficients`) và `CompositeRgbRows1To1` (`AR24`/`XR24` trên little-endian dùng `Unsafe.ReadUnaligned<ulong>`/`WriteUnaligned` + `AlphaMask2 = 0xFF000000_FF000000UL`, fallback `BlendAlphaPixel` khi bán trong suốt).
2. `IPGS.RemoteControl.ArmDrmAgent/Capture/DrmScreenCapturer.cs`:
   - Bổ sung `_stagingBuffer0`, `_stagingBuffer1` tái sử dụng và reset cùng `_pixelBuffer` trong `Dispose()`.
   - Bổ sung `StagedPlaneParams`, `TryStagePlane`, `TryStageFb2Plane`, `TryStageLegacyFbPlane`, `TryStageRgbPlane`, `TryInitStagedPlaneParams`, `CompositeStagedPlane`, `TryStageGemRegion`, `TryStageSingleGemYuv`, `RenderSingleStagedPlane`.
   - Đóng toàn bộ `primeFd`, `munmap`, `CloseFb2Handles` / `DrmCloseBufferHandle`, `DrmModeFreeFB2` / `DrmModeFreeFB` trước khi chạy `CompositeStagedPlane` trên cached buffers; chỉ giữ tối đa 1 `primeFd` mở tại một thời điểm (kể cả dual-GEM YUV).
   - Áp dụng hoãn `ClearToOpaqueBlack` trong `CaptureSinglePlane` / `CaptureMultiPlane` khi plane vẽ đầu tiên `CoversScreenOpaquely(...)`, đồng thời bảo đảm `_pixelBuffer` luôn được clear nếu staging/compositing lỗi hoặc tất cả plane bị skip.
   - Cập nhật `ReadPrimeFramebuffer`: giữ 1-pass `Buffer.MemoryCopy` cho `AR24`/`XR24`, stage qua `TryStageGemRegion` + `_stagingBuffer0` cho `AB24`/`XB24`/`RG16`.
3. `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs`:
   - Giữ nguyên `TC_DRM_01`..`17`, bổ sung `TC_DRM_18`..`22` (`[Trait("Cluster", "C14-ArmDrm")]`) kiểm thử bit-for-bit parity `NV12`/`NV21`, `AR24`/`XR24` `ulong`, staging padding/bounds/reuse/vertical crop (`minSy > 0` với cả `crtcY < 0` và `SRC_Y16 > 0`), clipping & `CoversScreenOpaquely`, và khung `800×1280` 2 planes `NV12 + AR24`.

### 4.2. Kết quả Verification độc lập của Tech Lead (L3) (Step 2b — Two-Eyes Principle)

- **Verdict:** **`APPROVED`** (0 lỗi blocking).
- **Kiểm tra cô lập dự án:** Quét timestamp toàn bộ thư mục mã nguồn (loại trừ `bin/`/`obj/`) xác nhận sau mốc bắt đầu plan (`2026-11-19 09:36`) chỉ có 3 file code được chỉnh sửa: `DrmPixelConverter.cs` (`09:39:31`), `DrmScreenCapturer.cs` (`09:40:36`), `ArmDrmAgentTests.cs` (`09:41:24`). Không có bất kỳ chỉnh sửa nào trong `IPGS.RemoteControl.WinAgent/`, `IPGS.RemoteControl.ZcuAgent/` (`ScreenCaptureBroadcaster.cs` giữ nguyên `2026-11-11`, `JpegEncoder.cs` giữ nguyên `2026-11-03`), hoặc `IPGS.RemoteControl.CcuClient/`.
- **Kiểm tra dọn dẹp DMA-BUF / FD / GEM Handle (`G003`, `G045`):**
  - `TryStagePlane`, `TryStageFb2Plane`, `TryStageLegacyFbPlane`, `CaptureSinglePlane`: luôn bọc `DrmModeFreeFB2` / `DrmModeFreeFB` (outer `finally`) và `CloseFb2Handles` (khử trùng lặp `Handles[0..3]` trước khi gọi `DrmCloseBufferHandle`) / `DrmCloseBufferHandle` (inner `finally`), giải phóng triệt để trước khi chạy `CompositeStagedPlane` / `RenderSingleStagedPlane`.
  - `TryStageGemRegion`, `TryStageSingleGemYuv`, `ReadPrimeFramebuffer`: mọi nhánh đều mở `DrmPrimeHandleToFD(..., DRM_CLOEXEC)` → `Mmap` → `IoctlDmaBufSync(START|READ)` → `finally { SYNC_END }` → `finally { Munmap }` → `finally { Close(primeFd) }`. Tối đa **1 `primeFd`** mở tại một thời điểm (kể cả dual-GEM YUV `h0 != h1` khi stage tuần tự). Plane ẩn (`ScalePlaneAlpha == 0` hoặc offscreen) dừng ở `staged.IsSkipped = true`, không gọi `DrmPrimeHandleToFD`/`Mmap`.
- **Kiểm tra biên, tràn số nguyên & ngân sách RAM (`986 MiB`):**
  - `CopyMappedRowsToStaging`: dùng số học `long` kiểm tra `reqSrc = (long)srcOffset + (long)(fbHeight - 1) * srcPitch + minRowBytes`, từ chối con trỏ null, `srcMappedLen < reqSrc`, `srcPitch < minRowBytes`, `minSy`/`maxSy` ngoài `[0..fbHeight-1]`, kiểm tra `reqStageLong <= int.MaxValue`, `stagedLen <= srcMappedLen`. Reuse `_stagingBuffer0`/`_stagingBuffer1` (`+4.41 MiB` cố định cho `800×1280`, `0` LOH/frame), `Dispose()` giải phóng `_pixelBuffer`, `_stagingBuffer0`, `_stagingBuffer1` và gọi `JpegEncoder.TrimProcessMemory()`.
  - `CompositeYuvRows1To1` & `CompositeRgbRows1To1`: xử lý sạch `dstW == 1`, `dstW` lẻ, `srcStartX` lẻ, `dstX0` lẻ (`Unsafe.ReadUnaligned`/`WriteUnaligned` chỉ chạy trên managed cached arrays, không chạm mmap uncached), dùng chung `GetYuvCoefficients`, trùng khớp **bit-for-bit** với đường tổng quát trên mọi blend mode (`PreMultiplied`, `Coverage`, `None`, `XR24`).
  - Hoãn `ClearToOpaqueBlack` trong `RenderSingleStagedPlane` & `CaptureMultiPlane`: chứng minh bất biến `_pixelBuffer` luôn được clear trước hoặc bị ghi đè 100% bởi plane `CoversScreenOpaquely` (`plA == 255`); trường hợp plane 0 lỗi staging/compositing hoặc bị skip đều không bao giờ làm lộ pixel frame cũ.
- **Kiểm tra Unit Tests & Rule R16 (chạy lại độc lập bản `Release`):**
  1. `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` → **Build succeeded: 0 Warning(s), 0 Error(s)** (`4.90 s`).
  2. `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build -c Release --filter "Cluster=C14-ArmDrm" -v normal` → **22 Passed, 0 Failed** (`1.6861 s`, `TC_DRM_01`..`17` giữ nguyên độ chặt + `TC_DRM_18`..`22` pass 100%).
  3. `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build -c Release --filter "Status!=KnownDefect" -v minimal` → **893 Passed, 0 Failed, 36 Skipped** (Total `929`, `12 s`; `36` skipped thuộc 4 lớp E2E phần cứng `LubuntuE2ETests`, `UbuntuE2ETests`, `WindowsE2ETests`, `ArmDrmE2ETests`).
  4. `dotnet publish IPGS.RemoteControl.ArmDrmAgent\IPGS.RemoteControl.ArmDrmAgent.csproj -c Release -r linux-arm64 --self-contained true -v minimal` → **0 Errors** (`218` files tại `E:\Kztech\RemoteControl\IPGS.RemoteControl.ArmDrmAgent\bin\Release\net8.0\linux-arm64\publish\`).

### 4.3. Handoff Payload cho Step 3 (`qa-engineer`, `devops-engineer`, `qa-lead`)

1. **Artifact Publish Linux ARM64 sẵn sàng deploy:**
   - Thư mục publish: `E:\Kztech\RemoteControl\IPGS.RemoteControl.ArmDrmAgent\bin\Release\net8.0\linux-arm64\publish\` (`218` files, `--self-contained true`, `InvariantGlobalization=true`, binary chính `IPGS.RemoteControl.ArmDrmAgent` `72,680` bytes + `IPGS.RemoteControl.ArmDrmAgent.dll` `214,016` bytes).
   - File nguồn đã sửa duy nhất cần đưa lên board qua bản build trên: `DrmPixelConverter.cs`, `DrmScreenCapturer.cs`.
2. **Ràng buộc an toàn khi deploy lên `192.168.21.59`:**
   - Kết nối SSH `root@192.168.21.59` qua `SshClientFactory` (đã fix PQ-KEX & PMTUD G047) hoặc quy trình deploy `/opt/ipgs-remote-agent` của dự án; **tuyệt đối bảo toàn** `/opt/ipgs-remote-agent/appsettings.json` (`TargetFps: 30`, `JpegQuality: 70`, `CpuAdaptive: false`) và chứng chỉ TLS (`agent-tls.pfx` — tránh G028 đổi fingerprint).
   - **KHÔNG** khởi động lại hoặc làm gián đoạn `ilocker-fb.service` (chỉ restart `ipgs-remote-agent.service` và xác nhận `ilocker-fb.service` giữ nguyên `active`).
3. **Danh sách hạng mục đo kiểm bắt buộc trên `192.168.21.59`:**
   - Chạy `ArmDrmE2ETests` (`E2E01`..`E2E09`) với `RC_E2E_TARGETS` trỏ `192.168.21.59` → **9/9 PASS**.
   - Bật màn hình camera trên `ILocker.App` (`FaceIdentityViewModel`: `Plane 74 NV12` `800×1280` `zpos=0` + `Plane 59 AR24` `800×1280` `zpos=1`) và đo FPS thực tế stream qua `RemoteControlClient` trong `15–30 s`: xác nhận đạt mục tiêu **≥ 8 FPS** (kỳ vọng `9–11 FPS`, so với baseline `1.2 fps`), giải mã JPEG xác nhận hình ảnh video camera + UI overlay sắc nét, đúng màu BT.601 Limited, không có pixel đen/rác hay xé hình, rồi thoát camera về màn hình chính.
   - Theo dõi `ls -l /proc/<pid>/fd | wc -l` và `dmabuf` trước/trong/sau stream camera (0 FD/DMA-BUF leak — G003), `VmRSS` trong `/proc/<pid>/status` (ổn định quanh mức tăng cố định `+4.41 MiB`, không phình theo thời gian — G002/G009), và kiểm tra `journalctl -u ipgs-remote-agent` không có exception/warning bất thường.
   - Chạy lại regression `Status!=KnownDefect`, cập nhật `code-graph/CODE-GRAPH.md` (R3), `docs/testing/TEST-CATALOG.md` (`C14-ArmDrm`: `22` unit tests), `PLAN-MASTER.md`, `STEP-03-deploy-e2e-and-regression.md`, và xuất `.docx` (R1).
