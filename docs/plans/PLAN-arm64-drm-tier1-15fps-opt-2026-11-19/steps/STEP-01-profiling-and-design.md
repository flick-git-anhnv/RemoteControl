---
step: 01
title: Live Profiling Benchmark trên 192.168.21.59 & Thiết kế Kiến trúc Tier 1 (15–22 FPS)
agent: task-planner, tech-lead
status: done
started: 2026-11-19
completed: 2026-11-19
---

# STEP 01: Live Profiling Benchmark trên `192.168.21.59` & Thiết kế Kiến trúc Tier 1 (`15–22 FPS`)

## 1. Mục tiêu
1. Đo chi tiết từng micro-stage của luồng Camera-On hiện tại (`v4.9`) trực tiếp trên board `192.168.21.59` bằng harness độc lập (`CamProf`, không sửa file production).
2. Kiểm chứng thực nghiệm tại board các giả thuyết tăng tốc Tier 1:
   - Thư viện `/oem/usr/lib/libturbojpeg.so` (`libjpeg-turbo 2.0.2` với ARM64 NEON `jsimd_neon`).
   - Tập lệnh ARM64 `AdvSimd` cho `CompositeYuvRows1To1` (`NV12`/`NV21`) và `CompositeRgbRows1To1` (`AR24`).
   - Hành vi thật của `Plane 59 AR24` (`FB_ID` change rate, in-place mutation rate, alpha histogram, active row bounding box) và `Plane 74 NV12`.
   - Hiệu quả overlap `convNv12_NEON ∥ stageAr24` và mô phỏng trực tiếp Async 2-Stage Pipeline (`Capture ∥ Encode`).
3. Chốt kiến trúc Tier 1 (`~15–22 FPS`) kèm đánh giá ranh giới cô lập (`Option A` vs `Option B`), ngân sách RAM/CPU/FD, và Handoff Payload chi tiết cho Step 2.

---

## 2. Kết quả Live Profiling thực nghiệm trên `192.168.21.59`

### 2.1. Điều kiện đo & Phát hiện môi trường hệ thống
- **Phần cứng & OS:** Rockchip RV1126B-P (`4× Cortex-A53 @ 1608 MHz`), `986 MiB` RAM (Swap `0`), Debian GNU/Linux 13 (`trixie`, `aarch64`), màn hình `DSI-1` `800×1280` (`CRTC 73`).
- **Trạng thái nền:** `ilocker-fb.service` (`active`, `ILocker.App` đang bật màn hình camera `FaceIdentityViewModel`, `~65–87%` của 1 core, `~330 MB` RSS), `rkipc` (`~17.4%` của 1 core, `~91 MB` RSS), `ipgs-remote-agent.service` ở trạng thái idle sau khi tap mở màn hình (`0%` streaming load).
- **2 phát hiện môi trường cực kỳ giá trị trong lúc profiling:**
  1. **`/tmp` là `tmpfs` chia sẻ RAM vật lý (`493 MiB`, đã chứa sẵn `142 MiB` gồm `ilocker_latest_arm64.deb` `148 MB`):** Khi bung binary test self-contained `~75 MB` vào `/tmp`, bộ nhớ trống tụt xuống làm kernel OOM killer giết `ILocker.App` (ở lần thử đầu tiên trước khi dời harness sang `/var/tmp` trên đĩa `/dev/root`). Khi chuyển harness sang `/var/tmp` (`1.7 GB` disk trống), `ilocker-fb` (`PID 3711`) và `ipgs-remote-agent` (`PID 725`) chạy hoàn toàn ổn định với **`218–293 MiB` RAM khả dụng**.
  2. **Bẫy `LD_LIBRARY_PATH=/oem/usr/lib` phá `libSkiaSharp.so`:** Shell SSH mặc định có `LD_LIBRARY_PATH=/oem/usr/lib:/usr/lib:/lib`, khiến `libfontconfig.so.1` tải `/oem/usr/lib/libfreetype.so.6` bản cũ và làm `SkiaSharp` crash (`undefined symbol: FT_Set_Var_Design_Coordinates`). Ngược lại `systemd` unit `ipgs-remote-agent.service` có `LD_LIBRARY_PATH` rỗng nên `SkiaSharp` hoạt động bình thường. Do đó `ArmDrmAgent` **tuyệt đối không** sửa `LD_LIBRARY_PATH`; chỉ tải trực tiếp `"/oem/usr/lib/libturbojpeg.so"` qua `NativeLibrary.TryLoad` (vốn chỉ phụ thuộc `libc.so.6` `GLIBC_2.17`).

