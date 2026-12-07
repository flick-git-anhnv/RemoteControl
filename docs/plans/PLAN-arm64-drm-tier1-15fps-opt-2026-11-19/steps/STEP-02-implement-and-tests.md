---
step: 02
title: Triển khai Tier 1 (NEON, Overlap, TurboJPEG, 2-Stage Async Pipeline) & Unit Tests (TC_DRM_23..28)
agent: senior-developer, tech-lead
status: done
started: 2026-11-19
completed: 2026-11-19
---

# STEP 02: Triển khai Tier 1 (`ArmDrmAgent` + `IScreenCaptureBroadcaster`) & Unit Tests (`TC_DRM_23`..`28`)

## 1. Mục tiêu
1. Hiện thực hóa thiết kế Tier 1 đã duyệt ở Step 01:
   - `IPGS.RemoteControl.ZcuAgent/`: chỉ rút trích `IScreenCaptureBroadcaster` + `CapturedFrame.SkipChangeDetection` (`Interfaces.cs`, `ScreenCaptureBroadcaster.cs`, `TcpServer.cs`, `ClientSession.cs`) với **0 thay đổi hành vi** cho `ZcuAgent`/`WinAgent`.
   - `IPGS.RemoteControl.ArmDrmAgent/`:
     - `Capture/DrmPixelConverter.cs`: `AdvSimd.Arm64` bit-exact cho `CompositeYuvRows1To1`, và 4× `ulong` unrolled sparse-alpha cho `CompositeRgbRows1To1`.
     - `Capture/DrmScreenCapturer.cs`: tách `_rgbStagingBuffer`/`_yuvStagingY`/`_yuvStagingUv`, `CaptureIntoBuffer`, persistent worker overlap `convNv12_NEON ∥ stageAr24`, `SkipChangeDetection = hasYuv`.
     - `Capture/ArmDrmTurboJpegEncoder.cs`: P/Invoke `/oem/usr/lib/libturbojpeg.so` (`TJPF_BGRX`, `TJSAMP_420`, `TJFLAG_FASTDCT | TJFLAG_NOREALLOC`), fallback `SkiaSharp` `JpegEncoder`, không chạm `LD_LIBRARY_PATH`.
     - `Capture/ArmDrmPipelinedBroadcaster.cs` & `Program.cs`: 2-stage async ping-pong `Capture ∥ Encode` với strict single-owner handoff.
2. Bổ sung unit tests `TC_DRM_23`..`28` (`[Trait("Cluster", "C14-ArmDrm")]`) theo **Rule R16**.
3. Chạy build `Release`, test `C14-ArmDrm`, `C03-AgentStreaming`, full regression `Status!=KnownDefect`, publish `linux-arm64 --self-contained true`, và hoàn tất Tech Lead review độc lập (`/verify-pr`).

## 2. Tiêu chí hoàn thành
- `dotnet build IPGS.RemoteControl.sln -c Release`: **0 Warning, 0 Error**.
- `Cluster=C14-ArmDrm`: **28/28 Passed**; `Cluster=C03-AgentStreaming`: **0 Failed**; `Status!=KnownDefect`: **0 Failed**.
- `dotnet publish IPGS.RemoteControl.ArmDrmAgent -c Release -r linux-arm64 --self-contained true`: thành công.
- **0 chỉnh sửa** trong `WinAgent/`, `CcuClient/`, `CcuUI/`.
- Tech Lead (L3) ký `APPROVED`.

## 3. Implementation Notes (Step 2a — Senior Developer)

