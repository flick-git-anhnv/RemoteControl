---
step: 02
title: Xây dựng IPGS.RemoteControl.ArmDrmAgent & Bộ Unit/E2E Tests
agent: senior-developer
status: done
started: 2026-11-18
completed: 2026-11-18
---

# STEP 02: Xây dựng `IPGS.RemoteControl.ArmDrmAgent` & Bộ Unit/E2E Tests

## 1. Mục tiêu
1. Tạo mới project `IPGS.RemoteControl.ArmDrmAgent` chạy độc lập trên ARM64 Linux DRM/KMS, tái sử dụng phần giao thức & mạng dùng chung qua link source giống `IPGS.RemoteControl.WinAgent`, **không chạm vào** `IPGS.RemoteControl.WinAgent` và `IPGS.RemoteControl.ZcuAgent`.
2. Bổ sung bộ Unit Tests trong `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs` và kịch bản E2E `ArmDrmE2ETests` trong `IPGS.RemoteControl.Tests/RealDeviceE2ETests.cs`.
3. Xác minh biên dịch, `dotnet test` pass và `dotnet publish -r linux-arm64 --self-contained true` thành công.

## 2. Đầu việc chi tiết

### 2.1. Khởi tạo Project `IPGS.RemoteControl.ArmDrmAgent`
- Tạo `IPGS.RemoteControl.ArmDrmAgent/IPGS.RemoteControl.ArmDrmAgent.csproj`:
  - `TargetFramework`: `net8.0`, `RuntimeIdentifier`: `linux-arm64`, `SelfContained`: `true` (mặc định khi publish cho board thiếu runtime — G006), `AllowUnsafeBlocks`: `true`.
  - Link `Protocol/*` từ `IPGS.RemoteControl.CcuClient` và shared files (`AgentOptions.cs`, `Interfaces.cs`, `RemoteControlHostedService.cs`, `Auth/AuthManager.cs`, `Net/*`, `Capture/MonitorInfo.cs`, `FrameChangeDetector.cs`, `JpegEncoder.cs`, `ScreenCaptureBroadcaster.cs`, `HeadlessResolutionAdapter.cs`) từ `IPGS.RemoteControl.ZcuAgent`.
  - Packages: `SkiaSharp`, `SkiaSharp.NativeAssets.Linux` (hoặc package ARM64 tương ứng theo kết quả Step 01), `Microsoft.Extensions.Hosting`, `Microsoft.Extensions.Configuration.Json`.
- Thêm project vào `IPGS.RemoteControl.sln` (hoặc cấu hình đúng theo quy chuẩn solution).
- Tạo `appsettings.json` và `Program.cs` (đăng ký DI các service ARM64 DRM, log console/file gọn nhẹ, `AutoHeadlessResolution = false`).

### 2.2. Triển khai các module nền tảng ARM64 DRM/KMS (theo thiết kế Step 01)
- `Interop/LibDrmInterop.cs`: P/Invoke `libdrm.so.2`, ioctl/prime/mmap helpers và struct ABI chuẩn `LP64` (`aarch64`).
- `Capture/DrmScreenCapturer.cs` (`IScreenCapturer`):
  - Mở `/dev/dri/card0`, lấy thông tin connector/CRTC/plane đang active (`DSI-1`, `800x1280`), đọc FB hiện hành (`drmModeGetFB2` / `drmModeGetFB` + `drmPrimeFDToHandle` / `mmap` theo thiết kế Step 01).
  - Chuyển pixel về `BGRA8888` vào buffer tái sử dụng (không cấp phát LOH liên tục — G009), đóng đầy đủ DRM FB/FD sau mỗi frame để không rò rỉ DMABUF (G003).
  - Hỗ trợ `malloc_trim(0)` định kỳ giữ RAM ổn định trên board 986 MiB (G002/G009).
- `Input/`:
  - `EvdevTouchMouseInjector.cs` (`IMouseInjector`): tiêm sự kiện touch/click/drag vào `/dev/input/event0` (theo kết quả khảo sát Step 01; xử lý an toàn nếu thiết bị không tồn tại/thiếu quyền).
  - `NoopKeyboardInjector.cs` (`IKeyboardInjector`): no-op an toàn kèm log cảnh báo 1 lần khi thiếu `/dev/uinput` (`CONFIG_INPUT_UINPUT is not set`).
- `Platform/`:
  - `ArmDrmMonitorProvider.cs` (`IMonitorProvider`): trả về màn hình DRM đang active (`DSI-1`, `0, 0, 800, 1280`).
  - `ArmDrmDesktopPlatformService.cs` (`IDesktopPlatformService`): `AgentName => "ArmDrmAgent"`, `GatherSystemInfoJson()`, `CreateLoadSampler()`, `ShowChatNotificationAsync` (log), `SetPrivacyModeAsync`.
  - `ArmDrmClipboardService.cs` (`IClipboardService`): in-memory UTF-8 clipboard + không làm crash luồng file clipboard.
  - `ArmDrmMachineLoadSampler.cs` (`IMachineLoadSampler`): đọc `/proc/stat` hoặc `/proc/loadavg` nhẹ nhàng.

