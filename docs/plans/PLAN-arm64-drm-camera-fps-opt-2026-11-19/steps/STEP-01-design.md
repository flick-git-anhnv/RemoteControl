---
step: 01
title: Phân tích Benchmark & Thiết kế Tối ưu FPS Camera-View (Staging DMA-BUF + 1:1 Fast-Paths)
agent: task-planner, tech-lead
status: done
started: 2026-11-19
completed: 2026-11-19
---

# STEP 01: Phân tích Benchmark & Thiết kế Tối ưu FPS Camera-View (Staging DMA-BUF + 1:1 Fast-Paths)

## 1. Mục tiêu
1. Phân tích định lượng nút thắt cổ chai khiến FPS khi bật camera trên `192.168.21.59` tụt còn `1.2 fps` (so với `11.9–14.7 fps` khi tắt camera).
2. Thiết kế kiến trúc tối ưu cô lập 100% trong `IPGS.RemoteControl.ArmDrmAgent/` với:
   - **Cached DMA-BUF Staging** (`DrmScreenCapturer.cs` + helper `DrmPixelConverter.CopyMappedRowsToStaging`) — cắt giảm `~522 ms` đọc bộ nhớ Uncached/WC về `Buffer.MemoryCopy` NEON + cached loop, đồng thời rút ngắn thời gian giữ `primeFd`/`mmap` từ `~522 ms` xuống `~8–25 ms`.
   - **1:1 Unscaled Fast-Paths** (`DrmPixelConverter.cs`): Pairwise `NV12`/`NV21` (2 pixel ngang dùng chung 1 cặp UV, khử `xMap`), và `ulong` 2-pixel block cho `AR24` (`PreMultiplied`/`Coverage`) + `XR24` (`AR24` `None`) đạt **bit-for-bit parity** với đường tổng quát.
   - **Đánh giá INCLUDE vs DEFER** rõ ràng cho mọi thành phần trong pipeline (`ClearToOpaqueBlack`, `ReadPrimeFramebuffer`, `CopyingFrameEncoder`, `libjpeg.so.62`, `ScreenCaptureBroadcaster` pipelining, `Parallel.For`, `AdvSimd`).
3. Khóa ngân sách RAM (`+4.41 MiB` tái sử dụng, `0` LOH rác/frame — G009), 0 FD/DMA-BUF leak (G003), và đặc tả bộ test `TC_DRM_18`..`22` theo Rule R16.

## 2. Phân tích nút thắt từ mã nguồn & Benchmark phần cứng (`192.168.21.59`)

### 2.1. Luồng xử lý hiện tại khi bật camera
Khi `FaceIdentityViewModel` / `rkipc` bật camera trên board RV1126B (`800×1280` `DSI-1`, CRTC `73`):
1. `ScreenCaptureBroadcaster.ExecuteAsync` (`IPGS.RemoteControl.ZcuAgent/Capture/ScreenCaptureBroadcaster.cs:180-200`, file được link read-only vào `ArmDrmAgent.csproj`) gọi tuần tự: `_capturer.Capture()` → `HasFrameChanged(detector, frame)` → `_encoder.EncodeJpeg(frame, targetQuality)` (`CopyingFrameEncoder` bọc `JpegEncoder`).
2. `DrmScreenCapturer.Capture()` (`DrmScreenCapturer.cs:132-152`) thu thập 2 active planes trên CRTC `73`, sắp xếp theo `(Zpos, PlaneId)` → `[Plane 74 NV12 (zpos=0), Plane 59 AR24 (zpos=1)]`, rồi gọi `CaptureMultiPlane(800, 1280)` (`DrmScreenCapturer.cs:562-620`).
3. Trong `CompositeSingleGemPlane` (`DrmScreenCapturer.cs:692-752`), con trỏ `mapPtr` trả về từ `Mmap(..., primeFd, 0)` ánh xạ trực tiếp vùng DMA-BUF **Uncached / Write-Combined**. `DrmPixelConverter.CompositePlaneToBgra8888` hiện đọc từng byte/pixel trực tiếp từ `mapPtr`:
   - `Plane 74 NV12` (`800×1280`, `pitch0=832`, `pitch1=832`, `offset1=1064960`, `mapLen=1597440`): tốn `352.82–356.13 ms/frame` do đọc từng `yRow[sx]` và `uvRow[uvIdx]` trên bus Uncached.
   - `Plane 59 AR24` (`800×1280`, `pitch0=3200`, `mapLen=4096000`): tốn `165.83–229.13 ms/frame` do đọc từng `uint` `sU32[xMap[i]]` trên bus Uncached.
   - `SkiaSharp EncodeJpeg(70)` trên `_pixelBuffer` cached: `32.18–33.83 ms/frame`; `FrameChangeDetector` trên cached buffer: `< 1 ms`.
   - Tổng cộng ~`555–619 ms/frame` → **`1.2 fps`**.

