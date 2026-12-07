---
step: 01
title: Phân tích Root Cause & Thiết kế Multi-Plane DRM Compositor + YUV NV12/NV21
agent: tech-lead, task-planner
status: done
started: 2026-11-18
completed: 2026-11-18
---

# STEP 01: Phân tích Root Cause & Thiết kế Multi-Plane DRM Compositor + YUV `NV12`/`NV21`

## 1. Mục tiêu
1. Đối chiếu dữ liệu thực nghiệm DRM đa lớp trên thiết bị thật `192.168.21.59` với mã nguồn hiện tại của `IPGS.RemoteControl.ArmDrmAgent`.
2. Chốt thiết kế kỹ thuật chi tiết cho:
   - Bổ sung ABI & P/Invoke atomic plane properties trong `LibDrmInterop.cs` (`aarch64` LP64, 0 leak).
   - Bộ chuyển đổi `NV12`/`NV21` + crop/scale (`SRC_*` → `CRTC_*`) + alpha compositing đa lớp theo `zpos`, `pixel blend mode`, `alpha` bằng **integer fixed-point** (0 rác heap LOH — G009) trong `DrmPixelConverter.cs` & `DrmScreenCapturer.cs`, vẫn bảo toàn **Fast Path ~2.74 ms/frame** khi chỉ có 1 plane RGB full-screen.
   - Bộ unit tests (`TC-DRM-12`..`TC-DRM-16`) và tiêu chí E2E thực tế trên `192.168.21.59`.

## 2. Phân tích Root Cause từ mã nguồn & thiết bị thật `192.168.21.59`
- **Thực trạng trên `192.168.21.59` (`/dev/dri/card0`, CRTC `73`, `800×1280`):**
  - `Plane 59` (`type=1` Primary, `zpos=1`, `pixel blend mode=0` Pre-multiplied, `alpha=65535`): lớp Avalonia UI (`AR24`). Khi mở màn hình camera, `ILocker.App` tô vùng khung camera bằng `alpha=0` (`[0, 0, 0, 0]` theo pre-multiplied alpha) để lộ lớp overlay bên dưới.
  - `Plane 74` (`type=0` Overlay, `zpos=0`): lớp video camera do `ILocker.DrmOutput.dll` commit qua `drmModeAddFB2` + `drmModeAtomicCommit` với định dạng `FourccNv12` (`NV12`), tọa độ đích `CRTC_X/Y/W/H`, vùng crop `SRC_X/Y/W/H` và `zpos`.
- **Nguyên nhân lỗi màn đen trên `ArmDrmAgent` hiện tại:**
  1. `DrmScreenCapturer.TryBindActiveOutput` (`DrmScreenCapturer.cs:266`) chỉ gọi `DrmSetClientCap(fd, DRM_CLIENT_CAP_UNIVERSAL_PLANES, 1)` mà chưa bật `DRM_CLIENT_CAP_ATOMIC = 3`, khiến `drmModeObjectGetProperties(..., DRM_MODE_OBJECT_PLANE)` không nhận đủ bộ thuộc tính atomic (`zpos`, `alpha`, `pixel blend mode`, `CRTC_*`, `SRC_*`, `COLOR_ENCODING`, `COLOR_RANGE`).
  2. `DrmScreenCapturer.GetActiveFramebufferId()` (`DrmScreenCapturer.cs:129-178`) chỉ đọc `crtc.BufferId` (`Plane 59` Primary) và trả về 1 `fbId` duy nhất; bỏ qua hoàn toàn `Plane 74` Overlay (`zpos=0`).
  3. `DrmScreenCapturer.Capture()` (`DrmScreenCapturer.cs:82-88`) chỉ trích `fb2.Handles[0]`, `fb2.Pitches[0]`, `fb2.Offsets[0]` và chỉ map `offset + pitch * height` byte — không hỗ trợ plane thứ 2 của `NV12`/`NV21`, không crop/scale, không blend đa lớp.
  4. `DrmPixelConverter` (`DrmPixelConverter.cs:11-16`) chỉ hỗ trợ RGB (`AR24`, `XR24`, `AB24`, `XB24`, `RG16`), không có `NV12`/`NV21` và compositing. Khi `JpegEncoder` nhận `Plane 59` (`AR24` có vùng `[0,0,0,0]`) với `SKAlphaType.Opaque`, vùng camera bị mã hóa thành màu đen thuần.

