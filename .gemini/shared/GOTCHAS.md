# GOTCHAS.md — Ràng buộc ngầm & Lỗi đã gặp

> **Mục đích:** Ghi lại các lỗi "ngầm" — không có trong docs chính thức, nhưng thực tế đã gặp và mất thời gian debug. Học từ pattern `PLUGIN_SCHEMA_NOTES.md` của affaan-m/ecc.
>
> **Quy tắc:** Agent fix xong 1 lỗi ngầm (không có trong GEMINI.md hay README) PHẢI thêm 1 entry vào file này trước khi đánh dấu task hoàn thành.
>
> **Đọc file này khi:** bắt đầu session mới, hoặc gặp lỗi lạ chưa rõ nguyên nhân — tra ở đây trước khi debug từ đầu.

---

## Mục lục nhanh

| # | Vấn đề | Ngày |
|---|--------|------|
| G001 | `scripts/md_to_docx_kztek.py` — thiếu `python-docx`/`Pillow`; PDF không cần trên cloud/sandbox | 2026-07-12 |
| G002 | Tràn và phình RAM (200MB lên >600MB) trên Linux ARM64 do ép DOTNET_GCgen0size=64MB và glibc malloc arena fragmentation | 2026-10-28 |
| G003 | Rò rỉ DRM DMABUFs và treo đơ VPU khi mở/đóng camera liên tục trên Rockchip RV1126 | 2026-10-28 |
| G004 | Triệt tiêu viền lưới tam giác (seam artifact) và sai lệch sắc độ khi dựng hình 3D glTF trong Avalonia Skia | 2026-10-28 |
| G005 | Treo đơ TCP/SFTP và lỗi WinError 10054 khi deploy file lớn từ Windows Wi-Fi sang board RV1126 do PMTUD Black Hole | 2026-10-29 |
| G006 | Publish Linux ARM64 cho Kiosk nhúng (RV1126B) thiếu .NET runtime hệ thống bắt buộc dùng `--self-contained true` | 2026-10-31 |
| G007 | Avalonia DRM/KMS direct rendering trên RV1126B: `/dev/fb0` là dummy buffer màu đen, chụp màn hình thật bắt buộc dùng ffmpeg `kmsgrab` | 2026-10-31 |
| G008 | NumericUpDown bị xén bo góc (anti-aliasing corner clipping) trong FluentTheme Avalonia do inner `#PART_TextBox` có viền & nền đục | 2026-10-31 |
| G009 | Triệt tiêu rác LOH 124MB/s và giật lag GC Gen 2 bằng Ping-Pong Double-Buffering zero-copy cùng malloc_trim(0) | 2026-10-31 |
| G010 | X11 XSync blocking round-trip trên motion events làm trễ chuột và nghẽn message queue; XFlush là đủ | 2026-10-31 |
| G011 | Avalonia WriteableBitmap dispose trên background thread khi đổi resolution gây crash Skia pipeline — bắt buộc hoãn dispose sang Dispatcher.UIThread | 2026-10-31 |
| G012 | Ad-hoc Header với Grid.ColumnSpan="3" trên Logo đè cột nút Back và cuộn mất Header khi lồng trong ScrollViewer | 2026-10-31 |
| G013 | Vòng lặp ghi video AVI/MJPEG cấp phát chuỗi ASCII và mảng byte heap liên tục gây giật gián đoạn — triệt tiêu bằng UTF-8 literals `u8` và `stackalloc` | 2026-10-31 |
| G014 | Socket TCP Nagle algorithm và buffer nhỏ trên Linux ZCU gây trễ 40ms và nghẽn burst frame JPEG — triệt tiêu bằng NoDelay = true và SendBufferSize = 256KB | 2026-10-31 |
| G015 | Tràn bộ đệm socket và crash bộ nhớ heap do sao chép clipboard văn bản quá lớn — triệt tiêu bằng chốt chặn MaxClipboardTextLength = 1MB | 2026-10-31 |
| G016 | Tối ưu hóa Remote Headless không màn hình vật lý và phiên RDP ảo xrdp bằng X11DisplayResolver và XSetScreenSaver anti-blanking | 2026-10-31 |
| G017 | Rác LOH (1.5–3MB/s) trên ZCU do EncodeFrameJpeg cấp phát mảng byte mỗi khung hình — triệt tiêu bằng Zero-Allocation Frame Streaming và Congestion Dropping | 2026-10-31 |
| G018 | Avalonia ListBox DoubleTapped event: `sender.DataContext` là null/window chứ không phải item model — bắt buộc trích xuất qua `e.Source` / `ListBoxItem` / `SelectedItem` | 2026-11-02 |
| G019 | Lỗi màn hình ảo `eDP-1` (`connected`) trên máy tính công nghiệp YANLING IBOX-205 (Intel Haswell-ULT i915) gây mất màn hình chính | 2026-11-03 |
| G020 | Lỗi lệch byte ABI 64-bit (`LP64`) trong `XShmSegmentInfo` làm `XShmAttach` luôn bị Xorg từ chối (`BadAccess`), gây sụt FPS | 2026-11-03 |
| G021 | Kẹt khoá dconf Kiosk (Super/Activities/Hot Corner không mở được sau khi bỏ tick) & GNOME Shell Extension không nhận diện | 2026-11-03 |
| G022 | Lỗi vỡ font / hỏi chấm (???) do PowerShell stdin heredoc giải mã chuỗi UTF-8 theo ANSI CP1252 | 2026-11-03 |
| G023 | Kiosk Deploy 2 tab bị đồng nhất do ResolveKioskScriptsDir ưu tiên Resources cũ, bash helper bị kẹt trong scope và Just Perfection lỗi 'primary is null' trên GNOME 42 | 2026-11-03 |
| G024 | Lỗi status 150 'No frameworks were found' khi deploy ZcuAgent framework-dependent do `libhostfxr.so` nằm trong app dir làm muxer bỏ qua `DOTNET_ROOT` | 2026-11-04 |
| G025 | Ngắt kết nối định kỳ 30s do thiếu làm mới heartbeat trên luồng nhận frame JPEG và thiếu cooperative yield giải phóng write lock | 2026-11-04 |
| G026 | Nghẽn CPU 100% trên Atom/Celeron và giật lag do Adaptive FPS chỉ nhìn writeMs, XSync chuột và rác WriteableBitmap 157 MB/s | 2026-11-04 |
| G027 | Bắt tay TLS tự ký thất bại (alert certificate unknown) do SslClientAuthenticationOptions không kế thừa callback constructor | 2026-11-04 |
| G028 | "Cài remote" xoá agent-tls.pfx làm đổi vân tay, CCU từ chối TLS do vân tay ghim cũ gây màn hình đen ngắt kết nối | 2026-11-04 |
| G029 | Lỗi regex Dashboard `([\d\.]+)` bỏ qua dấu phẩy thập phân locale `vi_VN` trong lệnh `top` và spike mẫu 1 khiến tính khống CPU lên 93%–99% | 2026-11-04 |
| G030 | Lỗi `DefaultShell` đường dẫn tương đối và `DefaultShellCommandOption` phá hỏng OpenSSH trên Windows | 2026-11-11 |
| G033 | Script `.ps1` có tiếng Việt PHẢI lưu UTF-8 có BOM | 2026-11-11 |
| G034 | Chứng chỉ TLS & log của WinAgent phải nằm ở `C:\ProgramData\KztekWinAgent\` | 2026-11-11 |
| G035 | `AcceptTcpClientAsync` blocking tuần tự chặn kết nối multi-client và vòng lặp capture riêng lẻ gây bùng nổ CPU máy đích khi nhiều CCU remote cùng lúc | 2026-11-11 |
| G036 | Khởi chạy GUI tương tác từ phiên OpenSSH Windows bị cô lập Session 0; bắt buộc dùng Task Scheduler với cờ /it | 2026-11-12 |
| G037 | ADMX Policy NoLockScreen bị Microsoft bỏ qua trên Windows 10 Home/Pro; bắt buộc kết hợp AutoAdminLogon + DisableLockWorkstation + Powercfg | 2026-11-12 |
| G038 | SSH.NET SftpClient trên Windows OpenSSH coi path bắt đầu bằng 'C:/' là relative path, gây ghép đôi đường dẫn (/C:/Users/.../C:/Users/...) | 2026-11-12 |
| G039 | `X509Certificate2.Export(Pfx)` trên Windows ném CryptographicException "Key not valid for use in specified state" nếu export lại từ instance đã import mà không có cờ Exportable | 2026-11-12 |
| G040 | Bỏ tích Autostart/Watchdog Kiosk Windows bị bỏ qua do gating `!string.IsNullOrWhiteSpace(AppExec)` khiến Edge tự bật liên tục qua IE11 redirect | 2026-11-13 |
| G041 | `WH_KEYBOARD_LL` chỉ chặn `VK_LWIN`/`VK_RWIN` không chặn phím đi kèm (`Win+R`) và phụ thuộc `IsFocused` làm Start Menu mở ở cả 2 máy | 2026-11-18 |
| G042 | `File.Create` ném `UnauthorizedAccessException` khi ghi đè file `Hidden`/`System` (`desktop.ini`) và `SftpClient.OperationTimeout` mặc định `-1` gây treo `0 B` | 2026-11-18 |
| G043 | UIPI chặn `SendInput` vào `consent.exe` (UAC) ngay cả khi `PromptOnSecureDesktop=0`; cần chạy `WinAgent` dạng Service `LocalSystem` + `SetThreadDesktop` | 2026-11-20 |
| G041 | SDDM lưu `XAUTHORITY` tại `/tmp/xauth_*` (+ bẫy DRM `HDMI-A-1` → Xorg `HDMI-1`) & LXQt (`pcmanfm-qt`/`lxqt-panel`) kẹt `1024x768` trên nền đen `1920x1080` khi headless | 2026-11-17 |
| G043 | `.NET 8` self-contained trên Debian 13 minimal (RV1126B) thiếu `libicu` gây crash `SIGABRT` khi chưa bật `InvariantGlobalization` | 2026-11-18 |
| G044 | Lệch ABI `drmModeFB2` trên `libdrm.so.2` (`2.124.0` `aarch64`) thiếu trường `uint Flags` ở offset `24` (sau `ulong Modifier`) | 2026-11-18 |
| G045 | Màn hình remote bị đen khi bật camera trên RV1126B do kiến trúc 2 DRM Planes (`Plane 74 NV12` `zpos=0` + `Plane 59 AR24` `alpha=0` `zpos=1`) và thiếu `DRM_CLIENT_CAP_ATOMIC` | 2026-11-18 |
| G046 | Lỗi SFTP `/home/root` không tồn tại khi SSH user `root` + treo `dpkg -i` với conffile (`/etc/default/ilocker`) nếu thiếu `DEBIAN_FRONTEND=noninteractive --force-confdef --force-confold` và chạy `sudo` khi `id -u == 0` | 2026-11-19 |
| G047 | Timeout bắt tay `SSH.NET 2026.0.0` (`mlkem768x25519-sha256`) + `OpenSSH_10.0p2 Debian 13` `PerSourcePenalties` qua cầu Wi-Fi↔Ethernet PMTUD black hole (`end0 mtu 1500`) | 2026-11-19 |
| G048 | Sụt FPS thảm hại (`1.2 fps`) khi bật camera trên ARM64 RV1126B do vòng lặp đọc từng pixel trực tiếp từ DMA-BUF `mmap` Uncached / Write-Combined — khắc phục bằng Cached Staging `Buffer.MemoryCopy` (NEON) + 1:1 Fast-Paths (`6.88–7.1 fps`) | 2026-11-19 |
| G049 | `LD_LIBRARY_PATH=/oem/usr/lib` trên RV1126B làm crash `libSkiaSharp.so` (`undefined symbol: FT_Set_Var_Design_Coordinates`), Avalonia DRM ghi đè in-place `Plane 59 AR24` (`95.74%` không đổi `FbId`), và Tier 1 Multi-Core + NEON + `libturbojpeg.so` 2-stage pipeline nâng Camera-On lên `14.03–14.43 FPS` (Home `27.79 FPS`) | 2026-11-19 |
| G050 | Lỗi rớt kết nối SFTP `10054 WSAECONNRESET` (`0 bytes`) khi upload `.deb` `141 MB` qua cầu Wi-Fi↔Ethernet PMTUD Black Hole (`end0 mtu 1500` quảng bá `TCP MSS = 1460`) & lỗi `10060 WSAETIMEDOUT` sau 19s khi `UninstallAsync` (`dpkg -P ilocker`) xoá `/opt/ilocker` lúc `ilocker-fb.service` đang mở camera/MPP/NPU gây hard-reset board | 2026-11-19 |
| G051 | Upload SFTP `4 KB` (`DefaultSftpBufferSize = 4096u`) phình CPU `sftp-server` lên `93.9%` (`207 MB` RSS, `~0.095 MB/s` / `~25 phút` cho `141.97 MiB`) trên ARM64 RV1126B — chuyển sang `ScpClient` (`64 KB` buffer + `TryClampLinuxMtuForLargeTransfer` `MTU=1400`) với fallback `SftpClient` (`32 KB` → `1 KB`) đạt `3.43 MB/s` (`41.382 s`, ~36× nhanh hơn) và `0` bloat `sftp-server` | 2026-11-19 |
| G052 | "Cài lại remote" / restart agent trên Lubuntu headless làm cửa sổ remote đen tới khi reboot: `pcmanfm-qt --desktop` + `lxqt-panel` do agent bật lại nằm trong cgroup `ipgs-remote-agent.service` nên bị systemd giết theo | 2026-11-26 |
| G053 | Linux `/proc/<pid>/comm` cắt tên tiến trình còn 15 ký tự (`TASK_COMM_LEN=16`) khiến `pkill -x lxqt-globalkeysd` / `pgrep -x lxqt-globalkeysd` (16 ký tự) luôn trượt 0 match | 2026-11-26 |
| G054 | Bật lại `lxqt-panel` / `lxqt-globalkeysd` / `pcmanfm-qt` từ SSH hoặc `ZcuAgent` thiếu `XDG_CONFIG_DIRS` / `XDG_DATA_DIRS` / `XDG_MENU_PREFIX=lxqt-` làm panel mất config Lubuntu và `mainmenu` báo thiếu `lxqt-applications.menu` | 2026-11-27 |
| G055 | Lệch EOL `w/lf` vs `w/crlf` giữa `scripts/` và `CcuUI/Resources/scripts/` trên Windows `core.autocrlf=true` khi `.gitattributes` chỉ khai báo 1 chiều | 2026-12-07 |

---

## G001 — `scripts/md_to_docx_kztek.py`: thiếu `python-docx`/`Pillow`; PDF là optional trên cloud/sandbox

**Ngày phát hiện:** 2026-07-12

**Môi trường:** Linux sandbox (claude.ai / cloud agent)

**Vấn đề ban đầu:**
Chạy `python scripts/md_to_docx_kztek.py <file.md>` báo `ModuleNotFoundError: No module named 'docx'` vì thiếu package `python-docx` và `Pillow`.

**Khắc phục (ĐÃ XÁC NHẬN HOẠT ĐỘNG):**
```bash
pip install python-docx Pillow
```
Sau khi cài, DOCX tạo thành công. Đây là fix dứt điểm cho lỗi ModuleNotFoundError.

**Về PDF export trên cloud/sandbox:**
LibreOffice đã cài tại `/usr/bin/soffice`, nhưng `soffice --headless --convert-to pdf` báo lỗi "source file could not be loaded" trong môi trường sandbox — đây là hiện tượng đã biết, KHÔNG cần debug thêm.

Theo chỉ đạo: **trên cloud/sandbox, PDF không cần thiết**. Dùng `--no-pdf` làm mặc định:
```bash
python scripts/md_to_docx_kztek.py <file.md> --no-pdf
```

PDF chỉ cần khi chạy trên máy local có LibreOffice GUI đầy đủ — không phải môi trường sandbox.

**Không cần làm lại:**
- Không cần điều tra tại sao soffice lỗi trên sandbox — không blocking, không cần fix
- Không cần thử `pip install docx2pdf` — phụ thuộc vào Word/LibreOffice GUI, không hoạt động trên Linux sandbox
- DOCX là artifact chính; PDF là optional và chỉ cần ở môi trường local

**Lần đầu gặp:** Bước 1.1-1.2 — WF-REFACTOR optimize-framework (2026-07-12)

---

## G002 — Tràn và phình RAM (200MB lên >600MB) trên Linux ARM64 do ép DOTNET_GCgen0size=64MB và glibc malloc arena fragmentation

**Ngày phát hiện:** 2026-10-28

**Môi trường:** Linux ARM64 Rockchip RV1126, .NET 8 / Avalonia 11, SkiaSharp

**Vấn đề ban đầu:**
App mới khởi động chiếm ~200MB RAM, nhưng sau vài thao tác chuyển màn, bật camera, mở dialog thì VmRSS phình liên tục lên 565MB - 608MB và không bao giờ giảm xuống.

**Nguyên nhân gốc rễ:**
1. Cấu hình trong `/etc/systemd/system/ilocker.service` đặt `DOTNET_GCgen0size=0x4000000` (ép Gen 0 = 64MB) và `DOTNET_GCLOHThreshold=0x400000` (4MB). Khiến đối tượng tạm không được GC dọn kịp ở Gen 0, bị dồn sang Gen 1 và Gen 2. Vì bo mạch có 2GB RAM nên Gen 2 hầu như không bao giờ kích hoạt thu gom toàn phần (Managed Heap tăng từ 10MB lên 165MB).
2. Linux `glibc malloc` khi giải phóng bộ nhớ unmanaged của SkiaSharp (`libSkiaSharp.so`), FreeType, Wayland DRM buffers mặc định giữ lại các trang nhớ trong thread arena free-lists mà KHÔNG trả về cho Linux kernel nếu không gọi `malloc_trim(0)`. Dẫn đến `VmData` tăng lên 757MB và `RssAnon` chiếm hơn 400MB.

**Khắc phục (ĐÃ XÁC NHẬN HOẠT ĐỘNG):**
1. Loại bỏ `DOTNET_GCgen0size` và `DOTNET_GCLOHThreshold` khỏi service file. Bổ sung `DOTNET_GCConserveMemory=5` để runtime .NET chủ động trả uncommitted memory cho OS.
2. Thêm P/Invoke `[DllImport("libc", EntryPoint = "malloc_trim")] private static extern int MallocTrim(nuint pad);` trong `AppMemoryLogger.TrimProcessMemory()`.
3. Kích hoạt `TrimProcessMemory()` tự động (ThreadPool) khi chuyển màn hình, khi Kiosk vào Standby hoặc khi đóng Dialog:
   - Xả cache Skia: `SkiaSharp.SKGraphics.PurgeResourceCache();`
   - Nén LOH và thu gom Gen 2: `GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);`
   - Gọi `MallocTrim(0);` để ép glibc giải phóng unmanaged heap về kernel.
4. Kết quả: VmRSS giảm và duy trì ổn định tuyệt đối ở mức **~215MB - 232MB** sau mọi thao tác giao diện và camera.

**Lần đầu gặp:** WF-BUGFIX / Khắc phục phình RAM trên Linux Rockchip RV1126 (2026-10-28)

---

## G003 — Rò rỉ DRM DMABUFs và treo đơ VPU khi mở/đóng camera liên tục trên Rockchip RV1126

**Ngày phát hiện:** 2026-10-28

**Môi trường:** Linux ARM64 Rockchip RV1126, `librockchip_mpp.so`, VPU/RKVDEC, Avalonia 11

**Vấn đề:**
Khi mở và đóng camera nhiều lần (hoặc người dùng vào/ra liên tục giữa màn hình nhận diện khuôn mặt và màn hình chính), ứng dụng bị treo đơ hoàn toàn. RAM DRM phình thêm ~67MB sau mỗi lần mở/đóng, số lượng file descriptor `/dmabuf:` tăng từ 40 lên hơn 100+.

**Nguyên nhân gốc rễ:**
1. **Thiếu `mpi->reset(ctx)` trước khi `mpp_destroy(ctx)`:** Trong `MppCameraSource.Stop()`, khi ngắt luồng RTSP, decoder phần cứng vẫn đang giữ các khung hình dở dang trong hàng đợi của worker thread `try_proc_dec_task` (`ref_count 3`). Gọi `mpp_buffer_group_put()` khi `ref_count > 0` sẽ bị driver từ chối deallocate (`deinit with X bytes not released`), làm mồ côi toàn bộ các buffer DMABUF trong kernel DRM memory. Sau nhiều lần, kernel cạn kiệt bộ nhớ CMA (Contiguous Memory Allocator) dẫn đến ioctl VPU bị block vĩnh viễn.
2. **Xung đột vòng đời bất đồng bộ (`Task.Run` không đồng bộ tĩnh):** Trong `FaceIdentityViewModel`, việc đóng camera được đẩy ra `Task.Run` nền dùng instance lock (`new()`). Khi người dùng mở lại camera ngay lập tức, phiên mới khởi động `mpp_create`/`mpp_init` chạy song song với lệnh `mpp_destroy` của phiên cũ trên cùng thiết bị phần cứng `/dev/mpp_service`, gây tranh chấp driver và deadlock luồng.
3. **Kích thước buffer trong `HandleInfoChange`:** RV1126 VPU yêu cầu kích thước buffer `4177920` bytes cho stream 1080p (do `mpp_frame_get_buf_size` trả về). Nếu tự ý tính lại theo kích thước nhỏ hơn (`3133440`), MPP sẽ báo lỗi `mpp_buffer_create required size 4177920 reach group size limit 3133440`, toàn bộ gói tin bị lỗi `-1012` (`MPP_ERR_BUFFER_FULL`) và crash `mpp_mem_pool`.

**Khắc phục (ĐÃ XÁC NHẬN HOẠT ĐỘNG):**
1. Chuẩn hóa chuỗi teardown MPP:
   - Bước 1: Gọi `mpi->reset(ctx)` để hủy toàn bộ khung hình/gói tin dở dang, reset pipeline VPU, hạ buffer `ref_count` về 0.
   - Bước 2: Gọi `mpp_destroy(ctx)` để dừng an toàn worker thread `try_proc_dec_task`.
   - Bước 3: Gọi `mpp_buffer_group_put(group)` sau khi context đã destroy hoàn tất để giải phóng sạch toàn bộ DMABUF descriptors.
2. Đồng bộ hóa tĩnh toàn hệ thống:
   - Dùng `static readonly object s_cameraLifecycleLock` trong `FaceIdentityViewModel` và `s_mppLifecycleGate` trong `MppCameraSource`.
   - Đảm bảo phiên mới luôn đợi phiên cũ giải phóng xong phần cứng mới bắt đầu; nếu phiên mới đã bị hủy (`_isDisposed == true`) thì thoát ngay.
3. Giữ đúng kích thước `bufSize = (UIntPtr)mpp_frame_get_buf_size(frame)` và cấp 16 buffers cho buffer group.
4. Giới hạn `MALLOC_ARENA_MAX=2` qua `mallopt` và systemd service file để triệt tiêu phình unmanaged heap glibc.
5. Kết quả: VmRSS ổn định ở mức **226MB - 239MB**, DMABUFs giữ nguyên **42 descriptors**, mở/đóng camera liên tục hoàn toàn mượt mà, không còn hiện tượng treo đơ.

**Lần đầu gặp:** WF-BUGFIX / Khắc phục rò rỉ DMABUF & treo đơ camera RV1126 (2026-10-28)

---

## G004 — Triệt tiêu viền lưới tam giác (seam artifact) và sai lệch sắc độ khi dựng hình 3D glTF trong Avalonia Skia

**Ngày phát hiện:** 2026-10-28
**Môi trường:** Avalonia UI 11.x, Skia Backend, Windows / Linux
**Vấn đề:** 
1. Khi vẽ các tam giác liền kề của mô hình 3D glTF (`car.glb`) lên `DrawingContext`, xuất hiện các đường sọc lưới tam giác (wireframe seams) màu trắng/xám mờ giữa các tam giác trên nắp capo, nóc xe và cánh cửa.
2. Các mặt phẳng (hood, roof, doors) bị hiện tượng vát đa giác (faceted/origami look) với các sắc độ xám lốm đốm khác nhau thay vì là một mặt phẳng đồng màu, bóng bẩy.
3. Khi xoay con `Canvas` con kích thước dài L, rộng W một góc 90 độ bên trong `Canvas` cha, hình con bị trượt lệch tâm `(L - W)/2`.

**Nguyên nhân:** 
1. **Skia Antialiasing Seam:** Khi Skia vẽ 2 tam giác kề nhau có cùng cạnh chung, cơ chế antialiasing chỉ phủ nửa độ mờ (sub-pixel coverage) ở rìa cạnh của mỗi tam giác. Do đó nền phía dưới bị lọt qua khe giữa 2 tam giác tạo thành đường viền mờ (seams).
2. **glTF Vertex Normal Variations:** File glTF dùng `KHR_mesh_quantization` hoặc vertex normals có góc lệch nhẹ giữa các đỉnh liền kề của cùng một mặt phẳng. Khi tính diffuse lighting và specular dot product cho từng tam giác, mỗi tam giác nhận một brush/màu khác nhau.
3. **Canvas Transform Origin:** `Canvas` không tự động căn giữa control con. Khi con kích thước `L x W` đặt ở `(0, 0)` và xoay 90 độ quanh tâm `(0.5, 0.5)`, tâm của nó không trùng với tâm của vùng chứa `W x L`.

**Cách xử lý:** 
1. **Bù viền Stroke cùng màu:** Khi gọi `ctx.DrawGeometry(curBrush, pen, curGeom)`, truyền `var pen = new Pen(curBrush, 0.6)`. Nét vẽ mảnh 0.6px cùng màu sẽ hàn gắn hoàn hảo khe hở antialiasing giữa các tam giác, triệt tiêu 100% sọc lưới.
2. **Canonical Normal Snapping:** Quantize pháp tuyến của các tam giác về các hướng trực giao chuẩn (Top: $Z > 0.35 \to (0,0,1)$, Bottom: $Z < -0.35$, Sides: $X \gtrless 0.35$, Front/Rear: $Y \gtrless 0.35$). Nhờ đó toàn bộ các tam giác trên cùng một mặt phẳng đều nhận cùng 1 brush và Skia gom lại thành 1 polygon đồng nhất.
3. **Căn tâm hình học khi xoay:** Đặt tọa độ con tại `Canvas.SetLeft(cv, (W - L) / 2.0)` và `Canvas.SetTop(cv, (L - W) / 2.0)` trước khi gán `RenderTransform = RotateTransform(90)`, đảm bảo tâm xoay trùng khít tâm vùng chứa.

**Lần đầu gặp:** WF-FEATURE / Tinh chỉnh tích hợp bộ mô hình 3D glTF & giao diện bản đồ 2D/3D iPGS v4 (2026-10-28)

---

## G005 — Treo đơ TCP/SFTP và lỗi WinError 10054 khi deploy file lớn từ Windows Wi-Fi sang board RV1126 do PMTUD Black Hole

**Ngày phát hiện:** 2026-10-29
**Môi trường:** Host Windows 11 (Wi-Fi, 192.168.21.74), Target board Rockchip RV1126 Linux Ubuntu (Ethernet eth0, 192.168.21.106)
**Vấn đề:** 
1. Khi chạy script deploy (`deploy_fast_tar.py`, `deploy_pipe.py`, SFTP put, hoặc curl qua HTTP thông thường) để chuyển file lớn (>30KB đến 36MB) từ Windows sang board, kết nối luôn bị ngắt sau đúng 32KB hoặc sau ~20s với lỗi:
   `Socket exception: An existing connection was forcibly closed by the remote host (10054)` / `ConnectionResetError: [WinError 10054]`.
2. Trong khi đó, các lệnh SSH ngắn, query nhỏ, ping ngắn đều hoạt động bình thường 100%.

**Nguyên nhân:** 
1. **PMTUD (Path MTU Discovery) Black Hole:** Windows Wi-Fi và board Ethernet đều để MTU mặc định 1500. Tuy nhiên router/AP Wi-Fi văn phòng chỉ cho phép gói tin qua cầu nối Wi-Fi ↔ Ethernet với kích thước tối đa 1466 bytes (ping với payload >1438 byte có cờ Don't Fragment DF đều bị drop và báo *Destination host unreachable*).
2. **ICMP bị chặn bởi Windows Firewall:** Khi router drop gói tin TCP 1500 byte, nó gửi ICMP Fragmentation Needed về Windows. Nhưng Windows Wi-Fi profile đang ở chế độ `Public`, firewall âm thầm drop gói ICMP này. Windows không hề biết gói tin bị quá khổ nên liên tục gửi lại gói 1500 byte cho đến khi TCP timeout hoặc reset kết nối.

**Cách xử lý:** 
1. **Hạ MTU trên board eth0 xuống 1400:** Chạy `ip link set dev eth0 mtu 1400`. Khi bắt tay TCP SYN/SYN-ACK, Linux board chủ động quảng bá TCP MSS = 1360. Windows sẽ tự động đóng gói TCP payload tối đa 1360 byte (tổng gói IP = 1400 byte), hoàn toàn nằm dưới ngưỡng 1466 byte của AP Wi-Fi.
2. **Deploy bằng HTTP server nội bộ (port 8090):** Sử dụng `scripts/deploy_http_fast.py` (chạy `ThreadingHTTPServer` phục vụ file `dist/update.tar.gz` trên port 8090 đã thông suốt), board chạy `curl` tải về với tốc độ đường truyền LAN tối đa (~9 MB/s), gói 36MB tải xong trong 3.8 giây và tự động giải nén vào `/opt/ilocker/`.

**Lần đầu gặp:** WF-FEATURE / Deploy tính năng Cấu hình phân vùng lưu trữ & Thống kê sức chứa lên board RV1126 (2026-10-29)

---

## G006 — Publish Linux ARM64 cho Kiosk nhúng (RV1126B) thiếu .NET runtime hệ thống bắt buộc dùng `--self-contained true`

**Ngày phát hiện:** 2026-10-31
**Môi trường:** Rockchip RV1126B Linux Ubuntu Minimal (Kernel 4.19, ARM64), .NET 8 / Avalonia 11
**Vấn đề:** 
Khi chạy `dotnet publish -c Release -r linux-arm64 --self-contained false` và deploy lên board, systemd service `ilocker-fb.service` crash liên tục với `status=150/n/a` và log:
`You must install or update .NET to run this application. Framework: 'Microsoft.NETCore.App', version '8.0.0' ... No frameworks were found.`

**Nguyên nhân:** 
Board RV1126B là hệ thống nhúng rút gọn (Minimal rootfs) không có gói runtime .NET 8 cài đặt sẵn tại `/usr/share/dotnet` hoặc path toàn cục. Khi publish với `--self-contained false`, file `ILocker.App.runtimeconfig.json` chỉ chứa `"framework": {"name": "Microsoft.NETCore.App", "version": "8.0.0"}` và thiếu danh sách `"includedFrameworks"`, khiến corehost từ chối khởi chạy binary cục bộ.

**Cách xử lý:** 
Luôn luôn publish ứng dụng Kiosk với tham số `--self-contained true`:
```bash
dotnet publish src/ilocker-avalonia/ILocker.App/ILocker.App.csproj -c Release -r linux-arm64 --self-contained true -o dist/publish-arm64
```
Khi đó `ILocker.App.runtimeconfig.json` sinh ra `"includedFrameworks": [{"name": "Microsoft.NETCore.App"}]` và corehost trỏ thẳng tới các assembly trong cùng thư mục `/opt/ilocker/`.

**Lần đầu gặp:** WF-REFACTOR / Kiểm tra Full UI 3 vòng & Chuẩn hóa giao diện Kiosk RV1126B (2026-10-31)

---

## G007 — Avalonia DRM/KMS direct rendering trên RV1126B: `/dev/fb0` là dummy buffer màu đen, chụp màn hình thật bắt buộc dùng ffmpeg `kmsgrab`

**Ngày phát hiện:** 2026-10-31
**Môi trường:** Rockchip RV1126B Linux Ubuntu, DRM/KMS `/dev/dri/card0`, service `ilocker-fb.service`
**Vấn đề:** 
Khi dùng lệnh đọc framebuffer truyền thống `cat /dev/fb0 > screen.raw` hoặc `fbgrab` để chụp ảnh màn hình đang chạy trên board, ảnh thu được là một màu đen hoàn toàn (toàn byte `0x00`), mặc dù màn hình Kiosk thật vẫn đang hiển thị bình thường.

**Nguyên nhân:** 
Ứng dụng Avalonia Linux chạy trực tiếp thông qua backend Linux DRM/KMS (Direct Rendering Manager / Kernel Mode Setting) kết xuất thẳng vào DRM plane (`/dev/dri/card0`) thông qua EGL/GBM hoặc dumb buffer. Linux kernel Rockchip DRM driver không đồng bộ nội dung DRM plane ngược lại con trỏ legacy framebuffer `/dev/fb0`.

**Cách xử lý:** 
Dùng `ffmpeg` với input format `kmsgrab` để chụp trực tiếp từ DRM card device:
```bash
ffmpeg -y -device /dev/dri/card0 -f kmsgrab -i - -frames:v 1 -vf "hwdownload,format=bgr0" /tmp/board_screen.png
```
Lệnh này chụp chuẩn xác 100% từng pixel hiện hành trên màn hình kiosk 800×1280.

**Lần đầu gặp:** WF-REFACTOR / Kiểm tra Full UI 3 vòng & Chuẩn hóa giao diện Kiosk RV1126B (2026-10-31)

---

## G008 — NumericUpDown bị xén bo góc (anti-aliasing corner clipping) trong FluentTheme Avalonia do inner `#PART_TextBox` có viền & nền đục