### 2.2. Tại sao bản thân `Plane 59` lúc tắt camera vẫn đạt `11.9–14.7 fps`?
Khi tắt camera, chỉ còn 1 plane `AR24` full-screen (`ShouldUseSinglePlaneFastPath == true`), `ReadPrimeFramebuffer` gọi `DrmPixelConverter.ConvertToBgra8888` → `CopyBgraRows` (`DrmPixelConverter.cs:596-609`), vốn đã dùng `Buffer.MemoryCopy` (`memcpy` NEON) đọc tuần tự từ `mapPtr` (`~22 ms`) + `SkiaSharp` (`~33 ms`). Ngược lại, ngay khi có 2 planes hoặc `NV12`, đường `CompositePlaneToBgra8888` lại rơi về vòng đọc từng pixel trực tiếp trên DMA-BUF Uncached!

## 3. Quyết định kiến trúc (INCLUDE vs DEFER)

| Kỹ thuật / Thành phần | Quyết định | Thời gian dự kiến / Tác động | Lý do kỹ thuật & Ràng buộc cô lập |
|---|---|---|---|
| **A. Cached DMA-BUF Staging (`DrmScreenCapturer` + `CopyMappedRowsToStaging`)** | **INCLUDE (Core P0)** | `NV12`: `354 ms → ~40 ms`; `AR24`: `190 ms → ~31 ms` | Dùng 1 lệnh `Buffer.MemoryCopy` (NEON `memcpy`) copy active slice vào `_stagingBuffer0`/`_stagingBuffer1` cached ngay trong `mmap`+`DMA_BUF_SYNC`, đóng ngay `primeFd`/`munmap`/`fb2` sau `8–25 ms`, rồi mới xử lý pixel trên RAM cached L1/L2. |
| **B1. 1:1 `NV12`/`NV21` Pairwise Fast-Path (`DrmPixelConverter`)** | **INCLUDE (Core P0)** | Giảm `conv` từ `~30 ms → ~12–18 ms` | Khi unscaled 1:1 và `plA == 255`: bỏ cấp phát/tra `xMap[i]`, bỏ nhánh `uvX != lastUvX`, xử lý cặp `(x, x+1)` chung 1 lần đọc `(U, V)` & nhân hệ số chroma, ghi `uint` trực tiếp với đúng công thức integer `CompositeYuvRows` (bit-for-bit identical). |
| **B2. 1:1 `AR24` / `XR24` `ulong` 2-Pixel Block (`DrmPixelConverter`)** | **INCLUDE (Core P0)** | Giảm `blend` từ `~8 ms → ~2–4 ms` | Với `AR24` `PreMultiplied`/`Coverage` (`plA == 255`): đọc 8 byte (`2` pixel) qua `Unsafe.ReadUnaligned<ulong>`: `alphaBits == 0` bỏ qua 2 pixel (chiếm 80–90% vùng camera trên `Plane 59`), `alphaBits == 0xFF000000_FF000000` ghi thẳng 8 byte, chỉ rơi về `BlendAlphaPixel` khi alpha bán trong suốt. Với `XR24` & `AR24 None`: `pair \| 0xFF000000_FF000000`. |
| **C1. Hoãn `ClearToOpaqueBlack` khi Plane 0 phủ kín đục (`CoversScreenOpaquely`)** | **INCLUDE (Low-risk)** | Tiết kiệm `~1–2 ms` băng thông DRAM | Trên `192.168.21.59` (`800×1280`), `Plane 74 NV12` phủ `100%` màn hình với `plA=255`. Chỉ gọi `ClearToOpaqueBlack` nếu Plane 0 KHÔNG phủ kín đục màn hình hoặc bước staging/composite Plane 0 thất bại. |
| **C2. Staging cho `AB24`/`XB24`/`RG16` trong `ReadPrimeFramebuffer`** | **INCLUDE (Cleanup)** | Nhanh hơn `5–8×` nếu gặp single-plane `RG16`/`AB24` | Giữ nguyên copy trực tiếp `Buffer.MemoryCopy` cho `AR24`/`XR24` (tránh double-copy); chỉ stage sang `_stagingBuffer0` với các format single-plane chạy pixel loop. |
| **D1. P/Invoke `libjpeg.so.62` thay `SkiaSharp`** | **DEFER / REJECT** | Không làm | `libturbojpeg.so.0` không có trên Debian 13 (`has tjCompress2: False`). P/Invoke `libjpeg.so.62` phụ thuộc ABI `jpeg_compress_struct` dễ vỡ giữa bản `libjpeg62-turbo`/`libjpeg8`, trong khi `SkiaSharp` đã dùng NEON nội bộ ở `32–34 ms`. |
| **D2. Ring-buffer / `ArrayPool` trong `CopyingFrameEncoder`** | **DEFER** | Tiết kiệm `< 0.05 ms` | JPEG `800×1280 Q70` (~`60 KB`) dưới ngưỡng LOH `85 KB` (copy `< 0.05 ms`). Đổi ring buffer không an toàn nếu subscriber Wi-Fi chậm bị wrap-around khi `ScreenCaptureBroadcaster` (`ZcuAgent/`, CẤM SỬA) giữ ref `BroadcastFrame` không có callback trả buffer. |
| **D3. Pipelining Capture(N+1) + Encode(N) trong `ArmDrmAgent`** | **DEFER** | Tăng độ trễ +4 MiB RAM | `ScreenCaptureBroadcaster` (`ZcuAgent/`, CẤM SỬA) gọi đồng bộ `Capture()` → `HasFrameChanged()` → `EncodeJpeg()`. Speculative capture gây trễ 1 frame, lãng phí CPU khi màn hình tĩnh (`SkipUnchangedFrames`), tốn thêm 4 MiB RAM. |
| **D4. `Parallel.For` chia hàng trên 4× Cortex-A53** | **DEFER** | Rủi ro giật `ILocker.App` / `rkipc` | 4 nhân Cortex-A53 dùng chung với `ILocker.App` + nhận diện khuôn mặt + camera `rkipc`. Single-thread pairwise đã đạt mục tiêu `~9–11 FPS` mà vẫn để trống 3 nhân cho app Kiosk. |
| **D5. ARM64 `AdvSimd` Intrinsics** | **DEFER (Phase 2)** | Nếu cần `> 15 FPS` sau này | Unit tests chạy trên Windows x64 (`net9.0`); nhánh `AdvSimd` sẽ không được test parity trên Windows CI. Thiết kế portable `ulong` + pairwise đạt ~8× tốc độ và kiểm thử parity 100% trên Windows/Linux. |

