---
step: 01
title: Khảo sát & Thiết kế kiến trúc ArmDrmAgent + Lập Test Plan căn bản
agent: tech-lead, qa-lead
status: done
started: 2026-11-18
completed: 2026-11-18
---

# STEP 01: Khảo sát & Thiết kế kiến trúc `IPGS.RemoteControl.ArmDrmAgent` + Lập Test Plan căn bản

## 1. Mục tiêu
1. Xác minh chi tiết giao diện DRM/KMS (`/dev/dri/card0`, `libdrm.so.2`) và thiết bị evdev (`/dev/input/event0`) trên board đích `192.168.21.59` khi `ilocker-fb.service` (`/opt/ilocker/ILocker.App`) đang chạy.
2. Chốt thiết kế kỹ thuật chi tiết cho project mới `IPGS.RemoteControl.ArmDrmAgent` bảo đảm cô lập 100% khỏi `IPGS.RemoteControl.WinAgent` và `IPGS.RemoteControl.ZcuAgent`.
3. Chốt bộ Test Plan & Test Cases căn bản (Unit Tests + E2E Tests + Regression Tests) dựa theo chuẩn hiện có trong `IPGS.RemoteControl.Tests` (và kiểm tra hiện trạng `IPGS.RemoteControl.Tests.Core`).

## 2. Đầu việc chi tiết

### 2.1. Khảo sát code nền & giao diện dùng chung
- Đọc `code-graph/CODE-GRAPH.md` (R2), `IPGS.RemoteControl.ZcuAgent/Interfaces.cs`, `IPGS.RemoteControl.WinAgent/IPGS.RemoteControl.WinAgent.csproj`, `IPGS.RemoteControl.ZcuAgent/Program.cs`, `IPGS.RemoteControl.ZcuAgent/Net/ClientSession.cs`, `IPGS.RemoteControl.CcuClient/ZcuRemoteInstallerService.cs`.
- Xác nhận danh sách file shared của `ZcuAgent` có thể link trực tiếp vào `IPGS.RemoteControl.ArmDrmAgent.csproj` (tránh trùng lặp logic hoặc sửa nhầm `ZcuAgent`).
- Kiểm tra `IPGS.RemoteControl.Tests` (đặc biệt `WindowsAgentTests.cs`, `AgentSessionTests.cs`, `RealDeviceE2ETests.cs`) và xác nhận `IPGS.RemoteControl.Tests.Core` chỉ là thư mục build cũ còn sót hay còn file tham chiếu nào.

### 2.2. Khảo sát read-only trên thiết bị thật `192.168.21.59` (chốt phương án kỹ thuật chắc chắn)
- Kiểm tra thông số DRM/KMS thực tế khi `/opt/ilocker/ILocker.App` đang hiển thị trên `DSI-1` (`800x1280`):
  - Kiểm tra `sysfs` (`/sys/class/drm/card0-DSI-1/*`, `/sys/class/backlight/*`), `libdrm.so.2` symbols (`drmModeGetResources`, `drmModeGetPlaneResources`, `drmModeGetFB`, `drmModeGetFB2`, `drmModeGetCrtc`, `drmPrimeFDToHandle`), và cơ chế kernel cho phép process ngoài (`root`) đọc framebuffer DRM hiện hành (kể cả khi `ILocker.App` đang giữ DRM master trên `/dev/dri/card0` — kiểm tra `CAP_SYS_ADMIN` / `drmGetCap` / `drmModeGetFB2` / `prime_fd` `mmap` vs `DRM_IOCTL_MODE_GETFB2`).
- Kiểm tra `/dev/input/event0` (`goodix-ts`):
  - Đọc capability `EVIOCGBIT` / `EVIOCGABS` (dải tọa độ X/Y, slot `ABS_MT_POSITION_X/Y`, `ABS_MT_TRACKING_ID`, `BTN_TOUCH`) để thiết kế phép ánh xạ tọa độ chuột `(x, y)` trên `800x1280` thành chuỗi sự kiện evdev hợp lệ (Down → Move → Up).
  - Xác nhận phương án xử lý `IKeyboardInjector`: vì `# CONFIG_INPUT_UINPUT is not set` và board chỉ có `goodix-ts`, chốt hành vi an toàn (no-op + log cảnh báo 1 lần khi nhận key event, không văng exception làm rớt session).