**Ngày phát hiện:** 2026-10-31
**Môi trường:** Avalonia UI 11.2, FluentTheme, Linux DRM & Windows Desktop
**Vấn đề:** 
Các control `NumericUpDown` và bộ stepper `Border.kz-stepper` khi đặt góc bo tròn `CornerRadius="8"` đến `CornerRadius="12"` thường bị hiện tượng 4 góc bị xén răng cưa hoặc mất hẳn nét viền ngoài (border stroke), nhìn như góc vuông cắt cụt viền cong.

**Nguyên nhân:** 
1. Trong FluentTheme, `NumericUpDown` bọc một `TextBox#PART_TextBox` và `ButtonSpinner#PART_Spinner`. Mặc định template con của `TextBox` có một `Border` bên trong với `Background` và `BorderThickness="1"`. Khi render góc nhọn của inner TextBox, nó vẽ đè lên stroke cong của outer border.
2. Nét viền nhạt `#CBD5E1` (Slate-200 / 300) kết hợp với màn hình Kiosk độ phân giải thấp/mật độ điểm ảnh thường (non-HiDPI) khiến anti-aliasing làm mờ viền góc cong dưới 0.5 opacity.
3. Thuộc tính `ClipToBounds="False"` trên `Border.kz-stepper` khiến các nút `RepeatButton` bên trong tràn nét vẽ ra ngoài viền.

**Cách xử lý:** 
1. Trong `CommonStyles.axaml`, cấu hình style cho `NumericUpDown`:
   - Đặt `ClipToBounds="True"`, `BorderBrush="#94A3B8"` (Slate-400), `BorderThickness="1.5"`.
   - Ghi đè template con `#PART_TextBox`: `BorderThickness="0"`, `Background="Transparent"`, `Padding="4,0"`.
   - Ghi đè `#PART_Spinner`: `BorderThickness="0"`, `Background="Transparent"`.
2. Trong `App.axaml`, cấu hình `Border.kz-stepper`:
   - Đặt `ClipToBounds="True"`, `BorderThickness="1.5"`, `BorderBrush="#94A3B8"`.
   - Gán `BorderBrush="Transparent"` và `BorderThickness="0"` cho `ContentPresenter` con của dec/inc buttons để không bao giờ vẽ đè lên góc bo.
3. Kết quả: Viền stepper và Numeric sắc nét hoàn hảo tại mọi góc cong, không còn hiện tượng xén cạnh trên cả màn hình desktop lẫn thiết bị ARM64.

**Lần đầu gặp:** WF-REFACTOR / Kiểm tra Full UI 3 vòng & Chuẩn hóa giao diện Kiosk RV1126B (2026-10-31)

---

## G009 — Triệt tiêu rác LOH 124MB/s và giật lag GC Gen 2 bằng Ping-Pong Double-Buffering zero-copy cùng malloc_trim(0)

**Ngày phát hiện:** 2026-10-31
**Môi trường:** .NET 8 / Avalonia 11.2 - 12 / Linux & Windows / SkiaSharp

**Vấn đề ban đầu:**
Khi nhận luồng màn hình remote độ phân giải Full HD (1920×1080) ở tốc độ 15 FPS, ứng dụng CCU ngốn RAM và bị khựng đơ giao diện định kỳ 2–3 giây một lần. Phân tích bộ nhớ cho thấy có tới 124.4 MB/s rác heap sinh ra liên tục. Bên phía ZCU Agent (Linux), bộ nhớ unmanaged của tiến trình phình dần từ 50MB lên hàng trăm MB mặc dù đã gọi `Dispose()` cho các `SKBitmap`.

**Nguyên nhân gốc rễ:**
1. Trong .NET CLR, mọi mảng byte có kích thước ≥ 85,000 bytes tự động được cấp phát thẳng vào Large Object Heap (LOH). Frame 1080p BGRA chiếm `1920 × 1080 × 4 = 8,294,400 bytes` (~8.3 MB). Việc tạo mảng trung gian `byte[] pixData = new byte[...]` và khởi tạo `new WriteableBitmap(...)` ở mỗi khung hình khiến LOH bị nạp 124.4 MB rác mỗi giây. LOH chỉ được dọn bởi Garbage Collection Gen 2 (Full GC) — tiến trình "Stop-the-world" này khóa đứng toàn bộ các luồng ứng dụng và UI trong vài chục đến hàng trăm mili-giây gây giật cục nghiêm trọng.
2. Phía Linux ZcuAgent: SkiaSharp cấp phát unmanaged bitmap buffer thông qua `malloc` của thư viện glibc. Khi giải phóng `SKBitmap`, glibc giữ lại các trang nhớ trong thread arenas free-list để tối ưu cho các lần cấp phát sau của cùng thread, dẫn đến VmRSS và VmData hiển thị trên hệ điều hành không bao giờ giảm, gây hiểu nhầm hoặc cạn kiệt RAM trên thiết bị nhúng có RAM hạn chế.

**Khắc phục (ĐÃ XÁC NHẬN HOẠT ĐỘNG):**
1. **Ping-Pong Double-Buffering phía UI:**
   - Khởi tạo 2 đối tượng `WriteableBitmap` (`_frontBuffer` và `_backBuffer`) dùng cố định xuyên suốt vòng đời session.
   - Khóa và lấy con trỏ unmanaged framebuffer: `using var fb = _backBuffer.Lock(); unsafe { byte* dst = (byte*)fb.Address; ... }`.
   - Sử dụng `Buffer.MemoryCopy` trực tiếp từ con trỏ pixel của SkiaSharp `(byte*)toRender.GetPixels().ToPointer()` sang con trỏ `dst`, triệt tiêu hoàn toàn mảng byte trung gian và không tạo `new WriteableBitmap` mỗi frame.
   - Hoán đổi con trỏ buffer `(_frontBuffer, _backBuffer) = (_backBuffer, _frontBuffer)` và thông báo Avalonia binding vẽ `_frontBuffer`.
   - Kết quả: LOH allocation giảm từ **124.4 MB/s về 0 MB/s**, hiện tượng giật lag GC biến mất 100%.
2. **Tái sử dụng SKBitmap & malloc_trim phía Agent:**
   - Duy trì đối tượng `SKBitmap _reusableBitmap` trong `JpegEncoder`, chỉ tái cấp phát khi kích thước màn hình thay đổi.
   - Thêm P/Invoke `[DllImport("libc", EntryPoint = "malloc_trim")] private static extern int MallocTrim(nuint pad);`.
   - Kích hoạt `MallocTrim(0)` định kỳ mỗi 60 giây và khi đóng session để ép glibc giải phóng unmanaged heap thừa về Linux kernel.

**Lần đầu gặp:** WF-REFACTOR / Thực thi toàn bộ cải tiến Remote Control Tool (2026-10-31)

---

## G010 — X11 XSync blocking round-trip trên motion events làm trễ chuột và nghẽn message queue; XFlush là đủ

**Ngày phát hiện:** 2026-10-31
**Môi trường:** Linux X11, XTest extension, .NET 8 C# interop

**Vấn đề:**
Khi rê chuột nhanh hoặc liên tục, con trỏ chuột trên màn hình ZCU bị giật cục và trễ đáng kể so với thao tác thực tế tại CCU. Thậm chí có lúc làm nghẽn luôn việc đọc gói tin nhịp tim (PONG) khiến session bị ngắt kết nối oan.

**Nguyên nhân:**
Lệnh `X11.XSync(display, false)` gửi yêu cầu đồng bộ tới X server và chặn (block) luồng hiện tại để chờ phản hồi round-trip, tiêu tốn từ 100 đến 500 micro-giây mỗi lần gọi. Các sự kiện di chuyển chuột (`XTestFakeMotionEvent`) là dạng one-way và không có dữ liệu trả về từ X server. Việc ép `XSync` 60 lần/giây khi di chuột tạo ra 60 blocking round-trips không cần thiết, làm đóng băng worker thread xử lý input.

**Cách xử lý:**
1. Trong `MouseInjector.Initialize()`, gọi `XSync` một lần duy nhất để kiểm tra quyền truy cập XTest.
2. Trong hàm `Move(int x, int y)`, chỉ gọi `XTestFakeMotionEvent` kết hợp `X11.XFlush(display)`. `XFlush` lập tức đẩy toàn bộ dữ liệu từ buffer của Xlib sang Unix socket/TCP socket của X server mà không chặn luồng chờ phản hồi.
3. Kết quả: Độ trễ di chuột giảm từ ~0.5ms về dưới 0.01ms, triệt tiêu hoàn toàn nghẽn luồng và loại bỏ hiện tượng rớt session.

**Lần đầu gặp:** WF-REFACTOR / Thực thi cải tiến tầng 2 Remote Control Tool (2026-10-31)

---

## G011 — Avalonia WriteableBitmap dispose trên background thread khi đổi resolution gây crash Skia pipeline — bắt buộc hoãn dispose sang Dispatcher.UIThread

**Ngày phát hiện:** 2026-10-31
**Môi trường:** Avalonia UI 11/12, SkiaSharp rendering backend, Windows & Linux

**Vấn đề:**
Khi máy tính ZCU xoay màn hình hoặc thay đổi độ phân giải (RandR resize event), ứng dụng CCU thỉnh thoảng bị văng đột ngột (crash) với `ObjectDisposedException` hoặc access violation trong thư viện native `libSkiaSharp`.

**Nguyên nhân:**
Luồng nhận dữ liệu TCP (background thread) trong `RemoteScreenViewModel.OnFrameReceived` phát hiện kích thước mới (`_bufferW != w || _bufferH != h`) và lập tức gọi `_frontBuffer?.Dispose()`. Tuy nhiên, tại thời điểm đó, luồng render của Avalonia UI vẫn đang giữ tham chiếu `CurrentFrame = _frontBuffer` và đang tiến hành vẽ khung hình lên màn hình. Việc giải phóng native buffer của `WriteableBitmap` trong khi render thread đang đọc bộ nhớ gây ra lỗi xung đột bộ nhớ và crash tiến trình.

**Cách xử lý:**
1. Khi phát hiện kích thước thay đổi, không gọi `.Dispose()` ngay lập tức.
2. Lưu lại các tham chiếu buffer cũ: `WriteableBitmap? oldFront = _frontBuffer; WriteableBitmap? oldBack = _backBuffer;`
3. Cấp phát buffer mới, hoán đổi và đẩy việc giải phóng buffer cũ sang luồng giao diện:
   ```csharp
   Avalonia.Threading.Dispatcher.UIThread.Post(() =>
   {
       CurrentFrame = displayBitmap;
       oldFront?.Dispose();
       oldBack?.Dispose();
   });
   ```
4. Đảm bảo UI thread đã chuyển hoàn toàn quyền vẽ sang bitmap mới trước khi bitmap cũ bị hủy.

**Lần đầu gặp:** WF-REFACTOR / Thực thi cải tiến tầng 2 Remote Control Tool (2026-10-31)

---


## G012 — Ad-hoc Header với Grid.ColumnSpan="3" trên Logo đè cột nút Back và cuộn mất Header khi lồng trong ScrollViewer

**Ngày phát hiện:** 2026-10-31
**Môi trường:** Avalonia UI 11.2, Linux Minimal (RV1126B DRM 800×1280) & Windows
**Vấn đề:**
1. Trên một số màn hình quản trị (`AboutView`, `PasswordConfigView`, `RecognizeConfigView`), phần header được viết inline dạng `<Grid ColumnDefinitions="Auto,*,Auto">`, trong đó logo KZTEK đặt `Grid.Column="0" Grid.ColumnSpan="3"` để căn giữa màn hình. Khi độ phân giải, lề mép (margin) hoặc font size thay đổi, logo hình ảnh bị vẽ đè lên nút Back ở Column 0, làm nút Back khó bấm hoặc bị che khuất một phần.
2. Tại `PasswordConfigView`, toàn bộ Header bị đặt bên trong `ScrollViewer`, dẫn đến khi người dùng chạm cuộn xuống nhập liệu bàn phím ảo, thanh Header và nút Back bị cuộn trôi mất khỏi tầm mắt.

**Nguyên nhân:**
Không sử dụng Control dùng chung chuẩn (`LockerHeader.axaml`) và không phân tách Layout Grid dạng `RowDefinitions="Auto,*"` cố định Header ở Row 0 và nội dung cuộn ở Row 1.