### Dự toán hiệu năng đạt được khi bật camera (`800×1280`, `192.168.21.59`)
- **Stage + Convert `Plane 74 NV12`:** copy `8–11 ms` + pairwise conv `~12–18 ms` = **`~20–29 ms`** (giảm từ `354 ms`)
- **Stage + Blend `Plane 59 AR24`:** copy `21.7–24.6 ms` + `ulong` blend `~2–4 ms` = **`~24–29 ms`** (giảm từ `190 ms`)
- **`FrameChangeDetector`:** **`< 1 ms`**
- **`SkiaSharp EncodeJpeg(70)`:** **`~32–34 ms`**
- **Tổng chu kỳ 1 khung hình:** **`~77–93 ms`** → **`~10.7–13.0 FPS` lý thuyết, `9–11 FPS` thực tế** (tăng **~7.5–9×** so với `1.2 fps` hiện tại).

## 4. Handoff Log

**Thực hiện bởi:** Task Planner & Tech Lead (L3) | **Ngày:** 2026-11-19 | **Trạng thái:** ✅ Hoàn thành thiết kế (chưa sửa file `.cs`, bàn giao đầy đủ cho Step 2 Senior Developer)

### 4.1. Ngân sách RAM & Tài nguyên Kernel (G002, G003, G009)
1. **RAM cố định tăng thêm (`986.8 MiB` total / ~`309 MiB` free / Swap `0`):**
   - `_pixelBuffer` (đã có): `800 × 1280 × 4 = 4,096,000` bytes (`3.91 MiB`).
   - `_stagingBuffer0` (**dùng chung tuần tự** giữa các plane trong `CaptureMultiPlane`):
     - `Plane 74 NV12` Y: `(1280 - 1) × 832 + 800 = 1,064,928` bytes (`1.02 MiB`).
     - `Plane 59 AR24`: `(1280 - 1) × 3200 + 3200 = 4,096,000` bytes (`3.91 MiB`).
     - Vì dùng chung tuần tự, `_stagingBuffer0` chỉ phình tối đa lên **`4,096,000` bytes (`3.91 MiB`)**.
   - `_stagingBuffer1` (dành cho chroma UV khi gặp plane YUV):
     - `Plane 74 NV12` UV: `(640 - 1) × 832 + 800 = 532,448` bytes (`0.51 MiB`).
   - **Tổng RAM bổ sung ròng:** `4,096,000 + 532,448 = 4,628,448` bytes = **`4.41 MiB`** (`1.4%` lượng RAM trống hiện có).
   - **LOH Allocation per-frame:** **`0 bytes/frame`** (chỉ gọi `GC.AllocateUninitializedArray` ở khung đầu tiên hoặc khi độ phân giải tăng; reset `_stagingBuffer0 = []`, `_stagingBuffer1 = []`, `_pixelBuffer = []` trong `DrmScreenCapturer.Dispose()`).