### 2.2. Số liệu từng giai đoạn Camera-On (`Run 1: n=101 khung`, `Run 2: n=20 khung`, `Q=70`)

Metadata DRM thực tế thu được trên `192.168.21.59`:
- **`Plane 74` (`zpos=0`):** `fourcc=0x3231564E ('NV12')`, `800×1280`, `handles=[1,1]`, `pitches=[832,832]`, `offsets=[0,1064960]`, `mod=0x0`, `flags=0x2`, `alpha=65535`, `blend=PreMultiplied`, `enc=Bt601`, `rng=Limited`, `src=(0,0,800×1280)`, `crtc=(0,0,800×1280)` → `used1To1FastPath_Nv12: true=101, false=0`.
- **`Plane 59` (`zpos=1`):** `fourcc=0x34325241 ('AR24')`, `800×1280`, `handles=[1,0]`, `pitches=[3200,0]`, `offsets=[0,0]`, `mod=0x0`, `flags=0x2`, `alpha=65535`, `blend=PreMultiplied`, `src=(0,0,800×1280)`, `crtc=(0,0,800×1280)` → `used1To1FastPath_Ar24: true=101, false=0`.
- **SIMD khả dụng:** `AdvSimd.IsSupported = True`, `AdvSimd.Arm64.IsSupported = True`.

| Giai đoạn đo | Avg (`n=101`) | P50 (`n=101`) | P95 (`n=101`) | Max (`n=101`) | Avg (`n=20` Run 2) | Ghi chú |
|---|---|---|---|---|---|---|
| `kmsCollectMs` | `0.75 ms` | `0.19 ms` | `1.10 ms` | `34.59 ms` | `2.83 ms` (`p50=0.26`) | `GetCrtc` + `ObjectGetProperties` + `Sort` |
| `stageNv12Ms` | `14.62 ms` | `13.13 ms` | `19.83 ms` | `118.60 ms` | `18.26 ms` (`p50=12.82`) | `GetFB2=0.05 ms`, `prime+copy=13.92 ms` |
| `convNv12Ms` (Scalar 1:1) | `27.83 ms` | `27.14 ms` | `33.88 ms` | `78.31 ms` | `31.77 ms` (`p50=29.73`) | Cũ (pairwise scalar) |
| `stageAr24Ms` | `34.94 ms` | `34.24 ms` | `43.78 ms` | `55.05 ms` | `38.79 ms` (`p50=38.08`) | `GetFB2=0.13 ms`, `prime+copy=34.76 ms` |
| `blendAr24Ms` (`ulong` 1:1) | `8.31 ms` | `7.46 ms` | `10.69 ms` | `33.32 ms` | `9.18 ms` (`p50=8.14`) | Đọc 8-byte `ulong` |
| `compareMs` (`FrameChangeDetector`) | `4.55 ms` | `3.83 ms` | `7.19 ms` | `25.01 ms` | `6.27 ms` (`p50=6.25`) | **`changed = 101/101` (`100%`)** khi camera bật |
| `skiaEncodeMs` (`Q=70`) | `44.30 ms` | `38.19 ms` | `50.68 ms` | `475.13 ms` | `61.91 ms` (`p50=40.53`) | `avg = 55.36 KB/frame` (`Home`: `33.84 ms`, `68.4 KB`) |
| `turboJpegFastMs` (`Q=70`, `FASTDCT \| NOREALLOC`) | **`18.93 ms`** | **`18.61 ms`** | **`22.02 ms`** | `30.24 ms` | **`19.82 ms`** (`p50=18.53`) | **`avg = 61.21 KB/frame`** (`Home`: **`17.11 ms`**) |
| `turboJpegAccMs` (`Q=70`, `NOREALLOC`) | `18.41 ms` (`n=20`) | `18.12 ms` | `25.47 ms` | `25.47 ms` | `19.42 ms` (`n=4`) | `avg = 60.98 KB/frame` |
| `totalSerial (Skia + Cmp)` | `135.31 ms` | `125.72 ms` | `154.48 ms` | `817.23 ms` | `169.00 ms` (`p50=139.91`) | Khớp `6.88–7.1 FPS` trước tối ưu |
| `totalSerial (TJ + NoCmp)` | `105.39 ms` | `101.64 ms` | `120.91 ms` | `338.38 ms` | `120.65 ms` (`p50=111.90`) | Chưa có NEON & Async Pipeline |
| `overlap(convNV12 ∥ stageAR24) + blend` | — | — | — | — | `84.95 ms` (`p50=63.00`, `min=47.23`) | Bao gồm cả overhead `Task.Run` + `CopyTo` trong benchmark |

