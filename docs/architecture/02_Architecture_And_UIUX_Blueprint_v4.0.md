# ĐẶC TẢ KIẾN TRÚC KỸ THUẬT THẾ HỆ MỚI & ĐẠI TU TOÀN DIỆN UI/UX HỆ SINH THÁI REMOTE CONTROL v4.0

| Trường thông tin | Nội dung chi tiết |
|---|---|
| **Đơn vị chủ quản** | CÔNG TY CỔ PHẦN ĐẦU TƯ VÀ PHÁT TRIỂN KZTEK (`kztek.net`) |
| **Dự án / Sản phẩm** | Nền tảng Điều khiển & Quản trị Đội Thiết bị Công nghiệp Hợp nhất (`IPGS.RemoteControl Ecosystem v4.0`) |
| **Mã tài liệu** | `ARCH-BLUEPRINT-v4.0-2026-12` (`docs/architecture/02_Architecture_And_UIUX_Blueprint_v4.0.md`) |
| **Liên kết Tài liệu Đầu vào** | Báo cáo Kiểm toán Hiện trạng `01_Full_System_Audit_Report_v3.8.md`; Handoff Bước `1.1` (Code & STRIDE), `1.2` (Thực nghiệm UI/UX), `1.3` (Benchmark Sản phẩm), `2.1` (Đặc tả UI/UX v4.0) |
| **Tác giả Thiết kế & Hợp nhất** | Tech Lead (L3 — Kiến trúc Hệ thống, Giao thức `Protocol v2`, Agents Đa nền tảng, Bảo mật & Licensing) hợp nhất cùng UI/UX Designer (L4 — Unified Workspace Shell & `KztekComponentAvalonia v2.0`) |
| **Ngày ban hành** | 2026-12-04 |
| **Chuẩn tuân thủ** | Rule `R1`, `R2`, `R9`, `R14`, `R15`, `GEMINI.md` §20.2 & §20.4 (100% sơ đồ `.png`, 0% cú pháp LaTeX, 0% cây chữ ASCII/Mermaid thô, 0% màu đỏ tươi FUTECH — chuẩn Navy `#251C53`, Cam `#F05922`, Deep Terracotta `#B43E18` / `#EB6B40`) |

---

## GIẢ ĐỊNH KỸ THUẬT & MỤC TIÊU KIẾN TRÚC (`ARCHITECTURAL ASSUMPTIONS & GOALS`)

> **ASSUMPTIONS I'M MAKING (Tech Lead Architecture Baseline):**
> 1. **Tương thích ngược không gián đoạn công trường (`Zero-Disruption Fleet Migration`):** Hàng trăm trạm ZCU ngoài thực địa đang vận hành `ZcuAgent v3.8` (`Protocol v1` trên cổng TCP/TLS `17600`) chưa thể nâng cấp trong cùng một ngày. Do đó, `CcuClient v4.0` và `CcuUI v4.0` bắt buộc phải tự động nhận diện phiên bản giao thức ngay trong bước bắt tay đầu tiên để điều khiển trơn tru cả Agent `v3.8` lẫn Agent `v4.0`.
> 2. **Giới hạn phần cứng biên khắc nghiệt (`Edge Hardware Constraints`):** Bo mạch tủ thông minh `iLocker` sử dụng SoC **ARM64 Rockchip RV1126 / RV1126B** (RAM `1–2 GB`, Minimal Linux Kernel `4.19+` không cài sẵn `.NET Runtime` toàn cục theo `G006`, chạy trực tiếp Avalonia DRM/KMS trên `/dev/dri/card0` không có X11 theo `G007`, chia sẻ bộ nhớ CMA với bộ giải mã camera VPU theo `G003`). Mọi thiết kế cho `ZcuAgent.Embedded` phải đảm bảo đóng gói tự thân (`--self-contained true`) và giữ mức `VmRSS ≤ 55 MB` ở chế độ chờ.
> 3. **Môi trường mạng phân tán không IP tĩnh (`Hostile NAT / 4G / Isolated Camera VLAN`):** Thiết bị công trường đặt sau Router SIM 4G (CGNAT 2 lớp) hoặc tường lửa doanh nghiệp chỉ cho phép kết nối chiều ra cổng `TCP 443`, trong khi các Camera LPR (`Dahua`, `Hikvision`, `Milesight`, `Tiandy` đẩy sự kiện cổng `10676`) và bộ điều khiển làn (`Kztek E02-E32`) nằm cô lập ở dải mạng phụ `eth1` sau lưng ZCU.
> 4. **Kỷ luật Design System tập đoàn (`KztekComponentAvalonia First`):** Toàn bộ giao diện Avalonia trên `CcuUI`, `LicenseStudio` và lớp phủ máy đích phải khai thác `≥ 98%` thành phần từ `KztekComponentAvalonia v2.0`, tuyệt đối không viết lẻ control tùy biến ngoài thư viện dùng chung (§20.2) và không sử dụng dải màu đỏ tươi thuộc nhận diện thương hiệu FUTECH.

- **Mục tiêu cốt lõi (`Goals`):** Giải quyết triệt để 100% nợ kỹ thuật, **14 lỗ hổng bảo mật (`SEC-01` → `SEC-14`)**, **7 lỗi gốc thư viện (`KZ-BUG-01` → `KZ-BUG-07`)** và **10 điểm mù vận hành thực địa** đã chỉ ra tại Báo cáo Kiểm toán `v3.8`; kiến tạo nền tảng thương mại đa nền tảng hợp nhất từ Desktop, Embedded ARM64, Windows, Cloud Relay đến Web HTML5.
- **Giới hạn ngoài phạm vi giai đoạn v4.0 (`Non-Goals`):** Không xây dựng ứng dụng điều khiển máy đích chạy hệ điều hành macOS hoặc iOS/Android (điện thoại/máy tính bảng đóng vai trò thiết bị **đi điều khiển** thông qua cổng `Web HTML5 Portal`, không làm thiết bị bị điều khiển); không nhúng bộ giải mã RTSP đa luồng nặng vào trong `ZcuAgent` mà giải quyết bằng đường hầm chuyển tiếp TCP nguyên bản sang trình duyệt/công cụ trên máy kỹ thuật viên.

---

## PHẦN 1. KIẾN TRÚC TỔNG THỂ HỆ SINH THÁI v4.0, CẤU TRÚC SOLUTION & ĐẶC TẢ WIRE-LEVEL `PROTOCOL v2`

### 1.1. Topo Kiến trúc Tổng thể Hệ sinh thái v4.0 (`Unified Industrial Remote & Fleet Platform`)

Kiến trúc `IPGS.RemoteControl v4.0` chuyển đổi toàn diện mô hình kết nối ngang hàng phụ thuộc mạng LAN + cổng SSH 22 rời rạc của `v3.8` sang kiến trúc **Đa tầng Hợp nhất (Direct LAN P2P + Outbound Cloud/On-Premise Relay + Multiplexed Single-Port Operations)** với 4 mặt phẳng tách biệt rõ ràng: (1) **Control & Identity Plane** (`RelayServer` + `RBAC` + `LicenseEngine v2` + `AuditVault`); (2) **Multiplexed Data Plane** (`Protocol v2` hợp nhất 8 kênh nghiệp vụ trên duy nhất một luồng TLS 1.3); (3) **Multi-Platform Edge Agents** (`ZcuAgent` X11/Wayland, `ZcuAgent.Embedded` ARM64 DRM/KMS, `WinAgent` Session 0/DXGI) kèm cầu nối xuyên vào VLAN thiết bị làn xe `eth1`; và (4) **Omnichannel Operator Consoles** (`CcuUI Unified Workspace Shell`, `Web HTML5 Slide-Over Viewer`, `NOC Smart Wallboard` và `KeyGen License Studio`).

![Topo kiến trúc tổng thể hệ sinh thái KZTEK Remote Control v4.0 đa nền tảng và Cloud Relay](assets/fig_arch_01_ecosystem_v4_topology.png)

---

### 1.2. Quy hoạch Cấu trúc Solution v4.0 Đồng bộ `.NET LTS` & Chiến lược Vệ sinh Kho Mã nguồn