2. **Vòng đời FD / GEM Handle / `mmap` (0 leak — G003):**
   - `TryStageGemRegion` và khối stage single-GEM YUV thực hiện tuần tự: `DrmPrimeHandleToFD` → `Mmap` → `IoctlDmaBufSync(START|READ)` → `CopyMappedRowsToStaging` → `finally { IoctlDmaBufSync(END|READ); Munmap; Close(primeFd); }`.
   - `CloseFb2Handles` & `DrmModeFreeFB2` (hoặc `DrmCloseBufferHandle` & `DrmModeFreeFB`) giải phóng hoàn toàn **trước khi** chạy `DrmPixelConverter.CompositePlaneToBgra8888`.
   - Thời gian khóa DMA-BUF rút từ `~522 ms` xuống còn `~8–25 ms`.

### 4.2. Đặc tả chi tiết thay đổi trong `IPGS.RemoteControl.ArmDrmAgent/Capture/DrmPixelConverter.cs`

1. **Helper tính vùng cắt & dải hàng nguồn dùng chung (`TryComputeDestinationClipAndSourceRowRange`):**
   ```csharp
   internal static bool TryComputeDestinationClipAndSourceRowRange(
       int fbWidth, int fbHeight,
       ulong srcX16, ulong srcY16, ulong srcW16, ulong srcH16,
       int crtcX, int crtcY, int crtcW, int crtcH,
       int screenW, int screenH,
       out int dstX0, out int dstY0, out int dstX1, out int dstY1,
       out int minSy, out int maxSy)
   ```
   - Kiểm tra hợp lệ `fbWidth > 0, fbHeight > 0, screenW > 0, screenH > 0, crtcW > 0, crtcH > 0, srcW16 > 0, srcH16 > 0`.
   - Tính `dstX0 = Math.Max(0, crtcX)`, `dstY0 = Math.Max(0, crtcY)`, `dstX1 = (int)Math.Min(screenW, (long)crtcX + crtcW)`, `dstY1 = (int)Math.Min(screenH, (long)crtcY + crtcH)`. Nếu `dstX0 >= dstX1 || dstY0 >= dstY1` trả `false` (ẩn hoàn toàn ngoài màn hình — caller bỏ qua `DrmPrimeHandleToFD`/`Mmap`!).
   - Tính `syFirst` (tại `dstY0`) và `syLast` (tại `dstY1 - 1`) bằng đúng công thức `ComputeSourceY(clampedSrcY16, clampedSrcH16, crtcY, crtcH, dy, fbHeight)` dùng chung với vòng lặp `CompositeYuvRows`/`CompositeRgbRows`; gán `minSy = Math.Min(syFirst, syLast); maxSy = Math.Max(syFirst, syLast);` và trả `true`.