**Kiểm chứng chất lượng ảnh TurboJPEG vs SkiaSharp (`Q=70`, `800×1280`):**
- Run 1: `Skia = 58,776 B` vs `TJFast = 64,820 B` → **`meanChannelMaxDiff = 0.41`**, `maxDiff = 18`.
- Run 2: `Skia = 43,793 B` vs `TJFast = 50,670 B` → **`meanChannelMaxDiff = 0.33`**, `maxDiff = 16`.

### 2.3. Telemetry `Plane 59 AR24`, `Plane 74 NV12` & Microbenchmark NEON (`AdvSimd.Arm64`)

| Hạng mục Telemetry / Microbenchmark | Kết quả đo thực tế (`n=101` Run 1 / `n=20` Run 2) | Kết luận thiết kế |
|---|---|---|
| `plane59_distinct_fbIds` | `[97, 100]` (double-buffered) | Avalonia xoay vòng 2 FB_ID |
| `plane59_fbId_change_rate` | `53/100` (**`53.00%`**) / `12/19` (`63.16%`) | Không đổi FB_ID vẫn vẽ đè |
| `plane59_sameFb_mutation_rate` | `45/47` (**`95.74%`**) / `7/7` (`100.00%`) | **CẤM cache `Plane 59` theo `FbId`** (sẽ làm đơ thanh quét & đồng hồ đếm ngược!) |
| `plane59_any_content_changed` | `98/100` (**`98.00%`**), `avg=111.03` rows (`p50=105`, `max=362`) | UI cập nhật liên tục bởi thanh quét xanh |
| `plane59_alpha_histogram` (`103,424,000` px) | **`a=0: 92.97%`**, `a=255: 1.64%`, `a=1..254: 5.39%` | 93% diện tích trong suốt! |
| `plane59_active_bbox` & bands | `X=[20..779], Y=[16..882]`, `activeRows=46.15%`, bands `[16..132], [317..382], [430..739], [742..753], [757..769], [817..882]` | Không hardcode crop vì toast/nút lỗi có thể hiện ở đáy |
| `plane74_fbId_change_rate` & same-FB mutation | `[101..104]`, `76.00%` đổi FB_ID, `24/24` (`100%`) đổi bytes | Camera thay đổi 100% frame |
| **NEON `NV12 1:1` (`30` iters trên frame thật)** | **Scalar = `25.70 ms` (Run 1) / `28.49 ms` (Run 2) → NEON = `10.72 ms` / `11.32 ms` (`~2.5×` nhanh hơn), `0 / 4,096,000` byte sai khác (`EXACT MATCH`)!** | **INCLUDE** bắt buộc trong `DrmPixelConverter` |
| **NEON `AR24 16px-skip` (`MaxAcross`) vs `Scalar-ulong`** | **`Scalar-ulong = 7.35 ms` / `8.37 ms` vs `NEON-16px-skip = 8.35 ms` / `9.68 ms` (`0` diff)** | **REJECT `MaxAcross`**, giữ `Scalar-ulong` và mở rộng **4× `ulong` unrolled (`8 px` / 1 nhánh)** |
| **Tier 1 Live Async 2-Stage Sim (`6.05s`)** | **`113` frames = `18.68 FPS`** (`Capture p50=35.76ms, avg=49.57ms` ∥ `TurboJPEG p50=20.96ms, avg=24.69ms`) | Khẳng định khả thi **15–22 FPS** khi kết hợp NEON + Overlap + TurboJPEG + 2-Stage Async |

---

## 3. Quyết định Kiến trúc Tier 1 (`~15–22 FPS`)

### 3.1. Phân tích Ranh giới Cô lập (`ZcuAgent` vs `ArmDrmAgent`) — Option A vs Option B