Để chấm dứt tình trạng phân mảnh 3 phiên bản `.NET 8.0 / 9.0 / 10.0`, xóa bỏ cơ chế chia sẻ tệp mong manh `<Compile Include="..." Link="..."/>` và dọn sạch 100% tệp nháp chứa mật khẩu cứng trong Git, `IPGS.RemoteControl.sln` thế hệ v4.0 được chuẩn hóa thông qua hai tệp cấu hình gốc ở thư mục cha (`Directory.Build.props` bật `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, đa đích `net8.0` / `net10.0` LTS; và `Directory.Packages.props` khóa tập trung `Avalonia 12.1.2`, `SSH.NET 2026.0.0`, `SkiaSharp 3.119.4`) với **10 dự án thành phần chính quy** (cùng thư viện nền `KztekComponentAvalonia`):

| STT | Tên Dự án Chuẩn hóa trong Solution v4.0 | Loại hình & `TargetFramework` | Trách nhiệm Kiến trúc Cốt lõi & Ranh giới Phụ thuộc (`SOLID / DIP`) |
|---:|---|---|---|
| 1 | **`IPGS.RemoteControl.Protocol`** | Class Library (`net8.0;net10.0`) | **Lõi Giao thức Độc lập Zero-Dependency:** Định nghĩa khung nhị phân `Protocol v1/v2`, `ProtocolCapabilities` (64-bit bitmask), bộ mã hóa/giải mã Zero-Allocation `ArrayPool<byte>`, `MultiplexedChannelRouter`, cấu trúc thông điệp 8 kênh, mật mã `HMAC-SHA256 Challenge` và hợp đồng dữ liệu `.kzlic` của `LicenseEngine v2`. Tuyệt đối không tham chiếu Avalonia hay `SSH.NET`. |
| 2 | **`IPGS.RemoteControl.CcuClient`** | Class Library (`net8.0;net10.0`) | **Core Operations & Fleet SDK:** Quản lý kết nối `RemoteControlClient` (Strict TLS Pinning sửa `SEC-01`, tự động chuyển mạch LAN P2P ↔ Cloud Relay), `LocalTcpTunnelListener` (1-Click Camera/Controller Proxy), `SshConnectionFactory` (Host Key TOFU sửa `SEC-04`), `SshSudoExecutor` (100% STDIN sửa `SEC-05`), `CanaryRolloutEngine` (60s Watchdog), `SecretProtector v2` (Windows DPAPI + Entropy / Linux LibSecret & AES-GCM sửa `SEC-08`) và `OpenDmlAvi64Recorder` / `Fmp4Recorder`. |
| 3 | **`IPGS.RemoteControl.CcuUI`** | Desktop App (`net8.0;net10.0`, Avalonia 12) | **Unified Desktop Control Center:** Ứng dụng bàn điều khiển hợp nhất dùng mô hình MVVM (`CommunityToolkit.Mvvm`), 1 cửa sổ gốc `MainWorkspaceWindow` chứa **34 Modular `UserControl` (`< 250` dòng AXAML/tệp theo §20.4)**, tích hợp cổng `StartupLicenseGate` ngay tại `App.OnFrameworkInitializationCompleted` (`SEC-02`). |
| 4 | **`IPGS.RemoteControl.ZcuAgent`** | Linux Worker + Overlay (`net8.0` LTS) | **Linux Desktop & Headless Target Daemon (`linux-x64` / `linux-arm64`):** Triển khai `IScreenCapturer` / `IInputInjector` cho cả **X11** (`XShm` + `XTest` + Native X11 `XConvertSelection` Clipboard loại bỏ hoàn toàn tiến trình ngoài `xclip` 2s) và **Wayland** (`PipeWire` + `XDG RemoteDesktop Portal` kèm Restore Token + `/dev/uinput`), tích hợp cửa sổ nhẹ vẽ `Floating Security Banner`, `True Privacy Curtain (Fail-Open 15s)`, `2-Way Chat` & `Laser Pointer`. |
| 5 | **`IPGS.RemoteControl.ZcuAgent.Embedded`** | Embedded Daemon (`net8.0` LTS, Self-Contained) | **Linux Embedded DRM/KMS Agent cho Rockchip RV1126 / RV1126B (`linux-arm64`):** Biên dịch `--self-contained true` (`G006`) tinh gọn không phụ thuộc X11/GTK; chụp trực tiếp plane đồ họa `/dev/dri/card0` (`drmModeGetFB2` / `PRIME DMABUF` / `kmsgrab` theo `G007`), mã hóa phần cứng qua `librockchip_mpp` (tuân thủ chuỗi đóng an toàn `G003` & `malloc_trim` `G002`), bơm cảm ứng đa điểm xoay dọc/ngang qua `/dev/uinput`, duy trì `VmRSS ≤ 55 MB`. |
| 6 | **`IPGS.RemoteControl.WinAgent`** | Windows Service + Worker (`net8.0-windows`) | **Windows Target Agent cho PC Thu ngân & Server:** Kiến trúc kép gồm `WinAgent.Service` chạy ở `Session 0` (`LocalSystem`) giao tiếp Named Pipe bảo mật ACL với `WinAgent.DesktopWorker` khởi chạy tự động trong phiên `Console / Winlogon / UAC Secure Desktop`; chụp màn hình qua `DXGI Desktop Duplication API` (native GPU Dirty-Rects), bơm phím `SendInput` + `SendSAS()` và che màn hình qua `SetWindowDisplayAffinity` / Magnification. |
| 7 | **`IPGS.RemoteControl.RelayServer`** | ASP.NET Core Server (`net8.0;net10.0`) | **Rendezvous, Zero-Copy TLS Relay & Governance Server:** Nhận kết nối ngược `Outbound TLS 443` từ mọi Agent sau NAT/4G/CGNAT; điều phối đục lỗ P2P hoặc chuyển tiếp luồng nhị phân `System.IO.Pipelines` không giải mã trung gian (End-to-End Encrypted Session); quản trị Danh bạ phân cấp 4 tầng, xác thực `RBAC` cấp vé phiên JWT hiệu lực `15 phút` và lưu trữ `Hash-Chained AuditVault`. |
| 8 | **`IPGS.RemoteControl.Web`** *(WebPortal)* | ASP.NET Core + TypeScript (`net8.0;net10.0`) | **HTML5 Zero-Install Portal & CMS Slide-Over Widget:** Trình điều khiển trực tiếp trên trình duyệt qua `WebSocket Secure (WSS)` sử dụng `WebCodecs API` (H.264) + `Canvas 2D` (Dirty-Rect WebP), `xterm.js` (PTY kênh `6`), trình duyệt tệp kênh `5` và chế độ nhúng `Signed Embed URL` 1-click cho phần mềm Web `iPGS` / `iLocker CMS`. |
| 9 | **`IPGS.RemoteControl.LicenseStudio`** | Desktop App (`net8.0;net10.0`, Avalonia 12) | **KeyGen License Studio GUI (Thay thế hoàn toàn `KeyGen` CLI 20 dòng):** Ứng dụng quản trị vòng đời bản quyền 4 phân khu dùng 100% `KztekComponentAvalonia v2.0`, kho khóa gốc `Ed25519` / `RSA-PSS-3072` mã hóa `AES-256-GCM`, quản lý hợp đồng, phát hành tệp `.kzlic` + mã QR Offline + biên bản PDF và xuất danh sách thu hồi `.kzcrl`. |
| 10 | **`IPGS.RemoteControl.Tests`** *(kèm `KztekComponentAvalonia`)* | xUnit + Avalonia Headless (`net8.0;net10.0`) | **Comprehensive Verification Suite & Shared UI Library:** Mở rộng từ `117` ca kiểm thử hiện tại lên `≥ 320` ca kiểm thử bao phủ 100% `Protocol v2`, `Strict TLS Pinning`, `HMAC Auth`, `O_NOFOLLOW File Sandbox`, `LicenseEngine v2` và kiểm thử giao diện tự động bằng **`Avalonia.Headless.XUnit`** cho `KztekComponentAvalonia v2.0` (`50` controls) cùng 34 `UserControl` của `CcuUI`. |

**Quy hoạch Dọn dẹp Triệt để Rác Kỹ thuật khỏi Kho Mã nguồn (`Repository Sanitization Plan`):**
1. **Xóa vĩnh viễn 4 tệp C# nháp ở thư mục gốc:** `check_ssh.cs` (lộ IP và mật khẩu `"kztek" / "123456"`), `GenerateKeys.cs` (bản sao trùng lặp của `KeyGen`), `check.cs` và `test.cs`; đồng thời xoay vòng toàn bộ mật khẩu mặc định tại phòng lab.
2. **Xóa bỏ 3 thư mục dự án thử nghiệm rời rạc ngoài `.sln`:** `TestSsh/` (loại bỏ hoàn toàn gói `SSH.NET 2025.1.0` dính 2 CVE thuộc `SEC-12`), `TestAva/` và `TestDeploy/` (các kịch bản kiểm chứng hữu ích được chuẩn hóa chuyển vào `IPGS.RemoteControl.Tests/Integration/`), cùng các thư mục tạm `temp*`.
3. **Loại bỏ 72 tệp nhị phân biên dịch sẵn khỏi Git Tracking:** Gỡ bỏ `IPGS.RemoteControl.ZcuAgent/publish/linux-x64/` và `IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64/` khỏi lịch sử theo dõi Git, bổ sung quy tắc vào `.gitignore` và thay bằng bước tự động đóng gói `MSBuild Target` / CI Pipeline kèm tệp manifest `sha256sums.txt` ký số (`SEC-14`).

---

### 1.3. Đặc tả Kỹ thuật Wire-Level Giao thức `Protocol v2` (Tương thích Ngược 100% với Agent v3.x)

#### 1.3.1. Cơ chế Đàm phán Phiên bản Tương thích Ngược (`Dual-Compatible Handshake`) & Khóa chặt TLS/HMAC

Để đảm bảo `CcuClient v4.0` giao tiếp mượt mà với cả `ZcuAgent v3.8` cũ lẫn các Agent `v4.0` mới mà không cần đổi cổng mạng (`17600`), quá trình thiết lập phiên diễn ra qua **4 pha xác định nghiêm ngặt**:

![Trình tự bắt tay Protocol v2 tương thích ngược, xác thực HMAC-SHA256 và ghép luồng 8 kênh Multiplexed](assets/fig_arch_02_protocol_v2_multiplex_sequence.png)

1. **Pha 1 — Thiết lập Tầng Truyền tải TLS 1.3 Nghiêm ngặt (Khắc phục Triệt để `SEC-01`):**
   - Mặc định mọi Agent v4.0 đặt `RequireTls = true`. Khi `CcuClient` mở kết nối tới cổng `17600` (hoặc qua đường hầm `RelayServer`), hàm `NegotiateTlsAsync` thực thi `SslStream.AuthenticateAsClientAsync` với bộ kiểm tra chứng chỉ phân tách rõ 3 trạng thái:
     - **Trường hợp A (`ExpectedCertFingerprint` đã được ghim trong hồ sơ máy):** Nếu chứng chỉ máy đích trả về có mã băm `SHA-256` khác với vân tay đã ghim, callback lập tức đánh dấu `TlsValidationOutcome.PinMismatch` và ném ngoại lệ chuyên biệt `TlsCertificatePinMismatchException`. **CẤM TUYỆT ĐỐI mọi nhánh `catch` hạ cấp về TCP thường!** Phiên chuyển thẳng sang trạng thái `SecurityBlocked` và kích hoạt hộp thoại `KzSecurityFingerprintDialog` cảnh báo tấn công xen giữa (`MitM`) trước khi gửi bất kỳ byte xác thực nào.
     - **Trường hợp B (Kết nối lần đầu tiên — `ExpectedCertFingerprint` rỗng):** Trả về trạng thái chờ xác nhận `TOFU` (`Trust On First Use`), hiển thị vân tay `SHA-256` trên giao diện để kỹ thuật viên bấm ghim vào hồ sơ.
     - **Trường hợp C (Hỗ trợ có kiểm soát cho trạm `v3.8` cũ tắt TLS trong LAN cô lập):** Chỉ cho phép kết nối TCP không mã hóa khi **đồng thời** thỏa mãn 2 điều kiện: (1) Hồ sơ máy chưa từng ghim `ExpectedCertFingerprint` VÀ (2) Quản trị viên chủ động bật cờ `AllowLegacyPlaintextLan = true` (mặc định `false`) kèm huy hiệu cảnh báo màu Hổ phách trên thanh tiêu đề phiên.
2. **Pha 2 — Bắt tay Nhận diện `Protocol v1` vs `Protocol v2` (`Backward-Compatible Hello`):**
   - Ngay sau khi thông luồng, Client gửi khung `ClientHello` tuân thủ đúng định dạng 5-byte cổ điển (`[Length: uint32 BE][Type = 0x01: byte]`) để Agent `v3.8` đọc hiểu bình thường, nhưng nối thêm phần mở rộng tự mô tả ở cuối payload: `[ClientVersion = "4.0": UTF8] + [MagicV2 = 0x4B5A5632 ("KZV2"): uint32] + [ClientCapabilities: uint64]`.
   - **Nếu máy đích là `ZcuAgent v3.8`:** Agent bỏ qua phần đuôi mở rộng (hoặc đọc theo độ dài cũ) và phản hồi gói `ServerHello (0x02)` không chứa chuỗi magic `"KZV2"` → `CcuClient` tự động kích hoạt **`ProtocolV1Adapter`** (giữ nguyên khung 5-byte đơn kênh và tự động chuyển các tác vụ SFTP/Terminal sang kênh SSH dự phòng).
   - **Nếu máy đích là Agent `v4.0` (`ZcuAgent` / `Embedded` / `WinAgent`):** Agent nhận diện `"KZV2"` và phản hồi gói `ServerHelloV2 (0x02)` chứa: `[MagicV2 = 0x4B5A5632] + [NegotiatedCapabilities: uint64] + [ServerNonce: 32 bytes CSPRNG] + [AgentPlatform: byte (1=LinuxX11, 2=LinuxWayland, 3=LinuxArmDrm, 4=Windows)] + [ScreenWidth: uint16] + [ScreenHeight: uint16]`. Ngay sau gói này, cả hai đầu chuyển sang **Bộ đóng khung Đa kênh `Protocol v2` (`12-byte Multiplex Frame Header`)**!
3. **Pha 3 — Xác thực Không Lộ Bí mật Gốc (`HMAC-SHA256 Challenge-Response` & `RBAC Ephemeral Ticket`, Khắc phục `SEC-09`):**
   - Thay vì truyền thẳng chuỗi `Token` tĩnh trên đường truyền như `v3.8`, `Protocol v2` hỗ trợ 2 phương thức xác thực trên `Channel 0`:
     - **Chế độ LAN Direct (`AuthChallengeResp`):** Client tính `Proof = HMAC-SHA256(Key = SHA256(SharedToken), Data = ServerNonce || ClientNonce || TimestampUnixSec || CertFingerprintBytes)` và gửi `[ClientNonce: 32B][Timestamp: int64][OperatorDisplayName: UTF8][Proof: 32B]`. Phía Agent kiểm tra độ lệch thời gian `± 120 giây`, băm cố định 32 bytes trước khi gọi `CryptographicOperations.FixedTimeEquals` (triệt tiêu 100% rò rỉ độ dài Token qua thời gian phản hồi) và quản lý chống vét cạn bằng bộ đệm `BoundedLruCache(Capacity = 4096)` gom theo tiền tố `/64` cho IPv6.
     - **Chế độ Cloud/Enterprise Relay (`AuthEphemeralJwt`):** Client trình vé phiên ngắn hạn `Ed25519-Signed JWT` (hiệu lực `15 phút`, gắn chặt `DeviceId`, `OperatorUserId`, `OperatorRole`, `TicketId`, `MandatoryRecordFlag`) do `RelayServer` cấp — nhân viên hỗ trợ hoàn toàn không hề biết `SharedToken` hay mật khẩu của máy đích.

#### 1.3.2. Cấu trúc Khung Nhị phân Đa kênh `12-Byte Multiplex Header` & Đường ống Đọc/Ghi Zero-Allocation

Ngay sau khi nâng cấp lên `Protocol v2`, mọi gói tin trên đường truyền đều dùng chung cấu trúc đầu khung **12 bytes cố định (Big-Endian)** đọc/ghi trực tiếp qua `Span<byte>` / `BinaryPrimitives` với **0 byte cấp phát rác trên Heap**:

| Offset (Byte) | Tên Trường (`Field`) | Kiểu Dữ liệu | Mô tả Kỹ thuật & Quy tắc Kiểm soát Biên An toàn |
|---:|---|---|---|
| `0..3` | `PayloadLength` | `uint32 BE` | Độ dài phần dữ liệu của khung hiện tại. Chốt chặn cứng `MaxFramePayload = 262,144 bytes (256 KB)` — các tệp lớn hoặc khung hình I-Frame lớn tự động cắt thành nhiều mảnh `64 KB` để các gói chuột/phím ưu tiên cao xen kẽ tức thì (chống Head-of-Line Blocking). |
| `4` | `ChannelId` | `uint8` | Định danh kênh ghép luồng từ `0` đến `8` (chi tiết tại Bảng 1.3.4). |
| `5` | `Opcode` | `uint8` | Mã lệnh nghiệp vụ riêng trong phạm vi từng kênh (`0x01..0xFF`). |
| `6` | `Flags` | `uint8` | Bitmask cờ khung: `Bit 0 = EndOfMessage (EOM)`, `Bit 1 = CompressedZstd`, `Bit 2 = PriorityUrgent`, `Bit 3 = AckRequired`, `Bit 4 = EncryptedPayload`. |
| `7` | `ReservedQoS` | `uint8` | Hạng ưu tiên hàng đợi gửi (`0 = Realtime Input`, `1 = Control/Privacy`, `2 = Video/Audio`, `3 = Interactive PTY/Tunnel`, `4 = Bulk File Transfer`). |
| `8..11` | `StreamOrSeqId` | `uint32 BE` | Mã luồng con (`SubStreamId`) cho phép mở đồng thời nhiều phiên truyền tệp song song trên `Channel 5` hoặc nhiều cổng Camera Proxy trên `Channel 7` mà không lẫn dữ liệu. |

**Giải pháp Triệt tiêu 100% Rác LOH ở Chiều Nhận CCU (Khắc phục `MessageCodec.cs:84` & `RemoteScreenViewModel.cs:407`):**
- Trong `IPGS.RemoteControl.Protocol`, phương thức mới `MultiplexFrameReader.ReadNextFrameAsync(PipeReader)` thuê vùng đệm trực tiếp từ `ArrayPool<byte>.Shared.Rent(payloadLength)` bọc trong cấu trúc `readonly struct PooledFrame : IDisposable` và chuyển thẳng `ReadOnlyMemory<byte>` tới bộ giải mã của kênh đích, trả lại vùng đệm trong khối `finally` — đưa tốc độ xả rác LOH từ `1.5–30 MB/s` về đúng **`0 B/s`**.
- Ở tầng hiển thị `RemoteViewportControl`, bộ giải mã hình ảnh ghi trực tiếp pixel `BGRA8888` vào con trỏ `ILockedFramebuffer.Address` của cặp Ping-Pong `WriteableBitmap` đã cấp phát sẵn (loại bỏ hoàn toàn lệnh `new SKBitmap` `8.3 MB` mỗi khung hình), và khi đổi độ phân giải màn hình đích luôn đẩy thao tác giải phóng bitmap cũ sang `Dispatcher.UIThread.Post` theo đúng bài học `G011`.

#### 1.3.3. Bảng Định nghĩa 64-Bit `ProtocolCapabilities` Bitmask

| Nhóm Bit | Tên Hằng số Cờ (`ProtocolCapabilities`) | Ý nghĩa Đàm phán Năng lực Giữa Client & Agent |
|---|---|---|
| `Bit 0..3` | `MultiplexV2 (0)`, `HmacAuth (1)`, `EphemeralJwtAuth (2)`, `ZstdCompression (3)` | Xác nhận hỗ trợ ghép kênh 12-byte, xác thực không lộ Token và nén nhanh Zstd cho dữ liệu tĩnh/file. |
| `Bit 4..9` | `DirtyRectTiles (4)`, `CodecWebPLossless (5)`, `CodecH264Hw (6)`, `CodecHevcHw (7)`, `ThumbnailStream (8)`, `VirtualDisplay (9)` | Đàm phán thuật toán truyền hình ảnh tối ưu theo phần cứng hai đầu (tự chọn WebP cho văn bản tĩnh và H.264 MPP/VAAPI/DXGI cho video động) và luồng ảnh nhỏ NOC. |
| `Bit 10..13` | `MultiTouchUinput (10)`, `HardwareScanCode (11)`, `SendSasCtrlAltDel (12)`, `RichClipboardImage (13)` | Cho phép gửi tọa độ chạm đa điểm chuẩn Kiosk dọc RV1126B, gửi `Ctrl+Alt+Del` cấp nhân và dán ảnh trực tiếp qua Clipboard. |
| `Bit 14..18` | `NativeFileZeroSsh (14)`, `NativePtyShell (15)`, `TcpPortTunnel (16)`, `LanOnvifDiscovery (17)`, `CanarySelfWatchdog (18)` | Kích hoạt toàn bộ công cụ quản trị hệ thống, SFTP an toàn `O_NOFOLLOW`, Terminal ANSI và **1-Click Camera Proxy** ngay trên cổng Agent mà **không cần mở cổng SSH 22**. |
| `Bit 19..23` | `TruePrivacyCurtain (19)`, `MultiViewerSession (20)`, `TwoWayChatOverlay (21)`, `LaserAnnotation (22)`, `AudioOpus (23)` | Mở khóa nút `🕶️ Che màn hình` (nếu bit `19 = 0`, UI tự động khóa nút và ghi rõ thiết bị không hỗ trợ, chấm dứt 100% ảo giác `SEC-07`), cộng tác đa kỹ thuật viên và con trỏ Laser. |

#### 1.3.4. Đặc tả Chi tiết 9 Kênh Ghép luồng (`Channel 0` → `Channel 8`) & Bộ Điều tiết QoS

Bộ lập lịch gửi khung (`Weighted Fair Priority Scheduler`) trên cả Agent và Client chia luồng dữ liệu thành **9 kênh chuyên biệt (`0..8`)** sử dụng cơ chế cấp tín dụng cửa sổ trượt (`ChannelWindowCredit = 512 KB` cho kênh tải tệp) nhằm đảm bảo ngay cả khi đang đẩy gói cập nhật `100 MB` trên `Channel 5`, độ trễ nhấp chuột trên `Channel 3` vẫn giữ ổn định **`< 5 ms`**:

| Kênh (`ID`) | Tên Kênh & Hạng Ưu tiên QoS | Tập Lệnh (`Opcodes`) & Cấu trúc Bản tin Trọng tâm | Giá trị Kỹ thuật & Bảo mật Đột phá Giải quyết Nợ v3.8 |
|---:|---|---|---|
| **`0`** | **`Control & Telemetry`** *(QoS P1)* | `HelloV2`, `AuthChallenge`, `CapUpdate`, `Ping/Pong`, `SelectMonitor`, `SetVirtualRes`, `TelemetryPush`, `PlaybookAlert` | Duy trì nhịp tim kiểm tra rớt mạng, đồng bộ danh sách màn hình thật/ảo và đẩy định kỳ mỗi `3–5s` gói chỉ số nhẹ (`CPU%`, `RAM%`, `Disk%`, `SoC Temp °C`, số lượng `DMABUF fd` phòng ngừa `G003`, trạng thái ping Camera nội bộ). |
| **`1`** | **`VideoMain`** *(QoS P2)* | `KeyFrameFull`, `DirtyTileBatch` (`64×64` WebP/JPEG), `VideoNalPacket` (`H.264/HEVC`), `VideoQualityHint`, `CongestionFeedback` | Truyền luồng hình ảnh điều khiển chính với cơ chế phản hồi độ trễ giải mã (`RenderAck`) giúp Agent tự động điều tiết tốc độ khung hình (`5–60 FPS`) mà không gây tồn đọng hàng đợi TCP (`G014`, `G017`). |
| **`2`** | **`VideoThumb`** *(QoS P3)* | `ThumbSubscribe(IntervalMs, MaxWidth)`, `ThumbFrameWebP`, `ThumbPause` | Cung cấp luồng ảnh thu nhỏ độc lập tốc độ thấp (`0.5–1 FPS`, kích thước `320×180` ngang hoặc `240×384` dọc, `< 25–35 KB/s`) phục vụ **Tường giám sát `NOC Smart Wallboard` 16–36 ô** mà không làm nghẽn mạng LAN hay tốn RAM máy trạm trực. |
| **`3`** | **`Input`** *(QoS P0 — Cao nhất)* | `MouseMoveRel/Abs`, `MouseButton`, `MouseWheel`, `KeyScan/Sym`, `TouchFrameMulti`, `ReleaseAllInputs`, `InjectSas` | Đi đường ưu tiên số 0 vượt trước mọi gói hình ảnh/file; bổ sung khung cảm ứng đa điểm `TouchFrameMulti` (`SlotId`, `TrackingId`, tọa độ chuẩn hóa `0..65535` tự xoay ma trận khi màn hình Kiosk RV1126B dựng dọc `800×1280`). |
| **`4`** | **`Audio & RichClipboard`** *(QoS P2/P3)* | `AudioOpusFrame`, `ClipboardMeta(MimeType, Size, Sha256)`, `ClipboardChunk` | Nâng cấp từ clipboard văn bản thuần túy (và bỏ hẳn lệnh gọi `xclip` 2 giây trên X11) lên truyền cả văn bản UTF-8 (`≤ 1 MB` theo `G015`) lẫn ảnh chụp màn hình `PNG/JPEG` (`≤ 10 MB`) trực tiếp bằng `Ctrl+C` / `Ctrl+V`. |
| **`5`** | **`FileZeroSsh`** *(QoS P4 — Có Credit Window)* | `DirListReq/Resp`, `FileStat`, `TransferInit(OffsetResume)`, `FileChunk(64KB)`, `TransferVerifySha256`, `DeleteRecursive`, `Mkdir` | **Thay thế hoàn toàn 3 trình truyền file chồng chéo cũ và gỡ bỏ phụ thuộc cổng SSH 22:** Hỗ trợ nối tiếp phân mảnh (`Chunked Resume` khắc phục đứt kết nối `PMTUD G005`), xóa đệ quy chuẩn xác. **Khóa chặt `SEC-06`:** Trên Linux bắt buộc gọi syscall `openat(..., O_NOFOLLOW | O_CLOEXEC)` và đối chiếu `realpath` nằm trong vùng được phân quyền; trên Windows chặn `FileAttributes.ReparsePoint` và lọc sạch ký tự `\`/`..` trong mọi tên tệp tải về! |
| **`6`** | **`PtyShell`** *(QoS P2)* | `PtyOpen(Cols, Rows, Term="xterm-256color")`, `PtyStdin`, `PtyStdout`, `PtyResize`, `PtySignal(SIGINT/SIGTERM)`, `PtyExit` | Cung cấp cửa sổ dòng lệnh tương tác thực thụ (`openpty` / `ConPTY`) cho `KzTerminalControl` ngay bên trong kết nối TLS của Agent (chỉ cho phép khi vé phiên RBAC có quyền `L2/L3 Admin` và ghi nhật ký toàn bộ dòng lệnh vào `AuditVault`). |
| **`7`** | **`TcpPortTunnel`** *(QoS P3 — 1-Click VLAN Proxy)* | `LanScanReq` (`ARP + ONVIF WS-Discovery`), `LanScanResp`, `TunnelOpen(SubStreamId, TargetIp, TargetPort)`, `TunnelData`, `TunnelClose` | **Vũ khí hiện trường chuyên biệt của KZTEK:** Ánh xạ tức thì cổng cục bộ `127.0.0.1:<port>` trên máy kỹ thuật viên xuyên qua ZCU vào thẳng mạng VLAN cô lập `eth1` để cấu hình trực tiếp trang Web/RTSP/Sự kiện của **Camera LPR Dahua, Hikvision, Milesight, Tiandy (cổng `80`, `443`, `554`, `8000`, `37777`, `10676`)** và bộ điều khiển **`Kztek E02-E32`**. Chống `OWASP A10 (SSRF)` bằng danh sách trắng dải subnet nội bộ được phép cầu nối và chặn tuyệt đối loopback `127.0.0.0/8` của chính ZCU nếu không có quyền Admin. |
| **`8`** | **`CollabAndPrivacy`** *(QoS P1)* | `PrivacyCurtainReq(Enable, HotlineText)`, `PrivacyCurtainAck(State)`, `PrivacyHeartbeat(3s)`, `ChatMsg(Id, Sender, Text)`, `ChatAck`, `LaserStroke(Viewer, Points, Ttl=3000)`, `ViewerList`, `RoleHandoff` | Khép kín an toàn vận hành phía máy đích: xác nhận 2 chiều **True Privacy Curtain** kèm nhịp tim `3 giây` nuôi công tắc sinh tử **`Fail-Open 15s`**; hội thoại **Chat nổi 2 chiều** không qua `notify-send`; chiếu **Laser Pointer** hướng dẫn tại chỗ và điều phối tối đa `5` kỹ thuật viên cùng xem/chuyển giao quyền điều khiển phiên. |


---

## PHẦN 2. ĐA NỀN TẢNG TARGET AGENTS, ADAPTIVE STREAMING ENGINE v2, CLOUD RELAY, LICENSE ENGINE v2 & CANARY HARDENING

### 2.1. Kiến trúc `Adaptive Streaming Engine v2` & Bộ Ghi hình Không Trần Dung lượng (`OpenDML AVI64 / fMP4`)

Mục tiêu cốt lõi của `Adaptive Streaming Engine v2` là giải quyết đồng thời hai bài toán đối lập trong môi trường vận hành của KZTEK: (1) Khi kỹ thuật viên đọc chữ nhỏ trong cửa sổ Terminal, tệp cấu hình JSON hoặc bảng đối soát vé xe trên đường truyền SIM 4G yếu (`1–2 Mbps`), chữ phải **sắc nét tuyệt đối không bị nhòe viền màu (`Chroma Subsampling 4:2:0`)** và tốn cực ít băng thông khi màn hình đứng yên; (2) Khi trên màn hình Kiosk/PC Làn đang phát luồng video camera nhận diện biển số chuyển động liên tục, khung hình phải **mượt mà `30–60 FPS` với mức tải CPU tối thiểu** nhờ bộ mã hóa phần cứng.

![Kiến trúc đường ống Adaptive Streaming Engine v2 đa phần cứng và cơ chế Canary 60s Watchdog Rollback](assets/fig_arch_03_streaming_and_canary_pipeline.png)

#### 2.1.1. Giải thuật Lai `64×64 Dirty-Rect Tile Diffing (WebP/Zstd)` ↔ `Hardware H.264/HEVC` Tự động Chuyển Mạch

1. **Chia lưới Ô vuông `64×64` & Đối khớp Mã băm Vector SIMD (`< 0.4 ms / khung 1080p`):**
   - Khung hình chụp từ màn hình đích được chia thành lưới ô `64×64 pixels` (`30×17 = 510` ô cho màn hình ngang `1920×1080`; `13×20 = 260` ô cho màn hình cảm ứng dọc `800×1280` của tủ `iLocker`).
   - Bộ so sánh `SimdTileDiffer` sử dụng tập lệnh vector hóa (`Avx2` trên `x64` và `AdvSimd NEON` trên `ARM64`) tính nhanh mã băm `XXHash64` của từng ô so với khung hình tham chiếu liền trước (`PreviousShadowHashes`). Những ô không thay đổi từng điểm ảnh nào được bỏ qua hoàn toàn ngay tại RAM nguồn với chi phí mạng bằng **`0 byte`**.
2. **Máy Trạng thái Chuyển mạch Codec Động (`Hybrid Codec Mode Switcher`):**
   - **Chế độ 1 — `Precision Tile Mode` (`DirtyTileRatio < 35%` — Giao diện Kiosk chờ, Cấu hình, Bảng biểu, Mã nguồn):**
     - Hợp nhất các ô bẩn liền kề thành các hình chữ nhật tối ưu (`Bounding Rect Merging`), phân tích mật độ màu trong ô: nếu số màu riêng biệt thấp (văn bản, biểu mẫu UI), nén bằng **`WebP Lossless` hoặc `Zstd-RGB`** để giữ độ sắc nét `4:4:4` tuyệt đối; nếu ô chứa ảnh chụp camera nhỏ, nén bằng `WebP Lossy / TurboJPEG` chất lượng cao.
     - **Hiệu quả định lượng:** Khi màn hình Kiosk hoặc bàn thu ngân ít biến động (chỉ nhấp nháy đồng hồ giây hoặc con trỏ chữ), băng thông tiêu thụ giảm từ `3,500 – 12,000 Kbps` (Full-frame JPEG v3.8) xuống chỉ còn **`15 – 120 Kbps`** (tiết kiệm `85–95%` lưu lượng 4G).
   - **Chế độ 2 — `Hardware Stream Mode` (`DirtyTileRatio ≥ 35%` trong `≥ 3` khung liên tiếp — Mở video RTSP toàn khung, cuộn trang nhanh):**
     - Tự động chuyển sang đường ống nén video phần cứng độ trễ cực thấp (`Zero B-Frames`, `Periodic Intra-Refresh`, `CBR/VBR Adaptive` bám theo độ trễ RTT và hàng đợi socket):
       - **Trên Bo mạch Nhúng `Rockchip RV1126 / RV1126B` (`librockchip_mpp.so`):** Gọi trực tiếp bộ mã hóa phần cứng VPU (`MPP_CTX_ENC`, `MPP_VIDEO_CodingAVC` / `HEVC`). **Tuân thủ bắt buộc bài học sống còn `G003` và `G002`:** (a) Bảo vệ toàn bộ vòng đời mở/đóng VPU bằng khóa tĩnh toàn cục `s_mppEncoderLifecycleGate`; (b) Cấp phát đúng kích thước `mpp_frame_get_buf_size(frame)` cho buffer group; (c) Khi kết thúc phiên hoặc đổi độ phân giải, thực thi nghiêm ngặt **chuỗi 3 bước đóng an toàn**: gọi `mpi->reset(ctx)` xả sạch các gói tin đang chờ và hạ `ref_count` về `0` → gọi `mpp_destroy(ctx)` dừng luồng nền → gọi `mpp_buffer_group_put(group)` trả lại 100% `DMABUF file descriptors` về nhân DRM; (d) Cấu hình systemd `MALLOC_ARENA_MAX=2`, `DOTNET_GCConserveMemory=5` và gọi `malloc_trim(0)` ngay khi đóng phiên để chống phân mảnh bộ nhớ `glibc`.
       - **Trên Máy trạm Linux `x64` (`ZcuAgent`):** Tăng tốc phần cứng qua `VAAPI` (`/dev/dri/renderD128` trên GPU tích hợp Intel Atom/Celeron/Core) với nhánh dự phòng mềm `OpenH264` / `Dirty-Rect WebP`.
       - **Trên Máy trạm Windows (`WinAgent`):** Truyền thẳng `ID3D11Texture2D` trên GPU từ `DXGI Desktop Duplication` vào `MediaFoundation Hardware H.264 MFT` (`Intel QuickSync`, `NVIDIA NVENC`, `AMD AMF`) không cần chép ngược khung hình thô về RAM hệ thống.
   - **Chế độ Khôi phục Độ nét Tự động (`Lossless Sharpening Pass`):** Ngay khi màn hình chuyển từ chuyển động nhanh về đứng yên quá `250 ms`, Engine tự động gửi bù 1 lượt ô `WebP Lossless` cho các vùng vừa thay đổi để khử sạch mọi vết mờ nén video H.264, mang lại chữ văn bản sắc như in!

#### 2.1.2. Bộ Ghi hình Phiên Thế hệ Mới (`OpenDML AVI64` & `Fragmented MP4 fMP4`)

Khắc phục hoàn toàn giới hạn tràn biến đếm 32-bit (`uint _moviDataBytes` trần `4 GB` tại `SessionRecorder.cs:19`) khi quay các ca trực dài hoặc đẩy về kho kiểm toán tập trung:
- **Định dạng 1 — `Fragmented MP4 (fMP4 / ISO BMFF)` (Mặc định cho phiên H.264 & `AuditVault`):** Ghi theo từng phân đoạn độc lập `moof + mdat` độ dài `2 giây`. Ưu điểm vượt trội: không bị giới hạn dung lượng tệp, phát lại tức thì trên trình duyệt HTML5 của `AuditVaultExplorerPageView`, và **chống hỏng tệp 100%** (nếu máy trạm mất điện đột ngột giữa chừng, toàn bộ video đến giây trước đó vẫn mở xem bình thường mà không cần bước vá chỉ mục cuối tệp).
- **Định dạng 2 — `OpenDML AVI 2.0 (AVI64)` (Tương thích luồng khung ảnh tĩnh MJPEG/WebP):** Hỗ trợ mở rộng nhiều phân đoạn `AVIX` 64-bit nối tiếp với bảng siêu chỉ mục `indx`, ghi hoàn toàn bằng hằng chuỗi `u8` UTF-8 và `stackalloc` (`0 byte` cấp phát Heap theo đúng chuẩn `G013`).

---

### 2.2. Kiến trúc Đa Nền Tảng Target Agents (`ZcuAgent`, `ZcuAgent.Embedded` DRM & `WinAgent`)

Toàn bộ các Agent máy đích trong hệ sinh thái v4.0 cùng triển khai bộ 4 giao diện trừu tượng thống nhất: `IScreenCapturer`, `IInputInjector`, `IPrivacyCurtainProvider` và `ISystemClipboardBridge`, cho phép tầng lõi `Protocol v2` và `MultiplexedSessionHost` tái sử dụng chung **100% mã nguồn mạng, bảo mật và quản trị tệp**.

| Thành phần Trừu tượng | `ZcuAgent` — Linux X11 (`Ubuntu/Lubuntu x64`) | `ZcuAgent` — Linux Wayland (`Ubuntu 22.04 / 24.04+`) | `ZcuAgent.Embedded` — ARM64 DRM (`Rockchip RV1126 / RV1126B`) | `WinAgent` — Windows 10/11 (`Cabin Thu ngân & Server`) |
|---|---|---|---|---|
| **Chụp Màn hình (`IScreenCapturer`)** | `XShmGetImage` tốc độ cao + `X11DisplayResolver` tự dò `/tmp/.X11-unix/X*` & chống tắt màn hình `XSetScreenSaver` (`G016`). | `PipeWire` đọc `SPA_DATA_DmaBuf` / `MemFd` qua D-Bus `xdg-desktop-portal` (`ScreenCast`) kèm lưu `RestoreToken` bền vững. | Mở `/dev/dri/card0` đọc trực tiếp plane DRM đang hiển thị (`drmModeGetFB2` + `PRIME DMABUF` + `Rockchip RGA` sang `NV12` / fallback `kmsgrab` theo `G007`). | `WinAgent.DesktopHelper` gọi `IDXGIOutputDuplication` trong phiên `Console / Winlogon / UAC Secure Desktop` (lấy sẵn GPU Dirty-Rects). |
| **Bơm Chuột/Phím/Chạm (`IInputInjector`)** | `XTestFakeMotionEvent` / `XTestFakeKeyEvent` dùng `XFlush` không chặn luồng (`G010`) + ánh xạ `KeySym` / `KeyCode` vật lý. | `xdg-desktop-portal` (`RemoteDesktop` EIS) kết hợp thiết bị nhân `/dev/uinput` cho tổ hợp phím hệ thống. | Thiết bị nhân **`/dev/uinput`** giả lập cảm ứng đa điểm (`ABS_MT_SLOT`, `ABS_MT_POSITION_X/Y` tự xoay ma trận dọc `800×1280`) + bàn phím ảo cấp kernel. | `SendInput` chuẩn tọa độ đa màn hình + hàm hệ thống `SendSAS(FALSE)` gửi `Ctrl+Alt+Del` thật vào màn hình đăng nhập. |
| **Màn che Bảo trì (`IPrivacyCurtainProvider`)** | Cửa sổ phủ `OverrideRedirect` lớp trên cùng vẽ biển bảo trì KZTEK (tách khỏi luồng chụp Composite/Window) + `XGrabPointer/Keyboard` cục bộ. | Lớp phủ toàn màn hình `Wayland Layer-Shell` (`zwlr_layer_shell_v1` / Fullscreen Kiosk Curtain) + khóa tạm thiết bị đầu vào vật lý qua `evdev grab`. | Đẩy trực tiếp bộ đệm ảnh "Đang bảo trì KZTEK" lên **DRM Overlay Plane** ưu tiên cao trên `/dev/dri/card0` (trong khi Agent vẫn chụp buffer gốc của Primary Plane ứng dụng!) + `EVIOCGRAB` khóa cảm ứng vật lý. | Tạo cửa sổ phủ toàn màn hình gắn cờ `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)` kết hợp `BlockInput` có kiểm soát bởi Watchdog. |
| **Clipboard 2 Chiều (`ISystemClipboardBridge`)** | **Native X11 `XConvertSelection` (`XA_CLIPBOARD` + `INCR`)** — xóa sổ hoàn toàn lệnh `Process.Start("xclip")` chờ 2 giây cũ! | Giao thức `wl-clipboard` / `ext-data-control-v1` hoặc Portal Clipboard tích hợp trực tiếp không chặn luồng. | Cầu nối IPC cục bộ với ứng dụng Avalonia `ILocker.App` để dán mã cấu hình / chuỗi văn bản dài vào ô nhập Kiosk. | Win32 `AddClipboardFormatListener` đọc/ghi cả `CF_UNICODETEXT` (`≤ 1 MB` theo `G015`) và `CF_DIB / PNG` (`≤ 10 MB`). |
| **Màn hình Ảo Không HDMI (`Virtual Display`)** | Tự động kích hoạt cấu hình `xorg-video-dummy` / `xrandr --newmode` khi không phát hiện đầu ra vật lý kết nối. | Tạo màn hình ảo `PipeWire Virtual Output` / `GNOME Headless Remote Display` theo độ phân giải CCU yêu cầu. | Không cần cáp HDMI (bảng điều khiển DSI/LVDS hoặc bộ đệm DRM Dumb Buffer luôn tồn tại cố định theo thiết bị). | Tích hợp driver nhẹ `IddCx Indirect Display` tự tạo màn hình ảo `1920×1080` khi máy chủ CCU rút cáp màn hình. |

**Đặc tả Kỹ thuật Chuyên biệt cho `ZcuAgent.Embedded` trên Bo mạch `Rockchip RV1126 / RV1126B`:**
1. **Giải quyết triệt để hiện tượng màn hình đen `/dev/fb0` (`G007`):** Trên các tủ `iLocker` chạy `ILocker.App` bằng Avalonia DRM, giao diện thực tế được vẽ vào các bộ đệm `GBM / Dumb Buffer` gắn với `Primary Plane` của bộ điều khiển hiển thị `/dev/dri/card0`, còn `/dev/fb0` chỉ là vùng nhớ trống không cập nhật. `DrmKmsScreenCapturer` truy vấn trực tiếp trạng thái `drmModeGetCrtc` mỗi chu kỳ để lấy đúng `fb_id` hiện hành (kể cả khi ứng dụng Kiosk thực hiện lật trang *Page-Flipping* giữa 2–3 buffer), ánh xạ qua `drmPrimeHandleToFD` và dùng bộ tăng tốc phần cứng 2D `Rockchip RGA` thu nhận khung hình với tải CPU **`< 3.5%`**.
2. **Ngân sách Bộ nhớ Nghiêm ngặt (`VmRSS ≤ 55 MB Idle / ≤ 85 MB Streaming`):** Không nạp thư viện giao diện nặng vào tiến trình nền nhúng — lớp phủ `Security Banner`, `Privacy Curtain` và `Laser Pointer` trên RV1126 được kết xuất trực tiếp bằng Skia nhẹ lên một `DRM Overlay Plane` ARGB8888 kích thước gọn hoặc qua kênh IPC nội bộ tới ứng dụng Avalonia Kiosk đang chạy sẵn, giúp tiết kiệm hơn `120 MB` RAM trên bo mạch `1 GB`.

---

### 2.3. Hạ tầng `IPGS.RemoteControl.RelayServer`, Phân quyền `RBAC`, `AuditVault` & Cổng `WebPortal`

#### 2.3.1. Kiến trúc Kết nối Ngược `Outbound TLS 443` Xuyên NAT / 4G / CGNAT & Zero-Copy Relay

1. **Kênh Đăng ký Bền vững Không Cần Mở Cổng (`Persistent Outbound Control Channel`):**
   - Mỗi Agent (`ZcuAgent`, `Embedded`, `WinAgent`) được cấu hình địa chỉ `RelayEndpoint = https://relay.kztek.net:443` và cặp khóa định danh thiết bị riêng (`DeviceEd25519Key` sinh lúc đăng ký trạm).
   - Agent chủ động mở một kết nối chiều ra duy nhất qua cổng `TCP 443` bọc `TLS 1.3` (tương thích 100% với tường lửa doanh nghiệp khắt khe nhất và mạng di động SIM 4G CGNAT), gửi gói nhịp tim siêu nhẹ (`128 bytes` mỗi `45 giây`) kèm tóm tắt trạng thái sức khỏe trạm.