2. **Helper stage bộ nhớ DMA-BUF có kiểm tra biên (`CopyMappedRowsToStaging`):**
   ```csharp
   internal static unsafe bool CopyMappedRowsToStaging(
       byte* srcBase,
       int srcMappedLen,
       int srcPitch,
       int srcOffset,
       int fbHeight,
       int minRowBytes,
       int minSy,
       int maxSy,
       ref byte[] stagingBuffer,
       out int stagedPitch,
       out int stagedLen)
   ```
   - Từ chối ngay (`return false`) nếu: `srcBase is null`, `fbHeight <= 0`, `srcPitch <= 0`, `srcOffset < 0`, `minRowBytes <= 0`, `srcPitch < minRowBytes`, `minSy < 0`, `maxSy < minSy`, `maxSy >= fbHeight`.
   - Kiểm tra biên chống đọc lố DMA-BUF: `long reqSrc = (long)srcOffset + (long)(fbHeight - 1) * srcPitch + minRowBytes;` → `if (srcMappedLen < reqSrc) return false;`.
   - Chọn `stagedPitch = (srcPitch <= minRowBytes + 256) ? srcPitch : minRowBytes;` (giữ nguyên pitch nếu padding nhỏ ≤ 256 byte để copy 1 nhát `Buffer.MemoryCopy`; nén chặt nếu stride lớn bất thường).
   - Tính `long reqStageLong = (long)(fbHeight - 1) * stagedPitch + minRowBytes;` → kiểm tra `reqStageLong > 0 && reqStageLong <= int.MaxValue`, gán `stagedLen = (int)reqStageLong`.
   - Cấp phát/tái sử dụng: `if (stagingBuffer is null || stagingBuffer.Length < stagedLen) stagingBuffer = GC.AllocateUninitializedArray<byte>(stagedLen);`.
   - `fixed (byte* pDst = stagingBuffer)`:
     - Nếu `stagedPitch == srcPitch`: gọi **1 lần** `Buffer.MemoryCopy(srcBase + srcOffset + (long)minSy * srcPitch, pDst + (long)minSy * stagedPitch, copyBytes, copyBytes)` với `copyBytes = (long)(maxSy - minSy) * srcPitch + minRowBytes`.
     - Ngược lại (`stagedPitch != srcPitch`): vòng lặp `y = minSy .. maxSy`, gọi `Buffer.MemoryCopy(srcBase + srcOffset + (long)y * srcPitch, pDst + (long)y * stagedPitch, minRowBytes, minRowBytes)`.
   - Lưu ý quan trọng: vì `srcOffset` đã được bóc khi copy vào `stagingBuffer`, caller truyền `stagedOffset = 0`, `stagedPitch`, `stagedLen` vào `CompositePlaneToBgra8888`. Khi có vertical crop (`minSy > 0` hoặc `maxSy < fbHeight - 1`), `Buffer.MemoryCopy` chỉ đọc đúng vùng `[minSy .. maxSy]` của DMA-BUF nhưng giữ đúng index hàng `sy * stagedPitch` trong `stagingBuffer` để kiểm tra biên của `CompositePlaneToBgra8888` vẫn khớp 100%.

3. **Helper kiểm tra phủ kín đục (`CoversScreenOpaquely`) & quy đổi alpha (`ScalePlaneAlpha`):**
   - `internal static int ScalePlaneAlpha(uint planeAlpha) => (int)((Math.Min(planeAlpha, 65535u) * 255u + 32767u) / 65535u);`
   - `internal static bool CoversScreenOpaquely(int crtcX, int crtcY, int crtcW, int crtcH, int screenW, int screenH, uint fourcc, DrmBlendMode blendMode, uint planeAlpha)`:
     - Trả `true` khi: `ScalePlaneAlpha(planeAlpha) == 255`, `crtcX <= 0`, `crtcY <= 0`, `(long)crtcX + crtcW >= screenW`, `(long)crtcY + crtcH >= screenH`, và `(IsYuvSemiPlanarFormat(fourcc) || fourcc is DRM_FORMAT_XRGB8888 or DRM_FORMAT_XBGR8888 or DRM_FORMAT_RGB565 || (fourcc is DRM_FORMAT_ARGB8888 or DRM_FORMAT_ABGR8888 && blendMode == DrmBlendMode.None))`.