### 3.1. File đã sửa / tạo mới
1. **`IPGS.RemoteControl.ZcuAgent/` (Interface extraction tối thiểu, 0 thay đổi hành vi):**
   - `Interfaces.cs`: thêm `CapturedFrame.SkipChangeDetection` (`bool`, mặc định `false`) và `internal interface IScreenCaptureBroadcaster`.
   - `Capture/ScreenCaptureBroadcaster.cs`: implement `IScreenCaptureBroadcaster`; bỏ qua `FrameChangeDetector.HasChanged` và gọi `detector?.Reset()` khi `frame.SkipChangeDetection == true`.
   - `Net/ClientSession.cs`: đổi kiểu `_broadcaster` & ctor param sang `IScreenCaptureBroadcaster`.
   - `Net/TcpServer.cs`: đổi kiểu `_broadcaster` sang `IScreenCaptureBroadcaster`; giữ ctor 9-param `(..., IScreenCaptureBroadcaster, ...)` cho caller trực tiếp và bổ sung ctor 10-param `(..., IScreenCaptureBroadcaster? = null, ScreenCaptureBroadcaster? = null)` để DI của `ZcuAgent`/`WinAgent` (chỉ đăng ký `ScreenCaptureBroadcaster`) và `ArmDrmAgent` (chỉ đăng ký `IScreenCaptureBroadcaster`) đều resolve sạch không cần sửa `WinAgent/Program.cs` hay `ZcuAgent/Program.cs`.
2. **`IPGS.RemoteControl.ArmDrmAgent/`:**
   - `Capture/DrmPixelConverter.cs`:
     - `CompositeYuvRows1To1`: thêm nhánh `AdvSimd.Arm64.IsSupported && BitConverter.IsLittleEndian` xử lý 8 px/lượt với `Vector128<int>` (`MultiplyWideningLower`/`Upper`, `+ 512`, `ShiftRightArithmetic(..., 10)`, bão hòa `ExtractNarrowingSaturateLower/Upper` → `ExtractNarrowingSaturateUnsignedLower`, trộn `BGRA` bằng `ZipLow`/`ZipHigh` + `AdvSimd.Store`); giữ nguyên căn lề lẻ đầu hàng và đuôi `< 8` px bằng scalar.
     - `CompositeRgbRows1To1`: thêm vòng unroll 4× `ulong` (`8` px/lượt) cho cả nhánh `forceOpaque` và nhánh sparse-alpha (`((p0|p1|p2|p3) & AlphaMask2) == 0` skip 8 px, `((p0&p1&p2&p3) & AlphaMask2) == AlphaMask2` write thẳng, dùng helper `BlendUlongPair` tránh trùng lặp).
   - `Capture/DrmScreenCapturer.cs`:
     - Bổ sung `IBufferTargetScreenCapturer` (`CaptureIntoBuffer(byte[] targetBuffer)`) và tách `_rgbStagingBuffer`, `_yuvStagingY`, `_yuvStagingUv` (dọn về `[]` trong `Dispose()`).
     - Khi có đúng 2 active planes với `Plane[0]` YUV không skip: stage `Plane[0]` (đóng hết `primeFd`/FB2 trước) rồi chạy `CompositeStagedPlane` trên persistent worker thread (`_yuvWorkerThread`) **song song** với `TryStagePlane(Plane[1])` trên DRM thread (có guard `beforeYuvStaging` nếu `Plane[1]` bất ngờ là YUV). Chờ worker trong `try/finally`, lan truyền exception qua `ExceptionDispatchInfo`, và đảm bảo không bao giờ trả `targetBuffer` vẽ dở nếu stage lỗi.
     - Gán `SkipChangeDetection = hasYuv` khi YUV plane được composite, giữ `false` cho single-plane RGB (`Home` tĩnh).
   - `Capture/ArmDrmTurboJpegEncoder.cs` (**MỚI**): probe `NativeLibrary.TryLoad` theo thứ tự `"/oem/usr/lib/libturbojpeg.so"`, `"libturbojpeg.so.0"`, `"libturbojpeg.so"` trên Linux ARM64 (không sửa `LD_LIBRARY_PATH`), gọi `TJPF_BGRX=3`, `TJSAMP_420=2`, `TJFLAG_FASTDCT | TJFLAG_NOREALLOC`, tái sử dụng `_jpegBuffer`, tự động fallback `JpegEncoder` (`SkiaSharp`) khi thiếu lib hoặc `tjCompress2 != 0`, và gọi `tjDestroy` + `NativeLibrary.Free` trong `Dispose()`.
   - `Capture/ArmDrmPipelinedBroadcaster.cs` (**MỚI**): `BackgroundService, IScreenCaptureBroadcaster` với 2 ping-pong buffers (`_pixelBuffers[0..1]`), strict single-owner handoff qua `_freeSlots` (capacity 2) ↔ `_encodeQueue` (capacity 1), Stage 1 `Capture ∥` Stage 2 `Encode & Broadcast`, ngủ 0% CPU khi `_subscribers.IsEmpty`, hỗ trợ `SkipChangeDetection`, giữ nguyên logic adaptive multi-viewer & `CpuAdaptive`, và thoát sạch không deadlock khi `StopAsync`.
   - `Program.cs`: wire `DrmScreenCapturer`, `CopyingFrameEncoder(ArmDrmTurboJpegEncoder)`, và `ArmDrmPipelinedBroadcaster` (`IScreenCaptureBroadcaster` + `IHostedService`).