| Tiêu chí | Option A (Extract `IScreenCaptureBroadcaster` + `SkipChangeDetection` trong `ZcuAgent/`) | Option B (`ZcuAgent/` 0-byte untouched, chỉ sửa `ArmDrmAgent/`) |
|---|---|---|
| Ảnh hưởng `WinAgent/`, `CcuClient/`, `CcuUI/` | **`0` byte sửa** | **`0` byte sửa** |
| Ảnh hưởng `ZcuAgent/` | Rất nhỏ (~15 dòng): 1 interface 4 member (`IScreenCaptureBroadcaster`) + `bool SkipChangeDetection` mặc định `false` trên `CapturedFrame`. **0 thay đổi hành vi** trên X11/Win32 | `0` byte sửa |
| Bỏ `FrameChangeDetector` (`4.55 ms`) CHỈ khi camera bật, nhưng giữ tiết kiệm băng thông `0 KB/s` khi Home tĩnh | **Đạt 100%** (`SkipChangeDetection = isYuvActive`) | **Không làm được sạch** (nếu tắt `SkipUnchangedFrames` trong config sẽ spam ~1.5 MB/s liên tục trên Home tĩnh; nếu bật sẽ mất `4.55–6.27 ms/frame` vô ích khi camera bật) |
| Pipelining thực sự `Capture (Core A) ∥ Encode (Core B)` không trễ khung & không lãng phí speculative capture | **Đạt 100%** qua `ArmDrmPipelinedBroadcaster : BackgroundService, IScreenCaptureBroadcaster` | Bị chặn bởi vòng lặp đồng bộ `Capture() → HasChanged() → Encode()` trong `ScreenCaptureBroadcaster`; speculative capture trong `DrmScreenCapturer` gây trễ +1 frame & lãng phí CPU khi Home tĩnh |

**Quyết định chính thức:** Chọn **Option A** — cô lập tối đa, giữ `WinAgent/`, `CcuClient/`, `CcuUI/` nguyên vẹn 100%, giữ hành vi `ZcuAgent/` không đổi 100% (xác minh bằng full regression `C03-AgentStreaming` + toàn bộ `Status!=KnownDefect`), và mở khóa hoàn toàn kiến trúc Tier 1 trong `ArmDrmAgent/`.

### 3.2. Thành phần kỹ thuật Tier 1 (5 mũi nhọn hiệp lực)

1. **`AdvSimd.Arm64` Bit-Exact Vectorization cho `NV12`/`NV21` 1:1 (`DrmPixelConverter.cs`):**
   - Trong `CompositeYuvRows1To1`, sau căn lề `sx` chẵn, khi `AdvSimd.Arm64.IsSupported` và `i + 7 < dstW`, xử lý **8 pixel ngang/lượt**:
     - Đọc 8 byte `Y` → `ZeroExtendWideningLower` → `.AsInt16()` trừ `yBias` (`0` hoặc `16` ở signed `Int16` để an toàn khi `Y < 16`) → `MultiplyWideningLower` vào hai `Vector128<int>` (`yTermLo`, `yTermHi`) + `512` (chống tràn `Int16`, khớp bit-for-bit với `yC * (y - yBias) + 512`).
     - Đọc 8 byte `UV` → `AdvSimd.Arm64.UnzipEven`/`UnzipOdd` tách `D`/`E` theo `isNv21`, trừ `128`, nhân widening `Vector128<int>` (`rOff4`, `bOff4`, `gOff4`), nhân đôi `ZipLow`/`ZipHigh` cho cặp pixel ngang, cộng `yTermLo`/`Hi`, `ShiftRightArithmetic(..., 10)`, bão hòa `ExtractNarrowingSaturateLower/Upper` → `ExtractNarrowingSaturateUnsignedLower` `[0..255]`, trộn `(b8, g8, r8, 255)` bằng `ZipLow`/`ZipHigh` và ghi 32 byte bằng `AdvSimd.Store`.
     - Phần đuôi `< 8` pixel dùng lại vòng cặp 2 pixel + 1 pixel lẻ hiện có.
     - **Hiệu quả:** `27.83 ms → 10.72–11.32 ms`, sai khác `0 / 4,096,000` bytes!

2. **4× `ulong` Unrolled Sparse-Alpha trong `CompositeRgbRows1To1` (`DrmPixelConverter.cs`):**
   - Vì `92.97%` pixel của `Plane 59` có `alpha == 0` và `NEON MaxAcross` chậm hơn `ulong` trên Cortex-A53: xử lý **4 × `ulong` (`8` pixel = `32` byte)** mỗi vòng trước khi rơi về vòng 2-pixel `ulong`:
     - `((p0 | p1 | p2 | p3) & AlphaMask2) == 0` → nhảy qua 8 pixel chỉ bằng 1 nhánh.
     - `((p0 & p1 & p2 & p3) & AlphaMask2) == AlphaMask2` → ghi thẳng 4 `ulong` (8 pixel đục).
     - Ngược lại xử lý từng `ulong` theo fast-path 2-pixel hiện có (`Alpha == 0` / `Alpha == 255` / `BlendAlphaPixel`).
   - Toàn bộ chạy portable trên cả x64 & ARM64 (`TC_DRM_19` xác nhận bit-exact parity).