4. **1:1 Unscaled Fast-Paths trong `CompositePlaneToBgra8888` (qua `CompositePlaneToBgra8888Core(..., bool allowFastPath = true)`):**
   - Giữ nguyên signature public/internal hiện có của `CompositePlaneToBgra8888` gọi `CompositePlaneToBgra8888Core(..., allowFastPath: true)` để mọi caller/test cũ không đổi và test mới có thể đối chiếu byte-for-byte giữa `allowFastPath: true` và `allowFastPath: false`.
   - Điều kiện `isUnscaled1To1`:
     ```csharp
     bool isUnscaled1To1 = allowFastPath &&
         srcX16 == 0UL &&
         srcY16 == 0UL &&
         srcW16 == ((ulong)fbWidth << 16) &&
         srcH16 == ((ulong)fbHeight << 16) &&
         crtcW == fbWidth &&
         crtcH == fbHeight;
     ```
   - Khi `isUnscaled1To1` đúng:
     - `srcStartX = dstX0 - crtcX`, `srcStartY = dstY0 - crtcY` (`0 <= srcStartX`, `srcStartX + dstW <= fbWidth`).
     - **KHÔNG** cấp phát/tính `Span<int> xMap`!
   - **Fast-path 1:1 `NV12` / `NV21` (`CompositeYuvRows1To1`, khi `isYuv && isUnscaled1To1 && plA == 255`):**
     - Dùng chung `GetYuvCoefficients(colorEncoding, colorRange, out yBias, out yC, out rV, out gU, out gV, out bU)` (không nhân bản bảng hệ số giữa fast-path và general path).
     - Tính sẵn ngoài vòng lặp `int uOff = isNv21 ? 1 : 0; int vOff = 1 - uOff;`.
     - Với mỗi hàng `dy = dstY0 .. dstY1 - 1` (`sy = srcStartY + (dy - dstY0)`):
       - `yRow = yOrigin + (long)sy * yPitch`, `uvRow = uvOrigin + (long)(sy >> 1) * uvPitch`, `dRow = pDstU32 + (long)dy * dstRowPixels + dstX0`.
       - `int i = 0, sx = srcStartX;`
       - Nếu `(sx & 1) != 0 && i < dstW`: xử lý 1 pixel lẻ đầu (`uvIdx = (sx >> 1) * 2`), `i++; sx++;`.
       - Vòng lặp cặp 2 pixel (`for (; i + 1 < dstW; i += 2, sx += 2)`): lúc này `sx` luôn chẵn nên `uvIdx == sx` (`(sx >> 1) * 2 == sx`), đọc `d = uvRow[sx + uOff] - 128`, `e = uvRow[sx + vOff] - 128`, tính `(rOff, gOff, bOff)` **1 lần**, chuyển cả `yRow[sx]` và `yRow[sx + 1]` bằng đúng phép tính `(yC * (y - yBias) + 512 + off) >> 10` + `ClampToByte` + `PackOpaqueBgra` ghi thẳng `dRow[i]` và `dRow[i + 1]`.
       - Nếu `i < dstW`: xử lý 1 pixel lẻ cuối (`uvIdx = (sx >> 1) * 2`).
   - **Fast-path 1:1 `AR24` / `XR24` `ulong` (`CompositeRgbRows1To1`, khi `!isYuv && isUnscaled1To1 && plA == 255 && BitConverter.IsLittleEndian && (fourcc == DRM_FORMAT_ARGB8888 || fourcc == DRM_FORMAT_XRGB8888)`):**
     - `const ulong AlphaMask2 = 0xFF000000_FF000000UL;`
     - Với `AR24` (`PreMultiplied` hoặc `Coverage`):
       - Vòng lặp cặp 2 pixel (`for (; i + 1 < dstW; i += 2)`):
         - `ulong pair = Unsafe.ReadUnaligned<ulong>(sU32 + i);` *(an toàn cả khi `srcStartX`, `dstX0`, `srcPitch` chỉ chẵn 4-byte trên RAM cached)*
         - `ulong alphaBits = pair & AlphaMask2;`
         - `if (alphaBits == 0) continue;` *(cả 2 pixel trong suốt — bỏ qua nhanh 80–90% diện tích `Plane 59`)*
         - `if (alphaBits == AlphaMask2) { Unsafe.WriteUnaligned(dRow + i, pair); continue; }` *(cả 2 pixel đục `A=255` — ghi thẳng 8 byte)*
         - Ngược lại: tách `px0 = (uint)pair`, `px1 = (uint)(pair >> 32)` gọi `BlendAlphaPixel` với `blendMode, 255`.
       - Nếu `i < dstW`: xử lý pixel lẻ cuối `sU32[i]` qua `BlendAlphaPixel`.
     - Với `XR24` hoặc `(AR24 && blendMode == DrmBlendMode.None)`:
       - Vòng lặp cặp 2 pixel: `Unsafe.WriteUnaligned(dRow + i, Unsafe.ReadUnaligned<ulong>(sU32 + i) | AlphaMask2);`
       - Pixel lẻ cuối: `dRow[i] = sU32[i] | 0xFF000000u;`

### 4.3. Đặc tả chi tiết thay đổi trong `IPGS.RemoteControl.ArmDrmAgent/Capture/DrmScreenCapturer.cs`

1. **Buffer tái sử dụng trên `DrmScreenCapturer`:**
   - Thêm `private byte[] _stagingBuffer0 = [];` và `private byte[] _stagingBuffer1 = [];`.
   - Trong `Dispose()`, reset thêm `_stagingBuffer0 = []; _stagingBuffer1 = []; _pixelBuffer = [];`.