### 2.3. Chốt tài liệu thiết kế kiến trúc & Test Plan
- Thiết kế từng thành phần của `IPGS.RemoteControl.ArmDrmAgent`:
  - `Interop/LibDrmInterop.cs` & `Capture/DrmScreenCapturer.cs` (`IScreenCapturer`): cơ chế capture, chuyển đổi định dạng pixel (XRGB8888/ARGB8888 → BGRA8888), xử lý thay đổi/re-acquire FB id khi `ILocker.App` swap buffer (double/triple buffering), giải phóng FD/handle tránh rò rỉ DRM handle / DMABUF (G003) và giữ RAM thấp (G002/G009).
  - `Capture/DrmFrameEncoder`: chọn `JpegEncoder` (SkiaSharp + `SkiaSharp.NativeAssets.Linux.ARM64` hoặc `TurboJpegEncoder` nếu board có `libturbojpeg.so.0` — kiểm tra trên board ở Step 1).
  - `Input/EvdevTouchMouseInjector.cs` (`IMouseInjector`) & `Input/NoopKeyboardInjector.cs` (`IKeyboardInjector`).
  - `Platform/ArmDrmMonitorProvider.cs`, `Platform/ArmDrmDesktopPlatformService.cs`, `Platform/ArmDrmClipboardService.cs`, `Platform/ArmDrmMachineLoadSampler.cs`.
  - `Program.cs` & `appsettings.json`: `AgentName = "ArmDrmAgent"`, tắt `AutoHeadlessResolution` (không gọi `xrandr`), cấu hình port `17600`, TLS `agent-tls.pfx`.
- Thiết kế luồng cài đặt trong `ZcuRemoteInstallerService.cs`:
  - Tiêu chí nhận diện nhánh `arm64` DRM (khi `uname -m` là `aarch64` hoặc `arm64`, không có `DISPLAY`/X11/Wayland, có `/dev/dri/card0`).
  - Xử lý khi `ZcuSetupWizardWindow` / `BulkActionWindow` truyền `PublishSourceDir` của `linux-x64` (`ZcuAgent`) vào `SshInstallerOptions` — tránh upload nhầm binary `x86_64`.
  - Cấu trúc đường dẫn & systemd service trên board (`root` vs user thường, unit system `ipgs-remote-agent.service` với `DOTNET_GCConserveMemory=5`, `MALLOC_ARENA_MAX=2`, bỏ `ufw` khi không cài, giữ `appsettings.json` & `agent-tls.pfx` theo G028).
- Chốt danh sách Test Cases căn bản:
  - **Unit Tests (`ArmDrmAgentTests`, `ArmDrmInstallerTests`):**
    1. Pixel format conversion & stride stripping → BGRA8888 đúng kích thước `800x1280`.
    2. Coordinate mapping / clamping `(x, y)` cho `goodix-ts` evdev (`ABS_MT` / `EV_SYN`).
    3. `ArmDrmClipboardService` in-memory set/get (kể cả tiếng Việt UTF-8) + `SetFiles`/`GetFilePathsAsync` an toàn.
    4. `ArmDrmMonitorProvider` & `ArmDrmDesktopPlatformService.GatherSystemInfoJson()` trả JSON hợp lệ (`os`, `arch=Arm64`, `cpu`, `memory`).
    5. `NoopKeyboardInjector` không throw khi nhận keysym/raw key và `ReleaseAllKeys()`.
    6. `ZcuRemoteInstallerService` nhận diện probe `aarch64` DRM vs `x86_64` X11 vs Windows; không dùng binary `linux-x64` cho `aarch64`; sinh JSON & systemd unit đúng.
  - **E2E Tests (`ArmDrmE2ETests` trong `RealDeviceE2ETests.cs`):**
    1. `E2E01_Connect_Tls_CorrectAgent` (`ArmDrmAgent/` + TLS).
    2. `E2E02_Frames_MatchScreenSize_AndAreJpeg` (`800x1280`, JPEG `0xFF 0xD8`, verify ảnh khác đen hoàn toàn).
    3. `E2E03_Fps_AndRtt_WithinLimits`.
    4. `E2E04_Clipboard_RoundTrip_Vietnamese`.
    5. `E2E05_File_UploadDownload_RoundTrip` (2 MB SHA-256).
    6. `E2E06_SysInfo_And_Monitors_Respond`.
    7. `E2E07_PrivacyMode_TurnsOnThenOff` (theo cấu hình `TestPrivacy`).
    8. `E2E08_WrongToken_Rejected_ThenCorrectTokenWorks`.
    9. `E2E09_Reconnect_AfterDisconnect`.
  - **Regression Tests:** Toàn bộ test suite `IPGS.RemoteControl.sln` (`dotnet test`).

## 3. Tiêu chí hoàn thành (Definition of Done)
- Không sửa code ứng dụng trong Step 01; chỉ hoàn thiện tài liệu thiết kế kỹ thuật & test plan (ghi trực tiếp kết quả khảo sát vào Handoff Log của Step 01 hoặc doc thiết kế liên quan).
- Mọi giả định kỹ thuật về DRM capture & `/dev/input/event0` trên `192.168.21.59` đã được kiểm chứng bằng thực nghiệm/lệnh đọc trên thiết bị thật.

## 4. Handoff Log