3. **Overlap `convNv12_NEON ∥ stageAr24` + Buffer Target Linh Hoạt (`DrmScreenCapturer.cs`):**
   - Tách bộ đệm staging thành `_rgbStagingBuffer` (`3.91 MiB`), `_yuvStagingY` (`1.02 MiB`), `_yuvStagingUv` (`0.51 MiB`) (tăng ròng **`+1.02 MiB`** so với `_stagingBuffer0`/`_stagingBuffer1` cũ) để `Plane 74 NV12` không bị `Plane 59 AR24` ghi đè trước khi convert!
   - Bổ sung `CapturedFrame? CaptureIntoBuffer(byte[] targetBuffer)` (giữ `Capture()` gọi với `_pixelBuffer` nội bộ để tương thích hoàn toàn `IScreenCapturer`):
     - Trong trường hợp phổ biến nhất (`2` active planes: `Plane[0]` là YUV và `Plane[1]` là RGB full-screen), ngay sau khi `TryStagePlane(Plane[0])` đóng hết `primeFd`/`mmap`, **Core C** (1 worker thread bền vững dùng `ManualResetEventSlim`/`AutoResetEvent`, không cấp phát `Task.Run` mỗi frame) thực hiện `CompositeStagedPlane(Plane[0] -> targetBuffer)` **SONG SONG** với **Core A** thực hiện `TryStagePlane(Plane[1])` (`~34.9 ms`).
     - Do `convNv12_NEON` (`~11 ms`) hoàn tất trước `stageAr24` (`~35 ms`) khoảng `24 ms`, toàn bộ chi phí convert `NV12` bị ẩn khỏi critical path!
     - Sau khi worker báo xong (`Wait()`), Core A chạy `CompositeStagedPlane(Plane[1] -> targetBuffer)` (`~5–7 ms`).
     - Fallback an toàn: nếu số plane ≠ 2, plane 0 không `CoversScreenOpaquely`, hoặc plane 0 không phải YUV (hoặc single-plane Home), chạy tuần tự như cũ không qua worker thread.
   - Đánh dấu `SkipChangeDetection = hasYuvPlane` trên `CapturedFrame` trả về: bỏ qua `4.55 ms` vô ích của `FrameChangeDetector` khi có video camera, nhưng giữ nguyên `SkipChangeDetection = false` khi màn hình Home tĩnh (`0 KB/s`).

4. **`ArmDrmTurboJpegEncoder` (`/oem/usr/lib/libturbojpeg.so` + Fallback `SkiaSharp`):**
   - Tạo `IPGS.RemoteControl.ArmDrmAgent/Capture/ArmDrmTurboJpegEncoder.cs` (`IFrameEncoder, IDisposable`):
     - Chỉ probe khi `OperatingSystem.IsLinux()` và `RuntimeInformation.ProcessArchitecture == Architecture.Arm64` (cho phép inject interface mock để test trên Windows x64).
     - Thử `NativeLibrary.TryLoad` theo thứ tự: `"/oem/usr/lib/libturbojpeg.so"`, `"libturbojpeg.so.0"`, `"libturbojpeg.so"` (**không** thay đổi `LD_LIBRARY_PATH`).
     - Dùng `delegate* unmanaged[Cdecl]` gọi `tjInitCompress`, `tjBufSize`, `tjCompress2(..., TJPF_BGRX=3, ..., TJSAMP_420=2, quality, TJFLAG_FASTDCT | TJFLAG_NOREALLOC)`, `tjGetErrorStr2`, `tjDestroy`.
     - Preallocate `_jpegBuffer` kích thước `>= tjBufSize(w, h, TJSAMP_420)` (`~2.93 MiB` cho `800×1280`, `0` alloc/frame — G009).
     - Nếu thiếu thư viện, `tjInitCompress == 0`, hoặc `tjCompress2 != 0`: log cảnh báo 1 lần và tự động fallback sạch sang `JpegEncoder` (`SkiaSharp`).
     - `Dispose()`: giải phóng `_tjHandle` (`tjDestroy`), `NativeLibrary.Free`, và dispose fallback encoder.