2. **Helper chung `TryStageGemRegion(...)` (0 trùng lặp `DrmPrimeHandleToFD` / `Mmap` / `DMA_BUF_IOCTL_SYNC`):**
   - Mở `primeFd` (`DRM_CLOEXEC`) → `Mmap` → `DMA_BUF_SYNC_START|READ` → gọi `DrmPixelConverter.CopyMappedRowsToStaging` → giải phóng triệt để `DMA_BUF_SYNC_END`, `Munmap`, `Close(primeFd)` trong các khối `finally` lồng nhau.
   - Riêng trường hợp YUV 1-GEM (`h0 == h1`, như `Plane 74 NV12`): map 1 lần `mapLen = Math.Max(reqLen0, reqLen1)`, gọi `CopyMappedRowsToStaging` cho Y (`_stagingBuffer0`) và UV (`_stagingBuffer1`) trong cùng 1 phiên `mmap`/`DMA_BUF_SYNC`, rồi giải phóng ngay trước khi compositing.
   - Riêng trường hợp YUV 2-GEM (`h0 != h1`): gọi `TryStageGemRegion` cho `h0` (`_stagingBuffer0`) rồi gọi `TryStageGemRegion` cho `h1` (`_stagingBuffer1`), giữ tối đa 1 `primeFd` mở tại một thời điểm!
3. **Luồng `CaptureSinglePlane` (non-fast-path) & `CaptureMultiPlane`:**
   - Tách thành quy trình sạch cho từng plane:
     1. Đọc `DrmModeFB2` (hoặc fallback `DrmModeFB` cho RGB cũ) lấy thông số `fbW, fbH, fourcc, handles, pitches, offsets` + kiểm tra `TryComputeDestinationClipAndSourceRowRange` (nếu ẩn hoàn toàn ngoài màn hình thì giải phóng FB2/handles và trả về `true` không cần `Mmap`).
     2. Stage dữ liệu từ DMA-BUF vào `_stagingBuffer0` (và `_stagingBuffer1` nếu YUV) → đóng ngay `CloseFb2Handles` + `DrmModeFreeFB2` (hoặc `DrmCloseBufferHandle` + `DrmModeFreeFB`) trong `finally` **trước** bước compositing.
     3. Với `bufferCleared`: nếu `!bufferCleared`, kiểm tra nếu đang ở plane đầu tiên (`isFirstPlane`) và `DrmPixelConverter.CoversScreenOpaquely(...)` đúng → bỏ qua `ClearToOpaqueBlack` rồi composite thẳng; nếu composite lỗi hoặc plane không phủ kín đục thì gọi `DrmPixelConverter.ClearToOpaqueBlack(_pixelBuffer, screenW, screenH)` (`bufferCleared = true`). Cuối `CaptureMultiPlane`, nếu `compositedAny && !bufferCleared` thì đảm bảo gọi `ClearToOpaqueBlack`.
     4. Chạy `DrmPixelConverter.CompositePlaneToBgra8888` hoàn toàn trên `_stagingBuffer0`/`_stagingBuffer1` cached.
4. **Cập nhật `ReadPrimeFramebuffer`:**
   - Giữ nguyên copy trực tiếp `ConvertToBgra8888((byte*)mapPtr, ...)` khi `fourcc is DRM_FORMAT_ARGB8888 or DRM_FORMAT_XRGB8888` (`CopyBgraRows` đã dùng `Buffer.MemoryCopy`, tránh double-copy).
   - Khi `fourcc is DRM_FORMAT_ABGR8888 or DRM_FORMAT_XBGR8888 or DRM_FORMAT_RGB565`: stage bằng `CopyMappedRowsToStaging(..., minSy: 0, maxSy: height - 1, ref _stagingBuffer0, ...)` bên trong `mmap`/`sync`, giải phóng `primeFd`/`munmap`, rồi convert từ `_stagingBuffer0`.

### 4.4. Đặc tả Unit Tests mới (`IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs`, `[Trait("Cluster", "C14-ArmDrm")]`, Rule R16)

Giữ nguyên toàn bộ `TC_DRM_01`..`17` (kiểm tra không có test nào lỗi thời) và bổ sung 5 unit test cases (`TC_DRM_18`..`22`):
1. **`TC_DRM_18_FastPath1To1_Nv12AndNv21_BitExactParityWithGeneralPath`:**
   - Kiểm thử ảnh gradient đa sắc (Y + UV biến thiên liên tục) cho `NV12` & `NV21`, 4 tổ hợp `Bt601`/`Bt709` × `Limited`/`Full`, kích thước chẵn (`16×8`) & lẻ (`15×7`), `yPitch`/`uvPitch` có padding, `yOffset`/`uvOffset > 0`, `crtcX = -3` (cắt mép trái tạo `srcStartX = 3` lẻ!), `crtcX = 5, crtcY = 2`, và cắt mép phải/dưới.
   - So sánh **byte-for-byte (`Assert.Equal(refDst, fastDst)`)** giữa `allowFastPath: true` và `allowFastPath: false`.