2. **Điều phối Kết nối Thông minh (`Smart Path Selection: LAN Direct → P2P → Zero-Copy Relay`):**
   - Khi kỹ thuật viên bấm kết nối tới một thiết bị từ `CcuUI`, `CcuClient` nhận thông tin định tuyến từ `RelayServer`: nếu phát hiện máy kỹ thuật viên và máy đích nằm thông dải LAN nội bộ (RTT `< 5 ms`), hệ thống tự động chuyển sang luồng **LAN Direct TLS** để không tiêu tốn băng thông máy chủ đám mây.
   - Nếu thiết bị nằm sau Router 4G hoặc mạng khách hàng khác tỉnh, `RelayServer` gửi tín hiệu `SpawnRelayTunnel(SessionId)` xuống Agent; Agent lập tức mở luồng dữ liệu thứ hai lên cổng `443` và `RelayServer` nối thông hai đầu bằng `System.IO.Pipelines` (`Zero-Copy Socket Splice` — chuyển tiếp các khung nhị phân đã mã hóa đầu-cuối giữa `CcuClient` và `Agent` với độ trễ tăng thêm tại máy chủ **`< 1.5 ms`** và mức RAM chỉ `~64 KB / phiên`).

#### 2.3.2. Kiểm soát Truy cập theo Vai trò (`RBAC`), Vé Phiên Ngắn hạn & Hộp Đen Kiểm Toán (`AuditVault`)

1. **Chấm dứt Chia sẻ Mật khẩu Gốc Công trình (`Zero Shared-Secret Exposure`):**
   - Kỹ thuật viên đăng nhập vào `CcuUI` hoặc `WebPortal` bằng tài khoản định danh cá nhân (`Username + Password + TOTP 2FA` hoặc `SSO OIDC`).
   - Hệ thống phân quyền theo **Ma trận RBAC 4 Vai trò gắn với Cây Dự án** (ví dụ: Kỹ thuật viên bảo trì miền Nam chỉ nhìn thấy nhánh dự án TP.HCM):
     - **`Role 1 — NOC Viewer`:** Chỉ xem `NOC Wallboard` và thông số sức khỏe `HealthTelemetry`, không được điều khiển chuột/phím hay mở SFTP.
     - **`Role 2 — Field Support L1`:** Được điều khiển màn hình (`Observe` hoặc `Full Control`), Chat 2 chiều, Laser Pointer và mở `1-Click Camera Web Proxy`, nhưng **bị khóa `PtyShell` và xóa tệp hệ thống**.
     - **`Role 3 — Senior Engineer L2`:** Có đầy đủ quyền `SftpExplorer`, `PtyShell`, cấu hình Kiosk và cập nhật ứng dụng `Canary Rollout` cho các dự án được giao.
     - **`Role 4 — Platform Security Admin L3`:** Quản trị người dùng, chính sách ghi hình bắt buộc, tra cứu `AuditVault` và thu hồi quyền truy cập toàn hệ thống trong `1 giây`.
   - Khi mở phiên, `RelayServer` kiểm tra quyền và ký cấp một **Vé phiên Ngắn hạn (`Ephemeral Session JWT` ký bằng `Ed25519`, hiệu lực đúng `15 phút`, khóa chặt vào `DeviceId` + `OperatorId` + `AllowedChannelsBitmask`)** để trình cho Agent — máy tính cá nhân của nhân viên hoàn toàn không lưu giữ bất kỳ mật khẩu gốc nào của khách hàng!
2. **Hộp Đen Sự Kiện Chuỗi Băm Chống Chỉnh Sửa (`SHA-256 Hash-Chained AuditVault`):**
   - Mọi hành động nhạy cảm (Mở/đóng phiên, Bật Privacy Curtain, Gõ lệnh trong `PtyShell`, Tải lên/Tải về/Xóa tệp trên `Channel 5`, Mở cổng Camera Tunnel, Chạy Canary Update) đều sinh bản ghi kiểm toán bất biến với công thức liên kết mật mã:
     `RecordHash[N] = SHA-256(RecordHash[N - 1] || TimestampUtcIso || OperatorId || TicketId || DeviceId || ActionCode || CanonicalPayloadJson)`
   - Bất kỳ can thiệp sửa hoặc xóa một dòng nào trực tiếp trong cơ sở dữ liệu SQL đều làm đứt gãy chuỗi kiểm chứng `VerifyAuditChain()` và báo động ngay trên `AuditVaultExplorerPageView`.

#### 2.3.3. Kiến trúc `IPGS.RemoteControl.Web` (`HTML5 Zero-Install` & Nhúng 1-Click vào Web CMS)

- **Gateway Chuyển đổi Giao thức (`WSS-to-Multiplex Bridge`):** Tích hợp trên ASP.NET Core Kestrel, xác thực `Signed Embed URL` (do phần mềm Web `iPGS Central` hoặc `iLocker Cloud CMS` tạo bằng khóa HMAC liên thông, thời hạn mở phiên `60 giây`) và ánh xạ trực tiếp các khung `Protocol v2` sang luồng nhị phân `WebSocket Secure`.
- **Trình Kết xuất Phía Trình duyệt Siêu Mượt (`Zero-Plugin Browser Engine`):**
  - Luồng `H.264/HEVC` giải mã phần cứng bằng **`WebCodecs API` (`VideoDecoder`)** vẽ thẳng `VideoFrame` lên `<canvas>`; luồng `Dirty-Rect WebP` giải mã bằng `createImageBitmap` cập nhật đúng tọa độ ô thay đổi trên `OffscreenCanvas`.
  - Hỗ trợ trọn vẹn ánh xạ cử chỉ chạm ngón tay trên iPad/Android (`TouchEvent` → `Channel 3 TouchFrameMulti` → `/dev/uinput` trên Kiosk RV1126B), cửa sổ dòng lệnh `xterm.js` nối thẳng vào `Channel 6 PtyShell` và trình tải tệp log nối vào `Channel 5 FileZeroSsh`.

---

### 2.4. Kiến trúc Bản quyền Thương mại `LicenseEngine v2` (`Ed25519`, Composite Fuzzy HWID, 0% Backdoor)

Giải quyết triệt để lỗ hổng nghiêm trọng `SEC-02` (khóa vạn năng `"ANHNV"`, bỏ qua kiểm tra tại `App.axaml.cs:16`, lỗi sập `RSACryptoServiceProvider` trên Linux và lỗi đổi `HardwareId` khi bật VPN):

1. **Mật mã Bất đối xứng Hiện đại & Định dạng Giấy phép `.kzlic`:**
   - Xóa bỏ vĩnh viễn 100% đoạn mã kiểm tra `"ANHNV"` và XML RSA cũ.
   - Sử dụng thuật toán chữ ký số đường cong Elliptic **`Ed25519`** (kèm cơ chế dự phòng **`RSA-PSS-SHA256 3072-bit`** đa nền tảng chuẩn `System.Security.Cryptography`), trong đó `PublicKey` được ghim cố định và làm rối kiểm tra toàn vẹn trong `IPGS.RemoteControl.Protocol`, còn `MasterPrivateKey` chỉ nằm duy nhất trong kho khóa mã hóa **`AES-256-GCM` (dẫn xuất mật khẩu chủ bằng `Argon2id`, `MemoryCost = 64 MB`, `Iterations = 4`)** của ứng dụng nội bộ `KeyGen License Studio`.
   - Tệp giấy phép `.kzlic` có cấu trúc `KZLIC-v2.<Base64Url(CanonicalPayloadJson)>.<Base64Url(Ed25519Signature64Bytes)>`, chứa đầy đủ: `LicenseId`, `ContractCode`, `CustomerName`, `ProductTier` (`Starter` / `Professional` / `Enterprise` / `Internal`), `CompositeHwDigests[4]`, `IssuedAtUtc`, `ExpiresAtUtc` (`null` nếu `Perpetual`), `MaintenanceUntilUtc`, `MaxManagedEndpoints`, `MaxConcurrentSessions` và mảng `EnabledFeatures`.
2. **Định danh Phần cứng Đa thành phần Dung sai `3-trên-4` (`Composite Fuzzy Hardware Fingerprint`):**
   - `HardwareFingerprintCollector` thu thập 4 mỏ neo phần cứng độc lập trên cả Windows và Linux, chuẩn hóa chữ hoa và băm riêng từng thành phần bằng `HMAC-SHA256` (với khóa muối ứng dụng để không lộ số serial thô của máy khách):
     - **Thành phần `H1` (`OS Installation ID`):** Registry `HKLM\SOFTWARE\Microsoft\Cryptography\MachineGuid` trên Windows hoặc `/etc/machine-id` trên Linux.
     - **Thành phần `H2` (`Board / System UUID`):** `Win32_ComputerSystemProduct.UUID` (SMBIOS) trên Windows, `/sys/class/dmi/id/product_uuid` trên Linux x64, hoặc `/proc/device-tree/serial-number` trên ARM64.
     - **Thành phần `H3` (`Processor / SoC Identity`):** Mã định danh dòng vi xử lý `CPUID` + số nhân vật lý và model chip.
     - **Thành phần `H4` (`Filtered Physical NIC MACs`):** Chỉ thu thập địa chỉ MAC của các card mạng gắn trên bus vật lý (`PCI` / `Onboard`), **lọc bỏ triệt để 100% giao diện mạng ảo** (`Tailscale`, `WireGuard`, `ZeroTier`, `TAP-Windows`, `OpenVPN`, `Hyper-V`, `WSL`, `Docker`, `veth`, `virbr`, `Bluetooth`).
   - **Quy tắc Đối khớp Dung sai (`3-of-4 Quorum`):** Giấy phép được công nhận hợp lệ trên máy trạm khi khớp tối thiểu **`≥ 3 / 4` thành phần** (`H1..H4`). Nhờ vậy, kỹ thuật viên bật/tắt bất kỳ phần mềm VPN nào, cắm thêm USB 4G hoặc thậm chí thay thế 1 card mạng rời vẫn giữ nguyên bản quyền 100%, nhưng nếu sao chép tệp `.kzlic` sang một máy tính khác thì tối thiểu 3 thành phần (`H1`, `H2`, `H4`) sẽ sai khác và bị khóa ngay lập tức!
3. **Chống Tua Ngược Đồng Hồ Hệ Thống & Cưỡng chế Đa Điểm (`Anti-Clock-Tampering & Runtime Gate`):**
   - Mỗi lần ứng dụng chạy hoặc nhận thời gian thực từ chứng chỉ TLS / `RelayServer`, `LicenseEngine v2` cập nhật mốc thời gian cao nhất từng ghi nhận (`MaxObservedUtcTicks`) vào vùng lưu trữ bảo vệ chữ ký HMAC cục bộ. Nếu phát hiện đồng hồ máy tính bị vặn lùi quá `24 giờ` so với `MaxObservedUtcTicks`, giấy phép có thời hạn tự động chuyển sang trạng thái tạm khóa yêu cầu đồng bộ lại giờ chuẩn.
   - Cưỡng chế kiểm tra tại **3 chốt chặn độc lập**: (1) Ngay trong `App.OnFrameworkInitializationCompleted()` trước khi khởi tạo `MainWorkspaceWindow`; (2) Bên trong `ComputerProfileStore` và `MultiplexSessionManager` ở tầng `CcuClient` (chặn vượt `MaxManagedEndpoints` và `MaxConcurrentSessions` ngay cả khi ai đó sửa giao diện); và (3) Đối chiếu danh sách thu hồi `.kzcrl` mỗi khi kết nối `RelayServer`.

---