5. **Async 2-Stage Pipeline (`ArmDrmPipelinedBroadcaster.cs`):**
   - Tạo `IPGS.RemoteControl.ArmDrmAgent/Capture/ArmDrmPipelinedBroadcaster.cs` (`BackgroundService, IScreenCaptureBroadcaster`):
     - Quản lý **2 ping-pong buffers cố định** `_pixelBuffers[2]` (chỉ cấp phát lazy khi có subscriber đầu tiên; giải phóng/trim khi dừng) với **strict single-owner handoff** qua 2 hàng đợi / slot (`freeSlots` ↔ `encodeQueue`):
       - **Stage 1 (Capture Loop):** Ngủ `0%` CPU khi `_subscribers.IsEmpty`. Lấy `bufIdx` từ `freeSlots` → gọi `DrmScreenCapturer.CaptureIntoBuffer(_pixelBuffers[bufIdx])` → nếu `!frame.SkipChangeDetection`, chạy `FrameChangeDetector.HasChanged` (nếu không đổi và `< StaticRefreshMs`, trả ngay `bufIdx` vào `freeSlots`, không đánh thức Stage 2!) → ngược lại đẩy `(bufIdx, width, height, targetQuality)` vào `encodeQueue` (dung lượng 1–2, backpressure tự nhiên không drop mất buffer đang giữ).
       - **Stage 2 (Encode & Broadcast Loop):** Nhận `(bufIdx, w, h, q)` → gọi `_encoder.EncodeJpeg(frame, q)` (`CopyingFrameEncoder` tạo slice `~61 KB` JPEG) → **ngay lập tức** trả `bufIdx` về `freeSlots` → gửi `BroadcastFrame` tới tất cả `_subscribers` (`Channel<BroadcastFrame>(1, DropOldest)`).
     - Khi dừng/hủy (`stoppingToken`), hoàn tất `encodeQueue`, đợi Stage 2 thoát sạch, giải phóng mọi tài nguyên không để lại zombie thread.
   - Cập nhật `ArmDrmAgent/Program.cs`: đăng ký `DrmScreenCapturer` (singleton `IScreenCapturer` + concrete), `ArmDrmTurboJpegEncoder` bọc bởi `CopyingFrameEncoder`, và `ArmDrmPipelinedBroadcaster` làm `IScreenCaptureBroadcaster` + `IHostedService`.

### 3.3. Dự toán Hiệu năng & Ngân sách Tài nguyên (G002, G003, G009)

- **Critical Path Camera-On (`800×1280`, `Q=70`):**
  - Stage 1 (Capture): `kmsCollect (0.75 ms)` + `stageNv12 (14.6 ms)` + `max(stageAr24 34.9 ms, convNv12_NEON 11.0 ms)` (`~35.0 ms`) + `blendAr24_4xUlong (~5.5–7.5 ms)` = **`~56–58 ms` avg** (`p50 ~ 53 ms`, `min ~ 46 ms`) → **`17.2–18.8 FPS` avg, đỉnh `~21–22 FPS`**.
  - Stage 2 (Encode ∥ Stage 1): `ArmDrmTurboJpegEncoder` **`~18.9 ms` avg** (`p50 = 18.6 ms`), ẩn hoàn toàn sau Stage 1!
  - `FrameChangeDetector`: **`0.00 ms`** khi camera bật; vẫn giữ **`0 KB/s`** băng thông khi Home tĩnh (`StaticRefreshMs = 2000 ms`).
  - **Home tương tác (single-plane đổi liên tục):** `Stage 1 (~25–30 ms)` ∥ `TurboJPEG (17.1 ms)` → **`~22–30 FPS`** (theo trần `TargetFps`).
- **Ngân sách RAM ròng tăng thêm so với `v4.9`:**
  - 2nd ping-pong `_pixelBuffers[1]`: `+3.91 MiB`
  - Tách `_yuvStagingY`: `+1.02 MiB` (`_rgbStagingBuffer` `3.91 MiB` + `_yuvStagingUv` `0.51 MiB` vốn đã có)
  - `_jpegBuffer` trong `ArmDrmTurboJpegEncoder` (`tjBufSize(800,1280,420)`): `+2.93 MiB`
  - **Tổng tăng thêm cố định: `+7.86 MiB`** (tổng RSS dự kiến `~68–72 MiB` / `218–293 MiB` RAM khả dụng; 0 LOH allocation/frame; tránh được bộ đệm codec của SkiaSharp khi TurboJPEG active).