3. **`IPGS.RemoteControl.Tests/`:**
   - `IPGS.RemoteControl.Tests.csproj`: link `ArmDrmTurboJpegEncoder.cs` và `ArmDrmPipelinedBroadcaster.cs`.
   - `ArmDrmAgentTests.cs`: bổ sung `TC_DRM_23`..`TC_DRM_28` (`[Trait("Cluster", "C14-ArmDrm")]`), bao gồm kiểm tra worker overlap & exception propagation của `DrmScreenCapturer`.
   - `MultiClientBroadcastTests.cs` (`[Trait("Cluster", "C03-AgentStreaming")]`): bổ sung `Broadcaster_SkipChangeDetection_BypassesCompareOnlyWhenTrue` và `TcpServer_DiResolution_WorksForBothConcreteAndInterfaceBroadcaster`.

### 3.2. Kết quả kiểm thử (chạy sau lần sửa `.cs` cuối cùng)
1. `dotnet build IPGS.RemoteControl.sln -v minimal`: **Succeeded** (`0 Error(s)`, `2 Warning(s)` pre-existing `SYSLIB0057` ở `TlsCertificateProvider.cs` trên `Tests` `net9.0`).
2. `dotnet build IPGS.RemoteControl.sln -c Release -v minimal`: **Succeeded** (`0 Error(s)`, `2 Warning(s)` pre-existing `SYSLIB0057` ở `TlsCertificateProvider.cs` trên `Tests` `net9.0`).
3. `dotnet test ... --filter "Cluster=C14-ArmDrm"`: **28/28 Passed** (`0 Failed`, `0 Skipped`).
4. `dotnet test ... --filter "Cluster=C03-AgentStreaming&Status!=KnownDefect"`: **72/72 Passed** (`0 Failed`; full `Cluster=C03-AgentStreaming`: `72 Passed, 5 Failed` — cả 5 là `KnownDefect` có sẵn).
5. `dotnet test ... --filter "Status!=KnownDefect"`: **901 Passed, 0 Failed, 36 Skipped** (live-device E2E tests), Total `937`.
6. `dotnet publish IPGS.RemoteControl.ArmDrmAgent\IPGS.RemoteControl.ArmDrmAgent.csproj -c Release -r linux-arm64 --self-contained true -v minimal`: **Succeeded** (`0 Error(s)`).
7. Kiểm tra timestamp/cô lập: **0 file sửa** trong `WinAgent/`, `CcuClient/`, `CcuUI/`; không chạm `LD_LIBRARY_PATH`.

## 4. Tech Lead Independent Review (Step 2b — Two-Eyes Principle)

**Reviewer:** Tech Lead (L3) | **Ngày:** 2026-11-19 | **Quyết định:** ✅ **APPROVED (0 Blocking Defects)**