### 2.5. Engine Cập nhật Hàng loạt `Canary 60s Watchdog Rollback` & Bảng Vá Trọn Bộ 14 Lỗ Hổng `SEC-01..14`

#### 2.5.1. Kiến trúc Triển khai Cuốn chiếu Tự Chữa Lành (`Canary Probe & 60-Second Autonomous Watchdog`)

Thay thế hoàn toàn cơ chế cập nhật đồng loạt chờ `sleep 3` đầy rủi ro của `RemoteAppUpdateService.cs` cũ bằng quy trình **4 chặng bảo hiểm công nghiệp**:

1. **Chặng 1 — Truyền gói Chống Đứt Gãy `PMTUD` & Xác thực Toàn vẹn:** Gói cập nhật `.tar.gz` kèm tệp `manifest.json` (chứa mã băm `SHA-256` từng tệp nhị phân, tên dịch vụ systemd/Windows cần giám sát và cổng kiểm tra sức khỏe) được truyền qua `Channel 5 FileZeroSsh` theo từng khối `64 KB` có nối tiếp tự động (`Chunked Resume`), hoặc qua máy chủ kéo HTTP nội bộ khi triển khai qua cầu nối Wi-Fi ↔ Ethernet để miễn nhiễm 100% với lỗi `PMTUD Black Hole` (`G005`). Staging luôn nằm trong thư mục bảo mật `/var/lib/kztek-agent/staging/upd-<guid>` quyền `0700` thuộc `root:root` (`SEC-03`).
2. **Chặng 2 — Kích hoạt trên Duy nhất 1 Máy Thử nghiệm (`Canary Node`) & Tạo Bản Sao Lưu Nguyên Tử:** Khi tập mục tiêu có `≥ 2` thiết bị, `CanaryRolloutEngine` chỉ thực thi cập nhật trên **1 máy đại diện đầu tiên**. Trước khi trỏ symlink `/opt/ilocker/current` sang bản mới, Agent tạo bản chụp nguyên trạng thư mục bản cũ (`previous_good`) và cấu hình đi kèm.
3. **Chặng 3 — Canh gác Sức khỏe Thực suốt `60 Giây` Độc lập Không Phụ thuộc Mạng (`Autonomous 60s Deep Health Gate`):**
   - Ngay trước khi khởi động lại dịch vụ nghiệp vụ (`ilocker.service` / `ipgs-lane.service`), Agent kích hoạt bộ đếm canh gác cục bộ **`CanaryWatchdogRunner`** chạy độc lập ngay trên máy đích trong đúng **60 giây** (lấy mẫu mỗi `2 giây` × `30` chu kỳ), kiểm tra đồng thời **4 điều kiện sống còn**:
     - `Check 1:` Trạng thái dịch vụ luôn là `active (running)` và số lần tự khởi động lại `NRestarts == 0` suốt 60 giây.
     - `Check 2:` Mức tiêu thụ RAM `VmRSS` không vượt ngưỡng trần an toàn và số lượng `DMABUF fd` ổn định (`G002`, `G003`).
     - `Check 3:` Cổng giao tiếp nghiệp vụ cục bộ hoặc socket IPC phản hồi mã `HTTP 200 / Pong` hợp lệ.
     - `Check 4 (Visual Liveness):` Ở giây thứ `15` và giây thứ `45`, `IScreenCapturer` chụp kiểm tra 1 khung hình màn hình Kiosk đảm bảo phương sai độ sáng pixel `> ngưỡng tối thiểu` (chứng minh giao diện Avalonia đã thực sự render lên màn hình chứ không bị treo màn đen!).
   - **Tự động Khôi phục Tức thì (`Fail-Safe Rollback`):** Nếu bất kỳ điều kiện nào thất bại ở giây thứ `1..60` — **kể cả trong trường hợp bản cập nhật làm đứt luôn kết nối mạng về máy CCU** — tiến trình canh gác cục bộ trên máy đích tự động dừng bản lỗi, hoán đổi nguyên tử về bản `previous_good`, khởi động lại dịch vụ ổn định trong `< 5 giây`, ghi biên bản lỗi chi tiết và báo hiệu cho `CcuUI` **HỦY BỎ NGAY LẬP TỨC** kế hoạch cập nhật cho toàn bộ `N - 1` làn xe còn lại!
4. **Chặng 4 — Triển khai Cuốn chiếu Theo Đợt (`Rolling Wave 10% → 30% → 100%`):** Chỉ khi máy Canary vượt qua trọn vẹn cột mốc `60.0 giây` xanh lục, hệ thống mới tự động đẩy sang các đợt tiếp theo (mỗi máy trong đợt vẫn luôn có lưới bảo vệ Watchdog 60 giây riêng của nó).

#### 2.5.2. Ma trận Đối chiếu Phương Án Khắc Phục Triệt Để 14/14 Lỗ Hổng Bảo Mật (`SEC-01` → `SEC-14`)

| Mã Lỗi | Mức độ v3.8 | Thành phần Kiến trúc v4.0 Chịu trách nhiệm Khắc phục & Cơ chế Kỹ thuật Khóa Chặt | Kiểm thử Tự động Bắt buộc (`Tests`) |
|---|---|---|---|
| **SEC-01** | **CRITICAL** | `RemoteControlClient.NegotiateTlsAsync`: Tách biệt `TlsCertificatePinMismatchException`, **xóa bỏ hoàn toàn nhánh hạ cấp về TCP thường** khi đã ghim vân tay hoặc gặp lỗi xác thực chứng chỉ; bật mặc định `RequireTls = true` trên mọi Agent; gắn cổng chặn `KzSecurityFingerprintDialog`. | Unit/Integration test giả lập chứng chỉ giả MitM → khẳng định 0 byte Token gửi ra và kết nối đóng ngay lập tức. |
| **SEC-02** | **CRITICAL** | `LicenseEngine v2` + `LicenseStudio` + `App.axaml.cs`: Xóa vĩnh viễn `"ANHNV"`; ký số `Ed25519` / `RSA-PSS-3072` tệp `.kzlic`; định danh `Composite Fuzzy HWID (≥ 3/4)`; chống tua ngược giờ `MaxObservedUtcTicks`; chặn ngay tại cổng khởi động ứng dụng và tầng SDK. | Test chuỗi `"ANHNV"` bị từ chối 100%; test bật/tắt card ảo VPN vẫn giữ bản quyền; test vượt quota thiết bị. |
| **SEC-03** | **CRITICAL** | `AgentBootstrapService` & `RemoteMountService`: Xóa bỏ hoàn toàn đường dẫn cố định `/tmp/ipgs-offline` và `/tmp/ipgs-conf.new`; mọi tệp cài đặt đặt trong thư mục ngẫu nhiên `/var/lib/kztek-agent/staging/<uuid>` quyền `0700` thuộc `root:root`, kiểm tra `SHA-256` trước khi chạy `dpkg -i`, cập nhật `/etc/fstab` nguyên tử bằng `mktemp` trong `/etc` + `rename`. | Kiểm thử đặt symlink bẫy trong `/tmp` → xác nhận dịch vụ không bao giờ đọc `/tmp` chung. |
| **SEC-04** | **HIGH** | `SshConnectionFactory` + `SshHostKeyStore`: Gom toàn bộ `18` điểm tạo `SshClient`/`SftpClient` về một nhà máy duy nhất cưỡng chế sự kiện `HostKeyReceived` đối chiếu trường `SshHostKeyFingerprint` (`SHA-256 Ed25519/RSA`) theo mô hình `TOFU` nghiêm ngặt. | Test giả lập đổi khóa SSH máy chủ → xác nhận `ComputerStatusChecker` chặn ngay trước bước gửi mật khẩu. |
| **SEC-05** | **HIGH** | `SshSudoExecutor`: Xóa sạch biến môi trường `KIOSK_SUDO_PASS` (`KioskDeployService:299`) và `echo pass \| sudo -S` (`ZcuRemoteInstaller:407`, `RemoteMount:240`), thống nhất 100% bơm mật khẩu qua luồng `CreateInputStream()`; đặt quyền `0600` cho `appsettings.json`; xóa vĩnh viễn `check_ssh.cs` và `TestSsh/`. | Quét AST mã nguồn đảm bảo `0` câu lệnh chứa `sudo -S` ghép chuỗi hoặc `KIOSK_SUDO_PASS`. |
| **SEC-06** | **HIGH** | `Channel 5 FileZeroSsh` & `SftpExplorerService`: Mở tệp trên Linux bằng cờ nhân `O_NOFOLLOW \| O_CLOEXEC` và kiểm chứng `realpath` nằm trong thư mục gốc cho phép; trên Windows chặn `ReparsePoint` và gọi `PathSanitizer.EnsureSafeChildName` khử sạch `\`, `/`, `..`, ký tự điều khiển khi tải tệp về. | Test tạo symlink trỏ tới `/etc/passwd` và tệp tên `..\..\evil.dll` → cả hai đều bị từ chối với mã `AccessDenied`. |
| **SEC-07** | **HIGH** | `Channel 8 CollabAndPrivacy` + `IPrivacyCurtainProvider`: Thực thi màn che vật lý thật trên X11/Wayland/DRM/Windows có gói xác nhận 2 chiều `PrivacyCurtainAck` và nhịp tim `3s` nuôi công tắc tự mở **`Fail-Open 15s`**; tự động vô hiệu hóa nút trên UI nếu bit năng lực `TruePrivacyCurtain = 0`. | Kiểm thử ngắt socket đột ngột khi đang bật màn che → xác nhận màn che tự động gỡ sau đúng `15.0 ± 0.5s`. |
| **SEC-08** | **MEDIUM-HIGH** | `SecretProtector v2`: Trên Windows bổ sung `ApplicationEntropy` cho `ProtectedData`; trên Linux tích hợp `libsecret` (`freedesktop Secret Service`) với fallback `AES-256-GCM` dẫn xuất `Argon2id` lưu quyền `0600`; chuyển 100% (8/8) ô nhập Token/Password trên UI sang `KzPasswordTextBox`. | Kiểm thử trên môi trường Linux xác nhận `profiles.json` chỉ chứa bản mã `enc:v2:` không còn chuỗi rõ. |
| **SEC-09** | **MEDIUM** | `HmacChallengeAuthenticator`: Băm `SHA-256` cố định `32 bytes` cả hai vế trước khi gọi `FixedTimeEquals`; xác thực bằng `HMAC-SHA256(ServerNonce)` chống phát lại gói tin; giới hạn bộ đếm khóa IP bằng `BoundedLruCache(4096)` gom nhóm `/64` cho IPv6. | Kiểm thử truyền `10,000` địa chỉ IPv6 ngẫu nhiên xác nhận bộ nhớ `_fails` giữ phẳng dưới `512 KB`. |
| **SEC-10** | **MEDIUM** | `RemoteMountService v2`: Đặt quyền gắn kết CIFS mặc định `file_mode=0660,dir_mode=0770,uid=<svc>,gid=<svc>,nosuid,nodev,noexec`; cấu hình tường lửa UFW cho NFS chỉ mở đúng từng dải CIDR trong `AllowedClients` thay vì `any`. | Unit test kiểm tra chuỗi tham số mount và lệnh UFW sinh ra không chứa `0777` hay `from any`. |
| **SEC-11** | **MEDIUM** | Chuẩn hóa tuần tự hóa `GatherSystemInfo()` bằng `System.Text.Json` Source Generator; bắt buộc gọi `ShellQuote.ValidateUsername` ở đầu mọi dịch vụ triển khai; tải tệp cấu hình qua luồng nhị phân `SFTP / Channel 5` quyền `0600` thay vì nối chuỗi heredoc `EOF`. | Fuzz test tên CPU/OS chứa dấu ngoặc kép, xuống dòng và chuỗi `EOF` xác nhận JSON luôn hợp lệ 100%. |
| **SEC-12** | **MEDIUM** | Xóa bỏ dự án nháp `TestSsh` chứa gói `SSH.NET 2025.1.0` có CVE; áp dụng `Directory.Packages.props` khóa cứng `SSH.NET 2026.0.0` và `SkiaSharp 3.119.4` đồng nhất toàn bộ 10 dự án. | Chạy `dotnet list package --vulnerable --include-transitive` trong CI Gate yêu cầu `0` cảnh báo. |
| **SEC-13** | **MEDIUM** | `MultiplexTcpListener`: Tách vòng lặp `AcceptTcpClientAsync` hoàn toàn khỏi tác vụ bắt tay (cho phép tối đa `8` luồng bắt tay song song với `FirstPacketTimeout = 3s` và `HandshakeTimeout = 5s`), hỗ trợ đa người xem (`≤ 5` phiên) và đặt trần `UniquePath` tối đa `1,000` lần thử. | Test mở 5 socket TCP ngâm không gửi byte nào → kỹ thuật viên thứ 6 vẫn kết nối và xác thực thành công trong `< 200 ms`. |
| **SEC-14** | **LOW-MEDIUM** | `TlsCertificateProvider v2`: Bổ sung phần mở rộng `SubjectAlternativeName` (`IP` + `DNS`), hạn chứng chỉ chuẩn `825 ngày` tự xoay vòng ký nối tiếp, mở tệp khóa `.pfx` ngay từ lúc tạo với `FileStreamOptions.UnixCreateMode = 0600`, và bắt buộc đối chiếu `SHA-256` cho mọi gói cài ngoại tuyến/trực tuyến. | Kiểm tra quyền tệp `.pfx` trên Linux ngay tích tắc tạo ra luôn là `-rw------- (0600)` không có cửa sổ hở. |


---

## PHẦN 3. ĐẶC TẢ ĐẠI TU TOÀN DIỆN UI/UX & HỆ THỐNG DESIGN SYSTEM HỆ SINH THÁI v4.0

### 3.1. Hệ thống Semantic Design Tokens Song hành `Light` & `Dark` Chuẩn Thương hiệu KZTEK

Kiến trúc giao diện v4.0 chấm dứt hoàn toàn 344 điểm gán cứng mã màu Hex (68 sắc độ pha tạp) của phiên bản cũ bằng hệ thống **Semantic Design Tokens hai chiều (`Light` cho văn phòng quản trị ban ngày & `Dark` cho phòng điều hành NOC 24/7)** thông qua `ResourceDictionary.ThemeDictionaries` trong `KzTokens.axaml`. Toàn bộ hệ sinh thái tuân thủ nghiêm ngặt quy tắc nhận diện thương hiệu tập đoàn KZTEK: lấy **Navy đậm `#251C53`** (`60–70%` diện tích cấu trúc) và **Cam thương hiệu `#F05922`** (`15–20%` điểm nhấn CTA/Active) làm trục xuyên suốt; **tuyệt đối không sử dụng bất kỳ sắc thái đỏ tươi nào thuộc nhận diện FUTECH** — mọi nút và cảnh báo mang tính chất phá hủy/nguy hiểm (`Danger` / `Destructive`) sử dụng sắc **Deep Terracotta `#B43E18` (Light) / `#EB6B40` (Dark)** kết hợp Hổ phách đậm `#B45309` và cơ chế xác nhận 2 bước `KzDestructiveConfirmDialog`.

| Nhóm Ngữ nghĩa | Khóa Token (`DynamicResource`) | Giá trị `Light Theme` | Giá trị `Dark Theme` (`NOC 24/7`) | Độ tương phản | Phạm vi Áp dụng Chuẩn hóa trên Toàn bộ 6 Nhóm Ứng dụng |
|---|---|---|---|---|---|
| **Thương hiệu Chính** | `kz.brush.brand.primary` | `#251C53` *(Navy đậm)* | `#33286E` *(Navy nâng sáng)* | `≥ 11.2:1` | Thanh `KzSidebar`, Header bảng `KzDataGrid`, tiêu đề khu vực, nền nút `Primary` ở Light Theme. |
| **Thương hiệu Nhấn** | `kz.brush.brand.accent` | `#F05922` *(Cam KZTEK)* | `#F46B38` *(Cam dịu chống lóa)* | `≥ 4.6:1` | Nút CTA chính (`Variant="Accent"`), vạch chọn Sidebar/Tab, viền Spotlight sự cố NOC, tâm con trỏ Laser. |
| **Thương hiệu Phụ** | `kz.brush.brand.secondary` | `#4A3F8C` *(Navy nhạt)* | `#8E84C9` *(Lavender Navy)* | `≥ 6.4:1` | Tiêu đề phụ H3, liên kết `KzLink`, đường viền ô nhập liệu khi nhận tiêu điểm (`:focus`). |
| **Nền Khung Chính** | `kz.brush.surface.canvas` | `#F6F7FB` | `#121024` *(Deep Midnight Navy)* | — | Nền tổng thể phía sau các vùng làm việc của `KzWorkspaceShell`, `LicenseStudio` và `NOC Wallboard`. |
| **Nền Thẻ / Panel** | `kz.brush.surface.card` | `#FFFFFF` | `#1B1833` *(Dark Navy Card)* | — | Nền của `KzCard`, `KzKpiCard`, `Inspector Drawer`, hộp thoại `KzMessageBox` và vùng bảng dữ liệu. |
| **Nền Tầng Nổi** | `kz.brush.surface.elevated` | `#F0EFF7` | `#252145` *(Elevated Navy)* | — | Dòng xen kẽ `KzDataGrid`, thanh công cụ con, hộp tìm kiếm `KzSearchBox`, thanh nổi `KzFloatingOsdBar`. |
| **Nền Video / Terminal** | `kz.brush.surface.viewport` | `#0E0C1D` | `#090814` *(Đen tuyền NOC)* | `≥ 14.5:1` | Vùng đệm quanh khung hình `RemoteViewportControl` (`Stretch="Uniform"`) và nền `KzTerminalControl` ANSI. |
| **Chữ Chính** | `kz.brush.text.primary` | `#18152E` | `#F2F1F9` | `≥ 12.8:1` | Tên thiết bị, nội dung bảng dữ liệu, nhãn biểu mẫu, con số chỉ báo KPI chính. |
| **Chữ Phụ / Chú thích** | `kz.brush.text.secondary` | `#524D6B` | `#B8B3D6` | `≥ 5.1:1` | Địa chỉ IP phụ, đơn vị đo (`ms`, `FPS`, `MB/s`), mô tả tùy chọn Kiosk, dấu thời gian nhật ký. |
| **Chữ Gợi ý / Vô hiệu** | `kz.brush.text.muted` | `#847F9E` | `#6E688F` | `≥ 3.8:1` | `PlaceholderText` trong ô nhập liệu, trạng thái điều khiển `:disabled`. |
| **Viền Tiêu chuẩn** | `kz.brush.border.default` | `#CBCBCB` | `#342E5C` | — | Đường phân cách vùng, viền thẻ `KzCard`, lưới `KzDataGrid`, thanh chia `KzSplitPane`. |
| **Viền Ô Nhập Liệu** | `kz.brush.border.input` | `#9490AD` *(≥ 1.5px)* | `#4C4480` | `≥ 3.2:1` | Viền `KzTextBox`, `KzComboBox`, `KzNumericUpDown`, `KzIPTextbox` sắc nét trên mọi mật độ điểm ảnh. |
| **Trạng thái Online** | `kz.brush.status.online` | `#15803D` | `#34D399` | `≥ 4.9:1` | Chấm `KzStatusDot` thiết bị trực tuyến, huy hiệu `🔒 TLS Đã ghim chuẩn`, vượt ải Canary 60s. |
| **Trạng thái Cảnh báo** | `kz.brush.status.warning` | `#B45309` | `#FBBF24` | `≥ 5.0:1` | Cảnh báo RTT `> 150 ms`, ổ cứng ZCU `> 80%`, sắp hết hạn giấy phép trong 15 ngày, đang kết nối lại. |
| **Trạng thái Nguy hiểm (`0%` Đỏ Tươi)** | `kz.brush.status.danger` | `#B43E18` *(Deep Terracotta)* | `#EB6B40` *(Deep Coral)* | `≥ 5.3:1` | Nút `Variant="Danger"` (nền `#FDF3EF` / `#2D1A18`, viền `#B43E18`, hover đảo nền đặc chữ trắng), chặn lệch vân tay TLS/SSH, nút Ngắt khẩn cấp. |
| **Trạng thái Offline** | `kz.brush.status.offline` | `#6E6A85` | `#7D7899` | `≥ 4.5:1` | Thiết bị mất kết nối, dịch vụ dừng chủ động, thẻ phiên đã ngắt kết nối. |

**Quy chuẩn Phông chữ & 4 Chốt chặn Kỹ thuật Chống Lỗi Đồ họa Skia/Avalonia (`GOTCHAS`):**
- **Phông chữ nhúng tĩnh đa nền tảng:** Giao diện chung dùng họ `Inter` (`12px – 18px`, cấm nhỏ hơn `11.5px`); các thông số kỹ thuật (`IP`, `MAC`, `SHA-256`, `Composite HWID`, `FPS/RTT`, `Terminal`) dùng `JetBrains Mono` bật thuộc tính `FontFeatures="tnum"` (chữ số đẳng rộng chống rung thanh công cụ khi số nhảy mỗi giây).
- **Bốn quy tắc phòng vệ cứng từ `GOTCHAS.md`:** (1) **`G008`:** Đặt `BorderThickness="1.5"`, `ClipToBounds="True"` ở khung bao ngoài và triệt tiêu hoàn toàn viền/nền của `#PART_TextBox` nội bộ ở trạng thái `:focus`; (2) **`G012`:** Cấm tuyệt đối bọc `KzDataGrid` hoặc thanh tiêu đề vào trong `<ScrollViewer>` — bắt buộc dùng `<Grid RowDefinitions="Auto, *, Auto">`; (3) **`G020`:** Chỉ đặt `CornerRadius="8"` và `ClipToBounds="True"` trên đúng **1 lớp `Border` vỏ bọc ngoài cùng** của khung hình video/ô lưới NOC, không đặt chồng góc bo ở lớp con bên trong; (4) **`G021`:** Khai báo từ điển song ngữ `vi-VN.json` và `en-US.json` với cờ `<EmbeddedResource Include="Resources\i18n\*.json" WithCulture="false" />`.