- **FD / DMA-BUF:** Giữ nguyên bất biến tối đa `1` `primeFd` mở đồng thời, `0` leak FD/DMA-BUF (`dmabuf = 0`).

---

## 4. Handoff Log & Payload cho Step 2 (`senior-developer`)

**Thực hiện bởi:** Task Planner & Tech Lead (L3) | **Ngày:** 2026-11-19 | **Trạng thái:** ✅ Hoàn thành thiết kế Tier 1, bàn giao cho Step 2

### 4.1. Danh sách file ĐƯỢC PHÉP sửa / thêm
1. **`IPGS.RemoteControl.ZcuAgent/` (chỉ interface extraction tối thiểu, 0 thay đổi hành vi):**
   - `Interfaces.cs`: thêm `public bool SkipChangeDetection { get; init; }` vào `CapturedFrame`; thêm `internal interface IScreenCaptureBroadcaster` (`ActiveSubscribersCount`, `ScreenSize`, `Subscribe(string)`, `Unsubscribe(string)`).
   - `Capture/ScreenCaptureBroadcaster.cs`: implement `IScreenCaptureBroadcaster`; tại dòng kiểm tra change-detection dùng `var changed = detector is null || frame.SkipChangeDetection || HasFrameChanged(detector, frame);`.
   - `Net/TcpServer.cs` & `Net/ClientSession.cs`: đổi kiểu field/ctor parameter từ `ScreenCaptureBroadcaster` sang `IScreenCaptureBroadcaster`.
2. **`IPGS.RemoteControl.ArmDrmAgent/`:**
   - `Capture/DrmPixelConverter.cs`: nâng cấp `CompositeYuvRows1To1` với nhánh `AdvSimd.Arm64.IsSupported` (`Vector128<int>` bit-exact); nâng cấp `CompositeRgbRows1To1` với khối 4× `ulong` (`8 px`) cho `AR24` `PreMultiplied`/`Coverage`.
   - `Capture/DrmScreenCapturer.cs`: tách `_rgbStagingBuffer`, `_yuvStagingY`, `_yuvStagingUv`; thêm `CaptureIntoBuffer(byte[] targetBuffer)` và `IsLastCaptureYuv` / `CaptureIntoBuffer(byte[] targetBuffer, out bool skipChangeDetection)`; triển khai persistent single worker overlap `convNv12_NEON ∥ stageAr24` cho trường hợp 2 planes (`Plane[0]` YUV `CoversScreenOpaquely` + `Plane[1]` RGB); gán `SkipChangeDetection = hasYuv`; dọn sạch worker thread + toàn bộ buffers trong `Dispose()`.
   - `Capture/ArmDrmTurboJpegEncoder.cs` (**MỚI**): P/Invoke `NativeLibrary.TryLoad` `/oem/usr/lib/libturbojpeg.so` (`TJPF_BGRX=3`, `TJSAMP_420=2`, `TJFLAG_FASTDCT | TJFLAG_NOREALLOC`), fallback tự động sang `JpegEncoder` (`SkiaSharp`), hỗ trợ mock interface cho unit test trên Windows, `Dispose()` gọi `tjDestroy`.
   - `Capture/ArmDrmPipelinedBroadcaster.cs` (**MỚI**): `BackgroundService, IScreenCaptureBroadcaster`, strict 2-buffer ping-pong (`_pixelBuffers[2]`), Stage 1 Capture ∥ Stage 2 Encode & Broadcast, hỗ trợ `SkipChangeDetection`, zero-CPU khi `ActiveSubscribersCount == 0`, sạch khi shutdown/dispose.
   - `Program.cs`: wire `DrmScreenCapturer`, `CopyingFrameEncoder(new ArmDrmTurboJpegEncoder(...))`, và `ArmDrmPipelinedBroadcaster`.