### 2.3. Viết Unit Tests & E2E Test Class
- Tạo `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs` bao phủ các unit test case đã chốt ở Step 01 (chạy được trên Windows dev host không cần phần cứng DRM thật bằng cách test pure mapping/conversion/parser/service logic).
- Cập nhật `IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj` (link các class thuần/logic của `ArmDrmAgent` tương tự cách test `WinAgent`) — đảm bảo không xung đột namespace/type với `WinAgent` hay `ZcuAgent`.
- Cập nhật `IPGS.RemoteControl.Tests/RealDeviceE2ETests.cs` thêm `[Trait("OS", "ArmDrm")] public class ArmDrmE2ETests` (`ExpectedAgentPrefix => "ArmDrmAgent/"`) và cập nhật `e2e-targets.example.json`.

### 2.4. Kiểm tra build & publish ban đầu
- Chạy `dotnet build IPGS.RemoteControl.sln` — 0 error.
- Chạy `dotnet test IPGS.RemoteControl.sln` — 100% pass (không làm hỏng test hiện có).
- Chạy `dotnet publish IPGS.RemoteControl.ArmDrmAgent/IPGS.RemoteControl.ArmDrmAgent.csproj -c Release -r linux-arm64 --self-contained true` — xác nhận tạo binary thành công và kiểm tra tổng dung lượng gói publish phù hợp với dung lượng trống 1.9 GB của board.

## 3. Tiêu chí hoàn thành
- Không có bất kỳ chỉnh sửa nào gây thay đổi hành vi trong `IPGS.RemoteControl.WinAgent/` và `IPGS.RemoteControl.ZcuAgent/`.
- `IPGS.RemoteControl.ArmDrmAgent` biên dịch & publish `linux-arm64 --self-contained true` sạch sẽ.
- Toàn bộ unit test cũ + mới đều pass.

## 4. Handoff Log

**Thực hiện bởi:** Senior Developer (L4) | **Ngày:** 2026-11-18 | **Trạng thái:** ✅ Hoàn thành

### 4.1. Files đã tạo mới
- `IPGS.RemoteControl.ArmDrmAgent/IPGS.RemoteControl.ArmDrmAgent.csproj` (`net8.0`, `linux-arm64`, `SelfContained=true`, `PublishSingleFile=false`, `AllowUnsafeBlocks=true`, `SkiaSharp` + `SkiaSharp.NativeAssets.Linux` `2.88.9`, `Microsoft.Extensions.Hosting` + `Configuration.Json` `8.0.1`, link shared sources từ `CcuClient/Protocol/*` và `ZcuAgent/*`)
- `IPGS.RemoteControl.ArmDrmAgent/appsettings.json` (`Port=17600`, `TargetFps=15`, `JpegQuality=70`, `CpuAdaptive=false`, `MaxConcurrentClients=3`, `MaxFrameBytes=8388608`)
- `IPGS.RemoteControl.ArmDrmAgent/Program.cs` (`UseContentRoot(AppContext.BaseDirectory)`, `AutoHeadlessResolution=false`, đăng ký DI đầy đủ các service ARM64 DRM, tắt ANSI console color)
- `IPGS.RemoteControl.ArmDrmAgent/Interop/LibDrmInterop.cs` (struct ABI LP64 `aarch64` cho `libdrm.so.2`, `mmap`/`munmap`/`DMA_BUF_IOCTL_SYNC`, FourCC constants)
- `IPGS.RemoteControl.ArmDrmAgent/Interop/LinuxInputInterop.cs` (`InputEvent` 24B, `InputAbsInfo` 24B, `EVIOCGABS`/`EVIOCGBIT` cho `aarch64`)
- `IPGS.RemoteControl.ArmDrmAgent/Capture/DrmPixelConverter.cs` (pure static converter `AR24`/`XR24`/`AB24`/`XB24`/`RG16` → `BGRA8888` không stride padding vào buffer tái sử dụng)
- `IPGS.RemoteControl.ArmDrmAgent/Capture/DrmScreenCapturer.cs` (`IScreenCapturer` duyệt `/dev/dri/card0..7`, query lại `fb_id` mỗi frame, `drmModeGetFB2` fallback `drmModeGetFB`, `drmPrimeHandleToFD` + `DMA_BUF_IOCTL_SYNC` + `mmap`, đóng sạch `primeFd` + deduplicated GEM handles + `drmModeFreeFB2` trong `finally`)
- `IPGS.RemoteControl.ArmDrmAgent/Capture/CopyingFrameEncoder.cs` (bọc `JpegEncoder` trả `jpeg.ToArray()` độc lập cho `ScreenCaptureBroadcaster`)
- `IPGS.RemoteControl.ArmDrmAgent/Input/EvdevTouchMouseInjector.cs` (`IMouseInjector` quét `/dev/input/event*` hỗ trợ `BTN_TOUCH` + `ABS_MT_POSITION_X/Y`, không hoán đổi X/Y, `MapToAbs`, gửi `ABS_MT_TRACKING_ID=0` + `ABS_MT_POSITION_X/Y` trước `BTN_TOUCH=1`, hover không phát event, tự release khi `Dispose()`)
- `IPGS.RemoteControl.ArmDrmAgent/Input/NoopKeyboardInjector.cs` (`IKeyboardInjector` no-op an toàn, log warning 1 lần duy nhất)
- `IPGS.RemoteControl.ArmDrmAgent/Platform/ArmDrmMonitorProvider.cs` (`IMonitorProvider` trả 1 màn hình từ `IScreenCapturer.ScreenSize`)
- `IPGS.RemoteControl.ArmDrmAgent/Platform/ArmDrmClipboardService.cs` (`IClipboardService` in-memory UTF-8 thread-safe, file clipboard trả `null`/`false`)
- `IPGS.RemoteControl.ArmDrmAgent/Platform/ArmDrmPrivacyScreen.cs` (sysfs `/sys/class/backlight/*/brightness` + marker `/tmp/ipgs-drm-privacy-brightness` tự khôi phục sau crash)
- `IPGS.RemoteControl.ArmDrmAgent/Platform/ArmDrmDesktopPlatformService.cs` (`AgentName => "ArmDrmAgent"`, `/proc/device-tree/model` + `/proc/meminfo`, `UnavailableLoadSampler`, log chat notification)
- `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs` (`TC-DRM-01`..`TC-DRM-10`, `[Trait("Cluster", "C14-ArmDrm")]`)