## 3. Đầu việc đã thực hiện trong Step 01
- Đọc và kiểm tra toàn bộ `LibDrmInterop.cs`, `DrmPixelConverter.cs`, `DrmScreenCapturer.cs`, `CopyingFrameEncoder.cs`, `JpegEncoder.cs`, `ArmDrmAgentTests.cs`, `RealDeviceE2ETests.cs` (`ArmDrmE2ETests`).
- Đối chiếu cấu trúc `IPGS.RemoteControl.Tests.csproj` (đã link sẵn `LibDrmInterop.cs`, `DrmPixelConverter.cs`, `DrmScreenCapturer.cs` vào project test) để đảm bảo các test `TC-DRM-12`..`TC-DRM-16` chạy được ngay trên Windows lẫn Linux mà không cần chỉnh cấu trúc `WinAgent` hay `ZcuAgent`.
- Tạo cấu trúc plan mới `docs/plans/PLAN-arm64-drm-camera-overlay-2026-11-18/` và chốt toàn bộ thiết kế chi tiết trong Handoff Log bên dưới.

---

## 4. Handoff Log

**Thực hiện bởi:** Tech Lead (L3) & Task Planner | **Ngày:** 2026-11-18 | **Trạng thái:** ✅ Hoàn thành (chưa sửa source C#, bàn giao đầy đủ cho Step 02)

### 4.1. Đặc tả ABI & Interop (`IPGS.RemoteControl.ArmDrmAgent/Interop/LibDrmInterop.cs`)

1. **Hằng số bổ sung:**
   - `public const ulong DRM_CLIENT_CAP_ATOMIC = 3;`
   - `public const uint DRM_MODE_OBJECT_PLANE = 0xEEEEEEEEu;`
   - `public const uint DRM_FORMAT_NV12 = 0x3231564Eu;` (`'NV12'` little-endian: Y plane full-res + interleaved `[U, V]` 2×2 chroma plane)
   - `public const uint DRM_FORMAT_NV21 = 0x3132564Eu;` (`'NV21'` little-endian: Y plane full-res + interleaved `[V, U]` 2×2 chroma plane)

2. **Struct ABI chuẩn `aarch64` LP64 (khớp 100% `Marshal.SizeOf` trên cả Linux ARM64 & Windows x64):**
   - `DrmModeObjProps` (`sizeof = 24` bytes):
     | Offset | Kiểu C# | Tên field | Mô tả ABI `xf86drmMode.h` |
     |---|---|---|---|
     | `0` | `uint` | `CountProps` | `uint32_t count_props` |
     | `4` | *(padding 4B)* | — | Căn lề con trỏ 8-byte trên LP64 |
     | `8` | `IntPtr` | `Props` | `uint32_t *props` |
     | `16` | `IntPtr` | `PropValues` | `uint64_t *prop_values` |
   - `DrmModePropRes` (`sizeof = 88` bytes):
     | Offset | Kiểu C# | Tên field | Mô tả ABI `xf86drmMode.h` |
     |---|---|---|---|
     | `0` | `uint` | `PropId` | `uint32_t prop_id` |
     | `4` | `uint` | `Flags` | `uint32_t flags` |
     | `8` | `fixed byte[32]` | `Name` | `char name[DRM_PROP_NAME_LEN]` (32B, null-terminated) |
     | `40` | `int` | `CountValues` | `int count_values` |
     | `44` | *(padding 4B)* | — | Căn lề con trỏ 8-byte |
     | `48` | `IntPtr` | `Values` | `uint64_t *values` |
     | `56` | `int` | `CountEnums` | `int count_enums` |
     | `60` | *(padding 4B)* | — | Căn lề con trỏ 8-byte |
     | `64` | `IntPtr` | `Enums` | `struct drm_mode_property_enum *enums` |
     | `72` | `int` | `CountBlobs` | `int count_blobs` |
     | `76` | *(padding 4B)* | — | Căn lề con trỏ 8-byte |
     | `80` | `IntPtr` | `BlobIds` | `uint32_t *blob_ids` |
   - `DrmModePropEnum` (`sizeof = 40` bytes — dùng đọc enum `pixel blend mode` / `COLOR_ENCODING` / `COLOR_RANGE` 1 lần khi init):
     | Offset | Kiểu C# | Tên field | Mô tả ABI `drm_mode_property_enum` |
     |---|---|---|---|
     | `0` | `ulong` | `Value` | `uint64_t value` |
     | `8` | `fixed byte[32]` | `Name` | `char name[DRM_PROP_NAME_LEN]` |

3. **P/Invoke `libdrm.so.2` bổ sung:**
   - `drmModeObjectGetProperties(int fd, uint objectId, uint objectType) → IntPtr`
   - `drmModeFreeObjectProperties(IntPtr ptr) → void`
   - `drmModeGetProperty(int fd, uint propertyId) → IntPtr`
   - `drmModeFreeProperty(IntPtr ptr) → void`

4. **Quy tắc cache & giải phóng tài nguyên (0 leak):**
   - Trong `DrmScreenCapturer.Initialize()` (sau khi gắn thành công `fd` + `crtcId`):
     - Gọi `DrmSetClientCap(fd, DRM_CLIENT_CAP_UNIVERSAL_PLANES, 1)` và `DrmSetClientCap(fd, DRM_CLIENT_CAP_ATOMIC, 1)`.
     - Đọc danh sách `uint[] _planeIds` từ `drmModeGetPlaneResources(fd)` (free bằng `drmModeFreePlaneResources` trong `finally`).
     - Quét `drmModeObjectGetProperties(fd, planeId, DRM_MODE_OBJECT_PLANE)` cho từng plane để dựng từ điển `Dictionary<uint, CachedPropMeta> _propMetaCache` ánh xạ `propId → (PropKind, propName, enumMap)` 1 lần duy nhất (`drmModeGetProperty` luôn bọc `try/finally { DrmModeFreeProperty(...); }`; `drmModeObjectGetProperties` luôn bọc `try/finally { DrmModeFreeObjectProperties(...); }`).
   - Trong `Capture()` **TUYỆT ĐỐI KHÔNG** gọi lặp `drmModeGetProperty`; chỉ tra từ điển `_propMetaCache` theo `propId` (nếu có `propId` lạ xuất hiện động, mới tra 1 lần rồi cache).

---

### 4.2. Thiết kế Multi-Plane Compositor & YUV Fixed-Point (`DrmPixelConverter.cs` + `DrmScreenCapturer.cs`)

#### A. Đọc danh sách plane đang active & sắp xếp
1. Với mỗi `planeId` trong `_planeIds`:
   - Gọi `drmModeObjectGetProperties(_drmFd, planeId, DRM_MODE_OBJECT_PLANE)` (bọc `try/finally { DrmModeFreeObjectProperties(...); }`).
   - Đọc bộ 15 thuộc tính cần thiết vào struct `DrmActivePlaneInfo`:
     - `FB_ID` (`uint`), `CRTC_ID` (`uint`): chỉ giữ plane thỏa `CRTC_ID == _crtcId && FB_ID != 0`.
     - `CRTC_X`, `CRTC_Y`: số nguyên 32-bit **có dấu** lưu trong `uint64_t` (`unchecked((int)(long)rawVal)`).
     - `CRTC_W`, `CRTC_H`: `(int)rawVal` (nếu property tồn tại mà `≤ 0` → skip plane; nếu property vắng mặt ở driver cũ → fallback `fb.Width`, `fb.Height`).
     - `SRC_X`, `SRC_Y`, `SRC_W`, `SRC_H`: **16.16 fixed-point** (`ulong rawVal`; nếu property tồn tại mà `SRC_W == 0 || SRC_H == 0` → skip plane; nếu vắng mặt → mặc định `(0, 0, (ulong)fb.Width << 16, (ulong)fb.Height << 16)`).
     - `zpos`: `uint` (mặc định `0`).
     - `alpha`: `uint` `0..65535` (mặc định `65535`).
     - `pixel blend mode`: ánh xạ theo tên enum từ `DrmModePropEnum` khi cache ở `Initialize()` (`"Pre-multiplied"` → `DrmBlendMode.PreMultiplied`, `"Coverage"` → `Coverage`, `"None"` → `None`), fallback giá trị số `0=PreMultiplied, 1=Coverage, 2=None` đúng với thực nghiệm `192.168.21.59`.
     - `COLOR_ENCODING`: ánh xạ enum `"ITU-R BT.601..."` → `Bt601`, `"ITU-R BT.709..."` → `Bt709`, fallback `0=Bt601, 1=Bt709`.
     - `COLOR_RANGE`: ánh xạ enum `"YCbCr limited range"` → `Limited`, `"YCbCr full range"` → `Full`, fallback `0=Limited, 1=Full`.
2. Nếu `_planeIds` trống hoặc `drmModeObjectGetProperties` trả `NULL` trên kernel quá cũ không có atomic cap → fallback về `GetActiveFramebufferId()` cũ (không regression).
3. Sắp xếp `_activePlanes` (dùng `List<DrmActivePlaneInfo>` tái sử dụng, `.Clear()` mỗi frame) tăng dần theo **`(Zpos, PlaneId)`** (không dùng LINQ để tránh cấp phát heap).

#### B. Phân nhánh Fast Path vs Multi-Plane / Scaled / NV12 Path
- **Fast Path (giữ nguyên ~2.74 ms/frame):**
  - Điều kiện đủ (`ShouldUseSinglePlaneFastPath`):
    1. `_activePlanes.Count == 1`
    2. `fb2` là RGB đơn lớp (`AR24`, `XR24`, `AB24`, `XB24`, `RG16` — **không** phải `NV12`/`NV21`)
    3. `fbWidth == screenW && fbHeight == screenH`
    4. `!hasCrtcRect || (crtcX == 0 && crtcY == 0 && crtcW == screenW && crtcH == screenH)`
    5. `!hasSrcRect || (srcX16 == 0 && srcY16 == 0 && srcW16 == ((ulong)fbWidth << 16) && srcH16 == ((ulong)fbHeight << 16))`
    6. `planeAlpha == 65535` (kể cả khi `blendMode == PreMultiplied/Coverage/None`, vì `ScreenCaptureBroadcaster`/`JpegEncoder` chụp ra mặt phẳng cuối với `SKAlphaType.Opaque` — trừ trường hợp chỉ 1 plane `AR24` có alpha nhỏ hơn 255? Thực tế khi chỉ có Primary `Plane 59` bình thường không bật camera, màn UI vẽ đục 100%, giữ đúng hành vi ~2.74 ms cũ).
  - Thực thi: gọi thẳng `ReadPrimeFramebuffer` + `DrmPixelConverter.ConvertToBgra8888`, **không** `Array.Fill` xóa nền, **không** chạy vòng blend pixel.

- **Multi-Plane / Scaled / Cropped / NV12 Path:**
  1. Đảm bảo `_pixelBuffer` đủ `screenW * screenH * 4` bytes; xóa vùng hoạt động về **đen đục `(0, 0, 0, 255)`** bằng `MemoryMarshal.Cast<byte, uint>(_pixelBuffer.AsSpan(0, needed)).Fill(0xFF000000u)` (SIMD fill tốc độ cao, 0 allocation).
  2. Duyệt từng plane trong `_activePlanes` theo thứ tự `(Zpos, PlaneId)` tăng dần:
     - Gọi `DrmModeGetFB2(_drmFd, plane.FbId)` (fallback `DrmModeGetFB` cho RGB cũ nếu `GetFB2` null).
     - Luôn bọc `CloseFb2Handles(ref fb2)` ở `finally` trong và `DrmModeFreeFB2(fb2Ptr)` ở `finally` ngoài (0 leak handle — G003).
     - **Xử lý mapping DMA-BUF cho `NV12` / `NV21` (hỗ trợ cả 1 GEM handle và 2 GEM handles):**
       - `chromaH = (fbHeight + 1) / 2`.
       - `reqLen0 = Offsets[0] + (long)Pitches[0] * fbHeight`.
       - `reqLen1 = Offsets[1] + (long)Pitches[1] * chromaH`.
       - `h1 = fb2.Handles[1] != 0 ? fb2.Handles[1] : fb2.Handles[0]`.
       - **Trường hợp 1 (`Handles[0] == h1` — chung 1 GEM buffer):**
         - `mapLen = Math.Max(reqLen0, reqLen1)`.
         - Export 1 `primeFd`, `Mmap` 1 lần với `mapLen`, `DMA_BUF_SYNC_START|READ`, truyền cùng `mapPtr` + `mapLen` làm cả plane 0 (`Offsets[0], Pitches[0]`) và plane 1 (`Offsets[1], Pitches[1]`), giải phóng trong `finally` (`SYNC_END`, `Munmap`, `Close`).
       - **Trường hợp 2 (`Handles[0] != h1` — 2 GEM buffer tách biệt):**
         - Export `primeFd0` → `Mmap` `reqLen0` → `SYNC_START` → Export `primeFd1` → `Mmap` `reqLen1` → `SYNC_START`, compositing trực tiếp không copy trung gian, giải phóng lồng `try/finally` đầy đủ cả 2 buffer.
     - **Trường hợp RGB (`AR24`, `XR24`, `AB24`, `XB24`, `RG16`):**
       - Map `Offsets[0] + (long)Pitches[0] * fbHeight`, gọi `DrmPixelConverter.CompositePlaneToBgra8888`.

#### C. Thuật toán Integer Fixed-Point YUV → BGRA8888, Crop/Scale & Blending (`DrmPixelConverter.cs`)

1. **Crop 16.16 + Scale + Safe Clipping (0 phép chia trong vòng lặp pixel, 0 rác heap):**
   - Tính vùng giao an toàn trên màn hình đích `[0..screenW, 0..screenH)`:
     ```csharp
     int dstX0 = Math.Max(0, crtcX);
     int dstY0 = Math.Max(0, crtcY);
     int dstX1 = Math.Min(screenW, crtcX + crtcW);
     int dstY1 = Math.Min(screenH, crtcY + crtcH);
     if (dstX0 >= dstX1 || dstY0 >= dstY1) return true; // Ngoài khung hình → an toàn
     ```
   - Bảo vệ bounds nguồn `srcX16/Y16/W16/H16` không vượt quá `[0..fbWidth, 0..fbHeight)` (`16.16`).
   - Dựng bảng ánh xạ cột `Span<int> xMap = dstW <= 2048 ? stackalloc int[dstW] : new int[dstW]` **1 lần trước vòng `dy`**:
     ```csharp
     for (int i = 0; i < dstW; i++)
     {
         int dx = dstX0 + i;
         int sx = (int)((srcX16 + ((long)(dx - crtcX) * srcW16) / crtcW) >> 16);
         xMap[i] = Math.Clamp(sx, 0, fbWidth - 1);
     }
     ```
   - Với mỗi hàng `dy` (`dstY0 .. dstY1 - 1`):
     ```csharp
     int sy = (int)((srcY16 + ((long)(dy - crtcY) * srcH16) / crtcH) >> 16);
     sy = Math.Clamp(sy, 0, fbHeight - 1);
     ```
   - Lưu ý: `xMap` loại bỏ **100% phép chia** trong vòng lặp ngang `1,024,000` pixels của khung `800×1280` và xử lý đồng nhất cả trường hợp 1:1, crop, upscale (`640×480 → 800×1280`), downscale (`1280×720 → 720×405`), `CRTC_X/Y < 0`, và vượt biên phải/dưới!

2. **Hệ số Integer Fixed-Point (`× 1024 >> 10`) cho `NV12` / `NV21`:**
   - `NV12`: `u = uvRow[uvX * 2]`, `v = uvRow[uvX * 2 + 1]`.
   - `NV21`: `v = uvRow[uvX * 2]`, `u = uvRow[uvX * 2 + 1]`.
   - Với `c = y - yBias`, `d = u - 128`, `e = v - 128` (`yBias = isFull ? 0 : 16`):
     - **BT.601 Limited** *(mặc định)*: `yC = 1192`, `rV = 1634`, `gU = 401`, `gV = 832`, `bU = 2066`.
     - **BT.601 Full**: `yC = 1024`, `rV = 1436`, `gU = 352`, `gV = 731`, `bU = 1815`.
     - **BT.709 Limited**: `yC = 1192`, `rV = 1836`, `gU = 218`, `gV = 546`, `bU = 2163`.
     - **BT.709 Full**: `yC = 1024`, `rV = 1613`, `gU = 192`, `gV = 479`, `bU = 1900`.
   - Công thức pixel (`clamp255` = `(uint)val <= 255 ? (byte)val : (val < 0 ? (byte)0 : (byte)255)`):
     - `yTerm = yC * c + 512`
     - `r = clamp255((yTerm + rV * e) >> 10)`
     - `g = clamp255((yTerm - gU * d - gV * e) >> 10)`
     - `b = clamp255((yTerm + bU * d) >> 10)`
   - Ghi nhận tối ưu cho Cortex-A53: có thể lưu cache `(uvIdx, rOff, gOff, bOff)` trên hàng ngang vì ảnh `NV12` khi `sx` cùng khối `sx >> 1` (ví dụ upscale hoặc 1:1 cặp pixel chẵn-lẻ) chia sẻ chung `d, e` → giảm 50%+ phép nhân chroma!

3. **Công thức Blending (`pixel blend mode` + `planeAlpha`) bằng integer `div255` không chia:**
   - Hàm `Div255(int x)` (`x ∈ [0..65025]`): `(x + 128 + ((x + 128) >> 8)) >> 8` (chính xác tuyệt đối cho mọi giá trị, 0 lệnh chia).
   - Quy đổi `planeAlpha` (`0..65535`) → `plA` (`0..255`): `(int)((planeAlpha * 255u + 32767u) / 65535u)` (tính 1 lần ngoài vòng lặp plane). Nếu `plA == 0` → bỏ qua toàn bộ plane ngay lập tức!
   - Với format không có alpha (`NV12`, `NV21`, `XR24`, `XB24`, `RG16`): pixel nguồn luôn coi `fgA = 255`; nếu `plA == 255` → **ghi trực tiếp `[B, G, R, 255]`** không đọc nền `dst`; nếu `plA < 255` → blend với `effA = plA`.
   - Với format có alpha (`AR24`, `AB24`):
     - **`DrmBlendMode.PreMultiplied` (`0`):**
       - Khi `plA == 255` (trường hợp chuẩn của `Plane 59` Avalonia):
         - `if (fgA == 0) continue;` *(tối ưu nhánh `a == 0` bỏ qua vùng camera)*
         - `if (fgA == 255) { dRow[i] = bgraOpaquePx; continue; }` *(tối ưu nhánh `a == 255` copy 32-bit trực tiếp)*
         - Ngược lại (`0 < fgA < 255`): `invA = 255 - fgA`; `outC = min(255, fgC + Div255(bgC * invA))`!
       - Khi `plA < 255`:
         - `effA = Div255(fgA * plA)` → nếu `fgA == 0` bỏ qua; ngược lại `fgScaled = Div255(fgC * plA)`, `invEffA = 255 - effA`, `outC = min(255, fgScaled + Div255(bgC * invEffA))`.
     - **`DrmBlendMode.Coverage` (`1`):**
       - `effA = (plA == 255) ? fgA : Div255(fgA * plA)`.
       - `if (effA == 0) continue;` (nhánh `a == 0`)
       - `if (effA == 255) { dRow[i] = bgraOpaquePx; continue; }` (nhánh `a == 255`)
       - Ngược lại: `invA = 255 - effA`; `outC = Div255(fgC * effA + bgC * invA)`.
     - **`DrmBlendMode.None` (`2`):**
       - Bỏ qua `fgA` pixel, chỉ dùng `effA = plA`:
         - `if (effA == 255) { dRow[i] = bgraOpaquePx; continue; }`
         - Ngược lại: `invA = 255 - effA`; `outC = Div255(fgC * effA + bgC * invA)`.
   - Mọi pixel đích sau blend luôn giữ kênh alpha `0xFF` (`255`) để tương thích tuyệt đối với `JpegEncoder` (`SKAlphaType.Opaque`).

---

### 4.3. Danh sách Test Cases bắt buộc bổ sung (`Step 02` & `Step 03`)

#### A. Unit Tests (`IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs`, `[Trait("Cluster", "C14-ArmDrm")]`)
- **`TC-DRM-12` (`TC_DRM_12_DrmObjectPropsStructs_LayoutMatchesAarch64Lp64`):**
  - Kiểm chứng `Marshal.SizeOf<LibDrmInterop.DrmModeObjProps>() == 24` và offsets (`CountProps=0`, `Props=8`, `PropValues=16`).
  - Kiểm chứng `Marshal.SizeOf<LibDrmInterop.DrmModePropRes>() == 88` và offsets (`PropId=0`, `Flags=4`, `Name=8`, `CountValues=40`, `Values=48`, `CountEnums=56`, `Enums=64`, `CountBlobs=72`, `BlobIds=80`).
  - Kiểm chứng `Marshal.SizeOf<LibDrmInterop.DrmModePropEnum>() == 40` (`Value=0`, `Name=8`) và hằng số `DRM_CLIENT_CAP_ATOMIC=3`, `DRM_MODE_OBJECT_PLANE=0xEEEEEEEE`, `DRM_FORMAT_NV12=0x3231564E`, `DRM_FORMAT_NV21=0x3132564E`.
- **`TC-DRM-13` (`TC_DRM_13_PixelConverter_Nv12AndNv21_ContiguousAndTwoPlaneWithPadding_Bt601AndBt709`):**
  - Test `NV12` 1-buffer contiguous (`Offset[1] = pitch0 * h`, không padding và có padding `pitch0 > w`, `pitch1 > w`) với 5 màu chuẩn (đen, trắng, đỏ, xanh lá, xanh dương) ở BT.601 Limited & Full, sai số RGB cho phép ≤ ±2 do làm tròn fixed-point 8-bit.
  - Test `NV12` 2-plane buffer tách rời hoàn toàn (`plane0 != plane1`) có offset & stride padding.
  - Test `NV21` (hoán đổi byte V/U ở plane chroma) không bị đảo màu xanh↔đỏ (red vẫn ra R≈255, B≈0; blue vẫn ra B≈255, R≈0).
  - Test BT.709 Limited trên màu đỏ/xanh lá/trắng/đen.
- **`TC-DRM-14` (`TC_DRM_14_PixelConverter_CropAndScaleNv12_AndSafeScreenClipping`):**
  - Crop 1 phần của `NV12` `1280×720` (dùng `SRC_X/Y/W/H` 16.16, ví dụ nửa phải `SRC_X = 640 << 16`, `SRC_Y = 360 << 16`, `SRC_W = 640 << 16`, `SRC_H = 360 << 16`) và scale lên `CRTC` `(40, 200, 720, 405)` trên màn `800×1280`: verify vùng trong `(40..760, 200..605)` mang đúng màu nửa phải-dưới nguồn, vùng ngoài vẫn là đen đục `(0,0,0,255)`.
  - Scale `NV12` `640×480` → `800×1280`.
  - Test clipping âm & vượt biên: `CRTC_X = -50, CRTC_Y = -30, CRTC_W = 200, CRTC_H = 100` và `CRTC_X = 750, CRTC_Y = 1230, CRTC_W = 200, CRTC_H = 100` trên màn `800×1280` — không throw, sample đúng phần lộ trong `[0..800, 0..1280)`.
- **`TC-DRM-15` (`TC_DRM_15_MultiPlaneCompositing_Nv12UnderlayAndAr24AlphaModes`):**
  - `Plane zpos=0` (`NV12` màu xanh lá/đỏ) + `Plane zpos=1` (`AR24`) trên cùng màn test:
    - Vùng `AR24` có `alpha=0` → lộ nguyên màu camera `NV12` bên dưới (không đen!).
    - Vùng `AR24` có `alpha=255` → che hoàn toàn bằng màu UI.
    - Vùng `AR24` có `alpha=128` → test cả `DrmBlendMode.PreMultiplied` (`0`), `DrmBlendMode.Coverage` (`1`), `DrmBlendMode.None` (`2`), và trường hợp `planeAlpha = 32768` (`< 65535`).
- **`TC-DRM-16` (`TC_DRM_16_PlaneSortingAndFastPathEligibility`):**
  - Test hàm sắp xếp plane theo `(Zpos, PlaneId)` tăng dần (bao gồm 2 plane cùng `zpos` thì `PlaneId` nhỏ đứng trước).
  - Test `ShouldUseSinglePlaneFastPath`:
    - `true` khi 1 plane RGB (`AR24`/`XR24`/`AB24`/`XB24`/`RG16`), full-screen, không crop/scale, `planeAlpha == 65535`.
    - `false` khi có ≥ 2 plane, hoặc format là `NV12`/`NV21`, hoặc `CRTC`/`SRC` có crop/scale, hoặc `planeAlpha < 65535`.

#### B. Kiểm thử thực tế trên `192.168.21.59` & Regression (`Step 03`)
1. Deploy `IPGS.RemoteControl.ArmDrmAgent` (`linux-arm64 --self-contained true`) lên `192.168.21.59`, đảm bảo **`ilocker-fb.service` không bị restart/gián đoạn**.
2. Chạy `ArmDrmE2ETests` (`E2E01`..`E2E09` với `RC_E2E_TARGETS`) trong trạng thái `ILocker.App` bình thường (`Plane 59` full-screen fast path).
3. Kiểm chứng thực nghiệm **2 DRM planes (`NV12` overlay `zpos=0` + `AR24` UI có vùng `alpha=0` `zpos=1`)** trên `/dev/dri/card0` thật của `192.168.21.59`:
   - Mở/kích hoạt camera trên `ILocker.App` (hoặc kiểm chứng trực tiếp bằng plane test/DRM nếu có cơ chế không phá `ilocker-fb.service`), chụp frame qua `ArmDrmAgent` → giải mã JPEG và xác minh tại tọa độ khung camera có pixel màu thực từ `Plane 74` (`NV12`) thay vì đen `(0,0,0)` và vùng nút UI xung quanh (`Plane 59` `AR24`) vẫn hiển thị sắc nét đúng vị trí!
4. Theo dõi `/proc/<pid>/fd` (0 rò rỉ PRIME FD / GEM handle), `VmRSS` (~91 MiB ổn định), thời gian capture mỗi frame.
5. Regression toàn `IPGS.RemoteControl.sln`, xác nhận `git diff` **0 thay đổi** trong `IPGS.RemoteControl.WinAgent/` và `IPGS.RemoteControl.ZcuAgent/`.

---

### 4.4. Ràng buộc cô lập & Quy tắc bàn giao cho Step 02
- **Cấm tuyệt đối:** Không sửa bất kỳ file nào trong `IPGS.RemoteControl.WinAgent/` và `IPGS.RemoteControl.ZcuAgent/`.
- **Quy chuẩn code:**
  - Nếu thêm helper/enum mới, đặt trong `LibDrmInterop.cs` / `DrmPixelConverter.cs` / `DrmScreenCapturer.cs` (đã link sẵn trong `IPGS.RemoteControl.Tests.csproj`), hoặc nếu thêm file `.cs` mới trong `ArmDrmAgent` thì nhớ link tương ứng vào `IPGS.RemoteControl.Tests.csproj`.
  - Giữ toàn bộ comment giải thích rõ lý do non-obvious và giữ nguyên các phương thức public/internal đang được `TC-DRM-01`..`11` gọi.
  - Trước khi kết thúc Step 02, Senior Developer chạy `dotnet build IPGS.RemoteControl.sln`, `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --filter "Cluster=C14-ArmDrm"`, `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --filter "Status!=KnownDefect"`, và `dotnet publish IPGS.RemoteControl.ArmDrmAgent\IPGS.RemoteControl.ArmDrmAgent.csproj -c Release -r linux-arm64 --self-contained true` (tất cả 0 error), gửi `/verify-pr` cho Tech Lead review.