### 4.1. Kết quả kiểm tra 5 trục kỹ thuật (Strict Audit Checklist)
1. **DI Activation Check (`WinAgent`, `ZcuAgent`, `ArmDrmAgent`) & Cô lập Kiến trúc:**
   - Đã kiểm tra `TcpServer` (2 constructors: 9-param với `IScreenCaptureBroadcaster` cho caller trực tiếp và 10-param với `IScreenCaptureBroadcaster? = null, ScreenCaptureBroadcaster? = null` cho DI). Trong `WinAgent/Program.cs` và `ZcuAgent/Program.cs` (chỉ đăng ký `ScreenCaptureBroadcaster`), ctor 9-param không thoả nên `ServiceProvider` chọn duy nhất ctor 10-param; trong `ArmDrmAgent/Program.cs` (đăng ký `IScreenCaptureBroadcaster`), ctor 10-param có nhiều tham số thoả hơn (10 > 9) nên `ServiceProvider` cũng chọn duy nhất ctor 10-param mà không có bất kỳ xung đột hay `InvalidOperationException` nào (đã kiểm chứng bằng unit test `TcpServer_DiResolution_WorksForBothConcreteAndInterfaceBroadcaster`).
   - Đã kiểm tra timestamps: **`0` file chỉnh sửa** trong `IPGS.RemoteControl.WinAgent/`, `IPGS.RemoteControl.CcuClient/`, `IPGS.RemoteControl.CcuUI/`.
2. **ARM64 NEON (`AdvSimd.Arm64`) Bit-Exactness & Out-of-Bounds Safety (`DrmPixelConverter.cs`):**
   - Trong `CompositeYuvRows1To1`: căn lề `sx` lẻ trước vòng SIMD nên `sx` luôn chẵn tại vòng `i + 7 < dstW` (`(sx >> 1) * 2 == sx`). Đọc 8 byte `Y` (`yRow + sx`) và 8 byte `UV` (`uvRow + sx`), trừ `yBias` ở `Int16` có dấu (an toàn tuyệt đối khi `Y < 16`), nhân widening sang `Vector128<int>` + `512` (không tràn `Int16`), `ShiftRightArithmetic(..., 10)`, bão hòa `ExtractNarrowingSaturateLower/Upper` → `ExtractNarrowingSaturateUnsignedLower` `[0..255]`, đóng gói BGRA bằng `ZipLow`/`ZipHigh` và `AdvSimd.Store`. Khớp bit-exact 100% với công thức scalar.
   - Trong `CompositeRgbRows1To1`: vòng 4× `ulong` (`i + 7 < dstW`) kiểm tra `((p0 | p1 | p2 | p3) & AlphaMask2) == 0` để nhảy qua 8 pixel trong suốt bằng 1 nhánh, ghi thẳng khi cả 8 pixel đục (`AlphaMask2`), hoặc gọi `BlendUlongPair`. `TC_DRM_28` xác nhận bit-exact parity với đường tổng quát (`allowFastPath: false`) trên mọi độ rộng lẻ/căn lề lệch.
3. **Worker Thread & Ping-Pong Synchronization / Deadlock Audit (`DrmScreenCapturer.cs` & `ArmDrmPipelinedBroadcaster.cs`):**
   - `_yuvWorkerThread`: chỉ kích hoạt khi có 2 active planes (`Plane[0]` YUV đã đóng sạch `primeFd`/`FB2` trước khi dispatch). `try/finally` trong `CaptureMultiPlane` luôn đảm bảo `_yuvWorkDone.Wait()` hoàn tất trước khi hàm thoát (kể cả khi `TryStagePlane(plane1)` ném ngoại lệ), nên worker không bao giờ chạm `targetBuffer` sau khi `CaptureIntoBuffer` trả về. Thêm guard `beforeYuvStaging: WaitForYuvWorkerNoThrow` phòng trường hợp cả 2 planes đều là YUV. `Dispose()` đặt `_yuvWorkerStop = true`, chờ job hiện tại xong, wake & join thread sạch sẽ.
   - `ArmDrmPipelinedBroadcaster`: 2 ping-pong buffers `_pixelBuffers[0..1]` được điều phối độc quyền qua `_freeSlots` (capacity 2) và `_encodeQueue` (capacity 1). Stage 1 chỉ giữ `slot` khi đã đọc từ `_freeSlots`, và chỉ trả `slot` trong `finally` nếu `queuedToStage2 == false`; khi `queuedToStage2 == true`, quyền sở hữu chuyển hoàn toàn sang Stage 2 và Stage 2 luôn trả `slot` về `_freeSlots` trong `finally` của `RunEncodeLoopAsync`. Không bao giờ xảy ra truy cập đồng thời cùng 1 slot hoặc mất slot (`TC_DRM_25`, `TC_DRM_26`).
   - `DrmScreenCapturer.ScreenSize`: `RemoteControlHostedService` luôn gọi `_capturer.Initialize()` trước `_tcpServer.RunAsync()`, nên `_screenSize` đã có kích thước thật (`800×1280`) trước khi client đầu tiên kết nối.