### 4.2. Files đã cập nhật
- `IPGS.RemoteControl.sln` (thêm `IPGS.RemoteControl.ArmDrmAgent`)
- `IPGS.RemoteControl.Tests/IPGS.RemoteControl.Tests.csproj` (link các class thuần của `ArmDrmAgent` + `ZcuAgent/Capture/JpegEncoder.cs`)
- `IPGS.RemoteControl.Tests/LoopbackAgentHost.cs` (thêm tham số override tùy chọn `capturer`, `keyboard`, `clipboard`, `monitors`, `platformOverride` giữ nguyên tương thích ngược)
- `IPGS.RemoteControl.Tests/RealDeviceE2ETests.cs` (thêm `[Trait("OS", "ArmDrm")] public class ArmDrmE2ETests` với `E2E01`..`E2E09` + verify SkiaSharp decode khác đen/>1 màu tại `E2E02`)
- `e2e-targets.example.json` (thêm entry mẫu `"arm64-drm"`)
- **Cô lập:** `IPGS.RemoteControl.WinAgent/` và `IPGS.RemoteControl.ZcuAgent/` **không bị chỉnh sửa bất kỳ file nào**.

### 4.3. Kết quả kiểm chứng Build / Test / Publish
- `dotnet build IPGS.RemoteControl.sln`: **Build succeeded — 0 Error(s)** (chỉ 2 warning `SYSLIB0057` có sẵn ở `ZcuAgent/Net/TlsCertificateProvider.cs` khi biên dịch dưới `net9.0` trong `Tests`).
- `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Cluster=C14-ArmDrm"`: **Total 10, Passed 10, Failed 0**.
- `dotnet test IPGS.RemoteControl.Tests\IPGS.RemoteControl.Tests.csproj --no-build --filter "Status!=KnownDefect"`: **Total 863, Passed 827, Skipped 36 (E2E chưa cấu hình `e2e-targets.json`), Failed 0**.
- `dotnet publish IPGS.RemoteControl.ArmDrmAgent\IPGS.RemoteControl.ArmDrmAgent.csproj -c Release -r linux-arm64 --self-contained true`:
  - Output tại `IPGS.RemoteControl.ArmDrmAgent\bin\Release\net8.0\linux-arm64\publish\`
  - Tổng **218 files**, **86.15 MB** (phù hợp với 1.9 GB trống trên `/` của board `192.168.21.59`).
  - Đã xác nhận có đủ `IPGS.RemoteControl.ArmDrmAgent`, `libcoreclr.so`, `libSkiaSharp.so` (8,056,736 bytes), `appsettings.json`, `IPGS.RemoteControl.ArmDrmAgent.runtimeconfig.json`.

### 4.4. Lưu ý cho Step 03 (Tích hợp `ZcuRemoteInstallerService.cs`)
- `FindOrPublishArmDrmAgentFolder` có thể tìm thư mục publish vừa tạo tại `IPGS.RemoteControl.ArmDrmAgent/bin/Release/net8.0/linux-arm64/publish` (chứa đủ `IPGS.RemoteControl.ArmDrmAgent` và `libcoreclr.so`) hoặc chạy `dotnet publish IPGS.RemoteControl.ArmDrmAgent/IPGS.RemoteControl.ArmDrmAgent.csproj -c Release -r linux-arm64 --self-contained true -p:PublishSingleFile=false`.
- Tổng dung lượng unpack là **86.15 MB** (218 files) → nên dùng cơ chế đóng gói `.tar.gz` + upload SFTP + giải nén trên board như thiết kế ở Step 01 để tránh nghẽn PMTUD / timeout SFTP nhiều file nhỏ (G005).