2. **`TC_DRM_19_FastPath1To1_Ar24AndXr24_UlongBlock_BitExactParityWithGeneralPath`:**
   - Kiểm thử `AR24` (`PreMultiplied`, `Coverage`, `None`) và `XR24` với `plA = 255` trên ma trận pixel phủ mọi cặp `ulong`: `[0,0]`, `[255,255]`, `[0,255]`, `[255,0]`, `[0,128]`, `[128,255]`, `[64,192]`.
   - Kiểm thử `dstW` lẻ (`15`, `3`, `1`), `srcStartX` lẻ (`1`, `3`), `dstX0` lẻ (`3`, `5` — ép ghi `WriteUnaligned` lệch 4-byte), `pitch0` có padding, `offset0 > 0`, trên nền không đen `[33,77,155,255]`.
   - So sánh **byte-for-byte (`Assert.Equal(refDst, fastDst)`)** giữa `allowFastPath: true` và `allowFastPath: false`.
3. **`TC_DRM_20_CopyMappedRowsToStaging_BoundsPaddingCropAndBufferReuse`:**
   - Kiểm thử fast contiguous copy (`srcPitch <= minRowBytes + 256` giữ `stagedPitch == srcPitch`, xóa `srcOffset`), tight row-by-row copy (`srcPitch > minRowBytes + 256` ép `stagedPitch == minRowBytes`), vertical crop `[minSy..maxSy]` chỉ copy hàng cần thiết (hàng ngoài dải giữ sentinel), tái sử dụng tham chiếu mảng (`Assert.Same` ở frame thứ 2 không cấp phát lại), và các ca từ chối biên (`null`, buffer thiếu byte, `srcPitch < minRowBytes`, `srcOffset < 0`, `minSy`/`maxSy` sai, tràn `int`).
4. **`TC_DRM_21_ClipAndRowRange_And_CoversScreenOpaquely_EdgeCases`:**
   - Kiểm thử `TryComputeDestinationClipAndSourceRowRange` (full-screen, partially clipped, offscreen hoàn toàn trả `false`, cropped `SRC_Y16`/`SRC_H16`).
   - Kiểm thử `CoversScreenOpaquely` cho `NV12`/`NV21`/`XR24`/`XB24`/`RG16`/`AR24` (`None` vs `PreMultiplied`/`Coverage`), `planeAlpha < 65535`, và CRTC nhỏ hơn màn hình.
5. **`TC_DRM_22_MultiPlane_800x1280_RealisticCameraOverlay_StagedParity`:**
   - Mô phỏng chuẩn bố cục `800×1280` thật trên `192.168.21.59` (`Plane 74 NV12` `800×1280`, `pitch=832`, `offset1=1064960`, `Bt601 Limited` + `Plane 59 AR24` `800×1280`, `pitch=3200`, `PreMultiplied` có lỗ trong suốt camera + viền bán trong suốt + UI đục) chạy 2 lần qua `CopyMappedRowsToStaging` (xác nhận tái sử dụng cùng `byte[]` ở lần 2) + 1:1 fast-paths, đối chiếu **byte-for-byte toàn bộ `4,096,000` bytes** với đường không stage (`allowFastPath: false`).

### 4.5. Ràng buộc cứng bàn giao cho Step 2 (`senior-developer`)
- **Cấm tuyệt đối:** Không sửa bất kỳ file nào trong `IPGS.RemoteControl.WinAgent/`, `IPGS.RemoteControl.ZcuAgent/`, hoặc `IPGS.RemoteControl.CcuClient/`.
- **Quy tắc code:** Giữ nhỏ gọn, không trùng lặp bảng hệ số YUV hay logic `DrmPrimeHandleToFD`/`Mmap`/`DMA_BUF_IOCTL_SYNC`; giữ nguyên toàn bộ comment/docstring giải thích lý do non-obvious.
- **Lệnh verify bắt buộc trước `/verify-pr`:**
  1. `dotnet build IPGS.RemoteControl.sln -v minimal` (0 Error)
  2. `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Cluster=C14-ArmDrm"` (`22/22` Passed)
  3. `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"` (0 Failed)
  4. `dotnet publish IPGS.RemoteControl.ArmDrmAgent\IPGS.RemoteControl.ArmDrmAgent.csproj -c Release -r linux-arm64 --self-contained true -v minimal` (0 Error)
  5. `git status --short` xác nhận 0 file bị sửa trong `WinAgent/`, `ZcuAgent/`, `CcuClient/`.