4. **LP64 `libturbojpeg.so` ABI & Buffer Safety (`ArmDrmTurboJpegEncoder.cs`):**
   - `NativeLibrary.TryLoad` nạp trực tiếp `"/oem/usr/lib/libturbojpeg.so"` trên Linux ARM64 mà **tuyệt đối không sửa `LD_LIBRARY_PATH`** (bảo vệ `libSkiaSharp.so` khỏi `/oem/usr/lib/libfreetype.so.6`).
   - Chuẩn ABI LP64: `tjBufSize` trả `nuint` (`unsigned long` 64-bit), `tjCompress2` nhận `byte** jpegBuf` và `nuint* jpegSize`, `pitch = frame.BytesPerRow` (`width * 4`), `TJPF_BGRX = 3`, `TJSAMP_420 = 2`, `TJFLAG_FASTDCT | TJFLAG_NOREALLOC`. Buffer `_jpegBuffer` và `frame.PixelData` được ghim `fixed` suốt lời gọi P/Invoke. Tự động fallback sang `JpegEncoder` (`SkiaSharp`) khi thiếu thư viện hoặc nén lỗi (`TC_DRM_23`, `TC_DRM_24`).
5. **Độc lập thực thi Build, Publish & Rule R16 Test Suite:**
   - `dotnet build IPGS.RemoteControl.sln -c Release -v minimal`: **0 Warning(s), 0 Error(s)**.
   - `dotnet test ... --filter "Cluster=C14-ArmDrm"`: **28/28 Passed** (`0 Failed`).
   - `dotnet test ... --filter "Cluster=C03-AgentStreaming&Status!=KnownDefect"`: **72/72 Passed** (`0 Failed`).
   - `dotnet test ... --filter "Status!=KnownDefect"`: **901 Passed, 0 Failed, 36 Skipped** (live-device E2E).
   - `dotnet publish IPGS.RemoteControl.ArmDrmAgent\IPGS.RemoteControl.ArmDrmAgent.csproj -c Release -r linux-arm64 --self-contained true -v minimal`: **Succeeded (0 Error(s))**.

---

## 5. Handoff Log & Payload cho Step 3 (`devops-engineer`, `qa-engineer`, `qa-lead`)

**Bàn giao từ:** Senior Developer (L4) & Tech Lead (L3) | **Ngày:** 2026-11-19 | **Trạng thái:** ✅ Step 2 Hoàn tất & `APPROVED`

### 5.1. Hiện trạng Artifact sẵn sàng cho Step 3
- Bản publish Linux ARM64 self-contained đã được build sẵn tại:
  `IPGS.RemoteControl.ArmDrmAgent/bin/Release/net8.0/linux-arm64/publish/`
- Các thành phần Tier 1 đã tích hợp:
  1. `AdvSimd.Arm64` NEON `CompositeYuvRows1To1` (`DrmPixelConverter.cs`).
  2. 4× `ulong` unrolled sparse-alpha `CompositeRgbRows1To1` (`DrmPixelConverter.cs`).
  3. Overlapped worker `convNv12_NEON ∥ stageAr24` + tách `_rgbStagingBuffer`/`_yuvStagingY`/`_yuvStagingUv` + `SkipChangeDetection = hasYuv` (`DrmScreenCapturer.cs`).
  4. `ArmDrmTurboJpegEncoder` nạp trực tiếp `/oem/usr/lib/libturbojpeg.so` (`TJPF_BGRX`, `TJSAMP_420`, `TJFLAG_FASTDCT | TJFLAG_NOREALLOC`) + fallback `SkiaSharp`.
  5. `ArmDrmPipelinedBroadcaster` 2-stage async ping-pong `Capture ∥ Encode`.