3. **`IPGS.RemoteControl.Tests/` (Rule R16 — giữ nguyên `TC_DRM_01`..`22`, bổ sung `TC_DRM_23`..`28`):**
   - `IPGS.RemoteControl.Tests.csproj`: link thêm `ArmDrmAgent/Capture/ArmDrmTurboJpegEncoder.cs` và `ArmDrmAgent/Capture/ArmDrmPipelinedBroadcaster.cs` (cẩn thận không kéo `ArmDrmAgent/Program.cs`).
   - `ArmDrmAgentTests.cs` (`[Trait("Cluster", "C14-ArmDrm")]`):
     - **`TC_DRM_23_ArmDrmTurboJpegEncoder_FallbackToSkiaWhenNativeUnavailable_ProducesValidJpeg`:** Khi native không sẵn có (Windows x64 hoặc đường dẫn giả), tự động fallback sang `SkiaSharp` `JpegEncoder`, trả về JPEG hợp lệ (`0xFF 0xD8 ... 0xFF 0xD9`), kích thước đúng, và gọi `Dispose()` an toàn.
     - **`TC_DRM_24_ArmDrmTurboJpegEncoder_NativeSuccessAndFailureFallback_Mocked`:** Mock `ITurboJpegApi` (hoặc delegate) kiểm tra gọi đúng `TJPF_BGRX`, `TJSAMP_420`, `TJFLAG_FASTDCT | TJFLAG_NOREALLOC`, `quality` clamp `[1..100]`, buffer reuse không realloc lặp lại, và fallback sang SkiaSharp khi `tjCompress2` trả lỗi != 0 + gọi `tjDestroy` trong `Dispose()`.
     - **`TC_DRM_25_ArmDrmPipelinedBroadcaster_PingPongConcurrency_NoBufferCorruptionAndDropsGracefully`:** Dùng `MockCapturer` (ghi pattern định danh khác nhau cho mỗi frame + đếm concurrent overlap) và `MockEncoder` (xác minh toàn bộ pixel của frame đang encode KHÔNG bị capture loop ghi đè trong lúc encode chậm!), kiểm tra subscriber nhận frame hợp lệ và thứ tự tăng dần.
     - **`TC_DRM_26_ArmDrmPipelinedBroadcaster_ZeroSubscribersIdleAndCleanShutdown`:** Khi chưa có subscriber hoặc sau `Unsubscribe`, `Capture` dừng về `0` calls (0% CPU); `StopAsync` / `Dispose` kết thúc sạch trong `< 1s` không treo.
     - **`TC_DRM_27_SkipChangeDetection_SkipsCompareOnlyWhenFlaggedTrue`:** Kiểm tra cả `ArmDrmPipelinedBroadcaster` và `ScreenCaptureBroadcaster`: khi `SkipChangeDetection == true` và pixel giống hệt frame trước, `EncodeJpeg` vẫn được gọi mỗi frame (không tốn `FrameChangeDetector`); khi `SkipChangeDetection == false` (`Home` tĩnh), các frame giống hệt bị bỏ qua và chỉ gửi refresh sau `StaticRefreshMs`.
     - **`TC_DRM_28_CompositeRgbRows1To1_4xUlongUnrolled_BitExactParityWithGeneralPath`:** Bổ sung độ rộng lớn (`dstW = 33, 64, 129, 800`, `srcStartX = 1, 3`, `dstX0 = 3, 5`) với khối ≥ 8 pixel `alpha == 0`, khối ≥ 8 pixel `alpha == 255`, và khối pha tạp bán trong suốt (`PreMultiplied`, `Coverage`, `None`, `XR24`), kiểm tra **bit-exact parity** với `allowFastPath: false`.

### 4.2. Ràng buộc CỨNG cho Step 2 (`senior-developer` & `tech-lead`)
- **CẤM TUYỆT ĐỐI** sửa bất kỳ file nào trong `IPGS.RemoteControl.WinAgent/`, `IPGS.RemoteControl.CcuClient/`, `IPGS.RemoteControl.CcuUI/`.
- **CẤM TUYỆT ĐỐI** sửa `LD_LIBRARY_PATH` hoặc thêm tham chiếu trực tiếp vào `ArmDrmAgent.csproj` kéo thư viện ngoài.
- **Lệnh kiểm thử bắt buộc trước `/verify-pr`:**
  1. `dotnet build IPGS.RemoteControl.sln -c Release -v minimal` (`0` Error, `0` Warning).
  2. `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build -c Release --filter "Cluster=C14-ArmDrm"` (`28/28` Passed).
  3. `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build -c Release --filter "Cluster=C03-AgentStreaming"` (`0` Failed).
  4. `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build -c Release --filter "Status!=KnownDefect"` (`0` Failed).
  5. `dotnet publish IPGS.RemoteControl.ArmDrmAgent\IPGS.RemoteControl.ArmDrmAgent.csproj -c Release -r linux-arm64 --self-contained true -v minimal` (`0` Error).
  6. `git diff --name-only` xác nhận 0 file thuộc `WinAgent/`, `CcuClient/`, `CcuUI/`.