---

### 3.2. Kiến trúc 5 Phân vùng `CcuUI Unified Workspace Shell` & Quy hoạch 34 Modular `UserControl` (§20.4)

Toàn bộ trải nghiệm của `IPGS.RemoteControl.CcuUI v4.0` được hợp nhất vào một cửa sổ khung duy nhất `MainWorkspaceWindow` (`MinWidth="1280"`, `MinHeight="768"`, hỗ trợ kéo tách thẻ phiên *Tear-off / Pop-out* sang màn hình phụ thứ 2 hoặc thứ 3 tại phòng điều hành NOC), tổ chức thành **5 phân vùng điều phối trực quan**:

![Wireframe bố cục 5 phân vùng của CcuUI v4.0 Unified Workspace Shell chuẩn thương hiệu KZTEK](assets/fig_ui_01_ccu_unified_workspace_wireframe.png)

- **Vùng `Z1` — Top Global Command Header (`48px`):** Góc trái gắn Logo & tên sản phẩm; trung tâm đặt ô tìm kiếm mở bảng lệnh nhanh `KzCommandPalette` (`Ctrl+K`); góc phải hiển thị huy hiệu hạn ngạch giấy phép (`PRO • 38/50 Thiết bị`), chỉ báo kết nối `RelayServer`, nút chuyển nhanh `Light/Dark` (`Ctrl+Shift+D`), ngôn ngữ `VI/EN` và tài khoản kỹ thuật viên RBAC.
- **Vùng `Z2` — Left Primary Navigation Rail (`KzSidebar` `220px ↔ 60px`, `Ctrl+B`):** Nền Navy `#251C53` với vạch chọn Cam `#F05922` chuyển đổi tức thì giữa **6 phân khu nghiệp vụ** (`Alt+1..6`: `1. Thiết bị & Phiên`, `2. Tường Giám sát NOC`, `3. Triển khai & Cập nhật`, `4. Cầu nối Camera/LAN`, `5. Nhật ký Kiểm toán`, `6. Hệ thống & Bản quyền`) mà không làm ngắt bất kỳ phiên điều khiển nào đang chạy.
- **Vùng `Z3` — Hierarchical Device Explorer Pane (`280px`, `Ctrl+E`):** Cây thiết bị phân cấp 4 tầng `KzDeviceTree` (`Dự án/Khu đô thị` ▸ `Tòa nhà/Cổng` ▸ `Hầm/Làn xe/Cụm tủ` ▸ `Thiết bị đích`) kèm bộ lọc chip nhanh (`Online`, `Cảnh báo`, `ARM64 Kiosk`, `Windows`), chấm trạng thái thời gian thực và số đếm `Online/Tổng`.
- **Vùng `Z4` — Center Multi-Session Tabbed Workspace (`* × *`):** Khung `KzSessionTabControl` mở song song nhiều thẻ `Remote Desktop`, `SFTP Dual-Pane`, `Interactive Terminal`, `Health Telemetry`, `Kiosk Config`; cho phép chia đôi `KzSplitPane` (vừa nhìn màn hình Kiosk ở nửa trên vừa gõ Terminal chẩn đoán ở nửa dưới) và phóng toàn màn hình `F11`.
- **Vùng `Z5` — Right Context Inspector & Action Drawer (`340px`, `Ctrl+I`):** Hiển thị ảnh chụp thu nhỏ, cấu hình phần cứng, vân tay chứng chỉ TLS, biểu đồ mini `KzMetricSparklineCard` và nhóm 6 hành động phân cấp rõ ràng — xóa bỏ hoàn toàn cảnh nhồi nhét 13 nút bấm lặp lại trên mỗi dòng máy cũ.

![Sơ đồ quy hoạch chuyển đổi 21 cửa sổ rời rạc v3.8 sang hệ thống 34 Modular UserControl hợp nhất ở v4.0](assets/fig_ui_02_21_windows_consolidation_map.png)

Tuân thủ nghiêm ngặt quy tắc `GEMINI.md` §20.4 (**mỗi `UserControl` giới hạn `< 250` dòng AXAML, code-behind `< 40` dòng chỉ chứa khởi tạo thuần túy, 100% logic nằm ở `ViewModel` dùng `CommunityToolkit.Mvvm`**), bảng dưới đây quy hoạch toàn bộ **21 màn hình cũ + 3 tính năng mới** sang **34 Modular `UserControl`**:

| Nhóm Phân khu | Cửa sổ Cũ được Hợp nhất / Thay thế (`v3.8`) | Danh sách 34 Modular `UserControl` Chuẩn hóa (`CcuUI/Views/Modules/...`) | Giải quyết Dứt điểm Lỗi Kiến trúc & UX Cũ |
|---|---|---|---|
| **Khung gốc & Bản quyền** | `App.axaml` + `LicenseWindow` *(mồ côi)* | `MainWorkspaceWindow` *(khung vỏ)* + **(1)** `LicenseActivationGateView`, **(2)** `SystemSettingsAndLicenseView` | Gắn cổng kiểm tra `.kzlic` bắt buộc ngay tại lúc khởi động (`SEC-02`); nạp tự động đủ 4 `StyleInclude` và `ThemeDictionaries`. |
| **1. Danh bạ & Chi tiết Trạm** | `ConnectionEntryWindow` (`768` dòng), `SystemInventoryWindow`, `NetworkScanWindow`, `ComputerEditWindow`, `SessionPickerWindow` | **(3)** `DeviceDirectoryPageView`, **(4)** `DeviceTreeExplorerView`, **(5)** `DeviceFleetGridView`, **(6)** `QuickConnectBarView`, **(7)** `DeviceInspectorDrawerView`, **(8)** `SystemInventoryCardView`, **(9)** `LanDiscoveryDialogView`, **(10)** `DeviceProfileEditDialogView`, **(11)** `DeviceMultiPickerDialogView` | Xóa bỏ 13 nút lặp mỗi dòng và 4 `new Window` C#; che kín Token bằng `KzPasswordTextBox`; thêm nút *Kiểm tra kết nối thử* và nút *Thêm tất cả máy tìm thấy*; xóa máy bắt buộc qua `KzDestructiveConfirmDialog`. |
| **2. Phiên Điều khiển & Cộng tác** | `RemoteScreenWindow` (`723` dòng) + `RemoteScreenControl` | **(12)** `RemoteSessionTabView`, **(13)** `RemoteSessionToolbarView`, **(14)** `RemoteViewportControl`, **(15)** `SessionChatDrawerView`, **(16)** `LaserAnnotationToolbarView` | Bổ sung Toàn màn hình `F11` với thanh nổi `KzFloatingOsdBar` chống `G020`; kết nối thật với `True Privacy Curtain (Fail-Open 15s)`; hội thoại Chat 2 chiều; con trỏ Laser và chuyển quyền Multi-Viewer. |
| **3. Tường Giám sát NOC** | `MultiRemoteWindow` (`453` dòng) | **(17)** `NocWallboardPageView`, **(18)** `WallboardTileItemView` | Chặn cứng lỗi mở đồng loạt toàn bộ kho máy; chạy luồng `Channel 2 VideoThumb` (`0.5–1 FPS`) siêu nhẹ và tự động bật viền Cam `#F05922` phóng lớn `Spotlight 30 FPS` khi có cảnh báo. |
| **4. Quản trị Tệp & Dòng lệnh Hợp nhất** | **Hợp nhất 3 màn hình File trùng lặp** (`FileManagerWindow`, `FileTransferWindow`, `RemoteCommandWindow` `893` dòng) | **(19)** `SftpExplorerTabView` *(Dual-Pane `KzSplitPane`)*, **(20)** `FilePaneGridView` *(dùng lại cho Trái & Phải)*, **(21)** `TransferQueueDrawerView`, **(22)** `InteractiveTerminalTabView` | **Khôi phục đầy đủ nút `Download`**, kéo-thả 2 chiều, xóa đệ quy chính xác trên `Channel 5 FileZeroSsh` (`O_NOFOLLOW` chống `SEC-06`, fallback SFTP cho v3.8); thay hộp text thô bằng `KzTerminalControl` ANSI trên `Channel 6`. |
| **5. Sức khỏe, Lịch trình & Lưu trữ** | `HealthMonitorWindow` (`535` dòng), `CronJobWindow`, `MountFolderWindow` | **(23)** `HealthTelemetryTabView`, **(24)** `HardwareSparklineDeckView`, **(25)** `ProcessAndServiceGridView`, **(26)** `CronManagerTabView`, **(27)** `NetworkStorageMountView` | Tách 2 `DataGrid` ra khỏi `ScrollViewer` (`G012`); vẽ biểu đồ xu hướng CPU/RAM/Nhiệt độ SoC/DMABUF 0-alloc; chọn lịch bằng `KzCronSchedulePicker` diễn giải tiếng Việt; kiểm tra kết nối NAS an toàn (`SEC-10`). |
| **6. Triển khai Kiosk & Canary Fleet** | `KioskDeployWindow` (`738` dòng), `BulkActionWindow`, `AppUpdateWindow`, `RemoteAppInstallWindow`, `ZcuSetupWizardWindow` | **(28)** `KioskProvisioningTabView`, **(29)** `KioskDesktopHardeningView`, **(30)** `KioskAutostartWatchdogView`, **(31)** `DisplayCalibrationCardView`, **(32)** `CanaryAppRolloutView` *(kèm `FleetExecutionResultGridView`)*, **(33)** `AgentBootstrapWizardView` *(4 bước chuẩn + `PackageInstaller`)* | Sửa dứt điểm ô `KzComboBox IsEditable` bị liệt; tự động đổi nhãn đúng giữa GNOME/LXQt/DRM; hiển thị đồng hồ đếm ngược **Canary 60s Watchdog Rollback**; cài gói trong thư mục bảo mật `0700` (`SEC-03`). |
| **7. Cầu nối VLAN & Hộp đen Kiểm toán** | *(Module Đột phá Mới ở v4.0 + thay thế `ConfirmDeleteDialog`)* | **(34)** `DevicePortTunnelAndAuditView` *(tổ hợp ngăn kéo `DevicePortTunnelDrawerView` 1-Click Camera Proxy & trang `AuditVaultExplorerPageView`; các hộp thoại xác nhận/vân tay dùng trực tiếp `KzDestructiveConfirmDialog` trong thư viện)* | Mở trang cấu hình Camera `Dahua/Hikvision/Milesight/Tiandy` & Controller `E02-E32` trong `< 5 giây` không cần trình duyệt trên ZCU; tra cứu nhật ký chuỗi băm và phát lại video `fMP4`. |

---

### 3.3. Đặc tả Đại tu Thư viện `KztekComponentAvalonia v2.0` (`KZ-BUG-01..07` & 12 Controls Mới)

1. **Khắc phục Triệt để 7 Lỗi Gốc Nội tại (`KZ-BUG-01` → `KZ-BUG-07`):**
   - **`KZ-BUG-01` (`KzButton.cs`):** Trong `OnAttachedToVisualTree`, nếu `Classes` chưa chứa tiền tố `kz-btn-` thì tự động gán `VariantToStyleClass(Variant)` (`kz-btn-primary`), và nếu chưa có `kz-size-` thì tự gán `kz-size-md` (`36px`); bổ sung `KzButtonVariant.Accent` (nền Cam `#F05922` chữ trắng).
   - **`KZ-BUG-02` (`KzComboBox.axaml`):** Bổ sung `TextBox#PART_EditableTextBox` (ẩn/hiện theo `IsEditable`, triệt tiêu viền Fluent chống `G008`) cùng `PlaceholderText` chuẩn Avalonia 12.
   - **`KZ-BUG-03` (`KztekThemeExtension.cs`):** Hàm `UseKztekTheme()` tự động nạp đầy đủ cả `Default.axaml` lẫn 4 `StyleInclude` (`KzDataGrid`, `KzTabControl`, `KzDateTimePicker`, `KzMenu`) vào `app.Styles`.
   - **`KZ-BUG-04` (`KzTokens.axaml`):** Chuyển toàn bộ bảng màu sang `ThemeDictionaries` (`Light` & `Dark`) và đổi `306` tham chiếu `StaticResource` sang `DynamicResource`.
   - **`KZ-BUG-05` (`KzNumericUpDown` & `KzNavigation`):** Chặn rò rỉ viền focus của `#PART_TextBox` nội bộ và xử lý dứt điểm 3 cảnh báo nullability `CS8602`/`CS8603` (cùng cảnh báo ở `KzRoundCountdown.cs:280` và `KzTelexEngine.cs:187`).
   - **`KZ-BUG-06` (`KzTextBox` & `KzSearchBox`):** Chuyển sang `PlaceholderTextProperty` (khử sạch 2 cảnh báo `CS0618`) và thêm selector `[AcceptsReturn=True]` tự động đặt `VerticalContentAlignment="Top"`, `Padding="12,10"`.
   - **`KZ-BUG-07` (`KzButtonVariant.Danger`):** Thiết kế lại nút nguy hiểm chuẩn KZTEK (viền và chữ Deep Terracotta `#B43E18` trên nền `#FDF3EF` ở Light / `#EB6B40` trên nền `#2D1A18` ở Dark; khi `:pointerover` đảo sang nền đặc chữ trắng).

2. **Hợp đồng API Chuẩn hóa của 12 Controls Chuyên dụng Mới trong `KztekComponentAvalonia v2.0`:**

| STT | Tên Control Mới | Lớp Cơ sở | Thuộc tính (`StyledProperty`) & Lệnh (`ICommand`) Cốt lõi | Trạng thái (`PseudoClasses`) & Đặc tính Kỹ thuật Nổi bật |
|---:|---|---|---|---|
| 1 | **`KzWorkspaceShell`** | `TemplatedControl` | `TopBarContent`, `SidebarContent`, `ExplorerPaneContent`, `WorkspaceContent`, `InspectorDrawerContent`, `IsSidebarCollapsed`, `IsExplorerVisible`, `IsInspectorOpen` | `:sidebar-collapsed` (`220px → 60px`), `:inspector-open` (trượt mượt `160ms` không gây bố cục lại khung video trung tâm); tích hợp sẵn `Ctrl+B`, `Ctrl+E`, `Ctrl+I`. |
| 2 | **`KzSessionTabControl`** | `TabControl` | `PinnedHeaderTab`, `CloseTabCommand`, `PopOutTabCommand`, `AllowTearOff`, `MaxVisibleTabs` | `:active-session`, `:reconnecting`, `:alert` (viền Cam `#F05922`), `:popped-out`; đầu tab cao `36px`, đóng bằng chuột giữa hoặc `Ctrl+W`, tách cửa sổ phụ `Ctrl+Shift+O`. |
| 3 | **`KzSplitPane`** | `TemplatedControl` | `Orientation`, `PrimaryContent`, `SecondaryContent`, `SplitRatio` (`0.5`), `MinPrimarySize` (`200`), `IsSecondaryCollapsed` | `:dragging-splitter` (thanh kéo rộng vùng bắt chuột `8px`, sáng Cam `#F05922` khi kéo, nhấp đúp tự cân bằng `50% / 50%`). |
| 4 | **`KzTerminalControl`** | `Control` *(Skia 0-alloc)* | `OutputRingBuffer` (`10,000` dòng), `SendInputCommand`, `InterruptCommand` (`SIGINT`), `SearchQuery`, `FontSize` (`13`) | `:connected`, `:executing`, `:read-only`; hỗ trợ đủ 256 màu ANSI VT100, lịch sử lệnh `Up/Down`, tìm log `Ctrl+Shift+F`, sao chép `Ctrl+Shift+C`. |
| 5 | **`KzBreadcrumbBar`** | `TemplatedControl` | `CurrentPath`, `PathSeparator`, `NavigateSegmentCommand`, `CopyPathCommand`, `IsEditingPath` | `:display-mode` (chip thư mục bấm được) ↔ `:edit-mode` (`Ctrl+L` gõ đường dẫn trực tiếp, `Enter` đi ngay, `Alt+Up` lên cấp cha). |
| 6 | **`KzFloatingOsdBar`** | `TemplatedControl` | `SessionTitle`, `IsTlsVerified`, `Fps`, `RttMs`, `BitrateKbps`, `IsPinned`, `AutoHideDelaySeconds` (`3.0`), `ExitFullscreenCommand` | `:pinned`, `:peeking` (dải mảnh `4px` Cam `#F05922` sát mép trên khi ẩn), `:poor-network`; bọc trên đúng 1 lớp `Border` tách biệt chống lỗi vệt đen 4 góc `G020`. |
| 7 | **`KzCommandPalette`** | `TemplatedControl` | `IsOpen`, `QueryText`, `GroupedResults`, `ExecuteItemCommand` | `:open` (hộp nổi rộng `640px` kích hoạt bằng `Ctrl+K`, tìm máy/lệnh dưới `50 ms`, `Enter` mở ngay, `Ctrl+Enter` mở ở thẻ nền, `Esc` đóng). |
| 8 | **`KzTransferQueuePanel`** | `TemplatedControl` | `TransferItems`, `TotalSpeedMbps`, `PauseItemCommand`, `ResumeItemCommand`, `CancelItemCommand` | `:transferring`, `:paused`, `:checksum-verified`, `:failed-retryable` (hiển thị tiến độ nối mảnh `Chunked Resume`, tốc độ `MB/s` và `ETA`). |
| 9 | **`KzMetricSparklineCard`** | `KzCard` | `Title`, `CurrentValueText`, `UnitText`, `HistoryValues` (`60` mẫu), `WarningThreshold` (`75`), `DangerThreshold` (`90`) | `:normal`, `:warning` (`#B45309`), `:danger` (`#B43E18`); vẽ đường xu hướng trực tiếp lên `DrawingContext` với `0 byte` cấp phát Heap (`G009`). |
| 10 | **`KzCronSchedulePicker`** | `TemplatedControl` | `CronExpression`, `SelectedPresetMode`, `HumanReadableSummary`, `NextRunTimes`, `IsValidSyntax` | `:preset-mode`, `:custom-mode`, `:invalid-syntax`; tự động sinh câu diễn giải tiếng Việt rõ ràng và liệt kê 3 mốc thời gian chạy tiếp theo. |
| 11 | **`KzPropertyList`** | `ItemsControl` | `PropertiesSource` (`Group`, `Label`, `Value`, `IsMonospace`, `IsSecret`), `CopyRowCommand`, `CopyAllAsJsonCommand` | `:copied-feedback`; cột nhãn `160px`, cột giá trị co giãn `*`, có nút con mắt cho trường bí mật và nút sao chép từng dòng cao `28px`. |
| 12 | **`KzDestructiveConfirmDialog`** | `Window` / Modal | `Title`, `ImpactSummary`, `AffectedTargets`, `RequireTypeToConfirm` *(tự bật khi `≥ 5` máy)*, `ConfirmationKeyword`, `SecurityFingerprintOld/New` | `:standard-confirm`, `:strict-type-confirm`, `:security-block` (dùng chung cho cả xác nhận xóa/cập nhật nguy hiểm và cổng chặn lệch vân tay MITM `SEC-01`/`SEC-04`; mặc định focus nút `Hủy Esc`). |


---

### 3.4. Ma trận Tuân thủ Tuyệt đối 100% Rule R14 (`32/36/42px`, 30 Phím tắt & 12 Bảng `KzDataGrid` Cột `*`)

#### 3.4.1. Quy chuẩn Căn giữa Dọc Tuyệt đối (`Rule R14.1` — Lưới Chiều cao Chuẩn `32 / 36 / 42 px`)

- **Cấp `Compact (KzSize="Sm" — 32px)`:** Font `12.5px Medium`, Icon SVG `14×14 px`, `Spacing="6"`, `VerticalAlignment="Center"`, `VerticalContentAlignment="Center"`, `Padding="10,0"` — áp dụng cho thanh công cụ phiên `RemoteSessionToolbarView`, `KzFloatingOsdBar`, nút thao tác nhanh trong dòng bảng và `KzBreadcrumbBar`.
- **Cấp `Standard (KzSize="Md" — 36px, Mặc định)`:** Font `13px Regular/Medium`, Icon SVG `16×16 px`, `Spacing="8"`, `VerticalAlignment="Center"`, `VerticalContentAlignment="Center"`, `Padding="12,0"` — áp dụng đồng bộ cho 100% biểu mẫu nhập liệu, `KzSearchBox`, `KzComboBox`, `KzIPTextbox`, `KzPasswordTextBox`, `KzNumericUpDown` và đầu thẻ `KzSessionTabControl` (loại bỏ hoàn toàn các mẹo căn lề `Margin="0,0,0,2"` dễ vỡ khi đổi DPI).
- **Cấp `Prominent (KzSize="Lg" — 42px; 48px trên cảm ứng Kiosk RV1126)`:** Font `14px SemiBold`, Icon SVG `18×18 px`, `Padding="18,0"` — áp dụng cho các nút CTA chính (`Kết nối nhanh`, `Phát hành Giấy phép .kzlic`, `Bắt đầu Canary Rollout`), mục `KzSidebarItem` và vùng chạm trên màn hình cảm ứng máy đích.
- **Ô nhập đa dòng (`AcceptsReturn="True"`):** Đặt `MinHeight="84"` đến `200px`, tự động chuyển sang `VerticalContentAlignment="Top"` và `Padding="12,10"` để con trỏ nằm chuẩn tại góc trên bên trái.

#### 3.4.2. Hệ thống 30 Phím tắt Chuẩn hóa & Cơ chế `Host-Key Capture Toggle` (`Rule R14.2`)