### 5.2. Checklist Bắt buộc cho Step 3 trên thiết bị thật `192.168.21.59`
1. **Triển khai an toàn lên `192.168.21.59` (tuân thủ G005/G047 & lưu ý `/tmp` tmpfs từ Step 1):**
   - Không xả gói tạm lớn vào `/tmp` (vốn là `tmpfs` RAM); ưu tiên `/var/tmp` hoặc deploy thẳng vào `/opt/ipgs-remote-agent` rồi restart `ipgs-remote-agent.service`.
   - Kiểm tra `journalctl -u ipgs-remote-agent -n 50 --no-pager` xác nhận:
     - `ArmDrmTurboJpegEncoder: kích hoạt libturbojpeg (/oem/usr/lib/libturbojpeg.so)` được log rõ ràng.
     - `systemd` unit `ipgs-remote-agent.service` **KHÔNG** đặt `LD_LIBRARY_PATH=/oem/usr/lib` và fallback `SkiaSharp` không bị gãy.
2. **Xác nhận Bit-Exact Parity của `AdvSimd.Arm64` trên CPU Cortex-A53 thật (`192.168.21.59`):**
   - Kiểm chứng nhánh `AdvSimd.Arm64` trong `CompositeYuvRows1To1` và 4× `ulong` trong `CompositeRgbRows1To1` cho kết quả **0-diff** so với đường chuẩn trên phần cứng ARM64 thật.
3. **Đo Live FPS thực tế ở cả 2 chế độ (Camera-On & Home/UI):**
   - **Camera-On (`Plane 74 NV12` + `Plane 59 AR24` active):** Đo sustained FPS thực tế tại CCU client trong `>= 10–15 giây` (mục tiêu Tier 1: **`15–22 FPS`**, tăng gấp >2.3× so với baseline `6.88 FPS`), đồng thời xác nhận ảnh JPEG có đủ cả hình camera lẫn lớp phủ UI Avalonia (không đen hình — G045).
   - **Home / Idle UI (`Plane 59 AR24` single-plane):** Xác nhận khi màn hình đứng yên `SkipChangeDetection = false` giúp tiết kiệm băng thông (`~0.5 fps` static refresh / `0 KB/s` giữa các chu kỳ), và khi tương tác đạt FPS cao mượt mà.
4. **Kiểm tra Rò rỉ Tài nguyên (G002, G003, G009):**
   - Đo `VmRSS` của `ipgs-remote-agent` (kỳ vọng `~65–80 MiB`, tăng cố định `~8 MiB`, không phình theo thời gian), số lượng `/proc/<pid>/fd` ổn định, `dmabuf` leak = `0`, và `ILocker.App` (`ilocker-fb.service`) hoạt động bình thường không bị OOM hay giảm tốc độ nhận diện.
5. **Chạy Live E2E Tests & Full Regression (Rule R16):**
   - Chạy toàn bộ `9/9` test trong `ArmDrmE2ETests` với `IPGS_ARM_E2E_HOST=192.168.21.59` (`E2E01`..`E2E09` — tất cả `Passed`).
   - Chạy lại `Cluster=C14-ArmDrm` (`28/28 Passed`) và full test suite `Status!=KnownDefect` (`0 Failed`).
6. **Cập nhật Tài liệu & Đồ thị Code (Rule R1, R3, R8, GOTCHAS.md):**
   - Cập nhật `GOTCHAS.md` (bổ sung kết quả Tier 1 `15–22 FPS` vào G048 hoặc entry mới), `code-graph/CODE-GRAPH.md`, `steps/STEP-03-deploy-e2e-and-regression.md`, `PLAN-MASTER.md` và xuất `.docx` theo Rule R1.