**Thực hiện bởi:** Tech Lead (L3) + QA Lead (L3) | **Ngày:** 2026-11-18 | **Trạng thái:** ✅ Hoàn thành (chưa sửa bất kỳ file source C# nào)

### 4.1. Kết quả khảo sát code nền & danh sách file dùng chung

1. **Xác nhận `IPGS.RemoteControl.Tests.Core`:**
   - Thư mục `IPGS.RemoteControl.Tests.Core/` chỉ còn artifact build cũ (`bin/Debug/net9.0/*` và `obj/*`), **không còn file `.csproj` hay file mã nguồn `.cs` nào** và không thuộc `IPGS.RemoteControl.sln`.
   - Project kiểm thử chính thức duy nhất của solution là `IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj` (`.NET 9`, `xUnit 2.9.2`, link source từ `ZcuAgent` và `WinAgent`). Toàn bộ Unit Tests & E2E Tests mới cho `ArmDrmAgent` sẽ đặt tại `IPGS.RemoteControl.Tests/`.

2. **Baseline test hiện trạng của `IPGS.RemoteControl.Tests` (đo trước khi code):**
   - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-restore`: Total **872** (`822 Passed`, `27 Skipped` E2E cho Windows/Ubuntu/Lubuntu do chưa có `e2e-targets.json`, `23 Failed` tồn tại sẵn gồm các test đánh dấu `[Trait("Status", "KnownDefect")]` trong `LogicDefectTests.cs` / `AgentSessionTests.cs` / `OsScriptTests.cs` và 8 check CRLF trên script `.sh` có sẵn khi checkout trên Windows).
   - `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"`: Total **844** (`817 Passed`, `27 Skipped`, **`0 Failed`**).

3. **Kiểm tra tương thích UI/Client phía CCU (`CcuClient` / `CcuUI`):**
   - `RemoteScreenControl.ShouldHideLocalCursor` chỉ ẩn con trỏ local khi `ServerName` bắt đầu bằng `"WinAgent"`; với `"ArmDrmAgent/1.3"` sẽ giữ nguyên con trỏ bình thường.
   - `RemoteScreenControl.AgentSupportsFiles` và `RemoteScreenWindow.IsAgentOlderThan` chỉ cắt phần phiên bản sau dấu `'/'` (`"ArmDrmAgent/1.3"` → `1.3 ≥ 1.2`), tương thích hoàn toàn với truyền file, privacy mode, sysinfo, clipboard.
   - `ZcuSetupWizardWindow.axaml.cs` (dòng 145) và `BulkActionWindow.axaml.cs` (dòng 315) đều gọi `ZcuSetupWizardWindow.FindPrebuiltZcuAgentPublishDir()` và truyền thư mục `linux-x64` (`IPGS.RemoteControl.ZcuAgent`) vào `SshInstallerOptions.PublishSourceDir`! Do đó `ZcuRemoteInstallerService` cho ARM64 DRM **bắt buộc** xác thực folder nguồn phải chứa `IPGS.RemoteControl.ArmDrmAgent` (+ `libcoreclr.so`) mới dùng, không dùng nhầm `PublishSourceDir` của `linux-x64`.

4. **Danh sách file shared link trực tiếp vào `IPGS.RemoteControl.ArmDrmAgent.csproj` (tái sử dụng 100% theo pattern `WinAgent.csproj`, không sửa file gốc):**
   - Từ `IPGS.RemoteControl.CcuClient\Protocol\`:
     - `ProtocolException.cs`
     - `MessageTypes.cs`
     - `MessageCodec.cs`
   - Từ `IPGS.RemoteControl.ZcuAgent\`:
     - `AgentOptions.cs`
     - `Interfaces.cs`
     - `RemoteControlHostedService.cs`
     - `Auth\AuthManager.cs`
     - `Net\TcpServer.cs`
     - `Net\ClientSession.cs`
     - `Net\FileTransferHandler.cs`
     - `Net\TlsCertificateProvider.cs`
     - `Net\AdaptiveRateController.cs`
     - `Net\AdaptiveFpsController.cs`
     - `Net\StreamStats.cs`
     - `Capture\MonitorInfo.cs`
     - `Capture\FrameChangeDetector.cs`
     - `Capture\JpegEncoder.cs`
     - `Capture\ScreenCaptureBroadcaster.cs`
     - `Capture\HeadlessResolutionAdapter.cs` (để thỏa tham chiếu từ `RemoteControlHostedService`; `Program.cs` ép `o.AutoHeadlessResolution = false` nên `xrandr` không bao giờ chạy).
   - **Packages cho `IPGS.RemoteControl.ArmDrmAgent.csproj`:**
     - `SkiaSharp` `2.88.9` + `SkiaSharp.NativeAssets.Linux` `2.88.9` (đã xác minh trong NuGet cache có sẵn `runtimes/linux-arm64/native/libSkiaSharp.so`).
     - `Microsoft.Extensions.Hosting` `8.0.1` + `Microsoft.Extensions.Configuration.Json` `8.0.1`.
     - Properties: `TargetFramework=net8.0`, `RuntimeIdentifier=linux-arm64`, `SelfContained=true` (G006), `AllowUnsafeBlocks=true`, `PublishSingleFile=false`.

---

### 4.2. Kết quả kiểm chứng thực nghiệm read-only trên thiết bị thật `192.168.21.59`

1. **Thông số OS, phần cứng & tiến trình đích:**
   - Kernel & OS: `Linux aura 6.1.141 #5 SMP aarch64 GNU/Linux`, `Debian GNU/Linux 13 (trixie)`, Python `3.13.5`.
   - CPU: 4x ARM Cortex-A53 (`CPU implementer 0x41`, `CPU part 0xd03`), `/proc/device-tree/model` = `Rockchip RV1126B-P EVB V14 Board`. Lưu ý: `/proc/cpuinfo` trên ARM64 **không có dòng `model name`**, và `/proc/pressure/cpu` (PSI) **không tồn tại** trên kernel này.
   - RAM & Disk: `986 MiB` RAM (`437–477 MiB` available, `0` swap), `/` `4.2 GB` (`1.9 GB` trống).
   - Công cụ hệ thống: Có `systemctl`, `curl`, `tar`, `gzip`, `sudo`, `dpkg`, `apt-get`, `cpufreq` (`performance` khả dụng). **KHÔNG CÓ:** `ufw`, `xclip`, `xrandr`, `notify-send`, `/dev/uinput`, `libturbojpeg.so.0` (trong `/usr/lib/aarch64-linux-gnu/`).
   - `ilocker-fb.service`: chạy `/opt/ilocker/ILocker.App` (PID 852, user `root`, `ILOCKER_DISPLAY=drm`), đang mở `/dev/dri/card0` (DRM master) và `/dev/input/event0` (read-only).

2. **Kiểm chứng DRM/KMS (`/dev/dri/card0`, `libdrm.so.2`):**
   - `/dev/dri/card0` dùng driver `rockchip v4.0.0` (`RockChip Soc DRM`); `/dev/dri/card1` là `rknpu v0.9.8` (`drmModeGetResources` trả NULL — code C# phải duyệt `/dev/dri/card*` để tìm card có resources & CRTC/connector active).
   - Connector `id=96` (`type=16` DSI, `connection=1`, `mm=100x220`, `enc=95`) → CRTC `id=73`: `800x1280`, `mode_valid=1`. Plane `id=59` (`crtc_id=73`).
   - Quan sát trong 1.5s: `crtc[73].buffer_id` luân phiên giữa **`97` và `100`** (double buffering) → `Capture()` **bắt buộc** query lại `fb_id` từ CRTC/Plane mỗi khung hình.
   - `drmModeGetFB2(fd, fb_id)` (chạy dưới quyền `root` không làm crash hay cản trở `ILocker.App`):
     - `width=800`, `height=1280`, `pixel_format=0x34325241` (`'AR24'` = `DRM_FORMAT_ARGB8888`, little-endian `[B,G,R,A]` khớp trực tiếp `SKColorType.Bgra8888`), `modifier=0x0` (linear), `pitches=[3200, 0, 0, 0]`, `offsets=[0, 0, 0, 0]`, `handles=[1, 0, 0, 0]`.
     - `drmModeGetFB(fd, fb_id)` cũng hoạt động (`800x1280`, `pitch=3200`, `bpp=32`, `depth=32`, `handle=1`) — dùng làm fallback nếu kernel không hỗ trợ `GetFB2`.
   - `drmPrimeHandleToFD(fd, handle, DRM_CLOEXEC=0x80000)` + `DMA_BUF_IOCTL_SYNC` (`0x40086200`) + `mmap(PROT_READ, MAP_SHARED)` đọc đủ **4,096,000 bytes**:
     - Xác nhận pixel thật khác đen: `sampled nonzero=42227`, `unique_px=28`, `TL=f7f1f0ff`, `MID=ffffffff`, `BR=f7f1f0ff`.
     - Benchmark 30 vòng liên tiếp (`GetCrtc` + `GetFB2` + `drmPrimeHandleToFD` + `DMA_BUF_IOCTL_SYNC` + `mmap` + `munmap` + `close` + `drmCloseBufferHandle`): trung bình **`2.74 ms/frame`** (min `1.69 ms`, max `5.05 ms`), FD count `before=5, after=5` (**0 leaked FDs/DMABUFs**).
     - `libdrm.so.2` có đầy đủ symbol: `drmModeGetResources`, `drmModeGetConnector`, `drmModeGetEncoder`, `drmModeGetCrtc`, `drmModeGetPlaneResources`, `drmModeGetPlane`, `drmModeGetFB`, `drmModeGetFB2`, `drmPrimeHandleToFD`, `drmCloseBufferHandle`, `drmSetClientCap` và các `drmModeFree*`.

3. **Kiểm chứng Evdev (`/dev/input/event0`, `goodix-ts`) & `GoodixTouchBackend` của `ILocker.App`:**
   - `/dev/input/event0`: `name='goodix-ts'`, `props=['INPUT_PROP_DIRECT']`, `ev_types=['EV_SYN', 'EV_KEY', 'EV_ABS']`.
   - `EV_KEY`: chỉ hỗ trợ `BTN_TOUCH` (`0x14a`). Không có `ABS_X`/`ABS_Y`, không có `ABS_MT_SLOT`.
   - `EVIOCGABS` (`0x80184540 + code`, `sizeof(input_absinfo)=24` bytes):
     - `ABS_MT_POSITION_X (0x35)`: `min=0, max=1280`
     - `ABS_MT_POSITION_Y (0x36)`: `min=0, max=800`
     - `ABS_MT_TOUCH_MAJOR (0x30)`: `min=0, max=255`
     - `ABS_MT_WIDTH_MAJOR (0x32)`: `min=0, max=255`
     - `ABS_MT_TRACKING_ID (0x39)`: `min=0, max=255`
   - `sizeof(struct input_event)` trên `aarch64` LP64 = **24 bytes** (`long tv_sec` 8B, `long tv_usec` 8B, `ushort type` 2B, `ushort code` 2B, `int value` 4B).
   - Xác nhận `open("/dev/input/event0", O_WRONLY | O_NONBLOCK)` thành công dưới quyền `root`.
   - **Phát hiện QUAN TRỌNG từ IL của `ILocker.App.Platform.GoodixTouchBackend`:**
     - `ILocker.App` đọc trực tiếp `/dev/input/event0` (không qua `libinput`).
     - `GoodixTouchBackend` đọc `EVIOCGABS(0x35)` (`0..1280`) → ánh xạ **ngang (`screenW = 800`)** và `EVIOCGABS(0x36)` (`0..800`) → ánh xạ **dọc (`screenH = 1280`)** theo công thức tuyến tính:
       `screenX = (rawX - minX) * screenW / Math.Max(1, maxX - minX)`
       `screenY = (rawY - minY) * screenH / Math.Max(1, maxY - minY)`
       → **TUYỆT ĐỐI KHÔNG hoán đổi X↔Y hay đảo trục**, phải giữ `x -> ABS_MT_POSITION_X (minX..maxX)` và `y -> ABS_MT_POSITION_Y (minY..maxY)`.
     - `GoodixTouchBackend.ReadLoop` gọi `TouchBegin` ngay khi nhận `EV_KEY BTN_TOUCH=1` bằng `(rawX, rawY)` hiện có và `TouchUpdate` tại `EV_SYN SYN_REPORT`. Vì vậy khi bấm chuột trái **bắt buộc gửi `ABS_MT_TRACKING_ID=0`, `ABS_MT_POSITION_X=rawX`, `ABS_MT_POSITION_Y=rawY` TRƯỚC `BTN_TOUCH=1`**, rồi mới gửi `SYN_REPORT=0`.

4. **Kiểm chứng Backlight (Privacy Mode candidate):**
   - `/sys/class/backlight/backlight/brightness` (`0..255`, hiện `255`) và `bl_power` (`0`) có quyền `-rw-r--r-- root root` → khả thi làm privacy mode phần cứng mà không ảnh hưởng DRM framebuffer capture.

---

### 4.3. Kiến trúc kỹ thuật chi tiết đã chốt

#### A. Project mới `IPGS.RemoteControl.ArmDrmAgent/`
1. **`Interop/LibDrmInterop.cs` & `Interop/LinuxInputInterop.cs`:**
   - Struct ABI `aarch64` LP64: `DrmModeRes`, `DrmModeConnector`, `DrmModeEncoder`, `DrmModeCrtc`, `DrmModePlaneRes`, `DrmModePlane`, `DrmModeFB`, `DrmModeFB2` (offset chuẩn với `ulong modifier`), `DmaBufSync`, `InputEvent` (24B), `InputAbsInfo` (24B).
   - Constants: `DRM_CLOEXEC = 0x80000`, `DRM_CLIENT_CAP_UNIVERSAL_PLANES = 2`, `DMA_BUF_IOCTL_SYNC = 0x40086200`, `DMA_BUF_SYNC_START/END/READ`, `EVIOCGABS(code) = 0x80184540 + code`, `EVIOCGBIT(ev, len)`.
   - FourCC constants: `AR24` (`0x34325241`), `XR24` (`0x34325258`), `AB24` (`0x34324241`), `XB24` (`0x34324258`), `RG16` (`0x36314752`).
2. **`Capture/DrmPixelConverter.cs` & `Capture/DrmScreenCapturer.cs` (`IScreenCapturer`):**
   - `DrmPixelConverter`: static pure methods chuyển `AR24`/`XR24` (copy theo hàng nếu có stride padding), `AB24`/`XB24` (đổi R↔B), `RG16` (RGB565 → BGRA8888) sang buffer `BGRA8888` tái sử dụng (không cấp phát mỗi frame — G009).
   - `DrmScreenCapturer`: duyệt `/dev/dri/card0..7`, chọn card có CRTC/connector active (`DSI-1` `800x1280`). Mỗi `Capture()` đọc lại `crtc.buffer_id` (fallback plane `fb_id`), gọi `drmModeGetFB2` (fallback `drmModeGetFB`) → `drmPrimeHandleToFD` → `DMA_BUF_IOCTL_SYNC(START|READ)` → `mmap` → `DrmPixelConverter` vào `_pixelBuffer` tái sử dụng → `DMA_BUF_IOCTL_SYNC(END|READ)` → `munmap` → `close(primeFd)` → `drmCloseBufferHandle` mọi handle khác 0 → `drmModeFreeFB2` trong `finally` (chống rò rỉ DMABUF — G003).
3. **`Capture/CopyingFrameEncoder.cs`:**
   - Bọc `JpegEncoder` (SkiaSharp ARM64) trả về `jpeg.ToArray()` độc lập cho từng frame phát lên `ScreenCaptureBroadcaster`, tránh lỗi ghi đè vùng đệm khi có nhiều client (`D-STR-01`) đồng thời giữ `JpegEncoder.TrimProcessMemory()` (`malloc_trim(0)` định kỳ G002/G009).
4. **`Input/EvdevTouchMouseInjector.cs` (`IMouseInjector`) & `Input/NoopKeyboardInjector.cs` (`IKeyboardInjector`):**
   - `EvdevTouchMouseInjector`: tự động tìm thiết bị touch có `BTN_TOUCH` + `ABS_MT_POSITION_X/Y` (ưu tiên `/dev/input/event0`, kiểm tra `EVIOCGABS`), ánh xạ tuyến tính `MapToAbs(coord, screenSize, absMin, absMax)` (pure static method test được), giữ `_lastX, _lastY` và trạng thái `_isPressed`:
     - `Move(x, y)`: cập nhật `_lastX, _lastY`; chỉ ghi `(EV_ABS ABS_MT_POSITION_X/Y + SYN_REPORT)` khi `_isPressed == true` (kéo/vuốt).
     - `Button(Left, true)`: ghi `ABS_MT_TRACKING_ID=0`, `ABS_MT_POSITION_X`, `ABS_MT_POSITION_Y`, `BTN_TOUCH=1`, `SYN_REPORT=0`.
     - `Button(Left, false)`: ghi `ABS_MT_TRACKING_ID=-1`, `BTN_TOUCH=0`, `SYN_REPORT=0`.
     - `Right`/`Middle`/`Wheel`: bỏ qua an toàn; khi `Dispose()` nếu `_isPressed` đang true thì tự động release để không kẹt touch.
   - `NoopKeyboardInjector`: no-op an toàn, log `LogWarning` 1 lần duy nhất (`Interlocked.Exchange`) khi nhận `SendKey`/`SendRawKey`, không ném exception.
5. **`Platform/`:**
   - `ArmDrmMonitorProvider` (`IMonitorProvider`): trả về màn hình DRM active (`0, DSI-1, 0, 0, width, height`) từ `IScreenCapturer.ScreenSize`.
   - `ArmDrmClipboardService` (`IClipboardService`): in-memory thread-safe UTF-8 text clipboard (`SetTextAsync`/`GetTextAsync`), `GetFilePathsAsync` trả `null`, `SetFiles` trả `false` (vì board không có X11/xclip/desktop file manager).
   - `ArmDrmPrivacyScreen`: ghi `brightness = 0` vào `/sys/class/backlight/*/brightness`, lưu giá trị cũ vào file marker (`/tmp/ipgs-drm-privacy-brightness`) để khôi phục khi tắt hoặc khi agent khởi động lại sau crash; trả `false` nếu không có backlight hoặc ghi thất bại (hỗ trợ inject root dir cho unit test).
   - `ArmDrmDesktopPlatformService` (`IDesktopPlatformService`): `AgentName => "ArmDrmAgent"`, `CreateLoadSampler()` trả về `UnavailableLoadSampler` (vì board không có X11/PSI; `appsettings.json` đặt `"CpuAdaptive": false`), `ShowChatNotificationAsync` ghi log thông tin, `GatherSystemInfoJson()` đọc `/proc/device-tree/model` (fallback `/proc/cpuinfo` `Hardware`/`CPU part`) + `/proc/meminfo` + `RuntimeInformation.OSDescription` + `OSArchitecture` (`Arm64`).
6. **`Program.cs` & `appsettings.json`:**
   - Ép `o.AutoHeadlessResolution = false`.
   - Cấu hình mặc định: `Port: 17600`, `TargetFps: 15`, `JpegQuality: 70`, `CpuAdaptive: false`, `MaxConcurrentClients: 3`, `MaxFrameBytes: 8388608`.
   - Thêm `IPGS.RemoteControl.ArmDrmAgent` vào `IPGS.RemoteControl.sln`.

#### B. Tích hợp vào `ZcuRemoteInstallerService.cs` ("Cài remote")
1. **Nhận diện nhánh Linux ARM64 DRM:**
   - Thêm enum `LinuxAgentTarget { X64X11, Arm64Drm }` và pure helper `ParseLinuxAgentTarget(string probeOutput)` (test được không cần SSH).
   - Sau `RemoteOsType.Linux`, chạy probe nhẹ: `uname -m`, `DISPLAY`, `WAYLAND_DISPLAY`, `XDG_SESSION_TYPE`, `pgrep -x Xorg/Xwayland/gnome-shell/lxqt-session`, `ls /dev/dri/card*`, `/tmp/.X11-unix/X*`.
   - Nếu `arch` là `aarch64`/`arm64` + có `/dev/dri/card*` + không có X11/Wayland chạy → rẽ sang `InstallArmDrmAgentCore(...)`. Các trường hợp khác giữ nguyên 100% `InstallLinuxAgentCore(...)`.
2. **Đường dẫn & Systemd service:**
   - Thư mục cài đặt cố định: `/opt/ipgs-remote-agent` (bảo toàn `appsettings.json` và `agent-tls.pfx` theo G028).
   - System unit `/etc/systemd/system/ipgs-remote-agent.service`: `User=root`, `After=network-online.target ilocker-fb.service`, `WorkingDirectory=/opt/ipgs-remote-agent`, `ExecStart=/opt/ipgs-remote-agent/IPGS.RemoteControl.ArmDrmAgent`, `Environment=DOTNET_GCConserveMemory=5`, `Environment=MALLOC_ARENA_MAX=2`, `Environment=MALLOC_TRIM_THRESHOLD_=131072`, `Environment=MALLOC_MMAP_THRESHOLD_=131072`, `Restart=on-failure`, `RestartSec=5`.
   - Nếu SSH user không phải `root`, chạy lệnh ghi unit / `systemctl` qua `ExecuteSudoCommandDetailed`; nếu đã là `root` (`id -u == 0`), chạy trực tiếp.
   - Bỏ qua `apt-get`, `xclip`, `libturbojpeg`, `ufw` (khi thiếu `command -v ufw`), `gsettings`, `loginctl enable-linger`, `LinuxVirtualDisplayCleaner`, và không cài `.NET 8 Runtime` (do gói `linux-arm64 --self-contained true` theo G006). Nếu có `cpufreq` (`scaling_governor`) thì kích hoạt `performance`.
3. **Resolve/Publish binary ARM64:**
   - `FindOrPublishArmDrmAgentFolder(string? preferredDir, Action<string, double>? report)` kiểm tra tồn tại cả `IPGS.RemoteControl.ArmDrmAgent` **và** `libcoreclr.so` (nên tự động bỏ qua `PublishSourceDir` của `ZcuAgent linux-x64` do `ZcuSetupWizardWindow` / `BulkActionWindow` truyền vào). Tìm trong `Resources/arm-drm-agent/linux-arm64`, `publish/linux-arm64`, hoặc chạy `dotnet publish ... -c Release -r linux-arm64 --self-contained true -p:PublishSingleFile=false`.
   - **Lưu ý G005 (SFTP gói lớn ~75 MB):** Đặt `SftpClient.OperationTimeout` hợp lý và hỗ trợ đóng gói `.tar.gz` tạm + upload + `tar -xzf` trên board (đã kiểm chứng board có `tar` + `gzip`) để tăng tốc độ truyền nhiều file nhỏ và giảm nguy cơ nghẽn SFTP.
4. **Cập nhật `ReadAgentConfigAsync` & `RestartAgentAsync`:**
   - `ReadAgentConfigAsync` kiểm tra `/opt/ipgs-remote-agent/appsettings.json` trước (nếu tồn tại), sau đó fallback `/home/{username}/ipgs/remote-agent/appsettings.json` và `"$HOME/ipgs/remote-agent/appsettings.json"`.
   - `RestartAgentAsync` kiểm tra nếu `/etc/systemd/system/ipgs-remote-agent.service` tồn tại thì restart system unit (dùng `systemctl` nếu `id -u == 0` hoặc `sudo -S` nếu user thường); ngược lại giữ nguyên `systemctl --user restart ipgs-remote-agent.service`.

---

### 4.4. Test Plan & Danh sách Test Cases căn bản (QA Lead + Tech Lead chốt)

1. **Unit Tests — `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs` (`[Trait("Cluster", "C14-ArmDrm")]`):**
   - `TC-DRM-01`: `DrmPixelConverter` chuyển `AR24`/`XR24` không padding (`pitch == width * 4`) và có stride padding (`pitch > width * 4`) sang `BGRA8888` chính xác từng pixel.
   - `TC-DRM-02`: `DrmPixelConverter` chuyển `AB24`/`XB24` (đảo R↔B) và `RG16` (RGB565 → BGRA8888) chính xác.
   - `TC-DRM-03`: `EvdevTouchMouseInjector.MapToAbs` ánh xạ `(0,0)`, `(400,640)`, `(799,1279)` và clamp tọa độ ngoài biên (`-10`, `9999`) trên dải `0..1280` × `0..800` không hoán đổi X/Y.
   - `TC-DRM-04`: `EvdevTouchMouseInjector.BuildPressEvents` / `BuildMoveEvents` / `BuildReleaseEvents` tạo gói `InputEvent` đúng 24 bytes/event (`aarch64` layout), đặt `ABS_MT_POSITION_X/Y` **trước** `BTN_TOUCH=1`, hover khi chưa nhấn không sinh event.
   - `TC-DRM-05`: `NoopKeyboardInjector` không throw khi nhận `SendKey`, `SendRawKey`, `ReleaseAllKeys`, `Dispose`.
   - `TC-DRM-06`: `ArmDrmClipboardService` round-trip UTF-8 tiếng Việt (`ấ ầ ẩ ẫ ậ đ ư ơ`), `GetFilePathsAsync` trả `null`, `SetFiles` trả `false`.
   - `TC-DRM-07`: `ArmDrmMonitorProvider` trả đúng 1 màn hình với kích thước từ `IScreenCapturer.ScreenSize`.
   - `TC-DRM-08`: `ArmDrmDesktopPlatformService` kiểm tra `AgentName == "ArmDrmAgent"`, `GatherSystemInfoJson()` parse `/proc/device-tree/model` và `/proc/meminfo` trả JSON hợp lệ (`cpu`, `memory`, `os`, `arch`).
   - `TC-DRM-09`: `ArmDrmPrivacyScreen` (dùng temp dir giả lập `/sys/class/backlight/backlight`) ghi `0` khi bật, khôi phục giá trị gốc khi tắt và tự khôi phục qua file marker khi khởi tạo lại sau crash.
   - `TC-DRM-10`: `LoopbackAgentHost` với `ArmDrm` mocks (`CopyingFrameEncoder` + `NoopKeyboardInjector` + `ArmDrmClipboardService`) xác nhận `HELLO_ACK` trả `"ArmDrmAgent/1.3"`, stream JPEG hợp lệ, multi-client không bị đè buffer.

2. **Unit Tests — `IPGS.RemoteControl.Tests/ArmDrmInstallerTests.cs` (`[Trait("Cluster", "C06-ProvisioningInstall")]`):**
   - `TC-INST-01`: `ParseLinuxAgentTarget` nhận diện đúng `aarch64` + không X11/Wayland + có `/dev/dri/card0` → `Arm64Drm`.
   - `TC-INST-02`: `ParseLinuxAgentTarget` với `x86_64` (kể cả headless không có `DISPLAY` và có `/dev/dri/card0`) → vẫn chọn `X64X11` (`ZcuAgent`).
   - `TC-INST-03`: `ParseLinuxAgentTarget` với `aarch64` nhưng đang có `Xorg` / `DISPLAY=:0` → không chọn nhầm `Arm64Drm`.
   - `TC-INST-04`: `FindOrPublishArmDrmAgentFolder` bỏ qua thư mục chỉ có `IPGS.RemoteControl.ZcuAgent` (`linux-x64`) và thư mục thiếu `libcoreclr.so` (không self-contained).
   - `TC-INST-05`: `BuildArmDrmSystemdUnit` sinh đủ `User=root`, `ExecStart=/opt/ipgs-remote-agent/IPGS.RemoteControl.ArmDrmAgent`, `DOTNET_GCConserveMemory=5`, `MALLOC_ARENA_MAX=2`, `Restart=on-failure`.
   - `TC-INST-06`: `BuildArmDrmAgentConfigJson` sinh JSON hợp lệ có `CpuAdaptive: false`, `TargetFps`, `Port`, `Token`, `AllowedClientIPs`, parse lại được qua `ParseAgentConfigJson`.
   - `TC-INST-07`: `BuildReadConfigCommand` / `BuildRestartCommand` ưu tiên kiểm tra `/opt/ipgs-remote-agent` và `/etc/systemd/system/ipgs-remote-agent.service`, vẫn giữ nhánh `--user` cho Ubuntu/Lubuntu.

3. **E2E Tests trên thiết bị thật `192.168.21.59` (`ArmDrmE2ETests` trong `RealDeviceE2ETests.cs`, `[Trait("OS", "ArmDrm")]`):**
   - Bổ sung entry mẫu `"arm64-drm"` trong `e2e-targets.example.json` (`Port=17600`, `MaxRttMs=200`).
   - Kế thừa `RealDeviceE2EBase` (`Os => "arm64-drm"`, `ExpectedAgentPrefix => "ArmDrmAgent/"`):
     - `E2E01_Connect_Tls_CorrectAgent` (TLS + `ArmDrmAgent/1.3`)
     - `E2E02_Frames_MatchScreenSize_AndAreJpeg` (`800x1280`, JPEG `0xFF 0xD8`, kèm kiểm tra ảnh decode SkiaSharp không bị đen toàn bộ / > 1 màu)
     - `E2E03_Fps_AndRtt_WithinLimits`
     - `E2E04_Clipboard_RoundTrip_Vietnamese`
     - `E2E05_File_UploadDownload_RoundTrip` (2 MB SHA-256)
     - `E2E06_SysInfo_And_Monitors_Respond` (`arch=Arm64`, `monitors` có `800x1280`)
     - `E2E07_PrivacyMode_TurnsOnThenOff` (bật tắt backlight privacy và kiểm tra state `[true, false]`, màn hình hồi phục)
     - `E2E08_WrongToken_Rejected_ThenCorrectTokenWorks`
     - `E2E09_Reconnect_AfterDisconnect`
   - Kèm xác minh qua SSH: `ilocker-fb.service` vẫn `active` không crash, `VmRSS` của `ArmDrmAgent` ổn định, số lượng FD/DMABUF không tăng theo thời gian.

4. **Regression Tests toàn Solution:**
   - `dotnet build IPGS.RemoteControl.sln` (0 error).
   - `dotnet test IPGS.RemoteControl.sln --filter "Status!=KnownDefect"` → **0 failed**, toàn bộ test cũ (817 passed) + test mới đều pass; đối chiếu `git diff` xác nhận 0 thay đổi trong `IPGS.RemoteControl.WinAgent/` và `IPGS.RemoteControl.ZcuAgent/`.