Để triệt tiêu hoàn toàn xung đột bàn phím giữa Máy trạm Điều khiển (`Host CCU`) và Hệ điều hành Máy đích (`Target OS`), `RemoteViewportControl` vận hành cơ chế **`Host-Key Capture Toggle`**: khi tiêu điểm nằm bên trong khung hình từ xa (viền khung hiển thị huy hiệu `⌨ Đang truyền phím sang máy đích`), mọi phím thông thường (`F5`, `Alt+Tab`, `Alt+F4`, `Ctrl+W`, `Delete`) được truyền sang máy đích; **chỉ riêng phím thoát chủ `Right-Ctrl` (hoặc `Ctrl+Alt+Break`)** được bắt tại tầng `PreviewKeyDown` để giải phóng ngay bàn phím/con trỏ về máy trạm CCU, cùng nhóm 6 tổ hợp điều khiển phiên dùng tiền tố `Ctrl+Alt+Shift+*`. Đồng thời, **100% nút bấm trên toàn hệ sinh thái bắt buộc gắn `ToolTip.Tip` theo công thức `[Tên hành động] ([Phím tắt])`**.

| STT | Tổ hợp Phím tắt | Phạm vi Áp dụng | Hành động Thực thi Chính xác & Chuỗi `ToolTip.Tip` Chuẩn hóa |
|---:|---|---|---|
| 1 | **`Ctrl+K`** *(hoặc `Ctrl+P`)* | Toàn cục (`MainWorkspace`) | Mở bảng điều khiển & tìm kiếm nhanh `KzCommandPalette` (`Mở bảng lệnh & tìm kiếm nhanh (Ctrl+K)`). |
| 2 | **`Ctrl+F`** | View đang hiển thị | Đặt tiêu điểm ngay vào ô `KzSearchBox` của Danh bạ, SFTP hoặc Nhật ký (`Tìm kiếm và lọc danh sách (Ctrl+F)`). |
| 3 | **`Ctrl+N`** | Thiết bị / `LicenseStudio` | Mở hộp thoại Thêm thiết bị mới hoặc Tạo hồ sơ cấp phép mới (`Thêm hồ sơ mới (Ctrl+N)`). |
| 4 | **`F5`** *(hoặc `Ctrl+R`)* | Danh bạ / SFTP / Health / Scan | Làm mới trạng thái Online/Offline, tải lại thư mục SFTP hoặc chỉ số sức khỏe (`Làm mới dữ liệu hiện tại (F5)`). |
| 5 | **`Ctrl+B`** | `KzWorkspaceShell` | Thu gọn hoặc mở rộng thanh điều hướng trái `KzSidebar` `220px ↔ 60px` (`Thu gọn / Mở rộng thanh điều hướng (Ctrl+B)`). |
| 6 | **`Ctrl+E`** | `KzWorkspaceShell` | Ẩn hoặc hiện ngăn Cây phân cấp thiết bị `DeviceTreeExplorerView` (`Ẩn / Hiện cây danh bạ thiết bị (Ctrl+E)`). |
| 7 | **`Ctrl+I`** | `KzWorkspaceShell` | Đóng hoặc mở ngăn kéo chi tiết bên phải `Inspector Drawer` (`Đóng / Mở ngăn thông tin chi tiết (Ctrl+I)`). |
| 8 | **`Alt+1` → `Alt+6`** | `KzSidebar` | Chuyển thẳng tới 1 trong 6 phân khu nghiệp vụ chính trên thanh điều hướng trái (`Chuyển tới phân khu 1..6 (Alt+1..6)`). |
| 9 | **`Ctrl+Tab` / `Ctrl+Shift+Tab`** | `KzSessionTabControl` | Chuyển tuần tự sang thẻ phiên kế tiếp / liền trước khi đã nhả bắt phím (`Chuyển giữa các thẻ phiên (Ctrl+Tab)`). |
| 10 | **`Ctrl+W`** | `KzSessionTabControl` | Đóng thẻ phiên hiện tại có kiểm tra tác vụ truyền tệp đang chạy (`Đóng thẻ phiên hiện tại (Ctrl+W)`). |
| 11 | **`Ctrl+Shift+O`** | `KzSessionTabControl` | Tách (*Pop-out*) thẻ phiên hiện tại ra cửa sổ riêng trên màn hình phụ thứ 2 (`Tách thẻ phiên ra màn hình phụ (Ctrl+Shift+O)`). |
| 12 | **`Enter`** | Danh bạ / SFTP / Hộp thoại | Mở kết nối tới máy đang chọn; đi vào thư mục SFTP; hoặc Xác nhận Lưu biểu mẫu (`IsDefault="True"`). |
| 13 | **`Esc`** | Hộp thoại / Command Palette | Đóng hộp thoại, hủy sửa đường dẫn hoặc đóng bảng lệnh nhanh (`IsCancel="True"` — mặc định an toàn). |
| 14 | **`Delete`** | Danh bạ / SFTP / CronJob | Mở hộp thoại xác nhận `KzDestructiveConfirmDialog` xóa mục đang chọn (`Xóa mục đang chọn kèm xác nhận (Delete)`). |
| 15 | **`F2`** | Cây thiết bị / Danh bạ / SFTP | Đổi tên nhanh nhánh khu vực, tên gợi nhớ thiết bị hoặc tên tệp/thư mục (`Đổi tên mục đang chọn (F2)`). |
| 16 | **`Right-Ctrl`** *(`Ctrl+Alt+Break`)* | **Trong `RemoteViewport`** | **`Host-Key Capture Toggle`:** Nhả hoặc khóa bắt bàn phím/chuột giữa máy đích và máy trạm CCU. |
| 17 | **`F11`** *(`Ctrl+Alt+Shift+F`)* | `RemoteSession` & `Wallboard` | Bật hoặc thoát chế độ Toàn màn hình kèm thanh nổi tự ẩn `KzFloatingOsdBar` (`Toàn màn hình (F11 / Ctrl+Alt+Shift+F)`). |
| 18 | **`Ctrl+Alt+Shift+S`** | `RemoteSession` | Chụp ảnh màn hình độ phân giải gốc của máy đích lưu ra tệp PNG kèm `KzToast` (`Chụp ảnh màn hình đích (Ctrl+Alt+Shift+S)`). |
| 19 | **`Ctrl+Alt+Shift+R`** | `RemoteSession` | Bắt đầu hoặc Dừng ghi hình phiên `fMP4 / AVI64` (`Bắt đầu / Dừng ghi video phiên (Ctrl+Alt+Shift+R)`). |
| 20 | **`Ctrl+Alt+Shift+P`** | `RemoteSession` | Bật hoặc Tắt **True Privacy Curtain** che màn hình vật lý tại Kiosk (`Bật / Tắt màn che riêng tư (Ctrl+Alt+Shift+P)`). |
| 21 | **`Ctrl+Alt+Shift+Delete`** | `RemoteSession` | Gửi lệnh hệ thống `Ctrl+Alt+Del` (`SendSAS`) sang máy đích Windows/Linux (`Gửi Ctrl+Alt+Del (Ctrl+Alt+Shift+Del)`). |
| 22 | **`Ctrl+Alt+Shift+L`** *(Giữ phím)* | `RemoteSession` | Chiếu **Con trỏ Laser / Khoanh vùng tự mờ 3 giây** hướng dẫn nhân viên tại trạm (`Chiếu con trỏ Laser (Ctrl+Alt+Shift+L)`). |
| 23 | **`Ctrl+Alt+Shift+C`** | `RemoteSession` | Mở hoặc đóng ngăn kéo **Chat nổi 2 chiều** với người đứng tại máy đích (`Mở hộp thoại Chat 2 chiều (Ctrl+Alt+Shift+C)`). |
| 24 | **`Alt+Up`** *(hoặc `Backspace`)* | `SftpExplorerTabView` | Đi lên thư mục cha 1 cấp trên khung duyệt tệp Local hoặc Remote (`Lên thư mục cấp trên (Alt+Up)`). |
| 25 | **`Ctrl+L`** | `SftpExplorerTabView` | Chuyển thanh `KzBreadcrumbBar` sang chế độ nhập đường dẫn bằng bàn phím (`Nhập đường dẫn trực tiếp (Ctrl+L)`). |
| 26 | **`F7`** | `SftpExplorerTabView` | Tạo thư mục mới tại khung Local hoặc khung Remote đang chọn (`Tạo thư mục mới (F7)`). |
| 27 | **`F8`** *(`Ctrl+U` / `Ctrl+D`)* | `SftpExplorerTabView` | Đẩy tệp tải lên máy đích (`Ctrl+U`) hoặc kéo tệp tải về máy trạm (`Ctrl+D`). |
| 28 | **`Ctrl+Shift+C` / `Ctrl+Shift+V`** | `InteractiveTerminalTabView` | Sao chép vùng chọn / Dán văn bản vào Terminal ANSI (bảo toàn `Ctrl+C` gửi tín hiệu hủy lệnh `SIGINT`). |
| 29 | **`Ctrl+Shift+T`** | Danh bạ / Inspector | Mở nhanh thẻ `Interactive Terminal` mới trên `Channel 6 PtyShell` cho thiết bị đang chọn. |
| 30 | **`Ctrl+Shift+D`** | Toàn cục | Chuyển đổi tức thì giữa giao diện Sáng (`KZTEK Light`) và giao diện Tối (`KZTEK NOC Dark`). |

#### 3.4.3. Quy chuẩn Cột Co Giãn `*` trên Toàn bộ 12 Bảng `KzDataGrid` (`Rule R14.3`)

Toàn bộ **12 bảng dữ liệu** trên hệ sinh thái bắt buộc dùng `<DataGrid Classes="kz-grid">` đặt trực tiếp trong hàng `*` của `Grid` (0% bọc trong `ScrollViewer` cha, bật sắp xếp cột `CanUserSortColumns="True"`):

| STT | Tên Bảng Dữ liệu & View Chứa | Cấu hình Độ rộng Cột Chuẩn hóa (`Pixel` cố định kết hợp Tỷ lệ Sao `*` kèm `MinWidth`) |
|---:|---|---|
| 1 | **Danh bạ Đội Thiết bị** (`DeviceFleetGridView`) | `[✓: 40px]` \| `[Trạng thái: 90px]` \| **`[Tên Thiết bị & Vị trí Làn: 2* (Min=200)]`** \| **`[IP / Relay ID: 1.2* (Min=140)]`** \| **`[Nền tảng: 1* (Min=130)]`** \| **`[Agent & CPU/RAM: 1.2* (Min=150)]`** \| `[Thao tác: 140px]` |
| 2 | **Duyệt Tệp Dual-Pane Trái & Phải** (`FilePaneGridView`) | `[✓: 36px]` \| **`[Biểu tượng & Tên Tệp/Thư mục: 3* (Min=180)]`** \| **`[Kích thước: 1* (Min=90)]`** \| `[Quyền rwx: 95px]` \| **`[Cập nhật lúc: 1.3* (Min=135)]`** |
| 3 | **Hàng đợi Truyền Tệp** (`KzTransferQueuePanel`) | `[Chiều: 70px]` \| **`[Đường dẫn Nguồn → Đích: 2.5* (Min=220)]`** \| **`[Tiến trình %: 1.5* (Min=160)]`** \| **`[Tốc độ & ETA: 1* (Min=120)]`** \| `[Điều khiển: 110px]` |
| 4 | **Tiến trình Hệ thống** (`ProcessAndServiceGridView` T1) | `[PID: 75px]` \| `[User: 100px]` \| **`[Tên Tiến trình & Tham số: 3* (Min=220)]`** \| **`[CPU %: 1* (Min=85)]`** \| **`[RAM MB/%: 1.2* (Min=110)]`** \| `[Hành động: 100px]` |
| 5 | **Dịch vụ Systemd / Windows** (`ProcessAndServiceGridView` T2) | `[Trạng thái: 100px]` \| **`[Tên Dịch vụ: 2* (Min=180)]`** \| **`[Mô tả & Uptime: 2.5* (Min=200)]`** \| `[Số lần Restart: 110px]` \| `[Điều khiển: 150px]` |
| 6 | **Kết quả Chạy Hàng loạt & Canary** (`FleetExecutionResultGridView`) | `[Wave: 85px]` \| **`[Thiết bị Đích: 1.5* (Min=160)]`** \| `[IP: 130px]` \| **`[Bước & Đếm ngược 60s: 1.5* (Min=160)]`** \| **`[Nhật ký Chi tiết: 2.5* (Min=220)]`** |
| 7 | **Lập lịch Tự động Cron** (`CronManagerTabView`) | `[Bật: 75px]` \| `[Biểu thức: 130px]` \| **`[Diễn giải Tiếng Việt: 1.8* (Min=180)]`** \| **`[Lệnh Thực thi: 2.2* (Min=200)]`** \| `[Chạy kế tiếp: 145px]` \| `[Sửa/Xóa: 100px]` |
| 8 | **Quét Mạng LAN & ONVIF** (`LanDiscoveryDialogView`) | `[✓: 40px]` \| `[IP: 135px]` \| `[MAC Vật lý: 145px]` \| **`[Hostname / Loại Thiết bị: 2* (Min=180)]`** \| **`[Phiên bản & Cổng: 1.5* (Min=140)]`** \| **`[Danh bạ: 1* (Min=120)]`** |
| 9 | **Cầu nối TCP Camera/Controller** (`DevicePortTunnelDrawerView`) | `[Loại: 90px]` \| `[IP Nội bộ eth1: 135px]` \| **`[Hãng & Tên Thiết bị (Dahua/Hikvision/Milesight/Tiandy/E02): 2* (Min=170)]`** \| **`[Cổng Đích → Local Proxy: 1.5* (Min=150)]`** \| `[Mở Web: 130px]` |
| 10 | **Nhật ký Hộp đen Chuỗi băm** (`AuditVaultExplorerPageView`) | `[Thời gian: 150px]` \| **`[Kỹ thuật viên: 1.3* (Min=140)]`** \| **`[Thiết bị Đích: 1.3* (Min=140)]`** \| `[Sự kiện: 130px]` \| **`[Chi tiết Lệnh / Ticket & SHA-256: 2.8* (Min=240)]`** \| `[Video: 95px]` |
| 11 | **Danh bạ Chủ Đầu Tư & Hợp Đồng** (`CustomerRegistryView`) | `[Mã HĐ: 120px]` \| **`[Chủ Đầu Tư & Tên Dự Án: 2.5* (Min=220)]`** \| `[Gói Cước: 130px]` \| **`[Đã cấp / Hạn ngạch: 1.2* (Min=130)]`** \| `[Hạn Bảo trì: 125px]` \| `[Thao tác: 130px]` |
| 12 | **Sổ cái Phát hành & Thu hồi Khóa** (`LicenseAuditLedgerView`) | `[Mã GP: 130px]` \| **`[Dự Án / Máy Trạm CCU: 2* (Min=180)]`** \| **`[Composite HWID: 1.4* (Min=150)]`** \| **`[Ngày cấp → Hết hạn: 1.4* (Min=155)]`** \| `[Trạng thái: 115px]` \| `[Xuất/Thu hồi: 155px]` |

---

### 3.5. Đặc tả Màn hình & Luồng UX Phía Máy Đích (`Target-side UX`), `KeyGen License Studio GUI` & `Web / NOC`

#### 3.5.1. Trải nghiệm An toàn Phía Máy Đích (`Floating Security Banner`, `True Privacy Curtain Fail-Open 15s`, `2-Way Chat` & `Laser`)

![Đặc tả trực quan giao diện máy đích: Floating Security Banner, True Privacy Curtain Fail-Open 15s, Chat 2 chiều và Laser Pointer](assets/fig_ui_03_target_ux_and_privacy_curtain.png)

1. **`Floating Security Banner` & Chính sách Phân tách `Workstation` vs `Public Kiosk`:** Dải viên nang bo tròn (`40px` trên PC ngang, `48px` trên Kiosk dọc `800×1280`, nền Navy `#251C53` độ đục `92%`, viền Cam `#F05922`) hiển thị rõ tên tài khoản kỹ thuật viên đang kết nối, chỉ báo `● REC` và nút mở hội thoại `Chat`. Trên **PC Thu ngân/Văn phòng (`Attended Workstation`)**, dải băng hiển thị nút **`⏹ Ngắt khẩn cấp`** (`#B43E18`, phím tắt tại chỗ `Ctrl+Alt+Esc`) kèm tùy chọn hộp thoại *Xin phép kết nối 30s*; trên **Tủ `iLocker` / Kiosk tự phục vụ (`Unattended Public Kiosk`)**, nút ngắt cảm ứng tự động ẩn để ngăn khách vãng lai bấm phá ngang phiên bảo trì.
2. **`True Privacy Curtain` Xác nhận 2 Chiều & Công tắc Sinh tử `Fail-Open 15 Giây`:** Khi kỹ thuật viên bấm `🕶️ Che màn hình đích`, giao diện `CcuUI` giữ trạng thái `⏳ Đang kích hoạt...` và chỉ chuyển sang trạng thái **Đã che an toàn** sau khi nhận gói `PrivacyCurtainAck(Active)` xác nhận màn hình vật lý tại hiện trường đã phủ kín biển thông báo *"HỆ THỐNG ĐANG ĐƯỢC BẢO TRÌ KỸ THUẬT TỪ XA — KZTEK"* và đã khóa cảm ứng cục bộ. Trong suốt lúc che, `CcuClient` phát gói `PrivacyHeartbeat` mỗi **3 giây** trên `Channel 8`; nếu mất kết nối quá **15.0 giây**, bộ canh gác nội tại của Agent tự động gỡ bỏ màn che và trả lại quyền cảm ứng 100% để Kiosk không bao giờ bị treo biển bảo trì ngoài công trường.
3. **`2-Way Floating Chat` (Tích hợp `KzKeyboard` Telex) & `On-Screen Laser Pointer`:** Hộp thoại hội thoại hai chiều vẽ độc lập góc dưới phải (miễn nhiễm hoàn toàn với lệnh tắt `notify-send` của Kiosk), tự bung bàn phím ảo tiếng Việt `KzKeyboard` khi chạm vào ô nhập trên màn hình cảm ứng; lớp phủ con trỏ Laser màu Cam `#F05922` kèm nhãn tên người chỉ dẫn tự làm mờ mượt sau `3 giây`.

#### 3.5.2. Giao diện 4 Phân khu `KeyGen License Studio GUI` (`IPGS.RemoteControl.LicenseStudio`) & Cổng `Web / NOC Wallboard`

![Wireframe chi tiết KeyGen License Studio GUI 4 phân khu, ngăn kéo nhúng CMS Slide-Over Web Viewer và NOC Smart Wallboard](assets/fig_ui_04_keygen_studio_and_web_portal.png)

1. **`KeyGen License Studio GUI` (4 Phân khu Chức năng Khép kín):**
   - **Phân khu 1 — `MasterKeyVaultView`:** Mở khóa kho khóa chủ `Ed25519` / `RSA-PSS-3072` bằng mật khẩu `KzPasswordTextBox` (`AES-256-GCM` + `Argon2id`), tự khóa lại sau `5 phút` không thao tác (`KzRoundCountdown`), xoay vòng khóa bắt buộc gõ `"ROTATE-MASTER-KEY"`.
   - **Phân khu 2 — `CustomerRegistryView`:** Quản lý danh bạ Chủ đầu tư, Mã hợp đồng, Dự án và theo dõi hạn ngạch bằng `KzKpiCard` + `KzDataGrid` cột `*`.
   - **Phân khu 3 — `LicenseIssuerView`:** Kiểm tra chuỗi `Composite HWID` 4 thành phần từ khách hàng, chọn 1 trong 4 gói cước (`Starter`, `Professional`, `Enterprise / NOC`, `KZTEK Internal`), cấu hình `MaxManagedEndpoints`, `MaxConcurrentSessions` và 6 cờ `FeatureFlags`; bấm nút CTA Cam **`🔏 Ký số & Xuất Giấy phép (.kzlic)`** để xuất đồng thời tệp `.kzlic`, **mã QR kích hoạt ngoại tuyến** và **Biên bản Bàn giao Bản quyền PDF** chuẩn thương hiệu KZTEK.
   - **Phân khu 4 — `LicenseAuditLedgerView`:** Sổ cái bất biến ghi nhận lịch sử cấp/gia hạn/thu hồi và xuất danh sách thu hồi ký số `.kzcrl` đồng bộ lên `RelayServer`.
2. **`CMS Slide-Over Remote Drawer` (`IPGS.RemoteControl.Web`) & `NOC Smart Wallboard`:**
   - Từ giao diện quản lý bãi xe Web `iPGS` hoặc `iLocker Cloud CMS`, bấm nút **`🖥️ Điều khiển trực tiếp`** trên bất kỳ làn xe/tủ đồ nào sẽ trượt mở ngăn kéo rộng `75%` màn hình ngay trong trình duyệt (qua `Signed Embed URL` 60s), tích hợp đủ 3 thẻ `Màn hình Canvas/WebCodecs`, `Web Terminal xterm.js` và `Tải Log / Camera Proxy` mà không rời ngữ cảnh nghiệp vụ.
   - Chế độ **`NOC Smart Wallboard`** hỗ trợ bố cục `2×2`, `3×3`, `4×4`, `6×6` và `1 Spotlight + 8 Vệ tinh` trên nền tối `#090814`: các ô vệ tinh chạy luồng `Channel 2 VideoThumb` (`0.5–1 FPS`, `< 35 KB/s`), tự động bật viền Cam `#F05922` và phóng lên khung trung tâm **`30 FPS Spotlight`** ngay khi nhận cờ cảnh báo sự cố từ trạm biên.

---