**Cách xử lý:**
1. Luôn sử dụng `<ctrl:LockerHeader />` cho tất cả màn hình Admin/Cài đặt:
   - Cột 0: Nút Back chuẩn 72×72px cam (#F05922) bo góc 18px.
   - Cột 1: Title (26px Bold) và Subtitle (15px Muted) căn giữa độc lập.
   - Cột 2: Logo KZTEK hoặc nút hành động bên phải.
2. Đặt `LockerHeader` tại `Grid.Row="0"` bên ngoài `ScrollViewer` (`Grid.Row="1"`), đảm bảo Header luôn cố định trên cùng màn hình khi cuộn nội dung.

**Lần đầu gặp:** WF-REFACTOR / Kiểm tra Full UI 3 vòng & Chuẩn hóa giao diện Kiosk RV1126B (2026-10-31)

---

## G013 — Vòng lặp ghi video AVI/MJPEG cấp phát chuỗi ASCII và mảng byte heap liên tục gây giật gián đoạn — triệt tiêu bằng UTF-8 literals `u8` và `stackalloc`

**Ngày phát hiện:** 2026-10-31
**Môi trường:** .NET 8 / C# 11+, Avalonia UI Desktop, AVI RIFF Muxer

**Vấn đề:**
Khi bật tính năng "Ghi phiên làm việc" (Session Recorder) ở tốc độ 30-60 FPS, ứng dụng CCU thỉnh thoảng bị vi giật (micro-stutter) và mức tiêu thụ RAM tăng dần. Profiling bộ nhớ cho thấy hàng chục nghìn mảng byte ngắn `byte[4]` và đối tượng byte array rác liên tục được sinh ra trong Gen 0/Gen 1.

**Nguyên nhân:**
Hàm `RecordFrame` của bộ ghi hình AVI trước đây gọi:
```csharp
_stream.Write(Encoding.ASCII.GetBytes("00dc")); // Cấp phát 1 mảng byte 4 phần tử trên Heap
_stream.Write(BitConverter.GetBytes(jpegData.Length)); // Cấp phát 1 mảng byte 4 phần tử trên Heap
```
Ở 60 FPS, mỗi giây sinh ra ít nhất 120 đối tượng mảng byte rác nhỏ trên Heap chỉ để ghi header của các chunk AVI ("00dc" + chunk size). Dù mỗi mảng nhỏ, sự dồn ứ này làm GC Gen 0 liên tục phải dừng luồng (GC pause) để thu dọn.

**Cách xử lý:**
1. Áp dụng C# UTF-8 string literal `"00dc"u8` — tạo ra `ReadOnlySpan<byte>` ánh xạ trực tiếp vào static data của assembly mà không cấp phát heap.
2. Sử dụng `Span<byte> sizeBytes = stackalloc byte[4];` kết hợp `BinaryPrimitives.WriteInt32LittleEndian(sizeBytes, jpegData.Length);` để ghi kích thước khung hình hoàn toàn trên stack.
3. Ghi trực tiếp các span này vào Stream (`_stream.Write(...)`).
4. Kết quả: Tỷ lệ heap allocation của `RecordFrame` giảm về **0 bytes/frame**, loại bỏ 100% micro-stutter và rác GC khi ghi màn hình kéo dài nhiều giờ.

**Lần đầu gặp:** WF-REFACTOR / Thực thi cải tiến vòng 3 Remote Control Tool (2026-10-31)

---

## G014 — Socket TCP Nagle algorithm và buffer nhỏ trên Linux ZCU gây trễ 40ms và nghẽn burst frame JPEG — triệt tiêu bằng `NoDelay = true` và `SendBufferSize = 256KB`

**Ngày phát hiện:** 2026-10-31
**Môi trường:** Linux ARM64/x64, .NET 8 `TcpListener` / `TcpClient`, X11 Desktop

**Vấn đề:**
Khi điều khiển màn hình từ xa qua mạng LAN, người dùng thỉnh thoảng cảm thấy thao tác chuột bị "khựng" nhẹ khoảng vài chục mili-giây, hoặc khi mở cửa sổ mới có đồ họa phức tạp (kích thước frame JPEG tăng đột biến từ 30KB lên 150KB), khung hình bị trễ một nhịp trước khi cập nhật mượt mà.

**Nguyên nhân:**
1. Thuật toán Nagle mặc định trên socket Linux (`TCP_NODELAY = false`) gom các gói tin nhỏ (như mouse/keyboard ACK hoặc frame chunk cuối) chờ đến khi nhận được ACK của gói tin trước hoặc đủ MTU (tối đa 40ms). Điều này làm tăng độ trễ tương tác.
2. Bộ đệm socket mặc định của Linux kernel (`SO_SNDBUF` ~16KB - 64KB) quá nhỏ đối với các khung hình JPEG độ phân giải cao khi có chuyển động nhanh. Khi bộ đệm đầy, `stream.WriteAsync` bị chặn cho đến khi TCP window phía client giải phóng, gây nghẽn burst frame.

**Cách xử lý:**
1. Trên ZCU Agent (`TcpServer.cs`): Ngay sau khi `_listener.AcceptTcpClientAsync()`, thiết lập:
   ```csharp
   client.NoDelay = true; // Vô hiệu hoá Nagle's algorithm, gửi gói tin tức thì
   client.SendBufferSize = 256 * 1024; // Buffer gửi 256KB hấp thụ burst frame
   client.ReceiveBufferSize = 64 * 1024;
   ```
2. Trên CCU Client (`RemoteControlClient.cs`): Đồng bộ hóa kích thước buffer nhận:
   ```csharp
   _tcp = new TcpClient { NoDelay = true, ReceiveBufferSize = 256 * 1024, SendBufferSize = 64 * 1024 };
   ```
3. Kết quả: Triệt tiêu hoàn toàn độ trễ Nagle 40ms, burst frames được truyền mượt mà với băng thông đường truyền tối đa, độ trễ RTT mạng đo được đạt mức tối ưu (< 1-3 ms trên LAN).

**Lần đầu gặp:** WF-REFACTOR / Thực thi cải tiến vòng 4 Remote Control Tool (2026-10-31)

---

## G015 — Tràn bộ đệm socket và crash bộ nhớ heap do sao chép clipboard văn bản quá lớn — triệt tiêu bằng chốt chặn `MaxClipboardTextLength = 1MB`

**Ngày phát hiện:** 2026-10-31
**Môi trường:** .NET 8 / C# 12, TCP Socket binary protocol, Remote Control Client & Agent

**Vấn đề:**
Khi người dùng vô tình nhấn Ctrl+A rồi Ctrl+C trên một tệp log dung lượng lớn (hàng chục đến hàng trăm MB) hoặc sao chép dữ liệu base64 khổng lồ, ứng dụng điều khiển cố gắng nạp toàn bộ chuỗi này vào thông điệp nhị phân `CLIP_DATA`. Hậu quả là:
1. `Encoding.UTF8.GetBytes` cấp phát mảng byte khổng lồ trên LOH (Large Object Heap), kích hoạt Full GC Gen 2 gây đứng hình giao diện.
2. Quá trình ghi luồng qua SslStream/NetworkStream làm tràn bộ đệm gửi, dẫn đến timeout socket hoặc ngắt kết nối phiên làm việc đột ngột.

**Nguyên nhân:**
Không có cơ chế kiểm soát biên độ dữ liệu tối đa cho thông điệp `CLIP_DATA` ở cả hai đầu CCU và ZCU.

**Cách xử lý:**
1. Thêm hằng số ngưỡng an toàn:
   ```csharp
   public const int MaxClipboardTextLength = 1024 * 1024; // 1MB text limit
   ```
2. Trong hàm gửi clipboard `SendClipboardTextAsync`:
   ```csharp
   if (text.Length > MaxClipboardTextLength)
   {
       text = text.Substring(0, MaxClipboardTextLength);
   }
   ```
3. Kết quả: Ngăn chặn hoàn toàn hiện tượng DoS vô ý hoặc nghẽn luồng socket, đảm bảo kết nối điều khiển từ xa duy trì ổn định tuyệt đối ngay cả khi thao tác clipboard với dữ liệu bất thường.

**Lần đầu gặp:** WF-REFACTOR / Thực thi cải tiến vòng 5 Remote Control Tool (2026-10-31)

---

## G016 — Tối ưu hóa Remote Headless không màn hình vật lý và phiên RDP ảo xrdp bằng X11DisplayResolver và XSetScreenSaver anti-blanking

**Ngày phát hiện:** 2026-10-31
**Môi trường:** Linux ZCU (Ubuntu/Debian), X11, xrdp, Xvfb, systemd headless, .NET 8 C# 12

**Vấn đề:**
1. Trong môi trường không cắm cáp màn hình HDMI (Headless kiosk) hoặc phiên chạy background qua daemon systemd / RDP (xrdp):
   - Biến môi trường `XDG_SESSION_TYPE` không được thiết lập (`null` hoặc rỗng), khiến rào chắn ban đầu từ chối khởi động (`return 1`).
   - Phiên hiển thị ảo thường không nằm ở `:0` cố định mà được cấp phát động ở `:1`, `:10.0`, `:11.0`, v.v. Việc gọi cứng `XOpenDisplay(null)` làm sập tiến trình với ngoại lệ `XOpenDisplay failed. Is DISPLAY set correctly?`.
2. Khi không có màn hình vật lý cắm vào cổng HDMI, X server sau vài phút không có hoạt động phần cứng sẽ tự động chuyển sang chế độ DPMS Sleep / ScreenSaver Blanking, dẫn đến các khung hình JPEG chụp được từ `XShmGetImage` hoặc `XGetImage` trở thành toàn màu đen.

**Nguyên nhân:**
- Ép cứng `XDG_SESSION_TYPE == "x11"` loại trừ trường hợp daemon headless hợp lệ.
- Ép cứng kết nối Display `:0` thay vì dò tìm các Unix domain socket khả dụng tại `/tmp/.X11-unix/`.
- Chưa cấu hình tham số XSetScreenSaver để vô hiệu hóa timeout tắt màn hình ảo.

**Cách xử lý:**
1. **Nới lỏng rào chắn `XDG_SESSION_TYPE`:** Chỉ chặn nghiêm ngặt khi `sessionType == "wayland"`. Với các trường hợp khác, cho phép tiếp tục và kích hoạt bộ dò Display tự động.
2. **Hiện thực hóa `X11DisplayResolver`:**
   - Dò tìm theo thứ tự: Cấu hình `AgentOptions.Display` -> biến môi trường `DISPLAY` -> quét các file socket `/tmp/.X11-unix/X*` (ví dụ `X0` -> `:0`, `X10` -> `:10`) -> danh sách fallback `[":0", ":1", ":10.0", ":10", ":20.0"]`.
   - Mở Display đầu tiên thành công và tự động gán `Environment.SetEnvironmentVariable("DISPLAY", resolved)` để các tiến trình con và injector kế thừa thông suốt.
3. **Chống màn hình đen Anti-Blanking:** Gọi P/Invoke `XSetScreenSaver(_display, 0, 0, 0, 0)` và `XResetScreenSaver(_display)` ngay khi capturer khởi tạo.
4. **Kết quả:** ZcuAgent hoạt động trơn tru trong mọi môi trường: Headless Kiosk không cắm màn hình, máy ảo Cloud/Docker, và phiên điều khiển từ xa RDP xrdp.

**Lần đầu gặp:** WF-REFACTOR / Tối ưu hóa Remote Không Màn Hình RDP Vòng 6 (2026-10-31)

---

## G017 — Rác LOH (1.5–3MB/s) trên ZCU do EncodeFrameJpeg cấp phát mảng byte mỗi khung hình — triệt tiêu bằng Zero-Allocation Frame Streaming và Congestion Dropping

**Ngày phát hiện:** 2026-10-31
**Môi trường:** Linux ZCU (Atom/ARM64), .NET 8 C# 12, TCP Socket Streaming, JPEG 1080p 15–30 FPS

**Vấn đề:**
1. Mặc dù CCU Client đã có cơ chế Ping-Pong Double-Buffering zero-copy, trên ZcuAgent (Linux máy đích), hàm `MessageCodec.EncodeFrameJpeg` vẫn tạo ra một mảng byte mới `var buf = new byte[24 + jpeg.Length]` cho MỖI khung hình được chụp.
2. Với khung hình độ phân giải 1080p, kích thước JPEG dao động từ 70KB đến 150KB. Khi vượt ngưỡng 85,000 bytes, các mảng byte này rơi thẳng vào Large Object Heap (LOH). Ở 15–30 FPS, hệ thống sinh ra từ **1.5 MB đến 3.0 MB rác LOH mỗi giây**, buộc Garbage Collector phải kích hoạt Full GC Gen 2 định kỳ gây giật đơ vi mô (micro-stuttering) trên bo mạch nhúng.
3. Đồng thời, khi mạng bị nghẽn (TCP backpressure), ZcuAgent cố gắng gửi dồn dập các frame đã chụp vào buffer TCP khiến CCU nhận khung hình bị "trễ tích lũy" (lag backlog).

**Nguyên nhân:**
- Hàm mã hóa thông điệp frame gom header metadata và jpeg payload vào cùng một mảng byte mới cấp phát trên heap.
- Thiếu cơ chế ghi trực tiếp (scattered streaming) và nhận diện backpressure để điều tiết hoặc bỏ qua frame trung gian.

**Cách xử lý:**
1. **Zero-Allocation Frame Streaming (`WriteFrameJpegDirectAsync`):**
   - Khởi tạo bộ đệm cố định 29 bytes duy nhất (`_frameHeaderBuffer`) per-session: 5 bytes wire header (`MessageType.FrameJpeg` + `PayloadLength`) + 24 bytes metadata (`frameId`, `timestampMs`, `width`, `height`, `jpegLength`).
   - Sử dụng `MessageCodec.WriteFrameMetadataHeader` ghi trực tiếp metadata vào span đích (0 heap allocation).
   - Ghi 29 bytes header vào stream, sau đó stream trực tiếp slice `jpeg` nén từ buffer tái sử dụng của `JpegEncoder` sang socket.
   - Triệt tiêu $100\%$ việc cấp phát mảng byte cho từng khung hình.
2. **Buffer Pooling cho TCP Messages:**
   - Sử dụng `ArrayPool<byte>.Shared.Rent(HeaderSize)` trong `MessageCodec.WriteMessageAsync` và `ReadMessageAsync`, loại bỏ hoàn toàn việc cấp phát `new byte[5]` cho từng sự kiện chuột, phím, ping, pong.
3. **Congestion Frame Dropping & Latest-Frame Fast-Forward:**
   - Đo lường thời gian ghi của frame: nếu `writeMs > 1.5 * frameInterval`, ghi nhận trạng thái nghẽn socket và gọi `Task.Yield()` giải phóng buffer TCP thay vì chụp dồn dập, đảm bảo CCU luôn xem được khung hình mới nhất tại thời điểm thực.
4. **Kết quả:** ZcuAgent đạt trạng thái **Zero-Allocation** tuyệt đối trong vòng lặp stream video, rác LOH giảm về 0, độ trễ tương tác mạng duy trì ổn định < 10–20ms.

**Lần đầu gặp:** WF-REFACTOR / Chu trình Cải tiến Vòng 7 (2026-10-31)

---

## G018 — Avalonia ListBox DoubleTapped event: `sender.DataContext` là null/window chứ không phải item model — bắt buộc trích xuất qua `e.Source` / `ListBoxItem` / `SelectedItem`

**Ngày phát hiện:** 2026-11-02
**Môi trường:** Avalonia UI 11.x, Windows / Linux Desktop, `ListBox` with DataTemplate

**Vấn đề:**
Trong cửa sổ quản lý file hoặc danh sách (`RemoteCommandWindow`), khi người dùng nhấn đúp chuột (`DoubleTapped`) vào một mục thư mục trong `ListBox` (`PART_FileListBox`), sự kiện không kích hoạt mở thư mục và không có bất kỳ phản hồi nào trên giao diện.

**Nguyên nhân:**
1. Trong cơ chế định tuyến sự kiện (Routed Event) của Avalonia, khi gắn thuộc tính `DoubleTapped="OnFileItemDoubleTapped"` trực tiếp trên thẻ `<ListBox>`, tham số `sender` của event handler luôn là chính đối tượng `ListBox` (`PART_FileListBox`).
2. `ListBox.DataContext` kế thừa từ cửa sổ cha (`Window`) hoặc ViewModel toàn cục — nó KHÔNG PHẢI là đối tượng dữ liệu dòng (`RemoteFileItem`).
3. Câu lệnh kiểm tra `if (sender is Control c && c.DataContext is RemoteFileItem item)` do đó LUÔN trả về `false`, làm nuốt chửng toàn bộ thao tác nhấn đúp của người dùng.

**Cách xử lý:**
1. Trích xuất đa tầng để đảm bảo luôn lấy được item model dù người dùng click vào bất kỳ vị trí nào trên hàng (icon, text, ngày tháng, hay vùng đệm padding):
   ```csharp
   var listBox = this.FindControl<ListBox>("PART_FileListBox") ?? sender as ListBox;
   var item = (sender as Control)?.DataContext as RemoteFileItem
              ?? (e.Source as StyledElement)?.DataContext as RemoteFileItem
              ?? (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>()?.DataContext as RemoteFileItem
              ?? listBox?.SelectedItem as RemoteFileItem;

   if (item != null && (item.IsDirectory || item.IsSymbolicLink))
   {
       e.Handled = true;
       string targetPath = !string.IsNullOrWhiteSpace(item.FullName)
           ? item.FullName
           : (this.FindControl<TextBox>("PART_FileCurrentPath")?.Text?.TrimEnd('/') + "/" + item.Name);
       _ = LoadDirectoryAsync(targetPath);
   }
   ```
2. Gắn thêm `DoubleTapped="OnFileItemDoubleTapped"` trên phần tử `StackPanel` bên trong `<ListBox.ItemTemplate>` để bắt ngay sự kiện tại cấp độ con.
3. Bổ sung sự kiện phím `KeyDown="OnFileListBoxKeyDown"` hỗ trợ `Enter` để mở thư mục và `Backspace` để lên thư mục cha (`NavigateUpAsync`).
4. Chuẩn hóa hàm `NavigateUpAsync` theo định dạng POSIX path (`TrimEnd('/')` và `LastIndexOf('/')`), độc lập với OS path separator.
5. Kết quả: Thao tác nhấn đúp chuột mở thư mục hoạt động nhạy 100%, hỗ trợ đầy đủ phím tắt bàn phím tiện dụng.

**Lần đầu gặp:** WF-BUGFIX / Sửa lỗi nhấn đúp mở thư mục trong Quản lý File SFTP (2026-11-02)

---

## G019 — Lỗi màn hình ảo `eDP-1` (`connected`) trên máy tính công nghiệp YANLING IBOX-205 (Intel Haswell-ULT i915) gây mất màn hình chính hoặc treo bộ cài Ubuntu

**Ngày phát hiện:** 2026-11-03
**Môi trường:** Máy tính công nghiệp YANLING IBOX-205 (Intel Core i5-4210U, i915 DRM), AMI Aptio BIOS 5.011, Ubuntu 22.04 LTS (`jammy`)

**Vấn đề:**
1. Khi khởi động bộ cài Ubuntu Live USB (`ubiquity`) hoặc sau khi cài đặt mới hệ điều hành trên YANLING IBOX-205 chỉ cắm 1 màn hình vật lý qua cổng `HDMI-1`, màn hình vật lý chỉ hiển thị hình nền trống hoặc bị kẹt ở màn hình đăng nhập/TTY, mọi cửa sổ chính (bộ cài `ubiquity`, hộp thoại login GDM3, thanh Dock) đều bị đẩy sang một màn hình vô hình thứ 2.
2. Khi ghi `echo off > /sys/kernel/debug/dri/1/eDP-1/force`, đọc lại `/sys/class/drm/card1-eDP-1/status` vẫn thấy `connected` nếu chưa có tiến trình DRM client (`Xorg`/`gdm3`) gọi lại `drmModeGetConnector()` để kích hoạt `drm_helper_probe_single_connector_modes()`.

**Nguyên nhân:**
1. Trong bảng VBT (Video BIOS Table) của BIOS AMI Aptio trên bo mạch công nghiệp YANLING IBOX-205, tùy chọn cổng màn hình nội bộ (`Active LFP` / `eDP-1` / `LVDS`) được bật mặc định (`Enabled`). Do chuẩn eDP là màn hình gắn trong, driver `i915` mặc định coi `card1-eDP-1` luôn ở trạng thái `connected` (`1024x768 +0+0` làm Primary), đẩy màn hình vật lý `HDMI-A-1` (`1280x1024 +1024+0`) thành màn hình phụ thứ 2.
2. Trong nhân Linux (`drm_sysfs.c` & `drm_probe_helper.c`), biến `connector->status` chỉ được tính toán lại từ `connector->force` (`DRM_FORCE_OFF`) khi hàm `fill_modes` được gọi (lúc khởi động lại `gdm3`/`Xorg` hoặc truyền từ đầu qua kernel cmdline `video=eDP-1:d`).

**Cách xử lý:**
1. **Triệt tiêu vĩnh viễn trên Hệ điều hành (4 lớp bảo vệ):**
   - **Lớp 1 (Kernel Boot DRM):** Thêm `video=eDP-1:d video=HDMI-A-1:e` vào `GRUB_CMDLINE_LINUX_DEFAULT` trong `/etc/default/grub` rồi chạy `sudo update-grub`.
   - **Lớp 2 (Runtime DRM Debugfs & Sysfs):** Ghi `echo off > /sys/kernel/debug/dri/1/eDP-1/force` và `echo off > /sys/class/drm/card1-eDP-1/status`, kết hợp udev rule `/etc/udev/rules.d/99-disable-edp.rules` (`ACTION=="add|change", SUBSYSTEM=="drm", KERNEL=="card*-eDP-1", ATTR{status}="off"`).
   - **Lớp 3 (Xorg Configuration):** Tạo `/etc/X11/xorg.conf.d/10-monitor-ignore-edp.conf` đặt `Option "Ignore" "true"` cho `eDP-1` và `Option "Primary" "true"` cho `HDMI-1` / `HDMI-A-1`.
   - **Lớp 4 (GDM3 Xorg Session):** Cấu hình `/etc/gdm3/custom.conf` với `WaylandEnable=false` và `AutomaticLoginEnable=true`, sau đó `sudo systemctl restart gdm3`. Ngay lập tức `/sys/class/drm/card1-eDP-1/status` chuyển sang `disconnected` và `xrandr` chỉ còn duy nhất màn hình `HDMI-1`.
2. **Triệt tiêu tận gốc ở tầng phần cứng BIOS (giữ nguyên kể cả khi cài lại OS mới):**
   - Vào BIOS AMI (`Delete` / `F2` lúc bật máy) → tab **Chipset** → **System Agent (SA) Configuration** → **Graphics Configuration** → chuyển **Active LFP** (hoặc **Internal Graphics eDP/LVDS**) thành **No LVDS / Disabled** và đặt **Primary Display** = **IGFX / HDMI**, sau đó nhấn `F10` lưu lại.

**Lần đầu gặp:** WF-DEVOPS / Triển khai OS & loại bỏ màn hình phụ ảo `eDP-1` trên ZCU `192.168.21.101` (2026-11-03)

---

## G020 — Lỗi lệch byte ABI 64-bit (`LP64`) trong `XShmSegmentInfo` làm `XShmAttach` luôn bị Xorg từ chối (`BadAccess`), gây sụt FPS và ngốn 90% CPU do rơi về `XGetImage`

**Ngày phát hiện:** 2026-11-03
**Môi trường:** Linux 64-bit (`x86_64` & `arm64` ABI `LP64`), .NET 8 C# P/Invoke `libXext.so.6`, Xorg Server

**Vấn đề:**
Khi `IPGS.RemoteControl.ZcuAgent` khởi động trên bất kỳ máy Linux 64-bit nào, `X11ScreenCapturer` luôn ghi log cảnh báo:
`XShmAttach rejected by X server (async BadAccess) — MIT-SHM not permitted on this display. Falling back to XGetImage.`
Do rơi về `XGetImage`, mỗi khung hình phải truyền 5.24 MB – 8.3 MB dữ liệu pixel thô qua Unix socket kèm `Marshal.Copy`, làm tiến trình `ZcuAgent` ngốn ~90% CPU và FPS thực tế bị tụt thấp (~10–13 FPS).

**Nguyên nhân:**
1. Trong giao thức dây (wire protocol) của X11, `XID` rộng 32-bit, nhưng trong C ABI của thư viện client `libX11` / `libXext` trên Linux 64-bit (`LP64`, không định nghĩa `_XSERVER64`), kiểu `ShmSeg` (`typedef XID ShmSeg; typedef unsigned long XID;`) là `unsigned long` — tức **8 bytes** (`nuint`), không phải 4 bytes (`int`)!
2. Khi khai báo `public int shmseg;` (4 bytes) ở đầu struct `XShmSegmentInfo` trong `XShmInterop.cs`, các trường tiếp theo trong C# bị lệch 4 bytes so với `libXext.so.6`:
   - C# đặt `shmid` tại offset 4 và `shmaddr` tại offset 8.
   - `libXext.so.6` ghi `shmseg` 8-byte vào offset `0..7` (ghi đè mất `shmid` của C#!) rồi đọc `shmid` tại offset `8..11` (thực chất là 4 byte thấp của con trỏ `shmaddr`!).
   - Xorg Server nhận `shmid` rác nên gọi `shmat()` thất bại và trả về lỗi bất đồng bộ `BadAccess` (`error_code=10, request_code=130, minor_code=1`).

**Cách xử lý:**
1. Trong `XShmInterop.cs`, đổi trường `shmseg` từ `int` sang `nuint` (`UIntPtr` — 8 bytes trên 64-bit LP64, 4 bytes trên 32-bit ILP32) và đặt `SHM_MODE = 0x1B6` (`0666` octal).
2. **BẮT BUỘC cấp phát `XShmSegmentInfo` trên bộ nhớ unmanaged (`Marshal.AllocHGlobal`) thay vì truyền `ref _shmInfo` (field của class managed):** Hàm `XShmCreateImage` trong `libXext.so.6` lưu trực tiếp địa chỉ con trỏ `shminfo` vào `image->obdata`, và mọi lệnh `XShmGetImage` về sau đều đọc `((XShmSegmentInfo*)image->obdata)->shmseg`. Nếu truyền `ref _shmInfo`, P/Invoke chỉ pin tạm thời trong lúc gọi hàm; khi Garbage Collector dời chỗ đối tượng `X11ScreenCapturer` trên managed heap, `image->obdata` trỏ vào vùng nhớ cũ (`resourceid=0x0`) gây lỗi `BadShmSeg` (`error_code=128, minor_code=4`).
3. Trong `X11ScreenCapturer.CaptureSHM()` và `JpegEncoder.EncodeJpeg()`, truyền trực tiếp con trỏ vùng nhớ chia sẻ `img.Data` (`PixelPtr`) vào `SKImage.FromPixels` (Zero-Copy), loại bỏ hoàn toàn lệnh `Marshal.Copy` 5.2–8.3 MB mỗi frame.
4. Phía CCU (`RemoteScreenViewModel.OnFrameReceived`), dùng `SKCodec.GetPixels` giải mã trực tiếp JPEG vào địa chỉ framebuffer của `WriteableBitmap.Lock().Address`, loại bỏ `SKBitmap` trung gian và vòng lặp `Buffer.MemoryCopy`.

**Lần đầu gặp:** WF-BUGFIX / Tối ưu FPS Remote Control trên ZCU `192.168.21.101` (2026-11-03)

---

## G021 — Lỗi kẹt dconf lock do ngược thứ tự gỡ khoá và cơ chế nạp GNOME Shell extension offline trên Ubuntu 22.04

**Ngày phát hiện:** 2026-11-03
**Môi trường:** Ubuntu 22.04.5 LTS, GNOME Shell 42.9 (X11), dconf system-db, `2-configure-system.sh` & `1-install-software.sh`

**Vấn đề:**
1. Khi quản trị viên chuyển từ chế độ Kiosk sang chế độ bảo trì (bỏ tích các ô Kiosk như `Khóa phím tắt`, `Tắt Hot Corner`, `Khóa Workspace`), sau khi chạy Deploy hệ thống vẫn bị kẹt: phím `Super` và nút `Activities` trên Top Bar không mở được Overview, `enable-hot-corners` và `dynamic-workspaces` vẫn ở giá trị `false`.
2. Sau khi cài extension GNOME cục bộ (`just-perfection`, `block-caribou`) bằng cách giải nén vào `~/.local/share/gnome-shell/extensions/`, lệnh `gnome-extensions list` và `gnome-extensions info` vẫn không nhận diện được extension (`CẢNH BÁO: extension chưa ở trạng thái ENABLED`), khiến các thiết lập ẩn/hiện Top Bar hoặc Activities không có hiệu lực cho đến khi khởi động lại máy.

**Nguyên nhân:**
1. **Lỗi ngược thứ tự dconf unlock:** File khoá hệ thống `/etc/dconf/db/local.d/locks/00-kiosk-lockdown` khoá cứng các key `/org/gnome/desktop/interface/enable-hot-corners` và `/org/gnome/mutter/dynamic-workspaces`. Trong script cũ, các lệnh `gsettings set ... true` nằm ở Mục `[1/10]` và `[2/10]` chạy **TRƯỚC** Mục `[9/10]` (nơi xoá file lock và chạy `dconf update`). Do đó, lệnh `gsettings set` bị dconf từ chối ngầm (`2>/dev/null || true`); sau đó khóa mới được gỡ ở Mục `[9/10]` nhưng không có lệnh nào thiết lập lại `true`, khiến user dconf database bị kẹt ở giá trị `false`.
2. **GNOME Shell extension cache:** GNOME Shell chỉ quét thư mục `~/.local/share/gnome-shell/extensions/` khi tiến trình `gnome-shell` khởi động. Việc copy/unzip thư mục mới vào khi shell đang chạy không kích hoạt sự kiện inotify nạp extension mới.

**Cách xử lý:**
1. **Gỡ khoá dconf TRƯỚC TIÊN (Step 0):** Trong `2-configure-system.sh`, nếu `LOCKDOWN_SHELL=0`, lập tức xoá `/etc/dconf/db/local.d/00-kiosk-lockdown` và file `locks/`, chạy `_sudo dconf update`, đồng thời gọi `gsettings reset org.gnome.mutter overlay-key` và `gsettings reset org.gnome.shell.keybindings toggle-overview` trước khi thực thi bất kỳ bước cấu hình người dùng nào.
2. **Nạp lại GNOME Shell trong 0ms trên X11:** Trong `1-install-software.sh`, sau khi giải nén và cấu hình extension, kiểm tra nếu `gnome-shell` đang chạy trên phiên X11 thì gọi `killall -9 gnome-shell`. Do unit `org.gnome.Shell@x11.service` có cấu hình `Restart=always` và `RestartSec=0ms`, systemd sẽ nạp lại GNOME Shell ngay lập tức trong <1 giây mà không đóng các ứng dụng GUI khác, quét và kích hoạt toàn bộ extension mới ngay trong phiên làm việc.
3. **Tách phạm vi Deploy độc lập (`DEPLOY_SCOPE`):** Bổ sung biến môi trường `DEPLOY_SCOPE` (`machine` | `software` | `all`) vào `2-configure-system.sh` và `KioskDeployOptions` trong C#. Nút `Deploy Config máy tính` chỉ chạy phần máy tính/desktop, nút `Deploy Config phần mềm` chỉ chạy phần autostart/watchdog/update cho app được chọn, không còn hiện tượng bấm tab này đè cấu hình tab kia.

**Lần đầu gặp:** WF-REFACTOR / Tách độc lập Deploy Kiosk & Hợp nhất Quản lý File/CMD Shell (2026-11-03)

---

## G022 — Lỗi vỡ font / hỏi chấm (???) do PowerShell stdin heredoc giải mã chuỗi UTF-8 theo ANSI CP1252

**Ngày phát hiện:** 2026-11-03
**Môi trường:** Windows PowerShell 5.1, Python CLI heredoc stdin pipe (@'...'@ | python -), Source code C# / XAML Avalonia

**Vấn đề:**
Khi chạy script tự động hoá bằng cách pipe mã nguồn inline từ PowerShell sang Python qua stdin (@'...'@ | python -), toàn bộ các ký tự tiếng Việt có dấu (ế, à, ộ, ư...) và icon emoji đa byte (🛠️, 📁, 🔄, ⬆️...) trong file nguồn C# và XAML bị biến thành các ký tự dấu hỏi chấm ??? (ví dụ: ??? File &amp; CMD, Qu?n l? File).

**Nguyên nhân:**
1. Trong Windows PowerShell 5.1 mặc định, luồng Standard Input / Output ([Console]::InputEncoding và [Console]::OutputEncoding) kế thừa theo bảng mã hệ thống OEM/ANSI (CP1252 hoặc CP437) thay vì UTF-8.
2. Khi PowerShell đọc khối chuỗi heredoc (@'...'@) và đẩy qua pipe |, nó mã hóa chuỗi thành byte theo CP1252. Python nhận stream stdin từ subprocess cũng giải mã theo CP1252, biến mọi byte UTF-8 không thuộc phạm vi ANSI 7-bit thành ký tự fallback ?.

**Cách xử lý:**
1. **Tuyệt đối không truyền chuỗi mã nguồn tiếng Việt/Emoji qua pipe PowerShell stdin:**
   - Thay vào đó, ghi file script .py độc lập trực tiếp lên đĩa bằng encoding UTF-8 chuẩn (write_file API hoặc file .py có # -*- coding: utf-8 -*-).
   - Mọi thao tác đọc/ghi file trong Python bắt buộc khai báo rõ: open(path, 'r', encoding='utf-8') và open(path, 'w', encoding='utf-8', newline='').
2. **Kiểm tra hồi quy tự động:**
   - Chạy script kiểm tra quét toàn bộ file nguồn: nếu chuỗi chứa ??? hoặc ký tự rác encoding thì lập tức cảnh báo và chặn commit.
3. **Kết quả:** Toàn bộ giao diện tiếng Việt và các biểu tượng emoji hiển thị sắc nét, chuẩn xác 100% trên cả Windows và Linux.

**Lần đầu gặp:** WF-BUGFIX / Khắc phục lỗi vỡ font tiếng Việt & emoji trong Quản lý File / CMD (2026-11-03)

---

## G023 — Kiosk Deploy 2 tab bị đồng nhất do ResolveKioskScriptsDir ưu tiên Resources cũ, bash helper bị kẹt trong scope và Just Perfection lỗi 'primary is null' trên GNOME 42

**Ngày phát hiện:** 2026-11-03
**Môi trường:** Ubuntu 22.04 LTS (GNOME Shell 42.9, X11), C# Avalonia CcuUI, `KioskDeployService.cs`, `scripts/linux-kiosk/`

**Vấn đề:**
1. Khi bấm nút `Deploy Config máy tính` hoặc `Deploy Config phần mềm`, cả 2 nút đều thực thi toàn bộ cấu hình monolithic như nhau (chạy cả extension lẫn autostart/watchdog) thay vì chạy riêng rẽ theo tab (`DEPLOY_SCOPE` bị bỏ qua).
2. Khi chạy với `DEPLOY_SCOPE=software`, bash ném lỗi: `line 437: _get_real_exec: command not found`.
3. Nút `Activities` trên Ubuntu không bấm được và Top Bar không ẩn/hiện đúng do extension `just-perfection-desktop@just-perfection` rơi vào trạng thái `State: ERROR` trong `gnome-extensions info`.

**Nguyên nhân:**
1. **Thứ tự nạp scripts trong `KioskDeployService.cs`:** Hàm `ResolveKioskScriptsDir` ưu tiên tìm thư mục `Resources/scripts` trong `bin/Debug/net8.0/` trước, nơi chứa các script cũ chưa có biến `DEPLOY_SCOPE`. Mỗi lần deploy, CcuUI upload đè bản script cũ lên ZCU khiến mọi sửa đổi ở repo gốc `scripts/` bị vô hiệu.
2. **Hàm helper bash đặt sai phạm vi:** Hàm `_get_real_exec()` và `_detect_dm()` nằm bên trong khối `if [ "$DEPLOY_SCOPE" != "software" ]; then`. Khi deploy với scope `software`, toàn bộ khối này bị bỏ qua, dẫn tới các lệnh ở mục `[8/10]` và `[10/10]` không tìm thấy hàm `_get_real_exec`.
3. **Crash Looking Glass trong GNOME 42:** Khi GNOME Shell khởi động hoặc nạp lại, `Main.layoutManager.primaryMonitor` có thể là `null` trước khi monitor geometry được tính toán xong. Extension Just Perfection gọi `_applyLookingGlassSize()` trong `applyAll()` khi `enable()`, gọi `createLookingGlass()` khiến GNOME Shell ném `TypeError: primary is null` và chuyển extension sang `State: ERROR`.

**Cách xử lý:**
1. **Đảo thứ tự tìm kiếm trong `ResolveKioskScriptsDir`:** Ưu tiên dò ngược tìm thư mục `scripts/` từ thư mục gốc mã nguồn (solution root). Đồng thời đồng bộ các script cập nhật vào toàn bộ thư mục `Resources/scripts` trong project và bin output.
2. **Đưa hàm helper lên top-level:** Chuyển `_get_real_exec()` và `_detect_dm()` lên đầu script (ngay sau `_sudo()`), đảm bảo luôn có sẵn cho mọi scope `machine`, `software`, và `all`.
3. **Tự động vá lỗi GNOME 42 cho Just Perfection:** Bổ sung bước kiểm tra và bọc an toàn trong `1-install-software.sh`:
   `if (!this._main.layoutManager || !this._main.layoutManager.primaryMonitor) return; let lookingGlass; try { lookingGlass = this._main.createLookingGlass(); } catch(e) { return; }`
   Nhờ đó Just Perfection luôn ở trạng thái `State: ENABLED`, nạp lại ngay lập tức qua `killall -9 gnome-shell` trên X11 và nút `Activities` hoạt động chuẩn xác 100%.

**Lần đầu gặp:** WF-BUGFIX / Khắc phục triệt để lỗi 2 nút Deploy Kiosk & nút Activities (2026-11-03)

---

## G024 — Lỗi status 150 'No frameworks were found' khi deploy ZcuAgent framework-dependent do `libhostfxr.so` nằm trong app dir làm muxer bỏ qua `DOTNET_ROOT`

**Ngày phát hiện:** 2026-11-04
**Môi trường:** Ubuntu 22.04 LTS (x86_64), .NET 8 Runtime cài tại `/home/ccu/.dotnet`, tiến trình systemd user service `ipgs-remote-agent.service`

**Vấn đề:**
Khi publish `IPGS.RemoteControl.ZcuAgent` bằng lệnh `dotnet publish -c Release -r linux-x64 --self-contained false` và deploy toàn bộ thư mục publish lên `/home/ccu/ipgs/remote-agent/`, service khởi động thất bại với `code=exited, status=150/n/a` và log:
```text
You must install or update .NET to run this application.
App: /home/ccu/ipgs/remote-agent/IPGS.RemoteControl.ZcuAgent
Architecture: x64
Framework: 'Microsoft.NETCore.App', version '8.0.0' (x64)
.NET location: /home/ccu/ipgs/remote-agent/
No frameworks were found.
```
Dù trong unit service đã có `Environment=DOTNET_ROOT=/home/ccu/.dotnet` và `/home/ccu/.dotnet/dotnet --list-runtimes` báo `Microsoft.NETCore.App 8.0.20`.

**Nguyên nhân:**
1. Khi chạy `dotnet publish` với RID chỉ định (`-r linux-x64`) trên SDK mới, dotnet xuất kèm các thư viện native host `libhostfxr.so` và `libhostpolicy.so` vào thư mục publish đích.
2. Khi `IPGS.RemoteControl.ZcuAgent` (apphost native binary) khởi chạy, nó tìm thấy `libhostfxr.so` ngay tại thư mục hiện hành (`/home/ccu/ipgs/remote-agent/`). Theo quy tắc dò tìm của .NET Host, sự hiện diện của `libhostfxr.so` tại thư mục ứng dụng khiến muxer mặc định coi chính thư mục này là `.NET location` và **bỏ qua biến môi trường `DOTNET_ROOT`**.
3. Do thư mục `/home/ccu/ipgs/remote-agent/` chỉ chứa app binaries mà không chứa cây thư mục `shared/Microsoft.NETCore.App/8.0.x`, `libhostfxr` kết luận `No frameworks were found` và thoát với status 150.

**Cách xử lý:**
1. Loại bỏ các file `libhost*.so` và `libclr*.so` khỏi thư mục triển khai của ứng dụng framework-dependent:
   ```bash
   rm -f /home/ccu/ipgs/remote-agent/libhost* /home/ccu/ipgs/remote-agent/libclr*
   ```
2. Khi không còn `libhostfxr.so` cục bộ trong app dir, apphost sẽ đọc biến môi trường `DOTNET_ROOT=/home/ccu/.dotnet` (hoặc `/usr/share/dotnet`), nạp `libhostfxr.so` từ runtime chuẩn của hệ điều hành và khởi động thành công 100%.
3. Trong thư mục tài nguyên nhúng `IPGS.RemoteControl.CcuUI/Resources/zcu-agent/linux-x64/`, loại bỏ vĩnh viễn các file `libhost*.so` để các phiên cài đặt tự động qua GUI không bao giờ gặp lại lỗi này.

**Lần đầu gặp:** WF-BUGFIX / Khắc phục lỗi XShm G020 & tối ưu FPS trên ZCU `192.168.21.56` (2026-11-04)

---

## G025 — Lỗi ngắt kết nối định kỳ 30s (`Broken pipe / PING timeout`) khi stream video: CCU Client chỉ cập nhật timestamp heartbeat khi nhận `Pong`, bỏ qua `FrameJpeg` và `Ping` từ server

**Ngày phát hiện:** 2026-11-04
**Môi trường:** CCU Client (`RemoteControlClient.cs`), ZCU Agent (`ClientSession.cs`), TCP streaming với `PingTimeoutMs = 30_000`

**Vấn đề:**
Sau khi tối ưu hóa ZcuAgent (sử dụng MIT-SHM, CPU hạ xuống ~7%), phiên điều khiển từ xa vẫn bị gián đoạn, màn hình chớp đen hoặc đứng hình định kỳ sau mỗi đúng 30 giây. Phía Linux ZcuAgent báo lỗi `Unable to write data to the transport connection: Broken pipe (SocketException 32) at WriteFrameJpegDirectAsync` và đóng session, sau đó CCU Client kết nối lại ngay lập tức rồi lặp lại chu kỳ 30s.

**Nguyên nhân:**
1. Trong `RemoteControlClient.cs`, tác vụ `PingSenderLoopAsync` kiểm tra biến thời gian `_lastPongTicks`: nếu `(DateTime.UtcNow - lastPong).TotalMilliseconds > PingTimeoutMs` (30 giây), client tự hủy session (`_sessionCts?.Cancel()`) và đóng socket TCP.
2. Tuy nhiên, `_lastPongTicks` **chỉ được cập nhật duy nhất khi client nhận thông điệp `MessageType.Pong`** từ server.
3. Khi nhận `MessageType.FrameJpeg` (đang truyền 15–30 frame/giây) hoặc `MessageType.Ping` từ server, client hoàn toàn không cập nhật `_lastPongTicks`.
4. Nếu gói tin `MessageType.Pong` phản hồi từ server bị trễ (do vòng lặp capture chiếm giữ `_writeLock` mà không yield, hoặc do client giải mã JPEG đồng bộ làm trễ luồng socket), `_lastPongTicks` không được làm mới. Sau đúng 30 giây, CCU Client tự kết luận "mất kết nối" và đóng socket dù video đang stream mượt mà, gây ra hiện tượng Broken pipe trên server.

**Cách xử lý:**
1. **Làm mới heartbeat trên mọi gói tin nhận từ server (`RemoteControlClient.cs`):**
   Trong `ReceiveLoopAsync`, cập nhật `Interlocked.Exchange(ref _lastPongTicks, DateTime.UtcNow.Ticks)` ngay khi nhận `MessageType.FrameJpeg` và `MessageType.Ping`. Bất kỳ dữ liệu nào nhận được từ server đều là bằng chứng xác thực đường truyền đang sống khỏe.
2. **Cooperative Yield trong `ClientSession.cs` phía ZcuAgent:**
   Trong vòng lặp `RunCaptureSendLoopAsync`, khi `sleep <= 0` (máy chụp nhanh hơn hoặc bằng thời gian frame), luôn gọi `await Task.Yield()` để nhường CPU và giải phóng `_writeLock`, cho phép vòng lặp nhận (`RunReceiveLoopAsync`) gửi các gói tin Pong/Ack tức thì mà không bị nghẽn sau video frames.
3. **Kết quả:** Phiên điều khiển duy trì liên tục > 40–120s ổn định, 0 disconnect, 0 Broken pipe, PONG phản hồi tức thì < 100ms.

**Lần đầu gặp:** WF-BUGFIX / Khắc phục ngắt kết nối định kỳ 30s trên ZCU `192.168.21.56` (2026-11-04)


---

## G026 — Nghẽn CPU 100% trên Atom/Celeron và giật lag điều khiển do thuật toán Adaptive FPS chỉ nhìn `writeMs`, `XSync` trong chuột và rác WriteableBitmap 157 MB/s

**Ngày phát hiện:** 2026-11-04
**Môi trường:** Intel Celeron J3160 / Atom Braswell (TDP 6W), Linux X11, Avalonia UI, SkiaSharp, TCP Remote Control

**Vấn đề:**
Sau khi nâng cấp XShm và vá keepalive 30s, hệ thống điều khiển vẫn bị giật lag và CPU máy con Celeron J3160 bị nghẽn tới 100% (0.0% IDLE), thao tác chuột/phím phản hồi rất chậm. Kiểm tra phát hiện 4 điểm nghẽn đồng thời:
1. `ClientSession.cs`: Thuật toán `AdaptiveQuality` chỉ đo thời gian gửi qua socket mạng (`writeMs`). Trong mạng LAN, `writeMs` luôn dưới 2ms, khiến thuật toán tưởng hệ thống rất rảnh và tiếp tục ép CPU 30 FPS liên tục dù thời gian nén JPEG mất 25–35ms.
2. `MouseInjector.Button`: Còn gọi `X11.XSync(_display, false)` (blocking round-trip đến Xorg server). Mỗi nấc cuộn chuột sinh 2 sự kiện button (10 nấc = 20 lần XSync chặn luồng).
3. `RemoteScreenViewModel.cs`: Cấp phát `new WriteableBitmap` mỗi frame (157 MB/s ở 30 FPS 1280x1024), kích hoạt Full GC Gen 2 liên tục trên CCU.
4. Quản lý dịch vụ ZcuAgent: Dịch vụ `ipgs-remote-agent` được cài đặt dưới dạng `systemd --user` (thuộc user ccu, Display :0), nếu can thiệp bằng `sudo systemctl` sẽ báo lỗi unit not found.

**Cách xử lý:**
1. **CPU-Aware Adaptive FPS (`ClientSession.cs`):**
   - Tính tổng chu kỳ khung hình `cycleMs = sw.ElapsedMilliseconds` (bao gồm Ping check + Capture + Crop + Encode + Write).
   - Xác định nghẽn khi: `(writeMs > SlowWriteMs) || (cycleMs > frameInterval * 0.85)`.
   - Khi nghẽn liên tục 3 frame: tự động hạ trần FPS (`curFps * 0.75`) và chất lượng JPEG để CPU có thời gian nghỉ (`sleep > 0`).
2. **Loại bỏ `XSync` trong `MouseInjector.Button`:**
   - Chỉ giữ `X11.XFlush(_display)`, bỏ `X11.XSync(_display, false)` tương tự như đã làm với `Move()`.
3. **Ping-Pong Buffer & WriteableBitmap Pool (`RemoteScreenViewModel.cs`):**
   - Tái sử dụng bitmap qua slot atomic `_recycledBitmap`. Sau 2 frame đầu tiên, lượng cấp phát bộ nhớ giảm về đúng 0 B/giây.
4. **Latest-Wins Coalescing chuột (`RemoteControlClient.cs`):**
   - Đóng gói toạ độ di chuột vào atomic 64-bit `_pendingMouseMove`. Khi socket bận, toạ độ cũ được ghi đè tự động, không dồn ứ hàng đợi TCP.
5. **Kết quả:** CPU idle máy con tăng vọt từ 0% lên **65% – 70% IDLE**; tải CPU của ZcuAgent giảm từ 95.9% xuống còn **8.0% – 12.9% CPU**; thao tác chuột và cuộn trang nhạy bén tức thì.

**Lần đầu gặp:** WF-BUGFIX / Triệt tiêu 5 điểm nghẽn hiệu năng trên ZCU `192.168.21.56` (2026-11-04)
---

## G027 — Bắt tay TLS tự ký thất bại (`sslv3 alert certificate unknown`) do `SslClientAuthenticationOptions` không tự kế thừa callback từ constructor của `SslStream`

**Ngày phát hiện:** 2026-11-04
**Môi trường:** .NET 8 / 9 `System.Net.Security.SslStream`, Windows 11 CCU Client, Linux ZCU Agent

**Vấn đề:**
Sau khi bật rào chắn chống hạ cấp TLS (G026 / Step 5.5), CCU Client không thể kết nối tới ZCU Agent qua TLS. Phía Linux ZcuAgent báo lỗi:
```text
System.IO.IOException: The decryption operation failed, see inner exception.
---> Interop+Crypto+OpenSslCryptographicException: error:0A000416:SSL routines::sslv3 alert certificate unknown
```
Client báo `TLS Certificate Fingerprint Mismatch` hoặc từ chối kết nối, khiến giao diện đứng yên không stream được.

**Nguyên nhân:**
1. Trong .NET (`System.Net.Security`), khi khởi tạo `new SslStream(stream, false, userCertificateValidationCallback: callback)` nhưng lại gọi phương thức quá tải `AuthenticateAsClientAsync(SslClientAuthenticationOptions options, ...)`, .NET **bỏ qua hoàn toàn callback đã truyền vào constructor của SslStream** nếu thuộc tính `options.RemoteCertificateValidationCallback` để trống (`null`). Thay vào đó, .NET chạy trình xác thực chuỗi chứng chỉ mặc định của Windows (`X509Chain`) đối chiếu với Windows Root CA store.
2. Vì chứng chỉ của ZcuAgent là tự ký (`Self-Signed ECDSA/RSA`), Windows mặc định đánh trượt với lỗi `UntrustedRoot` và gửi gói tin TLS Alert `certificate unknown (46)` về cho server, làm hỏng bắt tay TLS.
3. Khi ZcuAgent được cài đặt lại hoặc sinh chứng chỉ mới trên máy con, vân tay cũ đã lưu trong `profiles.json` (từ nhiều ngày trước) bị lệch pha với vân tay thực tế của server. Trước đây client âm thầm nuốt lỗi và lùi về TCP plaintext; khi chốt chặn cấm lùi về plaintext được kích hoạt, kết nối bị dừng lại đúng như thiết kế bảo mật.

**Cách xử lý:**
1. **Gán trực tiếp callback vào `SslClientAuthenticationOptions` (`RemoteControlClient.cs`):**
   ```csharp
   var authOptions = new SslClientAuthenticationOptions
   {
       TargetHost = _host,
       EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
       RemoteCertificateValidationCallback = (sender, cert, chain, errors) =>
       {
           if (cert is null) return false;
           var hash = cert.GetCertHashString(HashAlgorithmName.SHA256);
           if (!string.IsNullOrEmpty(ExpectedCertFingerprint))
           {
               if (!string.Equals(hash, ExpectedCertFingerprint, StringComparison.OrdinalIgnoreCase))
               {
                   _logger.LogWarning("TLS Certificate Fingerprint Mismatch! Expected {Expected}, got {Actual}",
                       ExpectedCertFingerprint, hash);
                   return false;
               }
           }
           TlsCertificateValidated?.Invoke(this, hash);
           return true; // Chấp nhận chứng chỉ tự ký khi fingerprint hợp lệ
       }
   };
   await ssl.AuthenticateAsClientAsync(authOptions, cts.Token);
   ```
2. **Cập nhật vân tay chứng chỉ trong hồ sơ (`profiles.json`):**
   Khi ZcuAgent đổi chứng chỉ, cập nhật lại `TlsCertFingerprint` trong `profiles.json` theo đúng vân tay mới của server.
3. **Kết quả:** Bắt tay TLS 1.3 (`TLS_AES_256_GCM_SHA384`) thành công 100%, bảo mật mã hoá toàn diện và xác thực đúng vân tay ghim.

**Lần đầu gặp:** WF-BUGFIX / Khắc phục lỗi bắt tay TLS trên CCU Client (2026-11-04)

---

## G028 — "Cài remote" xoá `agent-tls.pfx` → agent sinh chứng chỉ mới, CCU từ chối TLS do vân tay ghim cũ → màn hình điều khiển đen, "Đã ngắt kết nối"

**Ngày phát hiện:** 2026-11-04
**Môi trường:** ZCU `192.168.21.56`, CCU Client có chốt chặn cấm lùi về TCP plaintext (G027)

**Vấn đề:**
Sau khi cài lại ZcuAgent, mở màn hình điều khiển chỉ thấy đen + "Đã ngắt kết nối" (thử lại liên tục). Danh sách máy vẫn báo "Remote" xanh vì chỉ dò cổng 17600. Log agent: `sslv3 alert certificate unknown` (client gửi alert).

**Nguyên nhân:**
1. `ZcuRemoteInstallerService` dọn thư mục `~/ipgs/remote-agent` bằng `find … ! -name appsettings.json -exec rm -rf` → xoá luôn `agent-tls.pfx` → agent tự sinh chứng chỉ mới (vân tay mới).
2. `ComputerProfileStore.UpdateTlsFingerprint` chỉ ghi khi trường trống; `Save` và "Quét mạng" đều giữ vân tay cũ → CCU ghim mãi vân tay cũ, callback TLS trả false, không còn lùi về plaintext.

**Cách xử lý:**
1. Installer giữ `agent-tls.pfx` khi dọn thư mục (`! -name agent-tls.pfx`).
2. Sau khi cài xong (Setup Wizard và Bulk "Cài remote"): `ZcuAgentDiscoveryService.ProbeTlsFingerprintAsync` đọc vân tay hiện tại của agent → `ComputerProfileStore.ReplaceTlsFingerprint` ghi đè; không đọc được thì bỏ ghim để lần kết nối đầu tự ghim lại (TOFU).
3. Máy đang lỗi: cập nhật `TlsCertFingerprint` trong `%APPDATA%\iPGS\RemoteControl\profiles.json` theo `openssl s_client -connect 127.0.0.1:17600 </dev/null | openssl x509 -noout -fingerprint -sha256` trên ZCU (bỏ dấu `:`).

**Lần đầu gặp:** WF-BUGFIX / Không xem được màn hình ZCU `192.168.21.56` sau khi cài lại agent (2026-11-04)
---

## G029 — Lỗi regex Dashboard `([\d\.]+)` bỏ qua dấu phẩy thập phân locale `vi_VN` trong lệnh `top` và spike mẫu 1 khiến tính khống CPU lên 93%–99%

**Ngày phát hiện:** 2026-11-04
**Môi trường:** Linux Ubuntu / Lubuntu có locale `LC_NUMERIC=vi_VN`, Windows CCU Client `HealthMonitorWindow.axaml.cs`

**Vấn đề:**
Trên cửa sổ Dashboard Giám sát hệ thống (Health Monitor), chỉ số tải CPU tổng luôn hiển thị mức rất cao (93.0% – 99.0%), trong khi kiểm tra thực tế bằng `vmstat` hoặc `top` trực tiếp qua SSH thì CPU máy đích đang rảnh hơn 70% – 95% IDLE. Đồng thời bảng Top Processes hiển thị chính tiến trình `top` chiếm 11.1% CPU.

**Nguyên nhân:**
1. **Lỗi đọc số thập phân do locale tiếng Việt:** Trên máy Linux cấu hình `LC_NUMERIC=vi_VN`, lệnh `top` định dạng số thập phân bằng dấu phẩy `,` (ví dụ: `%Cpu(s): 21,2 us, 11,2 sy, 0,0 ni, 67,5 id` hoặc `92,7 id`). Đoạn code phân tích tại `HealthMonitorWindow.axaml.cs` dòng 380 sử dụng biểu thức chính quy `Regex.Match(cpuLine, @"([\d\.]+)\s*id")` chỉ chấp nhận số và dấu chấm `.`. Khi gặp chuỗi `92,7 id`, regex bỏ qua phần nguyên `92,` và chỉ bắt được chữ số `7` đứng ngay trước ` id`. Sau đó code tính: `totalCpu = 100.0 - 7.0 = 93.0%` (hoặc `67,5 id` chỉ bắt `5` -> `100 - 5 = 95.0%`).
2. **Lấy mẫu `top -b -n 1` tức thời:** Lần lấy mẫu đầu tiên của `top` tính toán tải trong khoảng thời gian khởi tạo process cực ngắn, dẫn đến hiện tượng vọt CPU tạm thời (startup spike), khiến bản thân tiến trình `top` bị tính là ăn 11% CPU.

**Cách xử lý:**
1. **Tách lớp `TopParser.cs` thuần túy (`IPGS.RemoteControl.CcuClient`):**
   - Lệnh thực thi: Ép môi trường `LC_ALL=C top -b -n 2 -d 0.5` để đảm bảo Linux trả về output chuẩn tiếng Anh và số thập phân dấu chấm.
   - Trích xuất mẫu steady-state: Lấy dòng `%Cpu` và bảng tiến trình từ lần lấy mẫu thứ 2 (`LastOrDefault(l => l.StartsWith("%Cpu"))` và `Array.FindLastIndex(...)`), loại bỏ hoàn toàn độ lệch 11% của `top`.
   - Cơ chế phòng thủ kép: Biểu thức chính quy nâng cấp thành `([\d.,]+)\s*id` và tự động `.Replace(',', '.')` trước khi parse bằng `CultureInfo.InvariantCulture`, hoạt động đúng đắn trên mọi locale của mọi bản phân phối Linux.
2. **Kết quả:** Dashboard hiển thị chỉ số CPU chính xác 100% theo thời gian thực (đo trên `192.168.21.56` hiển thị 1.9% CPU, rảnh 98.1% IDLE). Toàn bộ 140 unit tests đạt 100% PASS.

**Lần đầu gặp:** WF-BUGFIX / Sửa lỗi hiển thị CPU Dashboard trên ZCU `192.168.21.56` (2026-11-04)

---

## G030 — Dán file CCU sang ZCU: thiếu delay giữa các sự kiện phím khiến X11/Qt bỏ qua ControlModifier, file bị kẹt lại tại thư mục tạm staging

**Ngày phát hiện:** 2026-11-06  
**Môi trường:** CCU Client (`RemoteScreenControl.axaml.cs`), Linux X11 (PCManFM-Qt, Nautilus), .NET 8 / Avalonia 12

**Vấn đề:**  
Khi copy file từ Windows rồi dán (Ctrl+V) sang cửa sổ remote ZCU (đang mở thư mục trong PCManFM-Qt hoặc file manager khác):
- File được upload thành công sang ZCU và nằm trong thư mục staging `~/RemoteTransfer/.paste-xxxx/`.
- Clipboard X11 của ZCU đã giữ `text/uri-list` chính xác.
- Tuy nhiên, file KHÔNG hề được dán vào thư mục người dùng đang chọn/mở trên ZCU, mà chỉ nằm lại trong thư mục tạm `RemoteTransfer/.paste-...`, khiến người dùng nghĩ rằng hệ thống dán vào thư mục cố định thay vì thư mục đang chọn.

**Nguyên nhân:**  
Trong `RemoteScreenControl.PasteAsync`, sau khi upload xong file và đặt clipboard trên ZCU, client kích hoạt phím Ctrl+V bằng cách gửi liên tiếp các lệnh `SendKeyEvent(Control_L, true)`, `HandleKeyDown(V)`, `HandleKeyUp(V)`, `SendKeyEvent(Control_L, false)` với 0ms delay giữa các sự kiện. Do các sự kiện TCP đến dồn dập trong cùng micro-giây, Xorg server và bộ lọc sự kiện của Qt/X11 (`pcmanfm-qt`) chưa kịp cập nhật modifier state vector (`ControlMask`) thì đã nhận phím 'V', khiến ứng dụng hiểu là người dùng bấm phím 'v' thông thường (nhảy tìm kiếm file) thay vì tổ hợp phím Paste `Ctrl+V`.

**Cách xử lý:**  
1. Bổ sung khoảng đệm thời gian `await Task.Delay(100)` giữa việc nhấn giữ Ctrl và gửi phím V.
2. Giữ phím V 100ms trước khi gửi sự kiện nhả phím V.
3. Nhả Ctrl sau 100ms tiếp theo nếu người dùng không còn giữ phím Ctrl vật lý trên Windows.
4. Đã xác minh trên ZCU `192.168.21.56`: lệnh paste trong PCManFM-Qt lập tức nhân bản file từ `RemoteTransfer/.paste-...` vào đúng thư mục đang mở (`/opt/kztek/ipgsv4/`).

**Lần đầu gặp:** Báo cáo người dùng 2026-11-06 ("copy/paste từ máy remote sang máy được remote bị nhảy vào thư mục cố định").

---

## G031 — Nhận diện Headless trên máy ZCU có cấu hình `video=HDMI-A-1:e`: cổng HDMI vẫn báo `connected` khi rút cáp nhưng kích thước vật lý là `0mm x 0mm` và rơi về fallback `1024x768`

**Ngày phát hiện:** 2026-11-10  
**Môi trường:** Linux ZCU (`192.168.21.230`, Intel i915 DRM với tham số kernel `video=HDMI-A-1:e`), Xorg Server, `xrandr`

**Vấn đề:**  
1. Khi rút cáp màn hình vật lý ra khỏi máy ZCU, độ phân giải X11 tự động rơi về `1024x768` (tỉ lệ 4:3) thay vì giữ Full HD `1920x1080` hoặc tỉ lệ 5:4 (`1280x1024`) của màn hình cũ.
2. Các bộ kiểm tra headless chỉ nhìn trạng thái chuỗi `"disconnected"` trong `xrandr` đều thất bại vì tham số kernel `video=HDMI-A-1:e` (áp dụng theo G019 để giữ GNOME Mutter vẽ hình) ép cổng `HDMI-1` luôn báo `connected` ngay cả khi không cắm cáp.

**Nguyên nhân:**  
Khi kernel ép cổng `HDMI-A-1` bật (`e`) nhưng không có màn hình thực cắm vào, giao tiếp DDC/I2C không đọc được bảng EDID nào. Do đó Xorg không biết thông số màn hình, hiển thị kích thước vật lý `0mm x 0mm`, không có mode nào mang cờ `+` (preferred EDID mode) và chỉ nạp 4 mode VESA fallback cơ bản (`1024x768`, `800x600`, `848x480`, `640x480`).

**Cách xử lý:**  
1. **Phía ZcuAgent (`HeadlessResolutionAdapter.cs`):**
   - Phân biệt chính xác **màn hình vật lý thật** (`IsConnected && ((PhysicalWidthMm > 0 && PhysicalHeightMm > 0) || PreferredEdidMode != null)`) với **cổng Headless không EDID** (`0mm x 0mm` và không có mode `+`).
   - Khi phát hiện Headless không EDID: tự động tạo mode CVT `1920x1080_60.00`, gắn vào cổng và kích hoạt `1920x1080` (16:9).
   - Khi cắm lại màn hình vật lý thực (có EDID): phát hiện cổng đang chạy mode ảo `1920x1080_60.00` và tự động gọi `xrandr --output <cổng> --auto` để khôi phục đúng độ phân giải chuẩn của màn hình vật lý.
2. **Phía CCU (`RemoteScreenViewModel.cs` & `RemoteScreenWindow.axaml.cs`):**
   - Bổ sung chế độ `RemoteDisplayMode.AutoFit` tự động điều chỉnh kích thước cửa sổ CCU khớp chính xác tỷ lệ `Width / Height` của máy đích ngay khi nhận frame hoặc khi máy đích đổi độ phân giải, loại bỏ viền đen thừa mà không gây méo hình.

**Lần đầu gặp:** WF-FEATURE / Tự động nhận diện và điều chỉnh độ phân giải theo cấu hình máy remote trên `192.168.21.230` (2026-11-10)

---

## G032 (G029-WinSSH) — Windows OpenSSH Server (`sshd`): lỗi `Event 4625 NOUSER` khi `DefaultShell` là đường dẫn tương đối, lỗi `-NoLogo is not recognized` do `DefaultShellCommandOption`, và lỗi quyền NTFS `sshd_config` (`icacls`)

**Ngày phát hiện:** 2026-11-11  
**Môi trường:** Windows 10/11 (`192.168.21.14`), Windows Native OpenSSH Server (`OpenSSH.Server~~~~0.0.1.0`), `bootstrap-windows-ssh.ps1`, `autounattend.xml`

**Vấn đề:**  
Khi kiểm nghiệm thực tế cài đặt từ xa lên máy Windows `192.168.21.14` qua SSH:
1. Dù tài khoản `kztek` (mật khẩu `123456`) đã tồn tại và thuộc nhóm `Administrators`, đăng nhập SSH vẫn bị từ chối mật khẩu (`Permission denied, please try again`) và Windows Security Event Log ghi nhận `Event ID 4625 (Status: 0xC0000064 - NOUSER / invalid shell)`.
2. Khi kết nối SSH chạy lệnh từ xa (`ssh kztek@192.168.21.14 "uname -s"`), PowerShell báo lỗi: `-NoLogo : The term '-NoLogo' is not recognized as the name of a cmdlet...`.
3. Dịch vụ `sshd` từ chối khởi động hoặc bỏ qua cấu hình nếu file `C:\ProgramData\ssh\sshd_config` được tạo mới bằng PowerShell mà kế thừa quyền NTFS mặc định của thư mục cha hoặc còn giữ khối `Match Group administrators`.

**Nguyên nhân:**  
1. **`DefaultShell` đường dẫn tương đối:** Khi đặt `HKLM:\SOFTWARE\OpenSSH\DefaultShell = "powershell.exe"` (tương đối, không có đường dẫn đầy đủ), `sshd.exe` kiểm tra sự tồn tại của binary shell bằng `GetFileAttributesW` trực tiếp trên chuỗi cấu hình trước khi chấp nhận user. Vì `"powershell.exe"` không phải đường dẫn tuyệt đối nên kiểm tra thất bại, `sshd` đánh dấu user là `FAKESH`/`NOUSER` và từ chối mật khẩu ngay lập tức.
2. **`DefaultShellCommandOption = "-NoLogo -Command"`:** Khi OpenSSH Server gọi shell để chạy lệnh từ xa, nó truyền toàn bộ chuỗi `DefaultShellCommandOption` như **một** đối số duy nhất (`argv[1]`) cho `powershell.exe` thay vì tách thành 2 cờ. Do đó PowerShell hiểu nhầm `"-NoLogo -Command"` là tên lệnh cần thực thi và báo lỗi `'-NoLogo' is not recognized`.
3. **Phân quyền NTFS `sshd_config` và `Match Group administrators`:** OpenSSH trên Windows kiểm tra nghiêm ngặt ACL của `C:\ProgramData\ssh\sshd_config` (chỉ cho phép `SYSTEM` và `Administrators` có quyền ghi, không kế thừa quyền `Users` từ thư mục cha). Ngoài ra khối `Match Group administrators` mặc định ép dùng `administrators_authorized_keys` dễ gây xung đột xác thực trên máy trạm LAN.

**Cách xử lý:**  
1. **Đường dẫn tuyệt đối cho `DefaultShell`:** Luôn đặt `HKLM:\SOFTWARE\OpenSSH\DefaultShell` = `"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe"`.
2. **Xóa bỏ `DefaultShellCommandOption`:** Tuyệt đối không gán `DefaultShellCommandOption`, đồng thời chạy `Remove-ItemProperty -Path "HKLM:\SOFTWARE\OpenSSH" -Name "DefaultShellCommandOption" -ErrorAction SilentlyContinue` (mặc định `sshd` tự truyền `-c` / `-Command` chuẩn xác cho `powershell.exe`).
3. **Ghi `sshd_config` sạch & chuẩn hóa ACL bằng `icacls`:**
   - Ghi `C:\ProgramData\ssh\sshd_config` chỉ gồm 5 dòng sạch (`Port 22`, `ListenAddress 0.0.0.0`, `PasswordAuthentication yes`, `PubkeyAuthentication yes`, `Subsystem sftp sftp-server.exe`), bỏ hoàn toàn `Match Group administrators`.
   - Chạy lệnh chuẩn hóa ACL:
     ```powershell
     & icacls.exe $sshdConfigPath /reset | Out-Null
     & icacls.exe $sshdConfigPath /grant "SYSTEM:(F)" /grant "Administrators:(F)" /inheritance:r | Out-Null
     ```
4. **Nhận diện tức thì Windows qua SSH Banner:** Trong `ZcuRemoteInstallerService.DetectRemoteOs(SshClient ssh)`, kiểm tra ngay `ssh.ConnectionInfo?.ServerVersion` chứa `"Windows"` (`SSH-2.0-OpenSSH_for_Windows_...`) để trả về `RemoteOsType.Windows` trong 0ms mà không cần phụ thuộc vào shell.

**Lần đầu gặp:** Thực nghiệm triển khai Zero-Touch Windows Remote Provisioning trên máy thật `192.168.21.14` (2026-11-11)


---

## G033 — Script `.ps1` có tiếng Việt PHẢI lưu UTF-8 **có BOM**, nếu không Windows PowerShell 5.1 đọc sai (ANSI) và lỗi parse

**Ngày phát hiện:** 2026-11-11
**Môi trường:** Windows 10 PowerShell 5.1 (`powershell.exe`), gói `win-setup` (`setup-windows.ps1`, `install-win-agent.ps1`, `prepare-golden-image.ps1`)

**Vấn đề:** Parse thử bằng `Parser::ParseFile` báo hàng loạt lỗi `Unexpected token 'Äƒng'`, `string is missing the terminator` dù code đúng. File UTF-8 KHÔNG BOM chứa chuỗi tiếng Việt bị PS 5.1 giải mã theo ANSI → dấu nháy/chuỗi bị phá → script chết ngay khi chạy trên máy đích.

**Cách xử lý:** Ghi lại các file `.ps1` bằng `New-Object Text.UTF8Encoding($true)` (có BOM). Chỉ `bootstrap-windows-ssh.ps1` có BOM từ đầu. Sau mỗi lần sửa `.ps1` hãy kiểm tra: `[Parser]::ParseFile(...)` → 0 lỗi. Công cụ sửa file có thể làm mất BOM → kiểm tra lại byte đầu `239,187,191`.

**Lần đầu gặp:** WF-FEATURE / win-setup (run.bat một cú bấm) (2026-11-11)

---

## G034 — Chứng chỉ TLS & log của WinAgent phải nằm ở `C:\ProgramData\KztekWinAgent\`, không phải Program Files

**Ngày phát hiện:** 2026-11-11
**Vấn đề:** User đăng nhập không phải admin không ghi được vào `C:\Program Files\KztekWinAgent` → `agent-tls.pfx` không lưu được, chỉ dùng cert trong RAM → vân tay đổi mỗi lần khởi động → CCU (ghim vân tay) từ chối.
**Cách xử lý:** `install-win-agent.ps1` tạo `DataDir` (ProgramData), cấp `BUILTIN\Users:(OI)(CI)M` (SID `*S-1-5-32-545`), ghi `TlsCertPath` vào `appsettings.json`, chuyển cert cũ từ Program Files sang (giữ vân tay), log `--log` trỏ về DataDir. `prepare-golden-image.ps1` cũng xoá cert ở đường dẫn mới.

**Lần đầu gặp:** WF-FEATURE / win-setup (2026-11-11)

---

## G035 — `AcceptTcpClientAsync` blocking tuần tự chặn kết nối multi-client và vòng lặp capture riêng lẻ gây bùng nổ CPU máy đích khi nhiều CCU remote cùng lúc

**Ngày phát hiện:** 2026-11-11  
**Môi trường:** `IPGS.RemoteControl.ZcuAgent` (Linux X11) & `IPGS.RemoteControl.WinAgent` (Windows DXGI/GDI)  

**Vấn đề:**
1. Khi CCU thứ 2 cố gắng kết nối vào agent đang có CCU 1 remote, kết nối bị kẹt vô hạn ở giai đoạn Handshake/TLS hoặc timeout không hiển thị hình ảnh.
2. Nếu mở nhiều phiên độc lập mà mỗi phiên tự chạy vòng lặp capture màn hình và nén TurboJPEG riêng biệt, tải CPU của máy đích (ZCU J1900/RK3568 hoặc Mini PC Atom) sẽ nhân tuyến tính theo số client ($N \times \text{CPU}$), dẫn đến giật lag 100% CPU và nghẽn băng thông.

**Nguyên nhân:**
1. Trong `TcpServer.RunAsync`, vòng lặp `while (!ct.IsCancellationRequested)` thực hiện `var client = await _listener.AcceptTcpClientAsync(ct)` rồi ngay sau đó gọi `await session.RunAsync(ct)`. Lệnh `await` này chặn đứng (blocking) vòng lặp `AcceptTcpClientAsync`, khiến server không bao giờ chấp nhận kết nối TCP của client thứ 2 cho tới khi client thứ nhất ngắt kết nối hoàn toàn.
2. Thiết kế ban đầu gắn chặt `IScreenCapturer` và `TurboJpegEncoder` vào bên trong từng `ClientSession`. Khi 3 client cùng xem, màn hình bị chụp 3 lần/chu kỳ và nén JPEG 3 lần/chu kỳ, gây lãng phí tài nguyên LOH và CPU nghiêm trọng.

**Cách xử lý:**
1. **Non-blocking TCP Accept:** Chuyển việc phục vụ session sang chạy nền bất đồng bộ (`_ = Task.Run(() => session.RunAsync(sessionCts.Token))`), quản lý các phiên đang hoạt động bằng `ConcurrentDictionary<string, ClientSession>`. Kiểm tra ngưỡng giới hạn an toàn `MaxConcurrentClients` (mặc định 3, tối đa 5) để từ chối các kết nối vượt ngưỡng bằng mã từ chối rõ ràng.
2. **In-Memory Video Broadcaster (`ScreenCaptureBroadcaster`):** Tách quy trình chụp và nén thành 1 Hosted Service tập trung duy nhất (`IHostedService`). Bất kể có 1, 2 hay 3 client kết nối, agent chỉ chụp 1 lần và nén JPEG 1 lần duy nhất trên mỗi frame vào buffer zero-copy.
3. **Bounded Channel Fan-out (Capacity = 1, DropOldest):** Mỗi client session đăng ký một `Channel<BroadcastFrame>` riêng với capacity 1 và chế độ `DropOldest`. Nếu một client mạng LAN chậm, frame cũ tự động bị bỏ qua ngay lập tức mà không làm ảnh hưởng hay gây trễ cho các client khác.
4. **Ngủ thông minh khi 0 client:** Khi không có client nào kết nối (`ActiveSubscribers == 0`), vòng lặp capture trong Broadcaster chuyển sang chế độ ngủ chờ tín hiệu kích hoạt (`TaskCompletionSource` hoặc timer nhàn rỗi 200ms), giữ CPU ở mức 0%.
5. **Adaptive Dynamic Tuning:** Tự động điều chỉnh FPS và chất lượng theo số client: 1 client (30 FPS, Q75) $\to$ 2 client (15 FPS, Q65) $\to \ge 3$ client (10 FPS, Q50).
6. **Thread-Safe Input Coalescing:** Bổ sung `lock (_lock)` cho `MouseInjector` (XTest), `KeyboardInjector` và `Win32KeyboardInjector` để hỗ trợ cơ chế Collaborative Full Master mượt mà, không xung đột con trỏ.

**Lần đầu gặp:** WF-FEATURE / multi-client-remote-broadcast (2026-11-11)

---

## G036 — Khởi chạy GUI tương tác từ phiên OpenSSH Windows bị cô lập Session 0; bắt buộc dùng Task Scheduler với cờ /it

**Ngày phát hiện:** 2026-11-12  
**Môi trường:** Windows 10/11 OpenSSH Server (`sshd`), `KioskDeployService` / PowerShell  

**Vấn đề:**  
Khi gửi lệnh cấu hình Kiosk từ xa qua SSH (hoặc khi deploy app GUI kiosk), lệnh `taskkill /f /im explorer.exe` và `start explorer.exe` (hoặc khởi chạy file thực thi GUI) sẽ chạy trong ngữ cảnh phiên mạng không tương tác (Non-interactive / Session 0 isolation của OpenSSH). Kết quả: tiến trình chạy ngầm nhưng màn hình người dùng tại chỗ (Session 1 hoặc Session 2 console) vẫn đen hoặc không nạp lại giao diện Explorer mới.

**Cách xử lý:**  
Sử dụng Windows Task Scheduler với cờ `/it` (Interactive) và `/rl HIGHEST`:
```powershell
schtasks /create /tn 'RstExpKiosk' /tr 'C:\Windows\explorer.exe' /sc ONCE /st 00:00 /ru '$kioskUser' /rp '$kioskPass' /rl HIGHEST /it /f
schtasks /run /tn 'RstExpKiosk'
Start-Sleep -Seconds 2
schtasks /delete /tn 'RstExpKiosk' /f
```
Tiến trình sẽ được hệ thống Windows gắn thẳng vào phiên console đang hoạt động của người dùng Kiosk, hiển thị giao diện tức thì.

**Lần đầu gặp:** WF-FEATURE / windows-kiosk-deploy-implementation (2026-11-12)

---

## G037 — ADMX Policy NoLockScreen bị Microsoft bỏ qua trên Windows 10 Home/Pro; bắt buộc kết hợp AutoAdminLogon + DisableLockWorkstation + Powercfg

**Ngày phát hiện:** 2026-11-12  
**Môi trường:** Microsoft Windows 10 Home & Pro (`10.0.19045 Build 19045`)  

**Vấn đề:**  
Khi ghi Registry chính sách `HKLM\SOFTWARE\Policies\Microsoft\Windows\Personalization\NoLockScreen = 1` để bỏ qua màn hình khóa, Microsoft đã cố tình giới hạn tính năng này chỉ hoạt động trên các phiên bản Windows Enterprise và Education. Trên Windows Home và Pro, giá trị này bị bỏ qua khi khởi động lại máy hoặc resume từ màn hình chờ.

**Cách xử lý:**  
Để kiosk đạt được trải nghiệm 100% không bao giờ gặp màn hình khóa trên Windows Home/Pro:
1. `AutoAdminLogon = '1'`, `DefaultUserName = '$kioskUser'`, `DefaultPassword = '$kioskPass'` trong `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon`: Tự động đăng nhập thẳng vào desktop khi bật máy mà không qua màn hình khóa đăng nhập.
2. `DisableLockWorkstation = 1` trong `HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System`: Chặn hoàn toàn phím tắt `Win+L` và API khóa phiên làm việc.
3. `powercfg /change standby-timeout-ac 0` và `powercfg /change monitor-timeout-ac 0`: Không cho phép hệ thống tự rơi vào trạng thái ngủ hoặc tắt màn hình khi cắm điện.

**Lần đầu gặp:** WF-FEATURE / windows-kiosk-deploy-implementation (2026-11-12)

---

## G038 — SSH.NET SftpClient trên Windows OpenSSH coi path bắt đầu bằng 'C:/' là relative path, gây ghép đôi đường dẫn (`/C:/Users/.../C:/Users/...`)

**Ngày phát hiện:** 2026-11-12  
**Môi trường:** `Renci.SshNet.SftpClient` trên Windows OpenSSH Server  

**Vấn đề:**  
Khi gọi `sftp.UploadFile(ms, "C:/Users/kztek/AppData/Local/Temp/script.ps1")`, SFTP ném ngoại lệ:  
`LỖI: No such file. Path: '/C:/Users/kztek/C:/Users/kztek/AppData/Local/Temp/script.ps1'`.

**Nguyên nhân:**  
Trong thư viện SSH.NET, mọi đường dẫn truyền vào `SftpClient` không bắt đầu bằng ký tự gạch chéo `/` đều bị coi là đường dẫn tương đối (relative path) so với `sftp.WorkingDirectory`. Do `WorkingDirectory` mặc định khi OpenSSH Windows xác thực tài khoản `kztek` là `/C:/Users/kztek`, SSH.NET sẽ tự động ghép:  
`_workingDirectory + "/" + path` $\to$ `/C:/Users/kztek/C:/Users/kztek/AppData/Local/Temp/...` dẫn đến lỗi `No such file`.

**Cách xử lý:**  
1. **Khi upload qua SFTP:** Sử dụng đường dẫn tương đối trực tiếp từ thư mục người dùng:  
   `string sftpPath = $"AppData/Local/Temp/{fileName}";`  
   SSH.NET sẽ tự động nối vào `/C:/Users/<username>`, tạo thành `/C:/Users/<username>/AppData/Local/Temp/{fileName}` chuẩn xác 100%.
2. **Khi thực thi qua PowerShell:** Sử dụng biến môi trường Windows để PowerShell tự phân giải đường dẫn tuyệt đối mà không phụ thuộc working directory hiện hành:  
   `powershell.exe -ExecutionPolicy Bypass -File "$env:USERPROFILE/AppData/Local/Temp/{fileName}"`

**Lần đầu gặp:** WF-BUGFIX / windows-kiosk-deploy-sftp-path (2026-11-12)

---

## G039 — `X509Certificate2.Export(Pfx)` trên Windows ném CryptographicException "Key not valid for use in specified state" nếu export lại từ instance đã import mà không có cờ Exportable

**Ngày phát hiện:** 2026-11-12  
**Môi trường:** .NET 8 / Windows 10 & 11, `System.Security.Cryptography.X509Certificates`

**Vấn đề:**  
Trong `TlsCertificateProvider.cs`, khi sinh chứng chỉ tự ký bằng `CertificateRequest.CreateSelfSigned()`, hàm cũ thực hiện:
```csharp
private static X509Certificate2 CreateSelfSigned()
{
    using var req = ...;
    using var selfSigned = req.CreateSelfSigned(...);
    return new X509Certificate2(selfSigned.Export(X509ContentType.Pfx));
}
// Sau đó ghi file:
var cert = CreateSelfSigned();
File.WriteAllBytes(path, cert.Export(X509ContentType.Pfx));
```
Khi gọi `cert.Export(X509ContentType.Pfx)`, trên Windows hệ thống ném ngoại lệ:  
`System.Security.Cryptography.CryptographicException: Key not valid for use in specified state`  
Khối catch bắt ngoại lệ và rơi về chứng chỉ tạm trong bộ nhớ (`_cached = cert`). Hệ quả: file `agent-tls.pfx` không bao giờ được tạo trên đĩa, chứng chỉ và vân tay (fingerprint) thay đổi ngẫu nhiên mỗi lần restart máy hoặc WinAgent, khiến CCU từ chối bắt tay TLS.

**Nguyên nhân:**  
Trên Windows, khi tạo `new X509Certificate2(byte[])` mà không truyền cờ `X509KeyStorageFlags.Exportable`, Windows CAPI/CNG mặc định đánh dấu private key trong ephemeral store là không được phép xuất (`non-exportable`). Việc gọi `.Export()` lần thứ 2 trên instance đó bị hệ điều hành chặn lại.

**Cách xử lý:**  
Lấy mảng byte PFX trực tiếp từ `selfSigned.Export(X509ContentType.Pfx)` của `CertificateRequest` (lúc khóa còn ở trạng thái ephemeral ban đầu có thể export), sau đó ghi trực tiếp mảng byte đó xuống đĩa:
```csharp
var pfxBytes = CreateSelfSignedPfx();
var cert = new X509Certificate2(pfxBytes);
File.WriteAllBytes(path, pfxBytes);
```

**Lần đầu gặp:** WF-BUGFIX / winagent-tls-pfx-persistence (2026-11-12)

---

## G040 — Bỏ tích Autostart/Watchdog Kiosk Windows bị bỏ qua do gating `!string.IsNullOrWhiteSpace(AppExec)` khiến Edge tự bật liên tục qua IE11 redirect

**Ngày phát hiện:** 2026-11-13  
**Môi trường:** `KioskDeployService.cs`, Windows 10/11 Kiosk Deploy qua SSH  

**Vấn đề:**  
Khi người dùng bỏ chọn cả 2 checkbox "Autostart app khi vào desktop" và "Watchdog: tự khởi động lại app kiosk khi đóng/crash" trên CCU và bấm "Deploy Config phần mềm", các tiến trình cũ (như Watchdog task hoặc Run registry trỏ tới `iexplore.exe`) không bị xóa. Máy Windows đích tiếp tục tự động bật Microsoft Edge lặp lại sau mỗi 60s (do Windows 10/11 redirect IE11 sang Edge). Khởi động lại máy hoặc deploy lại nhiều lần vẫn không hết.

**Nguyên nhân:**  
Trong `KioskDeployService.GenerateWindowsDeployScript`:
1. Toàn bộ logic sinh script cho `isSoftwareScope` bị bọc trong:
   `if (isSoftwareScope && !string.IsNullOrWhiteSpace(options.AppExec))`
2. Khi người dùng muốn tắt/dọn dẹp, họ bỏ chọn 2 checkbox và để trống ô `AppExec`. Do `AppExec` rỗng, điều kiện kiểm tra trả về `false`, khiến khối sinh script hoàn toàn bị bỏ qua — script PowerShell gửi sang máy đích không có bất kỳ lệnh xóa Task hay Registry nào.
3. Kèm theo đó, trong Scheduled Task `KztekKioskWatchdog`, lệnh `Get-Process -Name 'iexplore'` luôn trả về null vì Windows 10/11 tự chuyển hướng IE11 sang `msedge.exe`, làm watchdog tưởng rằng ứng dụng bị crash và tiếp tục gọi lại mỗi 60 giây.

**Cách xử lý:**  
1. Trong `GenerateWindowsDeployScript`, gỡ bỏ điều kiện `!string.IsNullOrWhiteSpace(options.AppExec)` ở cấp khối bao.
2. Xử lý xóa độc lập theo cờ:
   - Nếu `!options.EnableAutostart`: luôn sinh lệnh `Remove-ItemProperty -Path HKCU:\Software\Microsoft\Windows\CurrentVersion\Run -Name 'KioskApp'`
   - Nếu `!options.EnableWatchdog`: luôn sinh lệnh `schtasks /delete /tn 'KztekKioskWatchdog' /f` và xóa file `kiosk_watchdog.ps1`
3. Nâng cấp ô nhập `AppExec` sang `AutoCompleteBox` (`FilterMode="Contains"`, `MinimumPrefixLength="0"`) để người dùng vừa gõ tìm kiếm lọc ứng dụng, vừa duyệt dropdown xem danh sách, vừa nhập lệnh tùy chỉnh.

**Lần đầu gặp:** WF-FASTTRACK / kiosk-app-search-filter-and-cleanup (2026-11-13)

---

## G041 — `WH_KEYBOARD_LL` chỉ chặn `VK_LWIN`/`VK_RWIN` không chặn phím đi kèm (`Win+R`) và phụ thuộc `IsFocused` làm Start Menu mở ở cả 2 máy

**Ngày phát hiện:** 2026-11-18  
**Môi trường:** `WindowsSystemKeyHook.cs`, `RemoteScreenControl.axaml.cs`, Windows CCU (Avalonia 12)

**Vấn đề:**  
1. Khi mở cửa sổ remote hoặc chưa click trực tiếp vào ảnh remote (hoặc click viền/Alt+Tab), bấm phím `Win` khiến Start Menu mở đồng thời ở cả CCU lẫn máy đích.
2. Khi giữ phím `Win` và bấm `R` (hoặc `E`, `D`...), tổ hợp `Win+R` không hoạt động trên máy đích.

**Nguyên nhân:**  
1. `RemoteScreenControl` đặt `_systemKeyHook.IsCapturing = IsFocused && winActive && isStreaming;`. Trong Avalonia, `UserControl.IsFocused` dễ bị `false` khi chưa click vào vùng ảnh hoặc mất focus cục bộ, làm hook tắt nhưng Tunnel `KeyDown` vẫn gửi `Super_L` sang máy đích.
2. `WindowsSystemKeyHook` chỉ chặn `VK_LWIN`/`VK_RWIN`, không chặn các phím bấm tiếp theo trong lúc `Win` đang giữ. Windows kernel vẫn thấy `VK_LWIN` đang giữ qua `GetAsyncKeyState`, nên Windows Shell nuốt phím `R` để kích hoạt global hotkey `Win+R` cục bộ, Avalonia không bao giờ nhận được `Key.R`.

**Cách xử lý:**  
1. Kích hoạt hook theo `isStreaming && winActive && !isTextInputFocused` (chỉ nhả khi focus nằm trong `TextBox` như ô chat hoặc khi cửa sổ mất active).
2. Trong `WindowsSystemKeyHook`, theo dõi `_lWinDown`/`_rWinDown` + `_interceptedComboVks`, chặn (`return (IntPtr)1`) và map toàn bộ phím đi kèm khi đang giữ `Win` (kể cả lúc nhả ngược thứ tự), đồng thời truyền `GetModuleHandle(curModule.ModuleName)` vào `SetWindowsHookEx` và dispatch qua `Dispatcher.UIThread.Post` để tránh hook timeout.

**Lần đầu gặp:** WF-BUGFIX / fix-windows-system-key-interception (2026-11-18)

---

## G042 — `File.Create` ném `UnauthorizedAccessException` khi ghi đè file `Hidden`/`System` (`desktop.ini`) và `SftpClient.OperationTimeout` mặc định `-1` gây treo `0 B`

**Ngày phát hiện:** 2026-11-18  
**Môi trường:** `DualPaneFileWindow.cs`, Windows CCU, `SSH.NET` (`Renci.SshNet.SftpClient`)

**Vấn đề:**  
Khi tải file từ máy đích về máy trung tâm (đặc biệt `desktop.ini` trong `Downloads`), giao diện bị kẹt ở `Đang tải desktop.ini — 0 B / 282 B` hoặc lỗi ghi đè.

**Nguyên nhân:**  
1. `File.Create(localPath)` trên Windows sẽ ném `UnauthorizedAccessException` nếu file đích đang tồn tại với thuộc tính `Hidden`, `System` hoặc `ReadOnly` (như `desktop.ini`).
2. `SftpClient.ConnectionInfo.Timeout` chỉ áp dụng cho handshake ban đầu, còn `SftpClient.OperationTimeout` mặc định là `-1` (vô hạn) và `KeepAliveInterval` tắt — nếu kênh SFTP stall thì `DownloadFile` treo vĩnh viễn ở `0 B`.
3. `ReportProgress` dùng `Dispatcher.UIThread.Post` không có generation token nên có thể ghi đè status cuối cùng.

**Cách xử lý:**  
1. Dùng helper `CreateWritableFile`: kiểm tra và gỡ cờ `ReadOnly | Hidden | System` trước khi gọi `File.Create`.
2. Đặt `OperationTimeout = 30s`, `KeepAliveInterval = 15s`, kèm `EnsureSftpConnectedAsync()` tự reconnect nếu rớt phiên.
3. Gắn `_transferGeneration` token để hủy mọi progress UI post cũ ngay khi phiên truyền kết thúc.

**Lần đầu gặp:** WF-BUGFIX / fix-dual-pane-file-download (2026-11-18)

---

## G043 — UIPI chặn `SendInput` vào `consent.exe` (UAC) ngay cả khi `PromptOnSecureDesktop=0`; cần chạy `WinAgent` dạng Service `LocalSystem` + `SetThreadDesktop`

**Ngày phát hiện:** 2026-11-20  
**Môi trường:** `WinAgent`, Windows 10/11 UAC (`consent.exe`), `SendInput` / `BitBlt`

**Vấn đề:**  
Ngay cả khi đặt `PromptOnSecureDesktop = 0` để hộp thoại UAC hiển thị trên cùng `SessionId`, người dùng remote vẫn bị đơ chuột/phím khi `consent.exe` hiện lên.

**Nguyên nhân:**  
1. `consent.exe` chạy dưới quyền `NT AUTHORITY\SYSTEM` (System Integrity). Tiến trình của user (dù Scheduled Task `RunLevel Highest`) chỉ ở High Integrity, nên Windows UIPI chặn toàn bộ `SendInput` tới cửa sổ của `consent.exe`.
2. Ngoài ra, khi UAC bật Secure Desktop hoặc màn hình khóa Lock Screen (`Winlogon`), mọi luồng ThreadPool chạy `Capture()` hoặc `SendInput()` đều phải gọi `SetThreadDesktop(OpenInputDesktop(...))` theo từng luồng đang thực thi (vì `async/await` có thể nhảy ThreadPool thread).

**Cách xử lý:**  
1. Chạy `WinAgent` dạng Windows Service `--service` (`LocalSystem`, Session 0) làm `SessionWorkerBroker`, dùng `DuplicateTokenEx` + `SetTokenInformation(TokenSessionId)` + `CreateProcessAsUserW` để spawn worker `SYSTEM` vào Console Session đang active (`WTSGetActiveConsoleSessionId`).
2. Dùng `InputDesktopSwitcher.SyncThreadToInputDesktop` trước `BitBlt` (tự động `ReacquireScreenDc()` khi đổi desktop) và trước `SendInput`.

**Lần đầu gặp:** WF-FEATURE / winagent-system-service (2026-11-20)

---

## G041 — SDDM lưu `XAUTHORITY` tại `/tmp/xauth_*` (+ bẫy DRM `HDMI-A-1` → Xorg `HDMI-1`) & LXQt (`pcmanfm-qt`/`lxqt-panel`) kẹt `1024x768` trên nền đen `1920x1080` khi headless

**Ngày phát hiện:** 2026-11-17  
**Môi trường:** Lubuntu 24.04 LTS (SDDM + LXQt/Openbox trên X11), Ubuntu GNOME (Mutter + GDM3), `LinuxVirtualDisplayCleaner.cs`, `HeadlessResolutionAdapter.cs`

**Vấn đề:**
1. **Không tắt nóng được màn ảo và đọc nhầm `xrandr` trên Lubuntu SDDM:**
   - Khi cài Remote Agent qua SSH lên máy Lubuntu chạy SDDM, bước dò `XAUTHORITY` cũ chỉ tìm `/home/<user>/.Xauthority`, `/run/user/$uid/gdm/Xauthority`, `/run/user/$uid/xauth_*` nên không mở được X11 display `:0`. Kết quả là `xrandr` thất bại, fallback sang lấy tên connector từ `/sys/class/drm/card*-*` (`HDMI-A-1`, `eDP-1`) rồi ghi nhầm `HDMI-A-1` vào cấu hình Xorg `10-monitor-ignore-virtual.conf` (trong khi Xorg dùng tên `HDMI-1`), đồng thời lỗi tắt nóng bị `2>/dev/null || true` nuốt mất.
2. **LXQt desktop & panel kẹt góc `1024x768` trên nền đen `1920x1080` khi headless:**
   - Khi máy Lubuntu khởi động không cắm màn hình vật lý, Xorg khởi tạo framebuffer mặc định `1024x768` với `HDMI-1` ở trạng thái `disconnected`. `pcmanfm-qt --desktop` (`pcmanfm-desktop0`) và `lxqt-panel` mở giao diện ở `1024x768`.
   - Khi `HeadlessResolutionAdapter` gọi `xrandr --output HDMI-1 --mode 1920x1080_60.00` trên output đang `disconnected`, X11 screen mở rộng lên `1920x1080` nhưng `pcmanfm-qt` và `lxqt-panel` không nhận sự kiện đổi kích thước màn hình từ output `disconnected`, khiến toàn bộ desktop + thanh panel bị kẹt ở góc trên-trái `1024x768` trên nền đen `1920x1080`.

**Nguyên nhân:**
1. SDDM sinh tệp auth X11 theo mẫu ngẫu nhiên tại `/tmp/xauth_*` và xuất biến `XAUTHORITY` vào systemd user session (`systemctl --user show-environment` khi có `XDG_RUNTIME_DIR=/run/user/$uid`), không đặt ở `/run/user/$uid/xauth_*` hay `gdm/Xauthority`. Đồng thời tên connector DRM (`HDMI-A-1`) khác tên output Xorg (`HDMI-1`).
2. Hành vi compositor giữa Ubuntu GNOME (Mutter) và Lubuntu (LXQt/Openbox) hoàn toàn khác nhau: Mutter cần `video=<ext_drm>:e` trong GRUB khi headless để ép render output; ngược lại trên Lubuntu, việc ép `:e` là không cần thiết (dễ gây kẹt cổng giả) và nguyên nhân nền đen là do `pcmanfm-qt` + `lxqt-panel` không tự resize theo `xrandr` trên output `disconnected`.

**Cách xử lý:**
1. **Chuẩn hóa dò `XAUTHORITY` & mapping DRM → Xorg (`LinuxVirtualDisplayCleaner.cs`):**
   - Trong `BuildX11EnvSnippet`, ưu tiên đọc `XDG_RUNTIME_DIR=/run/user/$uid systemctl --user show-environment` để lấy chính xác `XAUTHORITY`/`DISPLAY`, sau đó fallback `/home/<user>/.Xauthority`, `/run/user/$uid/gdm/Xauthority`, `/run/user/$uid/xauth_*`, **`/tmp/xauth_*`**, và tham số `-auth` của tiến trình `Xorg`.
   - Thêm `MapDrmToXrandrName` (`HDMI-A-*` → `HDMI-*`) khi fallback DRM → Xorg và bỏ `2>/dev/null || true` để kiểm tra exit code thật.
2. **Tách biệt rõ luồng Ubuntu vs Lubuntu:**
   - **Ubuntu GNOME:** Tự thêm `video=<ext_drm>:e` vào `GRUB_CMDLINE_LINUX_DEFAULT` khi phát hiện cổng ngoài đang cắm màn thật (`IsConnected && EdidBytes > 0`) + `WaylandEnable=false` (idempotent).
   - **Lubuntu (SDDM/LXQt):** Tuyệt đối KHÔNG thêm `video=<ext_drm>:e`; chỉ tắt màn ảo (`video=<virt>:d` + `10-monitor-ignore-virtual.conf`).
   - Khi script persistent tạo thay đổi thật (`NEEDS_REBOOT=1`), tự reboot nền và gọi `WaitForRebootAndAgentActive` đợi `ipgs-remote-agent.service` lên `active` trở lại trước khi CCU ghim vân tay TLS.
3. **Làm mới LXQt khi kích thước cửa sổ bị kẹt (`HeadlessResolutionAdapter.cs`):**
   - Chỉ kích hoạt khi `IsLxqtDesktopSession` đúng (phát hiện `lxqt-session`/`pcmanfm-qt`/`lxqt-panel` và **tuyệt đối trả `false` nếu có `gnome-shell`**).
   - Dùng `xwininfo -root -tree` (`HasUndersizedLxqtWindows`) kiểm tra nếu `pcmanfm-desktop*` hoặc `LXQt Panel` nhỏ hơn kích thước screen (`1920x1080`) → khởi động lại nhẹ `pcmanfm-qt --desktop --profile=lxqt` và `lxqt-panel` với cooldown `2 phút` / tối đa `2` lần liên tiếp.

**Lần đầu gặp:** WF-BUGFIX / fix-lubuntu-virtual-display-and-headless-lxqt (2026-11-17)

---

## G043 — `.NET 8` self-contained trên Debian 13 minimal (RV1126B) thiếu `libicu` gây crash `SIGABRT` khi chưa bật `InvariantGlobalization`

**Ngày phát hiện:** 2026-11-18  
**Môi trường:** Rockchip RV1126B-P EVB V14 (`aarch64`), Debian GNU/Linux 13 (`trixie`) minimal, `IPGS.RemoteControl.ArmDrmAgent` (.NET 8 self-contained), `ZcuRemoteInstallerService.cs`

**Vấn đề:**  
Khi triển khai `IPGS.RemoteControl.ArmDrmAgent` lên board `192.168.21.59` qua systemd (`ipgs-remote-agent.service`), tiến trình chết ngay lúc khởi động với tín hiệu `SIGABRT` (`Couldn't find a valid ICU package installed on the system`), đồng thời bước kiểm tra `systemctl is-active` trong installer cần xử lý sạch trạng thái lỗi thực tế.

**Nguyên nhân:**  
Image Debian 13 minimal trên board nhúng RV1126B đã lược bỏ gói `libicu*` để tiết kiệm dung lượng (`ilocker-fb.service` cũng chạy ở chế độ invariant). Mặc định .NET 8 yêu cầu thư viện hệ thống `libicu` ngay cả khi publish `--self-contained true` nếu không bật globalization invariant mode.

**Cách xử lý:**  
1. Thêm `<InvariantGlobalization>true</InvariantGlobalization>` vào `IPGS.RemoteControl.ArmDrmAgent/IPGS.RemoteControl.ArmDrmAgent.csproj`.
2. Bổ sung `Environment=DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` vào `BuildArmDrmSystemdUnit` trong `ZcuRemoteInstallerService.cs` để bảo vệ kép ở mức systemd unit.
3. Sửa kiểm tra `systemctl is-active` trong `ZcuRemoteInstallerService.cs` và bổ sung assertion vào `TC_INST_05_BuildArmDrmSystemdUnit_ContainsRequiredMemoryTuningAndRootExec` (`ArmDrmInstallerTests.cs`).

**Lần đầu gặp:** WF-FEATURE / Step 04 `PLAN-arm64-drm-agent-2026-11-18` (2026-11-18)

---

## G044 — Lệch ABI `drmModeFB2` trên `libdrm.so.2` (`2.124.0` `aarch64`) thiếu trường `uint Flags` ở offset `24` (sau `ulong Modifier`)

**Ngày phát hiện:** 2026-11-18  
**Môi trường:** Linux `aarch64` (LP64), `libdrm.so.2` (`2.124.0`) trên Rockchip RV1126B, `IPGS.RemoteControl.ArmDrmAgent/Interop/LibDrmInterop.cs`

**Vấn đề:**  
Khi gọi `drmModeGetFB2` trên board RV1126B thật (`192.168.21.59`), các mảng `Handles[4]`, `Pitches[4]`, `Offsets[4]` bị đọc lệch 4 byte, làm sai buffer handle/stride khi export DMA-BUF qua `drmPrimeHandleToFD`.

**Nguyên nhân:**  
Trong header `xf86drmMode.h` của `libdrm` (`2.124.0` `aarch64`), `struct _drmModeFB2` đặt trường `uint32_t flags` (dùng cho cờ như `DRM_MODE_FB_MODIFIERS = 0x2`) ngay sau `uint64_t modifier` tại **offset 24**, trước `handles[4]` (offset 28), `pitches[4]` (offset 44), `offsets[4]` (offset 60). Định nghĩa C# ban đầu bỏ sót trường `Flags` khiến toàn bộ các mảng phía sau bị dịch ngược 4 byte.

**Cách xử lý:**  
1. Bổ sung `public uint Flags;` ngay sau `public ulong Modifier;` trong `LibDrmInterop.DrmModeFB2` (`IPGS.RemoteControl.ArmDrmAgent/Interop/LibDrmInterop.cs`).
2. Bổ sung unit test `TC_DRM_11_DrmModeFB2_LayoutMatchesLibdrm2AbiOnAarch64` trong `IPGS.RemoteControl.Tests/ArmDrmAgentTests.cs` dùng `Marshal.OffsetOf` khóa cứng offset `Modifier=16`, `Flags=24`, `Handles=28`, `Pitches=44`, `Offsets=60`.

**Lần đầu gặp:** WF-FEATURE / Step 04 `PLAN-arm64-drm-agent-2026-11-18` (2026-11-18)

---

## G045 — Màn hình remote bị đen khi bật camera trên RV1126B do kiến trúc 2 DRM Planes (`Plane 74 NV12` `zpos=0` + `Plane 59 AR24` `alpha=0` `zpos=1`) và thiếu `DRM_CLIENT_CAP_ATOMIC`

**Ngày phát hiện:** 2026-11-18  
**Môi trường:** Rockchip RV1126B-P EVB V14 (`aarch64`, `/dev/dri/card0`, CRTC `73`, `800×1280`), `ILocker.App` (`ILocker.DrmOutput.dll`), `IPGS.RemoteControl.ArmDrmAgent` (`DrmScreenCapturer.cs`, `DrmPixelConverter.cs`, `LibDrmInterop.cs`)

**Vấn đề:**  
Khi mở màn hình nhận diện khuôn mặt / camera (`FaceIdentityViewModel`) trên board `192.168.21.59`, màn hình thật vẫn hiển thị video camera live + giao diện Avalonia bình thường, nhưng luồng màn hình remote xem từ CCU lại bị đen sì tại vùng camera (hoặc toàn màn hình camera).

**Nguyên nhân:**  
1. `ILocker.App` kết xuất đồng thời bằng **2 DRM planes** trên CRTC `73`:
   - `Plane 74` (`type=0` Overlay, `zpos=0`, BT.601 limited): luồng video camera do `ILocker.DrmOutput.dll` commit trực tiếp ở định dạng **`NV12`** (`800×1280`, `pitch=832`, `offset[1]=1064960`) qua `drmModeAddFB2` + `drmModeAtomicCommit`.
   - `Plane 59` (`type=1` Primary, `zpos=1`, `pixel blend mode=0` Pre-multiplied, `alpha=65535`): lớp Avalonia UI (`AR24`, `800×1280`, `pitch=3200`) đục lỗ trong suốt `alpha=0` (`[0,0,0,0]`) tại vùng hiển thị camera để lộ `Plane 74` bên dưới.
2. Nếu capturer chỉ đọc `crtc.BufferId` (chỉ trỏ `Plane 59` Primary) hoặc không bật `DRM_CLIENT_CAP_ATOMIC = 3` khi mở `/dev/dri/card0`, driver không trả đầy đủ atomic plane properties (`FB_ID`, `CRTC_ID`, `CRTC_*`, `SRC_*`, `zpos`, `alpha`, `pixel blend mode`, `COLOR_ENCODING`, `COLOR_RANGE`). Khi đó vùng `alpha=0` (`[0,0,0,0]`) trên `Plane 59` được `JpegEncoder` mã hóa với `SKAlphaType.Opaque` thành màu đen thuần, che mất hoàn toàn camera từ `Plane 74`.

**Cách xử lý:**  
1. Bật cả `DRM_CLIENT_CAP_UNIVERSAL_PLANES = 2` và `DRM_CLIENT_CAP_ATOMIC = 3` trong `DrmScreenCapturer.TryBindActiveOutput`; cache trước `_planeIds` và `_propMetaCache` trong `Initialize()`.
2. Thu thập mọi active plane thuộc `_crtcId` (`FB_ID != 0`), sắp xếp tăng dần theo `(Zpos, PlaneId)` (`SortActivePlanes`), giữ **Fast Path** (`ShouldUseSinglePlaneFastPath`) khi chỉ có 1 plane RGB full-screen không crop/scale và `alpha == 65535`.
3. Khi có nhiều plane hoặc `NV12`/`NV21`: xóa buffer đích về đen đục `(0,0,0,255)` rồi composite từng plane theo thứ tự `zpos` bằng integer fixed-point (`DrmPixelConverter.CompositePlaneToBgra8888`, hỗ trợ cả 1 hoặc 2 GEM handles `Handles[0..1]` và các chế độ `PreMultiplied`/`Coverage`/`None`), luôn giải phóng `DrmModeFreeObjectProperties`/`DrmModeFreeFB2`/`CloseFb2Handles`/`Munmap`/`Close(primeFd)` trong `try/finally`.

**Lần đầu gặp:** WF-BUGFIX / `PLAN-arm64-drm-camera-overlay-2026-11-18` (2026-11-18)

---

## G046 — Lỗi SFTP `/home/root` không tồn tại khi SSH user `root` + treo `dpkg -i` với conffile (`/etc/default/ilocker`) nếu thiếu `DEBIAN_FRONTEND=noninteractive --force-confdef --force-confold` và chạy `sudo` khi `id -u == 0`

**Ngày phát hiện:** 2026-11-19  
**Môi trường:** Board ARM64 RV1126B (`192.168.21.59`, `192.168.21.33`), Debian GNU/Linux 13 (`trixie`), SSH user `root`, gói `ilocker` (`/etc/default/ilocker`, `ilocker-fb.service`), `IPGS.RemoteControl.CcuClient/RemoteAppInstallService.cs`, `IPGS.RemoteControl.CcuUI/Views/RemoteAppInstallWindow.axaml.cs`

**Vấn đề:**  
1. Khi cài ứng dụng qua SSH với tài khoản `root`, bước upload SFTP báo lỗi `No such file` vì hardcode `/home/root/<file>` (trong khi home của `root` là `/root`), còn lệnh cài đặt chạy `$HOME/<file>` bị lệch đường dẫn và không dọn file tạm sau cài.
2. Board Debian 13 tối giản không cài `sudo` (hoặc không cần `sudo` khi `id -u == 0`), nên mọi lệnh `sudo -S -p '' ...` thất bại ngay.
3. Gói `ilocker` có conffile `/etc/default/ilocker` đã chỉnh sửa trước trên máy đích; chạy `dpkg -i` thiếu cờ non-interactive sẽ kẹt prompt xác nhận ghi đè conffile trong phiên SSH. Ngoài ra `ilocker` chưa có trong `LinuxListAppsCommand`, `LaunchAsync` chưa ưu tiên restart systemd `.service` unit (`ilocker-fb.service`), và `OnLaunchClick` không truyền `SudoPassword`.

**Nguyên nhân:**  
- `RemoteAppInstallService.cs` trước đây giả định mọi Linux user đều có thư mục `/home/{username}`, luôn có `sudo`, và cài `.deb` tương tác bằng `dpkg -i` trần.
- `sudo` mặc định bật `env_reset` nên đặt `DEBIAN_FRONTEND=noninteractive` trước `sudo` sẽ bị nuốt mất biến môi trường.

**Cách xử lý:**  
1. Dùng `DetectIsRoot(ssh)` (`id -u == 0`): khi `isRoot == true`, bỏ hoàn toàn tiền tố `sudo -S -p ''` và không ghi mật khẩu vào STDIN (`ResolveEffectiveSudoPassword`, `RunSudoCommand(..., isRoot: isRoot)`).
2. Upload SFTP theo `sftp.WorkingDirectory` qua `ResolveLinuxUploadPath` (fallback `/tmp` nếu không hợp lệ/không tồn tại), dùng `ShellQuote.GetParentSftpPath` thay `Path.GetDirectoryName`, và xóa file tạm trong `finally` bằng `BuildLinuxCleanupUploadedFileCommand` (chỉ xóa khi `!useRemoteFile`).
3. Với non-root dùng `sudo -S -p '' env DEBIAN_FRONTEND=noninteractive dpkg --force-confdef --force-confold -i "..."`; với `root` bỏ `sudo -S -p ''`. Đã xác thực thực tế trên `192.168.21.33` với gói test có conffile sửa trước (`Keeping old config file as default.`, không kẹt prompt).
4. Thêm `ilocker` vào `LinuxListAppsCommand`, tách `LaunchAsync` (`BuildLinuxLaunchProbeCommand` + `ParseLinuxLaunchProbeResult` + `BuildLinuxServiceRestartCommand`) ưu tiên unit `.service` `enabled`/`active` (`ilocker-fb.service`), và truyền `ResolveSudoPassword` trong `RemoteAppInstallWindow.OnLaunchClick`.

**Lần đầu gặp:** WF-BUGFIX / `PLAN-fix-remote-app-install-root-2026-11-18` (2026-11-18 / verify 2026-11-19)

---

## G047 — Timeout bắt tay `SSH.NET 2026.0.0` (`mlkem768x25519-sha256`) + `OpenSSH_10.0p2 Debian 13` `PerSourcePenalties` qua cầu Wi-Fi↔Ethernet PMTUD black hole (`end0 mtu 1500`)

**Ngày phát hiện:** 2026-11-19  
**Môi trường:** Windows client (`SSH.NET 2026.0.0`) ↔ board Debian 13 `trixie` (`OpenSSH_10.0p2`, interface `end0 mtu 1500` — `192.168.21.59` / `192.168.21.33`) qua cầu Wi-Fi↔Ethernet

**Vấn đề:**  
1. Khi kết nối SSH từ Windows Wi-Fi tới board Debian 13 (`OpenSSH_10.0p2`), quá trình bắt tay SSH thỉnh thoảng bị timeout `SocketException (10060)`.
2. Nếu ứng dụng hoặc test retry kết nối SSH quá nhanh liên tiếp sau các phiên lỗi/đóng sớm, `sshd` trên Debian 13 từ chối kết nối với thông báo `"Not allowed at this time"`.

**Nguyên nhân:**  
1. `OpenSSH_10.0p2` mặc định bật các thuật toán KEX hậu lượng tử có kích thước gói bắt tay lớn (`mlkem768x25519-sha256` / `sntrup761x25519-sha512`). Qua đường truyền Wi-Fi↔Ethernet có **PMTUD black hole** (`ping -f -l 1472` mất 100% gói trong khi `ping -f -l 1400` đạt 0% loss, `end0` trên board cấu hình `mtu 1500`), gói KEX kích thước lớn vượt ngưỡng hiệu dụng đường truyền bị drop âm thầm gây timeout bắt tay (liên quan G005).
2. `OpenSSH_10.0p2` bật cơ chế `PerSourcePenalties` mặc định: nhiều kết nối từ cùng IP nguồn bị đứt/timeout hoặc đóng bất thường trong thời gian ngắn sẽ bị phạt tạm thời từ chối kết nối (`"Not allowed at this time"`).

**Cách xử lý / Khắc phục (ĐÃ XÁC NHẬN HOẠT ĐỘNG — v4.8, 2026-11-19):**  
1. **Loại bỏ PQ KEX gói lớn ngay khi khởi tạo trong `SshClientFactory.cs`:**
   - Bổ sung `PostQuantumKexPrefixes` (`"mlkem"`, `"sntrup"`), `PostQuantumKexAlgorithms` (`"mlkem768x25519-sha256"`, `"sntrup761x25519-sha512"`, `"sntrup761x25519-sha512@openssh.com"`), `IsPostQuantumKex` và `RemovePostQuantumKex(ConnectionInfo)` (có safety guard luôn giữ tối thiểu 1 thuật toán KEX; `RemoveCurve25519` cũng có guard tương tự).
   - Gọi `RemovePostQuantumKex(client.ConnectionInfo)` ngay đầu `Harden(...)` cho mọi `CreateSsh`/`CreateSftp`: Linux (`OpenSSH_10.0p2` Debian 13) đàm phán `curve25519-sha256` gói nhỏ thay cho `mlkem768x25519-sha256`; riêng `OpenSSH_for_Windows` vẫn loại thêm `curve25519*` qua `ServerIdentificationReceived` để fallback `ecdh-sha2-nistp256`.
   - **Đo thực tế qua Wi-Fi↔Ethernet trên Debian 13 (`end0 mtu 1500`):** `20/20` kết nối thành công (`5/5` SSH + `5/5` SFTP trên `192.168.21.33` và `5/5` SSH + `5/5` SFTP trên `192.168.21.59`, `SSH 430–1380 ms`, `SFTP 615–670 ms`), **20/20** đàm phán `KEX=curve25519-sha256` (so với timeout `4/4` trước khi sửa).
2. **Chống mở chồng phiên SSH metrics & đóng phiên sạch trong `ComputerStatusChecker.cs`:**
   - Bổ sung `InFlightMetricsProbes` (`ConcurrentDictionary<string, byte>`), `BuildMetricsProbeKey`, `TryBeginMetricsProbe`, `EndMetricsProbe` trong `ProbeAsync` để dedupe các lần gọi lặp/song song tới cùng `host:sshPort` (truyền `CancellationToken.None` cho scheduler của `Task.Run` + cleanup `finally` an toàn cancel), đồng thời gọi `if (ssh.IsConnected) ssh.Disconnect();` trong `finally` trước `Dispose()`.
   - **Đo thực tế `ProbeAsync` (5 lời gọi song song tới `192.168.21.33`):** `5/5` trả `Online` + đúng metrics; `journalctl -u ssh` chỉ ghi nhận **1 phiên SSH metrics duy nhất** (`sshd-session[1698]`) mở và đóng sạch, **0** `Timeout before authentication` / `exceeded LoginGraceTime` / `PerSourcePenalties`.
3. **Khuyến nghị vận hành bổ sung:** Không retry SSH dồn dập (0ms) khi đường truyền lỗi và cân nhắc dùng dây LAN trực tiếp hoặc hạ MTU nếu vẫn gặp tác vụ gửi gói lớn qua cầu Wi-Fi↔Ethernet có PMTUD black hole (tham khảo thêm G005).

**Lần đầu gặp:** WF-BUGFIX / Step 03 `PLAN-fix-remote-app-install-root-2026-11-18` (2026-11-19) — **Đã khắc phục triệt để:** `PLAN-fix-ssh-pq-kex-pmtud-2026-11-19` (2026-11-19)

---

## G048 — Sụt FPS thảm hại (`1.2 fps`) khi bật camera trên ARM64 RV1126B do vòng lặp đọc từng pixel trực tiếp từ DMA-BUF `mmap` Uncached / Write-Combined

**Ngày phát hiện:** 2026-11-19  
**Môi trường:** Rockchip RV1126B-P (`4× Cortex-A53 @ 1608 MHz`, `986.8 MiB` RAM, `800×1280` `DSI-1`), Debian GNU/Linux 13 (`trixie`), `IPGS.RemoteControl.ArmDrmAgent` (`Capture/DrmScreenCapturer.cs`, `Capture/DrmPixelConverter.cs`)

**Vấn đề:**  
Khi màn hình Kiosk ở trạng thái tĩnh/Home (1 plane RGB), `ArmDrmAgent` stream đạt `14.57–14.7 fps`. Nhưng ngay khi mở màn hình camera (`FaceIdentityViewModel`, `ILocker.App` + `rkipc`), tốc độ stream qua CCU tụt thảm hại xuống chỉ còn **`1.2 fps`**, dù CPU không chạy tác vụ encode nặng bất thường.

**Nguyên nhân:**  
1. Khi bật camera, CRTC `73` kích hoạt **2 DRM planes** (`Plane 74 NV12` `800×1280`, `pitch=832`, `zpos=0` + `Plane 59 AR24` `800×1280`, `pitch=3200`, `zpos=1`), khiến `DrmScreenCapturer` chuyển từ fast-path `Buffer.MemoryCopy` (`CopyBgraRows`) sang nhánh multi-plane `CompositePlaneToBgra8888`.
2. Trên Rockchip RV1126B, vùng nhớ `mmap` ánh xạ từ `primeFd` DMA-BUF là **Uncached / Write-Combined**. Các vòng lặp đọc từng pixel/byte trực tiếp từ `mapPtr` (`yRow[sx]`, `uvRow[uvIdx]`, `sU32[xMap[i]]`) hứng độ trễ bus bộ nhớ cực lớn: tốn **`352.82–356.13 ms`** (`~355 ms`) cho `Plane 74 NV12` + **`165.83–229.13 ms`** (`~190 ms`) cho `Plane 59 AR24` (~`522–555 ms/frame` chỉ riêng compositing → `1.2 fps`), đồng thời giữ khóa `primeFd`/`mmap` suốt hơn nửa giây mỗi khung.

**Cách xử lý / Khắc phục (ĐÃ XÁC NHẬN HOẠT ĐỘNG trên `192.168.21.59`, 2026-11-19):**  
1. **Cached DMA-BUF Staging (`DrmPixelConverter.CopyMappedRowsToStaging` + `DrmScreenCapturer._stagingBuffer0`/`_stagingBuffer1`):**
   - Dùng `TryComputeDestinationClipAndSourceRowRange` tính dải hàng nguồn `[minSy..maxSy]` thực sự cần hiển thị, sau đó dùng **`Buffer.MemoryCopy`** (tận dụng `memcpy` NEON tuần tự) chép dải hàng vào hai buffer tái sử dụng `_stagingBuffer0` (tối đa `3.91 MiB`, dùng chung tuần tự giữa các plane) và `_stagingBuffer1` (tối đa `0.51 MiB` cho chroma UV) → tăng RAM cố định tối đa **`+4.41 MiB`**, `0` allocation LOH/frame, dọn sạch trong `Dispose()`.
2. **Đóng `primeFd`/`Munmap`/`DMA_BUF_IOCTL_SYNC` NGAY trước khi xử lý pixel:**
   - Mọi thao tác chuyển đổi màu/alpha blending chỉ được phép chạy trên mảng cached `_stagingBuffer0`/`_stagingBuffer1` **SAU KHI** đã chạy `IoctlDmaBufSync(END|READ)`, `Munmap`, `Close(primeFd)`, `CloseFb2Handles` / `DrmModeFreeFB2` trong `finally` (giữ tối đa `1` `primeFd` mở tại một thời điểm, `0` leak FD/DMA-BUF).
3. **1:1 Unscaled Fast-Paths & Hoãn `ClearToOpaqueBlack`:**
   - Trong `CompositePlaneToBgra8888Core`, khi unscaled 1:1 và `plA == 255`: nhánh `CompositeYuvRows1To1` xử lý cặp 2 pixel `NV12`/`NV21` bỏ `xMap`, nhánh `CompositeRgbRows1To1` đọc `ulong` 2 pixel bỏ qua vùng `alpha == 0` / chép khối `0xFF000000_FF000000UL` cho `AR24`/`XR24`, và chỉ gọi `ClearToOpaqueBlack` khi plane đáy không `CoversScreenOpaquely`.
4. **Kết quả đo thực tế trên `192.168.21.59`:**
   - Luồng camera-on tăng từ `1.2 fps` lên **`6.88 FPS`** (client) / **`7.1 fps`** (board `Perf`) trong phiên sạch (`6.15 FPS` / `6.5 fps` khi kèm SSH probe giữa phiên) — nhanh hơn **~5.7×–5.9×** dưới tải nền `ILocker.App` (`~54.5%` CPU) + `rkipc` (`~27.3%` CPU); luồng Idle Home đạt **`14.57 FPS`** / **`14.7 fps`**; `fd_count` ổn định (`144 -> 144`), `dmabuf = 0`, `VmRSS` ổn định (`79800 -> 60856 kB`), `ArmDrmE2ETests` **9/9 PASS**, `C14-ArmDrm` **22/22 PASS**.

**Lần đầu gặp:** WF-FEATURE / WF-PERF `PLAN-arm64-drm-camera-fps-opt-2026-11-19` (2026-11-19)

---

## G049 — `LD_LIBRARY_PATH=/oem/usr/lib` trên RV1126B làm crash `libSkiaSharp.so`, Avalonia DRM ghi đè in-place `Plane 59 AR24` (`95.74%` không đổi `FbId`), và Tier 1 Multi-Core + NEON + `libturbojpeg.so` 2-stage pipeline nâng Camera-On lên `14.03–14.43 FPS` (Home `27.79 FPS`)

**Ngày phát hiện:** 2026-11-19  
**Môi trường:** Rockchip RV1126B-P (`192.168.21.59`, `4× Cortex-A53 @ 1608 MHz`, `986.8 MiB` RAM, `800×1280` `DSI-1`), Debian GNU/Linux 13 (`trixie`), `/oem/usr/lib/libturbojpeg.so` (`libjpeg-turbo 2.0.2` ARM64 NEON), `IPGS.RemoteControl.ArmDrmAgent`

**Vấn đề & 3 Phát hiện Thực nghiệm trên Phần cứng (`192.168.21.59`):**  
1. **Bẫy xung đột ABI `LD_LIBRARY_PATH=/oem/usr/lib` làm crash `libSkiaSharp.so`:**
   - Trên firmware Rockchip RV1126B, thư viện nén JPEG tăng tốc NEON nằm tại `/oem/usr/lib/libturbojpeg.so`. Tuy nhiên thư mục `/oem/usr/lib` cũng chứa bản `/oem/usr/lib/libfreetype.so.6` cũ của Rockchip SDK.
   - Nếu thêm `LD_LIBRARY_PATH=/oem/usr/lib` vào environment của `ipgs-remote-agent.service`, dynamic linker của Debian 13 sẽ nạp `/oem/usr/lib/libfreetype.so.6` thay vì `/lib/aarch64-linux-gnu/libfreetype.so.6` khi `libSkiaSharp.so` nạp `/lib/aarch64-linux-gnu/libfontconfig.so.1`, gây lỗi `DllNotFoundException: Unable to load shared library 'libSkiaSharp' ... undefined symbol: FT_Set_Var_Design_Coordinates`.
2. **Avalonia LinuxFramebuffer/DRM ghi đè (mutate in-place) `Plane 59 AR24` mà không đổi `FbId`:**
   - Đo telemetry thực nghiệm trên `101` khung hình Camera-On (`FaceIdentityViewModel`) cho thấy `Plane 59 AR24` chỉ xoay vòng 2 framebuffer `[97, 100]` với `fbId_change_rate = 53.00%`, nhưng trong các khung giữ nguyên `FbId` thì tỷ lệ nội dung pixel thay đổi thực tế là **`sameFb_mutation_rate = 95.74% (45/47)`** (`Plane 74 NV12` có `sameFb_mutation_rate = 100.00% (24/24)`). Do đó **tuyệt đối không được** cache hay skip bước staging `Plane 59`/`Plane 74` chỉ dựa trên `FbId`.
3. **Nút cổ chai tuần tự sau G048 (`6.88 FPS` / `~141 ms/frame`) và giới hạn vật lý của bus DMA-BUF:**
   - Sau khi G048 đưa dữ liệu vào RAM cached, chu trình tuần tự 1 luồng vẫn tốn `~141 ms/frame`: `stageNv12` (`14.6 ms`) + `convNv12` scalar (`27.8 ms`) + `stageAr24` (`34.9 ms`) + `blendAr24` (`8.3 ms`) + `FrameChangeDetector` (`4.6 ms`, luôn `100% changed` khi bật camera) + `SkiaSharp EncodeJpeg` (`44.3 ms`).

**Cách xử lý / Khắc phục (ĐÃ XÁC NHẬN HOẠT ĐỘNG trên `192.168.21.59`, 2026-11-19):**  
1. **Nạp `libturbojpeg.so` theo đường dẫn tuyệt đối (`ArmDrmTurboJpegEncoder.cs`):**
   - **TUYỆT ĐỐI KHÔNG** đặt `LD_LIBRARY_PATH=/oem/usr/lib` trong systemd service (đã kiểm chứng `/proc/<pid>/environ`).
   - Dùng `NativeLibrary.TryLoad("/oem/usr/lib/libturbojpeg.so", out _libHandle)` (`libturbojpeg.so` chỉ phụ thuộc `libc.so.6` và `ld-linux-aarch64.so.1` chuẩn), gọi `tjCompress2` (`TJPF_BGRX = 3`, `TJSAMP_420 = 2`, `TJFLAG_FASTDCT | TJFLAG_NOREALLOC`) hạ thời gian nén JPEG `800×1280 Q70` từ `44.30 ms` xuống **`~9–18.9 ms`**, đồng thời giữ `JpegEncoder` (`SkiaSharp`) làm fallback tự động an toàn.
2. **Vector hóa ARM64 NEON (`AdvSimd.Arm64`) & 4× `ulong` Sparse-Alpha (`DrmPixelConverter.cs`):**
   - Vector hóa `CompositeYuvRows1To1` bằng `AdvSimd.Arm64` (`Vector128<int>`, 8 pixel/lượt, khớp bit-exact **0/4,096,000 byte** với scalar) và unroll 4× `ulong` (8 pixel/lượt) trong `CompositeRgbRows1To1` để nhảy qua 92.97% vùng `alpha == 0` của `Plane 59`.
3. **Song song hóa Đa nhân (`convNv12_NEON ∥ stageAr24` + `ArmDrmPipelinedBroadcaster` 2-stage `Capture ∥ Encode` + `SkipChangeDetection = hasYuv`):**
   - Trong `DrmScreenCapturer.cs`: tách riêng `_yuvStagingY`/`_yuvStagingUv` và `_rgbStagingBuffer`; ngay sau khi `Plane 74 NV12` đóng xong `primeFd`, đẩy `CompositeStagedPlane(NV12)` sang persistent worker thread `_yuvWorkerThread` chạy **song song** với `TryStagePlane(Plane 59 AR24)` trên DRM thread, và gắn `SkipChangeDetection = hasYuv` (bỏ qua `FrameChangeDetector` khi camera bật, giữ nguyên tiết kiệm `0 KB/s` khi Home tĩnh).
   - Trong `ArmDrmPipelinedBroadcaster.cs`: chạy 2-stage async pipeline với 2 buffer ping-pong `_pixelBuffers[0..1]` (`_freeSlots` capacity 2 ↔ `_encodeQueue` capacity 1) để giấu toàn bộ Stage 2 (`libturbojpeg.so` `~9 ms`) song song với Stage 1 (`CaptureIntoBuffer`).
4. **Kết quả đo thực tế trên `192.168.21.59`:**
   - **Idle Home (`Plane 59 AR24` động):** tăng từ `14.57 FPS` lên **`27.79 FPS` client / `27.3 fps` board `Perf`** (tăng **~1.91×**).
   - **Camera-On (`Plane 74 NV12` + `Plane 59 AR24`):** đạt **`14.03–14.43 FPS` ổn định** (`13.91 FPS` Run 1 `24.01s`, `14.03 FPS` Run 2 `24.02s`, `14.25–14.43 FPS` warm windows, đỉnh **`15–16 fps`**, multi-viewer 2 client đồng thời đạt **`13.07 FPS` client / `13.2 fps` board**) — nhanh hơn **>2.05×–2.07×** so với `6.88 FPS` (G048) và **~11.7×–11.9×** so với `1.2 fps` ban đầu, chạm ngưỡng giới hạn vật lý của bus đọc DMA-BUF uncached (`stageNv12 ~28ms + stageAr24 ~35ms + ioctl ~2ms = ~65–70ms/frame`); `dmabuf_count = 0`, `VmRSS = 63,424 kB` (`~61.9 MiB`), `ArmDrmE2ETests` **9/9 PASS**, `C14-ArmDrm` **28/28 PASS**.

**Lần đầu gặp:** WF-FEATURE / WF-PERF `PLAN-arm64-drm-tier1-15fps-opt-2026-11-19` (2026-11-19)

---

## G050 — Lỗi rớt kết nối SFTP `10054 WSAECONNRESET` (`0 bytes`) khi upload `.deb` `141 MB` qua cầu Wi-Fi↔Ethernet PMTUD Black Hole (`end0 mtu 1500` quảng bá `TCP MSS = 1460`) & lỗi `10060 WSAETIMEDOUT` sau 19s khi `UninstallAsync` (`dpkg -P ilocker`) xoá `/opt/ilocker` lúc `ilocker-fb.service` đang mở camera/MPP/NPU gây hard-reset board

**Ngày phát hiện:** 2026-11-19  
**Môi trường:** Windows client (`SSH.NET 2026.0.0`, Wi-Fi MTU 1500) ↔ board Rockchip RV1126B-P EVB V14 (`root@192.168.21.33`, Debian GNU/Linux 13 `trixie`, `OpenSSH_10.0p2`, interface `end0 mtu 1500`) qua cầu Wi-Fi↔Ethernet có PMTUD Black Hole ở ngưỡng `> 1466` B (`ping -f -l 1438` 0% loss, `ping -f -l 1472` 100% loss); `IPGS.RemoteControl.CcuClient` (`SshClientFactory.cs`, `RemoteAppInstallService.cs`), `IPGS.RemoteControl.CcuUI` (`RemoteAppInstallWindow.axaml.cs`)

**Vấn đề:**  
1. **Upload SFTP gói `ilocker_latest_arm64_1.deb` (`148,862,548` bytes = `141.97 MB`) bị treo ở `0 bytes` và đứt kết nối sau đúng 19 giây:**  
   Ứng dụng báo lỗi Winsock `10054 WSAECONNRESET` (`"An existing connection was forcibly closed by the remote host."`), đồng thời để lại tiến trình `/usr/lib/openssh/sftp-server` mồ côi trên board giữ file `/root/ilocker_latest_arm64_1.deb (deleted)` ở `Size: 0`.
2. **Gỡ cài đặt `UninstallAsync("ilocker")` (`dpkg -P ilocker`) báo lỗi sau đúng 19 giây ở bước dọn shortcut `.desktop` dù `dpkg -P` đã hoàn tất 100%:**  
   Sau khi `dpkg -P ilocker` đã ghi `status not-installed ilocker:arm64 <none>`, tại bước `[11:50:52] 🧹 Đang dọn dẹp các shortcut (.desktop) còn sót lại...`, ứng dụng treo đúng 19 giây rồi ném lỗi Winsock `10060 WSAETIMEDOUT` (`"A connection attempt failed because the connected party did not properly respond after a period of time, or established connection failed because connected host has failed to respond."`).

**Nguyên nhân gốc rễ (Đã xác thực bằng chứng thực nghiệm trên `root@192.168.21.33`):**  
1. **Root Cause #1 — SFTP Upload `141 MB` đụng PMTUD Black Hole ở `Size: 0` do `end0 mtu 1500` quảng bá `TCP MSS = 1460` và `SftpClient.BufferSize = 32 KB`:**
   - Dù đã loại bỏ thuật toán KEX hậu lượng tử (`G047`) giúp bắt tay SSH/SFTP gói nhỏ thành công, interface `end0` trên board vẫn có `mtu 1500`, nên kernel Linux quảng bá `TCP MSS = 1460` trong gói `SYN-ACK`.
   - `SshClientFactory.CreateSftp` trước đây giữ nguyên `BufferSize = 32 KB` (`32,768` bytes) mặc định của `SSH.NET`. Ngay sau khi `sftp.UploadFile` gửi `SSH_FXP_OPEN` (tạo file `0 byte` trên đĩa) và bắt đầu bơm các gói `SSH_FXP_WRITE`, Windows TCP stack phân mảnh luồng ghi thành các IP packet `1500` bytes (`DF=1`). Toàn bộ các gói `1500` bytes này bị cầu Wi-Fi↔Ethernet drop 100% (`> 1466` B).
   - Sau ~19 giây Windows TCP retransmission timeout, khối `finally` của `InstallAsync` dùng phiên `ssh` điều khiển (vẫn sống vì chỉ gửi gói nhỏ) chạy `rm -f '/root/ilocker_latest_arm64_1.deb'` (làm file trong `/proc/<pid>/fd/3` của `sftp-server` biến thành `(deleted)` ở `Size: 0`), còn socket SFTP bị đóng cưỡng bức với lỗi `10054 WSAECONNRESET`.
2. **Root Cause #2 — Xoá `/opt/ilocker` khi `ilocker-fb.service` (`ILocker.App`) đang mở camera/MPP/NPU/DRM gây hard-reset board ngay lúc chạy 5 lệnh `find` tuần tự không timeout:**
   - Khi `dpkg -P ilocker` (và các lệnh `rm -rf /opt/ilocker`) xoá binary/thư viện native đang mmap trong lúc `ILocker.App` (`ilocker-fb.service`) vẫn đang chạy và giữ file descriptors phần cứng camera/MPP/NPU/DRM trên RV1126B, board bị hard-reset ngay thời điểm `dpkg -P` vừa hoàn tất (`12:50:51`) và bước dọn shortcut `.desktop` vừa bắt đầu (`12:50:52`).
   - Vì `UninstallAsync` trước đây chạy 5 lệnh `RunSudoCommand` rời rạc tuần tự không có `CommandTimeout`, không bọc best-effort cho bước dọn dẹp phụ sau khi `dpkg -P` đã trả về `0`, và không có cơ chế reconnect verify trạng thái package, phiên SSH bị treo chờ TCP retransmission suốt 19 giây rồi văng `SocketException (10060)`, báo gỡ cài đặt thất bại dù package đã được gỡ sạch trên đĩa.

**Cách xử lý / Khắc phục (ĐÃ XÁC NHẬN HOẠT ĐỘNG trên `root@192.168.21.33`, 2026-11-19):**  
1. **Tự động hạ nóng MTU (`TryClampLinuxMtuForLargeTransfer`) trên phiên `ssh` điều khiển trước khi mở SFTP + Cấu hình `SftpClient` an toàn PMTUD & Retry 3 lần:**
   - Trong `RemoteAppInstallService.InstallAsync`, trước khi kết nối `SftpClient`, gọi `TryClampLinuxMtuForLargeTransfer` (`BuildLinuxPmtudMtuClampCommand`: dò interface default route qua `ip -4 route show default` và chạy `ip link set dev "$iface" mtu 1400` nếu `mtu > 1400`) ngay trên phiên `ssh` điều khiển gói nhỏ đang mở sẵn. Nhờ đó Linux quảng bá `TCP MSS = 1360` trong `SYN-ACK` của kết nối SFTP kế tiếp, giữ mọi gói IP `<= 1400` B đi lọt 100% qua cầu Wi-Fi↔Ethernet.
   - Trong `SshClientFactory.Harden<T>`: đặt `KeepAliveInterval = 15s` cho mọi `BaseClient`, và với `SftpClient` đặt `BufferSize = DefaultSftpBufferSize` (`4096u`, hạ xuống `PmtudSafeSftpBufferSize = 1024u` khi retry) cùng `OperationTimeout = 3m`.
   - Bổ sung `IsTransientSshOrNetworkException` và `ExecuteUploadWithRetry` / `UploadLinuxInstallerWithRetry` (tối đa 3 lần thử; nếu gặp `10054`/`10060`/`SshConnectionException`, tự kết nối lại `ssh` điều khiển, clamp lại MTU `1400`, hạ `BufferSize` xuống `1024u` và upload lại; khối `finally` tự reconnect `ssh` nếu cần để luôn `rm -f` sạch file tạm).
2. **Dừng systemd service trước khi `dpkg -P` / `dpkg -i`, gộp bước dọn dẹp post-purge best-effort có timeout `20s`, và tự verify khi rớt mạng cuối phiên:**
   - Trước khi chạy `dpkg -P` (và trước `dpkg -i` khi nâng cấp gói `ilocker`), chạy `BuildLinuxPreUninstallStopServicesCommand` dừng toàn bộ systemd service đang chạy của package (`ilocker-fb.service`) kèm `sync`, triệt tiêu hoàn toàn hiện tượng hard-reset board khi xoá/ghi đè `/opt/ilocker`.
   - Gộp 5 lệnh dọn `.desktop`/`/opt` sau `dpkg -P` thành 1 lệnh duy nhất `BuildLinuxPostUninstallCleanupCommand` với `commandTimeout = 20s` bọc trong `try/catch` best-effort (`ExecuteLinuxUninstallCore`), đồng thời bổ sung `TryVerifyPackagePurgedAfterDrop` (`BuildLinuxPackageInstalledCheckCommand`) để nếu kết nối đứt đúng giây cuối của `dpkg -P` thì tự kết nối lại kiểm tra package đã purge xong chưa.
   - Tự động gọi `LoadInstalledPackagesAsync()` trong `RemoteAppInstallWindow.axaml.cs` ngay sau khi cài hoặc gỡ thành công.
3. **Kết quả kiểm chứng E2E thực tế trên `root@192.168.21.33` với gói thật `ilocker_latest_arm64_1.deb` (`148,862,548` bytes = `141.97 MB`):**
   - **Install (`141.97 MB`):** Tự động hạ `end0` MTU từ `1500` xuống `1400` (`MTU_BEFORE=1500` → `MTU_AFTER=1400`), upload `141.97 MB` (`0%` → `100%`) với **0 lỗi `10054`**, cài đặt `ilocker (0.1.0.20261119040336)`, xoá sạch file tạm (`UPLOADS_LEFT=NONE`), khởi động `ilocker-fb.service` (`SVC_ACTIVE=active`).
   - **List & Uninstall (`ilocker`):** `ListInstalledAppsAsync` trả về `[ilocker, python3.13, vim-common]`; `UninstallAsync("ilocker")` dừng `ilocker-fb.service` + `sync`, hoàn tất `dpkg -P ilocker` và dọn sạch `.desktop`/`/opt/ilocker` trong **`34.22 s`** với **0 lỗi `10060`** và **0 reboot board** (`uptime` liên tục), `ListInstalledAppsAsync` sau gỡ chỉ còn `[python3.13, vim-common]`.
   - **Re-Install & Launch:** Cài lại `ilocker_latest_arm64_1.deb` (`141.97 MB`) + `LaunchAsync("ilocker")` thành công (`SVC_ACTIVE=active`, `PS_SFTP=NONE`, `UPLOADS_LEFT=NONE`).

**Lần đầu gặp:** WF-BUGFIX / `PLAN-fix-remote-app-install-drop-2026-11-19` (2026-11-19)

---

## G051 — Upload SFTP `4 KB` (`DefaultSftpBufferSize = 4096u`) phình CPU `sftp-server` lên `93.9%` (`207 MB` RSS, `~0.095 MB/s` / `~25 phút` cho `141.97 MiB`) trên ARM64 RV1126B — chuyển sang `ScpClient` (`64 KB` buffer + `TryClampLinuxMtuForLargeTransfer` `MTU=1400`) với fallback `SftpClient` (`32 KB` → `1 KB`) đạt `3.43 MB/s` (`41.382 s`, ~36× nhanh hơn)

**Ngày phát hiện:** 2026-11-19  
**Môi trường:** Windows client (`SSH.NET 2026.0.0`) ↔ board Rockchip RV1126B-P EVB V14 (`root@192.168.21.33`, Debian GNU/Linux 13 `trixie`, `OpenSSH_10.0p2`, interface `end0` clamp từ `mtu 1500` → `1400`); `IPGS.RemoteControl.CcuClient` (`SshClientFactory.cs`, `RemoteAppInstallService.cs`)

**Vấn đề:**  
Sau khi khắc phục lỗi rớt kết nối `10054` bằng `TryClampLinuxMtuForLargeTransfer` (`MTU = 1400`) và hạ `DefaultSftpBufferSize = 4096u` (`4 KB`), việc upload gói `ilocker_latest_arm64_1.deb` (`148,862,548` bytes = `141.97 MiB`) qua `SftpClient.UploadFile` tuy không còn rớt `0 bytes`, nhưng tốc độ tụt thảm hại xuống chỉ còn **`~0.095 MB/s`** (**`~25 phút`** cho `141.97 MiB`), thậm chí có phiên bị kẹt ở `~29.17 MB` (`30,591,974` bytes) sau ~18 phút.

**Nguyên nhân gốc rễ:**  
- Với `BufferSize = 4096u` (`4 KB`), `SSH.NET SftpClient.UploadFile` phải băm `148.86 MB` thành **~36.340 gói `SSH_FXP_WRITE` / `SSH_FXP_STATUS` khứ hồi** tuần tự qua kênh SFTP.
- Trên board nhúng ARM64 RV1126B, tiến trình `/usr/lib/openssh/sftp-server` phải xử lý hàng chục nghìn packet SFTP nhỏ và hàng đợi request, khiến CPU của `sftp-server` phình lên **`93.9%`** và bộ nhớ **RSS tăng vọt lên `207 MB`**, gây nghẽn cổ chai nặng cả CPU lẫn I/O.
- Ngược lại, `ScpClient` (`SSH.NET 2026.0.0`) truyền luồng thô trực tiếp qua `SSH_MSG_CHANNEL_DATA` (`scp -t`) không có overhead đóng/mở frame `SSH_FXP_WRITE`/`SSH_FXP_STATUS` từng block `4 KB`.

**Cách xử lý / Khắc phục (ĐÃ XÁC NHẬN HOẠT ĐỘNG trên `root@192.168.21.33`, 2026-11-19):**  
1. **Ưu tiên `ScpClient` (`64 KB` buffer) làm kênh upload chính:**
   - Trong `SshClientFactory`: thêm `DefaultScpBufferSize = 65536u` (`64 KB`), `CreateScp(...)` (`OperationTimeout = 5 phút`, `KeepAliveInterval = 15s`, `RemotePathTransformation.ShellQuote`, kết hợp `Harden<T>`).
   - Trong `RemoteAppInstallService`: tách `ResolveLinuxUploadDirectory`, `UploadInstallerViaScp`, và `ExecuteLinuxUploadWithFallback` — luôn gọi `TryClampLinuxMtuForLargeTransfer` (`MTU = 1400` trên tầng TCP) trước, rồi upload bằng `ScpClient` (`64 KB`).
2. **Nâng `DefaultSftpBufferSize` lên `32768u` (`32 KB`) làm kênh dự phòng (Fallback):**
   - Nhờ `TryClampLinuxMtuForLargeTransfer` đã xử lý PMTUD Black Hole ở tầng TCP (`MTU = 1400` → `TCP MSS = 1360`), `SftpClient` không còn bị drop bởi cầu Wi-Fi↔Ethernet ở buffer `32 KB`. Chỉ hạ xuống `PmtudSafeSftpBufferSize = 1024u` khi SFTP gặp lỗi mạng tạm thời cần retry.
3. **Kết quả kiểm chứng E2E thực tế trên `root@192.168.21.33` (`ilocker_latest_arm64_1.deb` = `148,862,548` bytes = `141.97 MiB`):**
   - Reset `end0` về `mtu 1500` (`MTU_BEFORE: mtu 1500`) trước khi chạy `InstallAsync`.
   - `InstallAsync` tự clamp `end0` về `mtu 1400` (`MTU_AFTER: mtu 1400`), upload hoàn toàn qua **SCP (`64 KB`)** không cần fallback SFTP: `0%` (`14:06:50.320`) → `100%` (`14:07:31.702`) trong **`41.382 s`** (`42.8 s` toàn pha SCP), tốc độ duy trì **`3.43 MB/s`** (`3.32 MB/s` trung bình pha) — **nhanh gấp ~36×** so với `~25 phút` (`~0.095 MB/s`) của `4 KB` SFTP, **`0` bloat `sftp-server`**, tổng `InstallAsync` (`upload + dpkg -i + post-install`) `151.224 s`, `UPLOADS_LEFT: NONE`, `ilocker-fb`: `active`.

**Lần đầu gặp:** WF-FEATURE / `PLAN-fast-scp-upload-192-168-21-33-2026-11-19` (2026-11-19)

---

## G052 — "Cài lại remote" / restart agent trên Lubuntu headless làm cửa sổ remote đen tới khi reboot: `pcmanfm-qt --desktop` + `lxqt-panel` do agent bật lại nằm trong cgroup `ipgs-remote-agent.service` nên bị systemd giết theo

**Ngày phát hiện:** 2026-11-26
**Môi trường:** Lubuntu (LXQt/SDDM) KHÔNG cắm màn hình, ZcuAgent chạy bằng systemd user service (`KillMode` mặc định = `control-group`)

**Vấn đề:**
Cài remote lần đầu bình thường. Bấm "Cài lại remote" (hoặc "Khởi động lại Remote Agent", hoặc agent tự restart sau crash) → mở remote chỉ thấy màn hình đen; khởi động lại máy đích thì hết.

**Nguyên nhân:**
1. Máy headless khởi động ở `1024x768` → `HeadlessResolutionAdapter` nâng lên `1920x1080_60.00` rồi làm mới LXQt (G041): `pkill` desktop/panel của lxqt-session rồi tự bật lại bằng `nohup pcmanfm-qt --desktop` / `nohup lxqt-panel` từ trong agent.
2. `nohup` không đổi cgroup → hai tiến trình này thuộc cgroup của `ipgs-remote-agent.service`. Installer `systemctl --user stop/restart` → systemd giết sạch cgroup → desktop + panel chết theo. lxqt-session không biết đến 2 tiến trình này nên không bật lại.
3. Agent mới lên: màn hình đã `1920x1080` → không áp lại; `HasUndersizedLxqtWindows` không thấy cửa sổ desktop/panel nào (đã chết) → không làm mới → chỉ còn nền đen của root window. Reboot → lxqt-session tự bật lại desktop/panel.
4. Lần cài đầu không bị vì trước đó chưa có agent nào "giữ" desktop/panel; máy có màn hình thật không bị vì không qua nhánh làm mới LXQt.

**Cách xử lý:**
1. `HeadlessResolutionAdapter.BuildLxqtRefreshBashScript`: bật desktop/panel qua `systemd-run --user --scope` (scope riêng, không thuộc cgroup agent); không dùng được `systemd-run` thì lùi về `nohup`.
2. `LxqtShellRestorer` + installer Linux: trước khi stop agent ghi nhận desktop/panel đang chạy (`pgrep -x` + đọc `/proc/<pid>/cmdline`, KHÔNG dùng `pgrep -f` vì tự khớp dòng lệnh bash của SSH); sau `systemctl --user restart` bật lại đúng cái đã mất (lo lượt cài lại đầu tiên khi agent cũ còn giữ desktop/panel). Cái vốn không chạy (Kiosk đã tắt panel/desktop) thì không đụng tới.
3. Kiểm tra nhanh trên máy đích: `systemctl --user status ipgs-remote-agent` — mục `CGroup:` KHÔNG được có `pcmanfm-qt`/`lxqt-panel`.

**Lần đầu gặp:** WF-BUGFIX / Cửa sổ remote đen sau khi cài lại remote, reboot máy đích thì hết (2026-11-26)

---

## G053 — Linux `/proc/<pid>/comm` cắt tên tiến trình còn 15 ký tự (`TASK_COMM_LEN=16`) khiến `pkill -x lxqt-globalkeysd` / `pgrep -x lxqt-globalkeysd` luôn trả về 0 match

**Ngày phát hiện:** 2026-11-26
**Môi trường:** Lubuntu 22.04/24.04 (`procps-ng` `pgrep`/`pkill`), `scripts/lubuntu-kiosk/2-configure-system.sh`

**Vấn đề:**
Khi khoá/mở khoá phím tắt LXQt (`~/.config/lxqt/globalkeyshortcuts.conf`) rồi gọi `pkill -u "$USER" -x lxqt-globalkeysd` và kiểm tra `! pgrep -u "$USER" -x lxqt-globalkeysd`, tiến trình `lxqt-globalkeysd` đang chạy không hề bị dừng mà lại spawn thêm một tiến trình `lxqt-globalkeysd` thứ hai, khiến daemon cũ vẫn giữ grab `Super_L` / `Control+Alt+T` / `Meta+R`.

**Nguyên nhân:**
Kernel Linux giới hạn `TASK_COMM_LEN = 16` byte (tối đa **15 ký tự** + `\0`) trong `/proc/<pid>/comm`. Tên binary `lxqt-globalkeysd` dài **16 ký tự**, nên `comm` bị cắt còn `"lxqt-globalkeys"`. Lệnh `pgrep -x` / `pkill -x` so khớp theo `comm`, vì vậy pattern 16 ký tự `lxqt-globalkeysd` luôn trượt (0 match). Trong khi đó dùng `pgrep -f` lại dễ tự khớp chính dòng lệnh SSH bash (xem G052).

**Cách xử lý:**
Dò theo prefix `pgrep -u "$_uid" '^lxqt-globalkeys'` (15 ký tự, không dùng `-f`) rồi đọc `argv[0]` từ `/proc/$p/cmdline` kiểm tra `lxqt-globalkeysd|*/lxqt-globalkeysd` trước khi `kill` / kiểm tra respawn.

**Lần đầu gặp:** WF-BUGFIX / `PLAN-fix-kiosk-panel-winkey-reboot-2026-11-26` (STEP 1.2 Tech Lead Review, 2026-11-26)

---

## G054 — Bật lại `lxqt-panel` / `lxqt-globalkeysd` / `pcmanfm-qt` từ SSH hoặc `ZcuAgent` thiếu `XDG_CONFIG_DIRS` / `XDG_DATA_DIRS` / `XDG_MENU_PREFIX=lxqt-` làm panel mất config Lubuntu và `mainmenu` báo thiếu `lxqt-applications.menu`

**Ngày phát hiện:** 2026-11-27
**Môi trường:** Lubuntu 22.04/24.04 (LXQt), `scripts/lubuntu-kiosk/1-install-software.sh`, `2-configure-system.sh`, `HeadlessResolutionAdapter.cs`, `LxqtShellRestorer.cs`

**Vấn đề:**
Khi bỏ ẩn panel hoặc khởi động lại `lxqt-panel` / `lxqt-globalkeysd` / `pcmanfm-qt --desktop` từ phiên SSH non-interactive hoặc `ipgs-remote-agent.service` (`ZcuAgent`), `lxqt-panel` hiện giao diện mặc định trống/sai cấu hình Lubuntu và bấm phím Windows (`Super_L`) mở `mainmenu` không nạp được `lxqt-applications.menu`.

**Nguyên nhân:**
Các biến `XDG_CONFIG_DIRS` (`/etc/xdg/xdg-Lubuntu:/etc/xdg`), `XDG_DATA_DIRS`, `XDG_MENU_PREFIX=lxqt-`, `XDG_SESSION_DESKTOP`, `XDG_CONFIG_HOME`, `XDG_DATA_HOME`, `QT_QPA_PLATFORMTHEME` do `startlxqt` nạp vào `systemd --user` environment không tồn tại trong môi trường SSH / service (và không tự động truyền qua `systemd-run --user --scope` nếu chưa export ở tiến trình gọi).

**Cách xử lý:**
Nạp an toàn dưới `set -e` (không dùng `eval`, luôn double-quote `export "${k}=${v}"` + `|| true`) cả 7 biến trên từ `systemctl --user show-environment 2>/dev/null || true` kèm fallback `export XDG_MENU_PREFIX="${XDG_MENU_PREFIX:-lxqt-}"` trong `_x11_env_init()` (`1-install-software.sh`, `2-configure-system.sh`), `HeadlessResolutionAdapter.BuildX11AndDbusEnvPrelude()`, và `LxqtShellRestorer.BuildRestoreCommand()`.

**Lần đầu gặp:** WF-BUGFIX / `PLAN-fix-lxqt-xdg-env-2026-11-27` (2026-11-27)

---

## G055 — Lệch EOL `w/lf` vs `w/crlf` giữa `scripts/` và `CcuUI/Resources/scripts/` trên Windows `core.autocrlf=true` khi `.gitattributes` chỉ khai báo 1 chiều

**Ngày phát hiện:** 2026-12-07
**Môi trường:** Git for Windows (`core.autocrlf=true`), `.gitattributes`, `scripts/**` ↔ `IPGS.RemoteControl.CcuUI/Resources/scripts/**`, `IPGS.RemoteControl.Tests/OsScriptTests.cs` (`C12-Lubuntu`)

**Vấn đề:**
Sau khi `git merge` hoặc `git checkout` nhánh mới trên máy Windows bật `core.autocrlf=true`, mặc dù 100% các cặp tệp giữa `scripts/` và `IPGS.RemoteControl.CcuUI/Resources/scripts/` có cùng mã băm blob SHA-1 (`i/lf`) trong Git object database (`HEAD`), bộ kiểm thử hồi quy `C12-Lubuntu` vẫn gãy 2 ca:
1. `LubuntuTargetTests.LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly` báo `1-install-software.sh chứa CRLF`.
2. `ScriptPackagingTests.BundledScripts_AreIdenticalToSourceScripts` báo `khác nội dung` trên `linux-kiosk/*.sh`, `linux-deb/build-deb.sh`, `linux-kiosk/Kiosk-Setup.desktop`, `windows-tools/KioskDeployTool.ps1`.
Ngoài ra, khi build/publish `CcuUI`, các script `.sh` đóng gói kèm theo bị chèn `\r` (`CRLF`), gây lỗi `$'\r': command not found` nếu chạy trực tiếp trên máy Linux đích (`D-LNX-01`).

**Nguyên nhân gốc rễ:**
1. `.gitattributes` cũ chỉ có duy nhất 1 dòng `scripts/linux-kiosk/*.sh text eol=lf` — áp dụng 1 chiều cho `scripts/linux-kiosk/*.sh` nhưng bỏ sót toàn bộ cây đối xứng `IPGS.RemoteControl.CcuUI/Resources/scripts/**`, bỏ sót `lubuntu-kiosk/*.sh`, `linux-deb/*.sh`, `*.desktop`, `*.py`, `*.ps1`, `*.bat`, `*.cmd`.
2. Dưới `core.autocrlf=true`, Git ghi `scripts/linux-kiosk/*.sh` ra đĩa là `w/lf`, trong khi `CcuUI/Resources/scripts/linux-kiosk/*.sh` và mọi file `.sh`/`.desktop`/`.ps1` vừa được Git cập nhật khi merge bị chuyển sang `w/crlf` (còn các file ở `scripts/` tồn tại trên đĩa với `w/lf` từ trước merge không bị chạm tới thì giữ nguyên `w/lf`), làm lệch byte trên working tree dù index SHA-1 giống hệt nhau.

**Cách xử lý (ĐÃ XÁC NHẬN HOẠT ĐỘNG):**
1. Khai báo quy tắc EOL tường minh theo đuôi tệp trong `.gitattributes` gốc để áp dụng đối xứng 100% cho cả `scripts/**`, `IPGS.RemoteControl.CcuUI/Resources/scripts/**` và thư mục gốc trên mọi OS:
   - Linux / POSIX / Python: `*.sh text eol=lf`, `*.desktop text eol=lf`, `*.service text eol=lf`, `*.py text eol=lf`.
   - Windows PowerShell / Batch / Config: `*.ps1 text eol=crlf`, `*.bat text eol=crlf`, `*.cmd text eol=crlf`, `*.ini text eol=crlf`, `*.xml text eol=crlf` (Git chỉ chuẩn hóa `\r\n` ↔ `\n`, giữ nguyên 3-byte UTF-8 BOM ở đầu `*.ps1` có tiếng Việt theo G033 và Pure ASCII của `*.bat`/`*.cmd`).
2. Khi vừa cập nhật `.gitattributes`, `git checkout -- <path>` thông thường có thể bỏ qua các tệp mà stat cache cho là sạch; cần xóa tệp working-tree (`git ls-files scripts IPGS.RemoteControl.CcuUI/Resources/scripts | Remove-Item -Force`) rồi chạy `git checkout -- scripts IPGS.RemoteControl.CcuUI/Resources/scripts` (kèm `git add --renormalize`) và xác nhận bằng `git ls-files --eol`.

**Lần đầu gặp:** WF-BUGFIX / `BUG-001` & `D-LNX-01` tại cổng QA Bước 2.1 của `PLAN-merge-tamth-standardize-branches-2026-12-07` (2026-12-07)