### 3.6. Ma trận 12 Chỉ số Nghiệm thu Kiến trúc & Giao diện Thế hệ Mới (`v4.0 Architecture & UI/UX Quality Gate`)

Toàn bộ các bước lập kế hoạch thực thi tại Phase 3 (`03_Master_Execution_Roadmap_v4.0.md`) và nghiệm thu phát hành sau này bắt buộc đối chiếu trực tiếp với **12 tiêu chí định lượng cứng** dưới đây:

| STT | Hạng mục Kiểm chứng Nghiệm thu (`Quality Gate`) | Chỉ số Hiện trạng `v3.8` | Cam kết Mục tiêu Kiến trúc `v4.0` | Phương pháp Đo kiểm & Xác nhận Tự động |
|---:|---|---|---|---|
| 1 | **Khóa chặt Bảo mật OWASP / STRIDE (`SEC-01..14`)** | `0/9` hạng mục đạt (`3 CRIT`, `4 HIGH`) | **`14/14` lỗ hổng được vá triệt để (`0` CRIT/HIGH)**, `RequireTls=true`, `0%` hạ cấp TCP thường, `100%` SSH TOFU & STDIN sudo | Bộ kiểm thử xâm nhập tự động trong `IPGS.RemoteControl.Tests/Security/`. |
| 2 | **Bảo vệ Bản quyền Thương mại (`LicenseEngine v2`)** | Backdoor `"ANHNV"`, `0%` kiểm tra lúc mở app | **`0%` backdoor**, ký số `Ed25519` `.kzlic`, `Composite Fuzzy HWID (≥ 3/4)` bền vững khi bật VPN, đủ 4 gói cước | Unit test giả lập đổi card mạng VPN, tua ngược giờ hệ thống và vượt hạn ngạch. |
| 3 | **Tương thích Ngược Giao thức (`Protocol v2 ↔ v1`)** | Đơn kênh 5-byte, thiếu đàm phán năng lực | **`100%` kết nối trơn tru tới cả `ZcuAgent v3.8` lẫn Agent `v4.0`** (9 kênh Multiplexed, QoS Input `< 5 ms`) | Integration test ma trận chéo `CcuClient v4.0` ↔ `ZcuAgent v3.8` & `v4.0`. |
| 4 | **Hiệu năng Băng thông & Bộ nhớ (`Zero-Alloc`)** | Xả `1.5–30 MB/s` rác LOH chiều nhận CCU; `3–12 Mbps` tĩnh | **`0 B/s` rác LOH ở cả chiều gửi và chiều nhận**; giảm **`75–90%` băng thông** màn hình tĩnh nhờ `Dirty-Rect WebP` | Đo bộ đếm `GC.GetAllocatedBytesForCurrentThread` & `LOH Size` suốt 60 phút stream. |
| 5 | **Độ phủ Phần cứng Thực địa & Tài nguyên Nhúng** | Chỉ chạy Linux X11 `x64` (`~45%` thiết bị) | **Phủ `100%` thiết bị** (Linux X11, Wayland, **ARM64 RV1126/RV1126B DRM `/dev/dri/card0`**, Windows Session 0/DXGI); `Embedded VmRSS ≤ 55 MB` | Kiểm chứng thực tế trên bo mạch Rockchip RV1126B suốt 72 giờ (`0` rò rỉ DMABUF `G003`). |
| 6 | **Xuyên thấu Mạng 4G/CGNAT & Cầu nối VLAN Camera** | Phụ thuộc LAN + mở cổng SSH 22 thủ công | **Kết nối `Outbound TLS 443` đạt `≥ 99.5%` dưới `< 3 giây`**; mở Web Camera `Dahua/Hikvision/Milesight/Tiandy` sau ZCU bằng **1 cú nhấp (`< 5 giây`)** | Thử nghiệm thực tế qua SIM 4G CGNAT truy cập Camera IP trong VLAN cô lập `eth1`. |
| 7 | **An toàn Triển khai Đội Thiết bị (`Canary 60s`)** | Chờ `sleep 3` dễ gây sập dây chuyền hàng loạt | **Canary 1 máy + `60s Autonomous Watchdog` tự động Rollback tại chỗ** kể cả khi đứt mạng | Giả lập gói cập nhật crash ở giây thứ `25` → xác nhận máy Canary tự khôi phục `< 5s` và dừng 100% các máy sau. |
| 8 | **Xóa bỏ Phân mảnh Cửa sổ & Quy chuẩn §20.4** | `20 Window` rời + `3` SFTP trùng (`893` dòng/file) | **`1 MainWorkspaceWindow` + `34` Modular `UserControl` (`< 250` dòng AXAML/tệp, code-behind `< 40` dòng)** + `1 SftpExplorer` Dual-Pane duy nhất | Script kiểm tra số dòng tệp tự động trong cổng `/verify-pr`. |
| 9 | **Tỷ lệ `KztekComponentAvalonia v2.0` & Bảng màu** | `7.9%` danh mục, `43.2%` nút mất style, `344` mã Hex | **`≥ 98%` thực thể dùng `Kz*`**, vá sạch `KZ-BUG-01..07`, **`0` mã Hex ngoài `KzTokens.axaml`**, **`0%` màu đỏ tươi FUTECH**, đủ `Light` & `Dark` | Quét regex `#[0-9A-Fa-f]{6}` trên `Views/` trả về `0` và chạy `Avalonia.Headless` test 50 controls. |
| 10 | **Tuân thủ Tuyệt đối 3 Quy chuẩn Rule R14** | `39` chỗ lệch dọc, `0` phím tắt, `6 ListBox` giả bảng | **`100%` căn giữa dọc `32/36/42px`**, đủ **`30` phím tắt + `Host-Key Right-Ctrl` + `100%` Tooltip**, **`12/12` bảng `KzDataGrid` cột `*`** không bọc `ScrollViewer` | Kiểm thử Headless chụp khung ở `100%`/`125%` DPI và resize `1280×768 → 2560×1440`. |
| 11 | **Trung thực An toàn Máy đích (`True Privacy Curtain`)** | `PrivacyMode` chỉ ghi log giả (`SEC-07`) | **Che màn hình vật lý thật 100% có `PrivacyCurtainAck`** + tự động mở khóa cảm ứng **`Fail-Open ≤ 15.5 giây`** khi đứt mạng | Rút cáp mạng đột ngột khi đang che màn hình Kiosk → đo đồng hồ tự khôi phục đúng hạn. |
| 12 | **Đồng bộ `.NET LTS`, Sạch Cảnh báo & Đa ngôn ngữ** | Lệch `.NET 8/9/10`, `5` warnings, trộn Anh–Việt | **Đồng bộ `.NET 8/10 LTS` (`TreatWarningsAsErrors=true`, `0` warnings)**, `≥ 320` tests xanh, `100%` chuỗi UI qua JSON `vi-VN` / `en-US` (`WithCulture="false"`) | Chạy `dotnet build --no-incremental` + `dotnet test` đạt `0 Error, 0 Warning`. |


---

## PHỤ LỤC A. HỒ SƠ QUYẾT ĐỊNH KIẾN TRÚC CHIẾN LƯỢC CẤP ĐIỀU HÀNH (`ADR-01` → `ADR-08` — CTO ARCHITECTURAL DECISION RECORDS)

Phụ lục này ghi nhận chính thức **08 Quyết định Kiến trúc Chiến lược (`Architectural Decision Records — ADRs`)** do **Giám đốc Công nghệ (`CTO — L1 Executive`)** thẩm định và khóa cứng cho chu kỳ kiến trúc `2026–2029` của hệ sinh thái `IPGS.RemoteControl v4.0`. Mọi thay đổi lệch khỏi 8 quyết định dưới đây trong quá trình triển khai `12 Sprints` bắt buộc phải đệ trình văn bản qua `Tech Lead (L3)` → `Engineering Manager (L2)` lên `CTO (L1)` phê duyệt lại theo đúng quy tắc không nhảy cấp.

### Bảng Tổng hợp Danh mục Quyết định Kiến trúc Chiến lược (`CTO ADR Summary Matrix`)

| Mã ADR | Chủ đề Kiến trúc Cốt lõi | Phương án Được Chọn & Khóa Cứng | Phương án Bị Bác bỏ (`Rejected`) | Sprints & Cổng Kiểm chứng |
|---|---|---|---|---|
| **`ADR-01`** | Giao thức lõi & Tương thích ngược hiện trường | Tách project độc lập `IPGS.RemoteControl.Protocol` + Bắt tay kép `"KZV2"` (`ProtocolV1Adapter`) trên cổng `17600` | Cắt đứt tương thích v3.8 hoặc mở cổng TCP thứ hai song song | `S1–S2` • Cổng `G1, G4` |
| **`ADR-02`** | Đường ống nén & truyền hình ảnh thời gian thực | Giải thuật lai `64×64 Dirty-Rect WebP/Zstd` + `Hardware H.264 (MPP/VAAPI/DXGI)` Zero-Alloc `ArrayPool` | Nhúng `libwebrtc` nặng nề hoặc giữ nguyên luồng Full-Frame JPEG v3.8 | `S5, S7–S8` • Cổng `G1, G4` |
| **`ADR-03`** | Kiến trúc Agent nhúng Linux ARM64 Kiosk | `ZcuAgent.Embedded` (`--self-contained`) đọc trực tiếp `/dev/dri/card0` DRM/KMS + `RGA/MPP` + `/dev/uinput` (`VmRSS ≤ 55 MB`) | Đọc `/dev/fb0` (màn đen `G007`) hoặc ép cài X11/Wayland lên bo mạch RV1126B | `S7–S8` • Cổng `G4` |
| **`ADR-04`** | Kiến trúc Agent máy trạm thu ngân Windows | Tách đôi `Session 0 Service` + `DesktopWorker DXGI` qua `Named Pipe` ký HMAC xuyên `Winlogon` & `UAC` | Tiến trình User-mode đơn lẻ bị mù đen khi hiện hộp thoại UAC / khóa máy | `S8–S9` • Cổng `G2, G4` |
| **`ADR-05`** | Xuyên thấu mạng 4G/CGNAT & Định danh Zero-Trust | `Outbound TLS 443 RelayServer` (Zero-Copy E2EE) + `Ed25519 Ephemeral JWT 15m` + `Hash-Chained AuditVault` | Mở port SSH 22 thủ công và chia sẻ mật khẩu `root` gốc của ZCU cho kỹ thuật viên | `S3, S10–S11` • Cổng `G2, G4` |
| **`ADR-06`** | Bảo vệ bản quyền thương mại & Định danh máy | Xóa backdoor `"ANHNV"` & RSA XML; chuẩn hóa `LicenseEngine v2` (`Ed25519` `.kzlic` + `Composite Fuzzy HWID 3-of-4`) | Giữ khóa cứng nội bộ hoặc khóa cứng theo 1 địa chỉ MAC đầu tiên dễ gãy khi bật VPN | `S1–S4` • Cổng `G1, G2` |
| **`ADR-07`** | Kiến trúc Giao diện Hợp nhất & Design System Tập đoàn | `CcuUI Unified Workspace Shell` (`34 UserControl < 250` dòng) trên nền `KztekComponentAvalonia v2.0` (`≥ 98%`, Light/Dark) | Giữ 21 cửa sổ rời rạc hoặc tự viết control tùy biến cục bộ pha mã Hex cứng | `S1–S6, S11` • Cổng `G1, G3` |
| **`ADR-08`** | Kỷ luật Chống Over-Engineering & Bảo vệ Đường găng | Khóa cứng 5 ranh giới `CẤM làm trong v4.0` (không làm Native Mobile App, không làm UDP Hole-Punching, không giải mã RTSP trên ZCU...) | Ôm đồm tính năng ngoại biên làm vỡ tiến độ `24 tuần` (`360 Man-days`) | Xuyên suốt `S1–S12` • `G1..G5` |

---

### Chi tiết Hồ sơ 08 Quyết định Kiến trúc Chiến lược (`ADR-01` → `ADR-08`)

#### `ADR-01` — Tách Lõi Độc lập `IPGS.RemoteControl.Protocol` & Cơ chế Bắt tay Kép `"KZV2"` Tương thích Ngược 100% với Agent v3.8
- **Trạng thái:** `APPROVED & LOCKED` (Ngày hiệu lực: `2026-12-04`)
- **Bối cảnh:** Trong phiên bản `v3.8`, định nghĩa thông điệp nhị phân bị chia sẻ chắp vá bằng liên kết tệp `<Compile Include="..." Link="..."/>`, khung truyền `5-byte` đơn kênh không phân biệt mức ưu tiên khiến luồng ảnh lớn làm trễ sự kiện chuột/phím và bắt buộc mở thêm kết nối SSH cổng `22` cho SFTP/Terminal. Tuy nhiên, ngoài hiện trường đang có hàng trăm tủ điều khiển làn xe `ZcuAgent v3.8` hoạt động `24/7` trên cổng `17600` không thể nâng cấp đồng loạt trong một đêm.
- **Phương án xem xét:**
  1. *Phương án A (Cắt đứt giao thức cũ — Breaking v2 Only):* Code gọn nhẹ nhất nhưng buộc kỹ thuật viên phải giữ song song 2 phần mềm `CcuUI v3.8` và `CcuUI v4.0`, gây nhầm lẫn nghiêm trọng khi xử lý sự cố khẩn cấp.
  2. *Phương án B (Mở cổng TCP mới `17601` cho Protocol v2):* Phải cấu hình lại toàn bộ tường lửa trạm thu phí, router 4G và script kiểm tra mạng hiện hữu.
  3. *Phương án C (Tách project `IPGS.RemoteControl.Protocol` Zero-Dependency + Bắt tay kép `"KZV2"` kèm `ProtocolV1Adapter` trên cùng cổng `17600`):* Ngay ở gói chào đầu tiên, `CcuClient v4.0` thăm dò chữ ký `"KZV2"`; nếu đích là Agent `v4.0` thì kích hoạt khung `12-byte Multiplex Header` (9 kênh `Channel 0..8`, QoS ưu tiên kênh Input `< 5 ms`), nếu đích phản hồi khung `v3.8` thì tự động bọc qua `ProtocolV1Adapter` hoàn toàn trong suốt.
- **Quyết định & Lý do:** **Chọn Phương án C.** Về mặt kinh doanh, phương án này bảo đảm `0%` gián đoạn vận hành tại các bãi xe `iPGS` đang khai thác thương mại. Về mặt kỹ thuật, việc tách lõi `IPGS.RemoteControl.Protocol` không phụ thuộc Avalonia hay `SSH.NET` cho phép dùng chung một mã nguồn giao thức duy nhất trên cả 6 hệ đích (`CcuClient`, `ZcuAgent`, `ZcuAgent.Embedded`, `WinAgent`, `RelayServer`, `Web Gateway`) và kiểm thử Fuzzing độc lập 100%.
- **Hệ quả & Điều kiện bắt buộc:** Giữ nguyên trạng bảng hằng số `MessageType` của `v1` bên trong `ProtocolV1Adapter` và duy trì container hồi quy `ZcuAgent v3.8` trong cổng CI từ `Sprint 2` đến hết vòng đời `v4.x`.
- **Người thực thi & Điểm kiểm soát:** Chủ trì bởi `Tech Lead (L3)` phối hợp `Engineering Manager (L2)` (WBS `SDK-01`, `SDK-05`, `SDK-06`, `QA-06`); nghiệm thu tại mốc đóng `Wave 1 (Tuần 6)`.

#### `ADR-02` — Giải thuật Truyền Hình ảnh Lai `64×64 Dirty-Rect WebP/Zstd` + `Hardware H.264 (MPP/VAAPI/DXGI)` Zero-Allocation
- **Trạng thái:** `APPROVED & LOCKED` (Ngày hiệu lực: `2026-12-04`)
- **Bối cảnh:** Luồng truyền Full-Frame JPEG mỗi khung hình của `v3.8` ngốn `3–12 Mbps` băng thông ngay cả khi màn hình Kiosk hoặc cửa sổ cấu hình đứng yên `95%` diện tích (gây cạn dung lượng gói cước SIM 4G công trường), đồng thời xả `1.5–30 MB/s` rác bộ nhớ `Large Object Heap (LOH)` ở phía nhận `CcuClient`.
- **Phương án xem xét:**
  1. *Phương án A (Giữ nguyên MJPEG toàn khung, chỉ hạ chất lượng JPEG xuống 40%):* Chữ nhỏ trên màn hình Terminal/Log và giao diện Web Camera bị nhòe không đọc được, vẫn tốn băng thông nền liên tục khi màn hình tĩnh.
  2. *Phương án B (Nhúng nguyên khối `WebRTC / libwebrtc` Native):* Thư viện native nặng thêm `45–80 MB` dung lượng đóng gói, ngốn `> 120 MB RAM` riêng cho pipeline ICE/SRTP/JitterBuffer (phá vỡ trần RAM nhúng RV1126B) và ép buộc nén video có suy hao làm mờ văn bản tĩnh.
  3. *Phương án C (Giải thuật lai tự thích ứng trên `Channel 1`: `64×64 SimdTileDiffer Dirty-Rect WebP/Zstd` cho giao diện tĩnh/văn bản + tự động chuyển sang `Hardware H.264` qua `Rockchip MPP` / `VAAPI` / `DXGI MediaFoundation` khi diện tích thay đổi `> 35%`, toàn trình Zero-Allocation `ArrayPool<byte>`):* Kết hợp độ sắc nét tuyệt đối cho chữ với độ mượt `30–60 FPS` khi xem video camera, băng thông màn hình tĩnh giảm `75–90%` xuống chỉ còn `< 50 Kbps`.
- **Quyết định & Lý do:** **Chọn Phương án C.** Giải pháp này giải quyết trực tiếp bài toán tiết kiệm chi phí dữ liệu 4G hàng tháng cho hàng nghìn điểm Kiosk/ZCU, giữ chữ nét căng khi kỹ sư đọc log hoặc chỉnh thông số, đồng thời triệt tiêu hoàn toàn hiện tượng giật khựng GC Gen 2 (`0 B/s` rác LOH theo `G009`, `G017`).
- **Hệ quả & Điều kiện bắt buộc:** Bắt buộc cài đặt cơ chế hoán đổi bộ đệm đôi `Ping-Pong WriteableBitmap` và giải phóng bitmap cũ đúng trên `Dispatcher.UIThread` (`G011`) để tuyệt đối không gây lỗi Skia khi máy đích đổi độ phân giải.
- **Người thực thi & Điểm kiểm soát:** Chủ trì bởi `Tech Lead (L3)` (WBS `ZCU-03`, `ZCU-04`, `CCU-06`, `EMB-03`, `WIN-02`); kiểm chứng bằng bộ đếm bộ nhớ 60 phút tại Cổng `G1` & `G4` (`Wave 2` và `Wave 3`).

#### `ADR-03` — Kiến trúc `ZcuAgent.Embedded` Đọc Trực tiếp `/dev/dri/card0` DRM/KMS + `Rockchip RGA/MPP` + `/dev/uinput` cho Bo mạch ARM64 RV1126/RV1126B
- **Trạng thái:** `APPROVED & LOCKED` (Ngày hiệu lực: `2026-12-04`)
- **Bối cảnh:** Dòng sản phẩm chiến lược tủ thông minh `iLocker` và Kiosk tự phục vụ thế hệ mới của KZTEK sử dụng SoC **ARM64 Rockchip RV1126 / RV1126B** (`1–2 GB RAM`), chạy trực tiếp ứng dụng Avalonia trên nhân Linux DRM/KMS không cài X11 hay Wayland. Thực nghiệm kỹ thuật nội bộ đã chứng minh `/dev/fb0` trên nền tảng này chỉ là bộ đệm giả màu đen kịt (`G007`), hệ điều hành tối giản không cài sẵn `.NET Runtime` toàn cục (`G006`), bộ giải mã phần cứng VPU dễ rò rỉ `DMABUF` nếu đóng sai thứ tự (`G003`) và glibc malloc giữ vùng nhớ làm phình `VmRSS` nếu không chủ động cắt gọt (`G002`).
- **Phương án xem xét:**
  1. *Phương án A (Ép cài thêm Xorg / Weston Wayland lên firmware bo mạch RV1126B để tái sử dụng nguyên xi `ZcuAgent` hiện tại):* Chiếm mất `180–260 MB RAM` quý giá trên bo mạch `1 GB`, làm giảm tốc độ dựng hình Kiosk và đòi hỏi nạp lại toàn bộ hệ điều hành của các tủ `iLocker` đã xuất xưởng.
  2. *Phương án B (Đọc `/dev/fb0` truyền thống bằng phần mềm):* Hoàn toàn thất bại trên Avalonia DRM/KMS vì chỉ thu được khung hình đen (`G007`).
  3. *Phương án C (Tách dự án chuyên biệt `IPGS.RemoteControl.ZcuAgent.Embedded` xuất bản `--self-contained true` cho `linux-arm64`, chụp trực tiếp plane phần cứng `/dev/dri/card0` qua `DRM ioctl / kmsgrab` + chuyển hệ màu bằng chip `Rockchip RGA` + nén H.264 phần cứng `librockchip_mpp` + bơm cảm ứng đa điểm qua `/dev/uinput` có ma trận xoay dọc `800×1280`):* Hoạt động nguyên bản trên mọi bo mạch RV1126/RV1126B hiện hữu với dấu chân bộ nhớ `VmRSS ≤ 55 MB`.
- **Quyết định & Lý do:** **Chọn Phương án C.** Đây là năng lực công nghệ độc quyền tạo lợi thế cạnh tranh tuyệt đối cho KZTEK trước mọi phần mềm điều khiển thương mại bên thứ ba (vốn không hỗ trợ bo mạch ARM64 chạy DRM trần không X11), mở khóa `100%` khả năng bảo trì từ xa cho toàn bộ hệ sinh thái `iLocker` và Kiosk màn hình dọc.
- **Hệ quả & Điều kiện bắt buộc:** Bắt buộc áp dụng nghiêm ngặt quy trình đóng 3 bước `mpi->reset(ctx)` → `mpp_destroy(ctx)` → `mpp_buffer_group_put(group)` có khóa tĩnh toàn cục (`G003`), đặt `DOTNET_GCConserveMemory=5` + `MALLOC_ARENA_MAX=2` + gọi `malloc_trim(0)` (`G002`), và ép `mtu 1400` trong hướng dẫn triển khai chống treo gói tin lớn (`G005`).
- **Người thực thi & Điểm kiểm soát:** Chủ trì bởi `Tech Lead (L3)` phối hợp `QA Lead (L3)` (WBS `EMB-01` → `EMB-08`); bắt buộc vượt qua bài ngâm tải liên tục `72 giờ` trên phần cứng thật `HIL-01` tại Cổng `G4` (`Wave 3 — Tuần 18`).

#### `ADR-04` — Mô hình `WinAgent` Tách Đôi Tiến trình `Session 0 Service` + `DesktopWorker DXGI` Xuyên suốt `Winlogon` & `UAC Secure Desktop`
- **Trạng thái:** `APPROVED & LOCKED` (Ngày hiệu lực: `2026-12-04`)
- **Bối cảnh:** Tại các trạm thu phí bãi xe và quầy lễ tân tòa nhà của KZTEK, máy tính thu ngân chạy **Windows 10 / 11** hiện phải cài phần mềm miễn phí/bên thứ ba (UltraViewer, AnyDesk) tiềm ẩn rủi ro bảo mật, thường xuyên bị mất kết nối khi khởi động lại máy vào màn hình đăng nhập Windows hoặc bị đen màn hình ngay khi kỹ thuật viên mở hộp thoại quản trị `UAC` để cài driver đầu đọc thẻ.
- **Phương án xem xét:**
  1. *Phương án A (Ứng dụng khay hệ thống chạy ở quyền User thông thường):* Dễ viết nhưng hoàn toàn vô dụng khi máy tính khởi động lại chưa ai đăng nhập (`Session 0 / Winlogon`) và bị Windows chặn mù hoàn toàn khi hiện bảng hỏi quyền `UAC Secure Desktop`.
  2. *Phương án B (Bật sẵn Windows RDP mặc định):* Đẩy nhân viên thu ngân văng ra khỏi màn hình làm việc tại chỗ, không thể cùng quan sát/hướng dẫn trực tiếp trên một màn hình vật lý.
  3. *Phương án C (Kiến trúc hai tiến trình chuẩn công nghiệp: `WinAgent.Service` chạy nền dưới quyền `NT AUTHORITY\SYSTEM` ở `Session 0` duy trì kết nối TLS + theo dõi `WTSGetActiveConsoleSessionId()`, tự động khởi chạy tiến trình con `WinAgent.DesktopWorker` gắn đúng token vào cả desktop `Default` lẫn `Winlogon`, chụp màn hình bằng `IDXGIOutputDuplication` và giao tiếp qua `Named Pipe` bảo vệ ACL có chữ ký HMAC):* Điều khiển xuyên suốt từ màn hình đăng nhập Windows, hộp thoại `UAC`, gửi tổ hợp `SendSAS() Ctrl+Alt+Del` tới chế độ màn hình ảo `IddCx` khi máy không cắm màn hình.
- **Quyết định & Lý do:** **Chọn Phương án C.** Cho phép KZTEK thay thế `100%` phần mềm điều khiển bên thứ ba trên toàn bộ máy tính Windows công trường, đồng bộ chung một bàn điều khiển `CcuUI v4.0` và một chính sách kiểm toán bảo mật duy nhất.
- **Hệ quả & Điều kiện bắt buộc:** Trên các máy tính có nhân viên thu ngân ngồi trực (`Attended Workstation`), bắt buộc bật mặc định hộp thoại *Xin phép nhân viên thu ngân 30 giây* và nút **`⏹ Ngắt khẩn cấp`** (`Ctrl+Alt+Esc`) trên dải `Floating Security Banner` để bảo đảm minh bạch quyền riêng tư nơi làm việc.
- **Người thực thi & Điểm kiểm soát:** Chủ trì bởi `Tech Lead (L3)` (WBS `WIN-01` → `WIN-08`); kiểm chứng thực tế trên cụm `HIL-03` tại Cổng `G2` & `G4` (`Wave 3 — Tuần 18`).

#### `ADR-05` — Kiến trúc Zero-Trust `Outbound TLS 443 RelayServer` + `Ed25519 Ephemeral Session JWT` + `Hash-Chained AuditVault`
- **Trạng thái:** `APPROVED & LOCKED` (Ngày hiệu lực: `2026-12-04`)
- **Bối cảnh:** Trong `v3.8`, mọi tác vụ SFTP, mở Terminal, kiểm tra sức khỏe hay cập nhật phần mềm đều đòi hỏi máy kỹ thuật viên kết nối trực tiếp vào cổng `SSH 22` của ZCU và phải lưu/chia sẻ mật khẩu tài khoản `sudo`/`root` của máy đích trong hồ sơ máy trạm. Mô hình này vừa bế tắc hoàn toàn khi trạm biên dùng SIM 4G (CGNAT không có IP tĩnh, tường lửa chặn mọi cổng chiều vào), vừa tạo rủi ro an ninh nghiêm trọng khi nhân sự nghỉ việc vẫn nhớ mật khẩu gốc của hàng trăm bãi xe.
- **Phương án xem xét:**
  1. *Phương án A (Dựng mạng riêng ảo OpenVPN / WireGuard tập trung cho từng dự án):* Tốn công cấu hình chứng chỉ VPN thủ công trên từng thiết bị biên, dễ xung đột bảng định tuyến với mạng nội bộ của tòa nhà/ngân hàng và vẫn không giải quyết được bài toán phân quyền theo ca trực hay ghi hình kiểm toán.
  2. *Phương án B (Mở NAT Port-Forwarding trên router khách hàng + giữ cơ chế đăng nhập SSH mật khẩu tĩnh):* Bị bộ phận IT Security của các chủ đầu tư lớn (ngân hàng, sân bay, khu công nghiệp FDI) từ chối thẳng ngay vòng thẩm định hồ sơ thầu.
  3. *Phương án C (Hợp nhất File/PTY/Camera Tunnel vào các kênh `Channel 5, 6, 7` của `Protocol v2` để xóa bỏ phụ thuộc cổng SSH 22 hàng ngày; triển khai `RelayServer` chỉ nhận kết nối chiều ra `Outbound TLS 443` từ Agent với chuyển mạch `System.IO.Pipelines` Zero-Copy E2EE `< 1.5 ms`; xác thực kỹ thuật viên bằng `RBAC 4 vai trò + TOTP 2FA`, cấp vé phiên ngắn hạn `Ed25519 Ephemeral Session JWT` sống đúng `15 phút` và ghi sổ cái chuỗi băm bất biến `SHA-256 Hash-Chained AuditVault` kèm băng ghi `fMP4`):* Đạt chuẩn bảo mật Zero-Trust cấp Doanh nghiệp.
- **Quyết định & Lý do:** **Chọn Phương án C.** Quyết định này chấm dứt vĩnh viễn thói quen chia sẻ mật khẩu `root` máy đích cho kỹ thuật viên hiện trường, xuyên thủng `≥ 99.5%` môi trường mạng 4G/tường lửa doanh nghiệp mà không cần mở bất kỳ cổng chiều vào nào, đồng thời cung cấp bằng chứng pháp lý chống chối bỏ giúp KZTEK thắng thầu các dự án trọng điểm yêu cầu tiêu chuẩn an toàn thông tin khắt khe.
- **Hệ quả & Điều kiện bắt buộc:** Khi hai đầu cùng nằm trong một mạng LAN nội bộ, `CcuClient` vẫn ưu tiên kết nối trực tiếp `Direct LAN TLS P2P` để đạt độ trễ thấp nhất và không tiêu tốn băng thông máy chủ `RelayServer`; chỉ tự động chuyển sang luồng Relay khi khác mạng hoặc bị chặn NAT.
- **Người thực thi & Điểm kiểm soát:** Chủ trì bởi `Tech Lead (L3)` phối hợp `DevOps Lead (L3)` (WBS `SDK-10..12`, `RLY-01..08`); nghiệm thu chịu tải `500` kết nối đồng thời tại Cổng `G2` & `G4` (`Wave 4 — Tuần 24`).

#### `ADR-06` — Khai tử `RSACryptoServiceProvider` XML & Khóa Cứng `"ANHNV"`, Chuẩn hóa `LicenseEngine v2` (`Ed25519` + `Composite Fuzzy HWID 3-of-4`)
- **Trạng thái:** `APPROVED & LOCKED` (Ngày hiệu lực: `2026-12-04`)
- **Bối cảnh:** Kiểm toán mã nguồn `v3.8` phát hiện lỗ hổng chí mạng `SEC-02`: lớp `LicenseManagerService` chứa chuỗi khóa vạn năng cứng `"ANHNV"` cho phép vượt qua toàn bộ cơ chế kiểm tra bản quyền mà không cần tệp khóa, `App.axaml.cs` chưa hề gọi hàm chặn bản quyền lúc khởi động, công cụ `KeyGen` chỉ là tệp console sơ sài `20` dòng dùng định dạng RSA XML cũ, còn mã phần cứng `HardwareId` lấy địa chỉ MAC đầu tiên khiến khách hàng hợp lệ bị mất bản quyền mỗi khi bật tắt VPN hoặc Docker.
- **Phương án xem xét:**
  1. *Phương án A (Chỉ xóa chuỗi `"ANHNV"`, giữ nguyên định dạng khóa RSA XML và cách lấy địa chỉ MAC cũ):* Tệp giấy phép dài cồng kềnh không thể mã hóa gọn vào mã QR kích hoạt ngoại tuyến cho các phòng máy cô lập Internet, và tiếp tục gây phiền hà hỗ trợ kỹ thuật khi khách hàng đổi trạng thái card mạng ảo.
  2. *Phương án B (Bắt buộc kích hoạt trực tuyến 100% qua máy chủ Cloud License):* Không khả thi với các dự án bãi xe ngầm, nhà máy quốc phòng hoặc ngân hàng chạy mạng nội bộ cắt hoàn toàn Internet.
  3. *Phương án C (Chuẩn hóa `LicenseEngine v2` ký số bất đối xứng đường cong Elliptic `Ed25519` cho tệp `.kzlic` siêu gọn hỗ trợ cả nạp tệp lẫn quét **mã QR ngoại tuyến**, kết hợp định danh phần cứng mờ `Composite Fuzzy HWID 3-of-4` gồm `CPU/Board UUID + OS MachineId + Disk Serial + Primary Physical MAC`, danh sách thu hồi khóa ký số `.kzcrl`, cổng chặn bắt buộc tại `App.axaml.cs` và ứng dụng quản trị `KeyGen License Studio GUI` 4 phân khu xuất biên bản PDF):* Vừa khóa chặt thất thoát doanh thu vừa tiện lợi tối đa cho cả mạng Online lẫn Air-Gapped Offline.
- **Quyết định & Lý do:** **Chọn Phương án C.** Bảo vệ tuyệt đối tài sản trí tuệ của KZTEK và mở đường thương mại hóa chính quy **04 gói bản quyền (`Lite / Starter`, `Standard / Professional`, `Enterprise / NOC`, `OEM / KZTEK Internal`)** theo đúng hạn ngạch số trạm quản lý, số phiên đồng thời và cờ tính năng nâng cao (`FeatureFlags`).
- **Hệ quả & Điều kiện bắt buộc:** Việc xóa bỏ khóa cứng `"ANHNV"` và gắn cổng chặn `App.axaml.cs` là hạng mục **P0 bắt buộc hoàn thành ngay trong `Sprint 1–2`**, đi kèm bộ khóa nội bộ chính thức cấp trước cho đội kỹ thuật KZTEK để không gián đoạn công việc.
- **Người thực thi & Điểm kiểm soát:** Chủ trì bởi `Tech Lead (L3)` phối hợp `Product Manager (L2)` (WBS `LIC-01` → `LIC-12`); kiểm chứng tại Cổng `G1` & `G2` (`Wave 1 — v3.9-Hardened` và `Wave 2 — Sprint 4`).

#### `ADR-07` — Quy hoạch `CcuUI Unified Workspace Shell` (`34 Modular UserControl`) trên Nền Tảng Tập đoàn `KztekComponentAvalonia v2.0`
- **Trạng thái:** `APPROVED & LOCKED` (Ngày hiệu lực: `2026-12-04`)
- **Bối cảnh:** Giao diện `CcuUI v3.8` bị phân mảnh thành `20 Window` rời rạc (trong đó có `3` cửa sổ SFTP trùng lặp chức năng, tệp code-behind phình tới `893` dòng trộn lẫn logic SSH), chỉ khai thác `7.9%` (`3/38` modules) thư viện `KztekComponentAvalonia`, rải `344` mã màu Hex cứng (lẫn cả sắc đỏ tươi của thương hiệu khác), thiếu hoàn toàn phím tắt và làm mất nền `43.2%` nút bấm do lỗi nội tại của thư viện gốc.
- **Phương án xem xét:**
  1. *Phương án A (Sửa chắp vá căn lề và màu sắc trực tiếp trên 20 cửa sổ cũ):* Không giải quyết được nỗi đau cốt lõi của kỹ sư trực ca khi phải bật tắt hàng chục hộp thoại chồng chéo và chỉ xem được duy nhất `1` thiết bị tại một thời điểm, đồng thời để lại nợ kỹ thuật code-behind khổng lồ.
  2. *Phương án B (Viết bộ control riêng nội bộ bên trong project `CcuUI` thay vì nâng cấp `KztekComponentAvalonia`):* Vi phạm trực tiếp quy chuẩn tái sử dụng tài sản tập đoàn (`Rule R9`, `GEMINI.md` §20.2), khiến các dự án Avalonia khác của KZTEK (`iPGS`, `iLocker`) không được hưởng lợi.
  3. *Phương án C (Đầu tư nâng cấp dứt điểm `KztekComponentAvalonia v2.0` ngay ở `Wave 1` — vá sạch `KZ-BUG-01..07`, chuẩn hóa `ThemeDictionaries` Light/Dark theo đúng Navy `#251C53` & Cam `#F05922` + Deep Terracotta `#B43E18` với `0%` màu đỏ tươi, xây mới `12` controls chuyên dụng nâng tổng lên `50` controls — sau đó tái cấu trúc `CcuUI v4.0` thành `1 MainWorkspaceWindow` 5 phân vùng hợp nhất và `34 Modular UserControl` MVVM `< 250` dòng AXAML tuân thủ `100% Rule R14`):* Kiến tạo chuẩn mực bàn điều khiển chuyên nghiệp ngang tầm các nền tảng RMM quốc tế.
- **Quyết định & Lý do:** **Chọn Phương án C.** Biến khoản đầu tư `40 Man-days` ở `Wave 1` thành tài sản Design System dùng chung lâu dài cho toàn bộ các dòng sản phẩm phần mềm thế hệ mới của KZTEK, đồng thời rút ngắn thời gian thao tác xử lý sự cố làn xe của kỹ thuật viên từ `5–10 phút` xuống dưới `< 30 giây`.
- **Hệ quả & Điều kiện bắt buộc:** Cấm tuyệt đối lập trình viên khai báo mã màu Hex trực tiếp trong thư mục `Views/` hoặc viết tệp `UserControl` vượt quá `250` dòng AXAML (`code-behind < 40` dòng); mọi PR giao diện bắt buộc vượt qua bộ quét tĩnh tại Cổng `G1` và thẩm định thực nghiệm `UX-UI Reflection` tại Cổng `G3`.
- **Người thực thi & Điểm kiểm soát:** Chủ trì bởi `UI/UX Designer (L4)` & `Tech Lead (L3)`, thẩm định độc lập bởi `UX-UI Reflection (L4)` (WBS `KZC-01..16`, `CCU-01..22`).

#### `ADR-08` — Kỷ luật Chống Thiết kế Quá mức (`Anti-Over-Engineering Guardrails & Explicit Non-Goals v4.0`)
- **Trạng thái:** `APPROVED & LOCKED` (Ngày hiệu lực: `2026-12-04`)
- **Bối cảnh:** Các dự án tái kiến trúc quy mô lớn thường thất bại hoặc trượt tiến độ kéo dài do hiệu ứng *"Second-System Syndrome"* — đội ngũ kỹ thuật sa đà vào những cơ chế phức tạp hào nhoáng về mặt học thuật nhưng mang lại rất ít giá trị thực tế cho khách hàng công nghiệp của KZTEK.
- **Phương án xem xét:** Để bảo vệ tuyệt đối ngân sách **`360 Man-days (24 tuần)`** và tốc độ ra thị trường của 4 mốc phát hành, CTO đối chiếu từng đề xuất mở rộng với tiêu chí *Giá trị Thực địa / Chi phí Bảo trì Dài hạn*.
- **Quyết định & Lý do — Khóa cứng 05 Ranh giới CẤM Đưa vào Phạm vi `v4.0` (`Strict Scope Guardrails`):**
  1. **CẤM xây dựng ứng dụng Native iOS / Android hoặc macOS Agent riêng biệt trong giai đoạn v4.0:** Kỹ sư và quản lý đi hiện trường dùng iPad/Tablet/Smartphone đã có thể điều khiển mượt mà qua **`WebPortal HTML5 Responsive / CMS Slide-Over Viewer`** mà không tốn thêm `80–100 Man-days` duy trì hai kho ứng dụng Apple App Store / Google Play.
  2. **CẤM triển khai giao thức đục lỗ `UDP P2P STUN/ICE Hole-Punching` phức tạp:** Mạng 4G công nghiệp tại Việt Nam phần lớn dùng Symmetric CGNAT làm tỷ lệ đục lỗ UDP thất bại cao và gây phức tạp khổng lồ cho bộ đệm chống mất gói. Tổ hợp **`Direct LAN TLS P2P` + `Outbound TLS 443 Zero-Copy Relay`** (độ trễ chuyển tiếp tại máy chủ `< 1.5 ms`, tổng độ trễ nội địa `< 25 ms`) đã giải quyết gọn gàng `100%` bài toán mạng với độ tin cậy cao nhất.
  3. **CẤM nhúng bộ giải mã/chuyển mã đa luồng `RTSP / ONVIF Video Transcoder` vào bên trong `ZcuAgent`:** Việc bắt trạm biên ZCU/RV1126B giải mã thêm luồng RTSP cho kỹ thuật viên xem từ xa sẽ tranh chấp tài nguyên VPU/CPU trực tiếp với phần mềm nhận diện biển số `iPGS` / khuôn mặt `iLocker`. Cơ chế **`Channel 7 1-Click TCP Port Tunnel`** mở thẳng giao diện Web gốc của Camera (`Dahua`, `Hikvision`, `Milesight`, `Tiandy`) ngay trên trình duyệt máy kỹ thuật viên vừa nhẹ `0% CPU` giải mã cho ZCU vừa giữ nguyên `100%` tính năng vẽ vùng `Polygon` gốc của hãng camera.
  4. **CẤM chia nhỏ `RelayServer` thành kiến trúc Microservices / Kubernetes / Kafka phân tán phức tạp:** Một tiến trình `.NET LTS` phi trạng thái duy nhất dùng `System.IO.Pipelines` kết hợp SQLite WAL (cho bản On-Premise vừa và nhỏ) hoặc PostgreSQL đơn cụm (cho bản Cloud Enterprise) đã đủ sức chịu tải `≥ 2,000` thiết bị biên kết nối chờ và `200+` phiên truyền hình đồng thời, giúp khách hàng cài đặt On-Premise chỉ bằng 1 câu lệnh Docker Compose trong `5 phút`.
  5. **CẤM tự sáng tác thuật toán mật mã hoặc cơ chế bắt tay khóa riêng (`No Roll-Your-Own-Crypto`):** Toàn bộ hệ thống bắt buộc dùng các thư viện mật mã chuẩn quốc tế đã qua kiểm định trong `.NET LTS` / hệ điều hành (`TLS 1.3`, `Ed25519`, `HMAC-SHA256`, `AES-256-GCM`, `Argon2id`, `DPAPI` / `LibSecret`).
- **Hệ quả & Điều kiện bắt buộc:** Bất kỳ Pull Request hay đề xuất tính năng nào vi phạm 5 ranh giới cấm trên trong suốt `12 Sprints` sẽ bị `Tech Lead (L3)` hoặc `Engineering Manager (L2)` từ chối ngay lập tức tại vòng thiết kế/review mà không cần họp kéo dài.
- **Người thực thi & Điểm kiểm soát:** Giám sát xuyên suốt bởi `Engineering Manager (L2)` và `Tech Lead (L3)` tại toàn bộ các đợt Sprint Planning (`S1` → `S12`).

> **KÝ DUYỆT KIẾN TRÚC BỞI GIÁM ĐỐC CÔNG NGHỆ (`CTO — L1 EXECUTIVE`):** Toàn bộ bản thiết kế `02_Architecture_And_UIUX_Blueprint_v4.0.md` cùng 08 Quyết định Kiến trúc Chiến lược (`ADR-01` → `ADR-08`) được **PHÊ DUYỆT & KHÓA CHUẨN (`APPROVED & BASELINED — 2026-12-04`)** làm căn cứ kỹ thuật pháp lý duy nhất cho Kế hoạch Thực thi Tổng thể `03_Master_Execution_Roadmap_v4.0.md`.
