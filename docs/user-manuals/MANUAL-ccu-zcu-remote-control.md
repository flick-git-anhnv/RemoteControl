# Hệ Thống Remote Control CCU–ZCU — Hướng Dẫn Sử Dụng

**Phiên bản:** 2.0 — Hỗ trợ CCU Windows/Linux, Multi-Remote Sidebar, Kiosk 3 HĐH & ARM64 DRM
**Ngày cập nhật:** 2026-12-03
**Biên soạn:** KZTEK Documentation Team

> Tài liệu hướng dẫn sử dụng đầy đủ cho **Phiên bản 2.0**, áp dụng cho phần mềm trung tâm **CCU** chạy trên cả **Windows x64** và **Linux x64** (`bash ./run-ccu.sh`), cùng **3 dòng máy đích**: **ZCU Linux (Ubuntu GNOME / Lubuntu LXQt)**, **Máy đích Windows 10/11 (`WinAgent` / `KztekWinSetup`)** và **Board Linux ARM64 DRM (`ArmDrmAgent`)**.
>
> Các giá trị IP, tên máy, Token xuất hiện trong ảnh chỉ mang tính minh họa — thay bằng thông tin thật của hệ thống bạn.

---

## Mục Lục

1. [Giới thiệu](#1-giới-thiệu)
   - 1.1 Hệ thống Remote Control CCU–ZCU là gì
   - 1.2 Tài liệu này dành cho ai — bạn nên đọc phần nào
   - 1.3 Thuật ngữ & quy ước
   - 1.4 Sơ đồ tổng quan hoạt động
2. [Yêu cầu hệ thống](#2-yêu-cầu-hệ-thống)
   - 2.1 Máy CCU (Windows x64 & Linux x64)
   - 2.2 Máy đích (Ubuntu / Lubuntu, Windows 10/11, ARM64 DRM)
   - 2.3 Mạng & cổng kết nối

**PHẦN 1 — SỬ DỤNG PHẦN MỀM CCU (dành cho Người vận hành)**

3. [Bắt đầu với ứng dụng CCU](#3-bắt-đầu-với-ứng-dụng-ccu)
   - 3.1 Khởi động ứng dụng (Windows & Linux)
   - 3.2 Màn hình chính — Danh sách máy tính
4. [Quản lý danh sách máy tính](#4-quản-lý-danh-sách-máy-tính)
   - 4.1 Thêm máy tính mới / Sửa thông tin máy (+ cảnh báo trùng IP)
   - 4.2 Thêm nhiều máy theo dải IP (4 bước)
   - 4.3 Quét mạng tìm máy tự động
   - 4.4 Xóa máy khỏi danh sách
5. [Điều khiển màn hình từ xa](#5-điều-khiển-màn-hình-từ-xa)
   - 5.1 Kết nối và xem màn hình một máy (gồm 5.1.7 Phím tắt & phím vật lý, 5.1.8 Chọn màn hình, 5.1.9 Gửi/nhận file, 5.1.10 Chất lượng hình tự điều chỉnh)
   - 5.2 Điều khiển nhiều máy cùng lúc — Multi-Remote Dashboard
6. [Quản lý file & thực thi lệnh từ xa](#6-quản-lý-file--thực-thi-lệnh-từ-xa)
   - 6.1 Trình quản lý file qua SFTP
   - 6.2 Chạy lệnh từ xa qua SSH ⚙️ nâng cao
   - 6.3 Thao tác hàng loạt trên nhiều máy ⚙️ nâng cao
   - 6.4 Lập lịch công việc định kỳ — Cron ⚙️ nâng cao
7. [Giám sát hệ thống](#7-giám-sát-hệ-thống)
   - 7.1 Theo dõi sức khỏe máy
   - 7.2 Xem thông tin cấu hình máy ZCU
8. [Đánh thức & kiểm tra máy từ xa](#8-đánh-thức--kiểm-tra-máy-từ-xa)
   - 8.1 Wake-on-LAN — bật máy ZCU từ xa
   - 8.2 Kiểm tra trạng thái kết nối
9. [Triển khai & cài đặt từ xa ⚙️ nâng cao](#9-triển-khai--cài-đặt-từ-xa-️-nâng-cao)
   - 9.1 Trình hướng dẫn cài Remote Agent từ xa
   - 9.2 Cài ứng dụng lên máy ZCU từ xa
   - 9.3 Triển khai chế độ Kiosk
10. [Bản quyền phần mềm](#10-bản-quyền-phần-mềm)
    - 10.1 Nhập & kích hoạt bản quyền
    - 10.2 Câu hỏi khi bản quyền không hợp lệ

**PHẦN 2 — TRIỂN KHAI ZCU (dành cho Kỹ thuật viên)**

11. [Chuẩn bị máy ZCU trước khi cài đặt](#11-chuẩn-bị-máy-zcu-trước-khi-cài-đặt)
    - 11.1 Yêu cầu phần cứng & hệ điều hành
    - 11.2 Kiểm tra và chuyển phiên làm việc sang X11
    - 11.3 Cài đặt & bật SSH server
    - 11.4 Kiểm tra kết nối mạng giữa CCU và ZCU
    - 11.5 Checklist trước khi cài
12. [Cài đặt ZcuAgent](#12-cài-đặt-zcuagent)
    - 12.1 Cách 1 — Cài từ xa bằng phần mềm CCU (khuyến nghị)
    - 12.2 Cách 2 — Cài thủ công bằng script setup-zcu-agent.sh
    - 12.3 Vị trí file sau khi cài
    - 12.4 Cấu hình appsettings.json
    - 12.5 Quản lý dịch vụ systemd
    - 12.6 Kiểm tra sau cài đặt
    - 12.7 Gỡ cài đặt / Nâng cấp
13. [Khóa & bảo mật hệ thống](#13-khóa--bảo-mật-hệ-thống)
    - 13.1 Khóa SSH
    - 13.2 Token ZcuAgent
    - 13.3 Sinh cặp khóa bản quyền bằng công cụ KeyGen ⚙️ nội bộ KZTEK
    - 13.4 Quy trình cấp & kích hoạt bản quyền
    - 13.5 Khuyến nghị bảo mật khi triển khai
    - 13.6 Mã hóa kết nối (TLS)

14. [Câu hỏi thường gặp (FAQ)](#14-câu-hỏi-thường-gặp-faq)
15. [Liên hệ hỗ trợ](#15-liên-hệ-hỗ-trợ)

Phụ lục A — Ghi chú về ảnh minh họa

---

## 1. Giới thiệu

### 1.1 Hệ thống Remote Control CCU–ZCU là gì

Hệ thống Remote Control CCU–ZCU của KZTEK cho phép một máy trung tâm (**CCU** — chạy **Windows x64** hoặc **Linux x64**) theo dõi và điều khiển từ xa nhiều máy trạm (**ZCU** chạy Ubuntu/Lubuntu, **máy Windows 10/11**, hoặc **board Linux ARM64 DRM**) trong cùng mạng LAN hoặc qua VPN. Từ phần mềm CCU, bạn có thể:

- Xem và điều khiển màn hình máy đích như đang ngồi trực tiếp trước máy (hỗ trợ phím ảo, phím vật lý, chọn màn hình, TLS, HUD hiệu năng mạng).
- Theo dõi nhiều máy cùng lúc trên lưới **Tự động**, **2x2**, **3x3**, lưới tùy chỉnh hoặc **Thẻ Tab** kèm thanh **Danh sách máy** bên phải.
- Duyệt & truyền file hai khung, chạy lệnh SSH, giám sát CPU/RAM/ổ cứng và thao tác hàng loạt.
- Cài đặt Remote Agent (tự nhận diện HĐH, tự tắt màn hình ảo `eDP-1` trên Linux) và thiết lập chế độ **Kiosk** cho cả 3 hệ điều hành (Ubuntu GNOME, Lubuntu LXQt, Windows 10/11).

### 1.2 Tài liệu này dành cho ai — bạn nên đọc phần nào

| Bạn là ai | Nên đọc |
|---|---|
| **Người vận hành hằng ngày** — dùng phần mềm CCU trên Windows để theo dõi/điều khiển các máy ZCU | **Phần 1** (chương 3–10). Các mục gắn nhãn ⚙️ nâng cao chỉ dùng khi được kỹ thuật viên hướng dẫn |
| **Kỹ thuật viên triển khai** — cài đặt ZcuAgent lên máy Linux tại hiện trường, cấp phát bản quyền | **Phần 2** (chương 11–13) + chương 9 (cài từ xa) + chương 10 (bản quyền) |

### 1.3 Thuật ngữ & quy ước

| Thuật ngữ | Ý nghĩa |
|---|---|
| **CCU** | Máy trung tâm chạy Windows, cài phần mềm điều khiển `IPGS.RemoteControl.CcuUI` |
| **ZCU** / **Máy khách** | Máy trạm chạy Ubuntu Linux được điều khiển từ xa |
| **ZcuAgent** / **Remote Agent** | Phần mềm chạy ngầm trên máy ZCU, nhận lệnh điều khiển từ CCU |
| **Token** | Mã bảo mật dùng chung giữa CCU và ZCU — hai bên phải nhập giống nhau mới kết nối được |
| **SSH** | Kênh quản trị an toàn tới máy ZCU — dùng cho quản lý file, chạy lệnh, cài đặt từ xa |
| **SFTP** | Kênh truyền file an toàn chạy trên nền SSH |
| **Wake-on-LAN (WoL)** | Kỹ thuật bật nguồn máy tính từ xa qua mạng, cần biết địa chỉ MAC của máy |

Quy ước trình bày trong tài liệu:

- Tên nút/menu in đậm đúng nguyên văn trên giao diện, ví dụ: nhấn **+ Thêm máy tính**.
- `> **Lưu ý:**` — thông tin cần biết thêm.
- `> ⚠️ **Cảnh báo:**` — rủi ro mất dữ liệu hoặc bảo mật.
- `⚙️ nâng cao` — chức năng dành cho kỹ thuật viên, người vận hành cân nhắc trước khi dùng.
- Các giá trị ví dụ như `192.168.1.x`, `<tên người dùng>`, `••••••` chỉ mang tính minh họa — thay bằng thông tin thật của hệ thống bạn.

### 1.4 Sơ đồ tổng quan hoạt động

![Sơ đồ kiến trúc tổng quan hệ thống KZTEK Remote Control v2.0](screenshots/architecture-overview-v2.png)
*Hình 0: Sơ đồ kiến trúc tổng quan hệ thống KZTEK Remote Control v2.0 — CCU (Windows/Linux) kết nối tới 3 nhóm máy đích qua TCP 17600 (TLS), TCP 22 (SSH/SFTP) và UDP 9 (WoL)*

Một máy CCU quản lý được nhiều máy đích thuộc cả 3 nhóm nền tảng. Mỗi máy đích cần cài Remote Agent tương ứng (`ZcuAgent`, `WinAgent` hoặc `ArmDrmAgent`) và nên bật SSH server để sử dụng đầy đủ các tính năng quản trị từ xa.

---

## 2. Yêu cầu hệ thống

### 2.1 Máy CCU (Windows x64 & Linux x64)

| Nền tảng | Yêu cầu tối thiểu | Ghi chú gói bàn giao |
|---|---|---|
| **Windows x64** (`win-x64`) | Windows 10 / Windows 11 (64-bit), **.NET 8 Runtime (x64)** (`dotnet --list-runtimes`), màn hình từ 1366×768 (khuyến nghị 1920×1080) | Chạy `IPGS.RemoteControl.CcuUI.exe` (~350.5 MB). Danh sách máy lưu tại `%APPDATA%\iPGS\RemoteControl\profiles.json` |
| **Linux x64** (`linux-x64`) | Ubuntu 22.04/24.04 hoặc Lubuntu x64 có môi trường đồ họa (**X11 / Wayland**). **Không cần cài sẵn .NET** (gói self-contained) | Chạy `bash ./run-ccu.sh` (~316.1 MB). Danh sách máy lưu tại `~/.config/iPGS/RemoteControl/profiles.json` |

> **Lưu ý:** Mật khẩu SSH và Token được mã hóa theo từng máy (DPAPI trên Windows). Không chép file `profiles.json` từ máy Windows sang máy Linux hoặc máy Windows khác vì không giải mã được — hãy nhập lại hoặc dùng nút **Lấy token của máy đích** trên máy mới.

### 2.2 Máy đích (3 dòng thiết bị được hỗ trợ)

| Nhóm máy đích | Hệ điều hành & môi trường | Agent & cách cài |
|---|---|---|
| **ZCU Linux (x64)** | Ubuntu Desktop 22.04/24.04 (GNOME Shell — phiên **X11 / Xorg**) hoặc Lubuntu (LXQt/Openbox) | `ZcuAgent` — cài từ xa qua nút **Cài remote** hoặc script `setup-zcu-agent.sh` |
| **Máy đích Windows** | Windows 10 / Windows 11 (64-bit) | `WinAgent` — cài từ xa qua nút **Cài remote** (SSH) hoặc bộ cài USB `KztekWinSetup` |
| **Board Linux ARM64** | Linux ARM64 dùng trực tiếp **DRM/KMS** (không cần X11/Wayland) | `ArmDrmAgent` — cài từ xa qua nút **Cài remote** (SSH) |

### 2.3 Mạng & cổng kết nối

| Cổng | Giao thức | Dùng cho | Ghi chú |
|---|---|---|---|
| **17600** | TCP (TLS) | Kênh điều khiển màn hình giữa CCU và Remote Agent | Cổng mặc định, có thể đổi khi cài đặt |
| **22** | TCP (SSH/SFTP) | Quản lý file, chạy lệnh, giám sát, cài Agent & thiết lập Kiosk từ xa | Cổng SSH tiêu chuẩn |
| **9** | UDP | Wake-on-LAN (bật nguồn máy từ xa) | Cần bật WoL trong BIOS và điền MAC |

> **Lưu ý:** Máy CCU và các máy đích phải nhìn thấy nhau trong mạng LAN (ping được). Nếu mạng có tường lửa hoặc đi qua VPN, cần mở 2 cổng TCP trên và cấu hình đúng `AllowedClientIPs` khi cài Agent.

---

# PHẦN 1 — SỬ DỤNG PHẦN MỀM CCU
*(dành cho Người vận hành)*

---

## 3. Bắt đầu với ứng dụng CCU

### 3.1 Khởi động ứng dụng (Windows & Linux)

#### Trên máy CCU Windows x64 (`win-x64`)
**Bước 1:** Xóa (hoặc đổi tên) thư mục bản cũ nếu nâng cấp, rồi chép **nguyên** thư mục `win-x64\` vào máy (ví dụ `C:\KZTEK\RemoteControl\`). Đảm bảo máy đã cài **.NET 8 Runtime (x64)** (kiểm tra bằng `dotnet --list-runtimes`). Nếu tải qua Zalo/trình duyệt, chạy PowerShell trong thư mục app: `Get-ChildItem -Recurse | Unblock-File`.

**Bước 2:** Nhấp đúp tệp **`IPGS.RemoteControl.CcuUI.exe`** để mở ứng dụng.

#### Trên máy CCU Linux x64 (`linux-x64`)
**Bước 1:** Chép **nguyên** thư mục `linux-x64\` sang máy Ubuntu/Lubuntu x64 (ví dụ `~/KZTEK/RemoteControl/`). Bản Linux là gói **self-contained**, **không cần cài .NET**.

**Bước 2:** Mở Terminal ngay trong thư mục đó (cần môi trường đồ họa X11 hoặc Wayland) và chạy:

```bash
bash ./run-ccu.sh
```

Script `run-ccu.sh` tự động cấp quyền thực thi (`chmod +x`) cho `IPGS.RemoteControl.CcuUI` (phòng khi chép qua USB/ZIP làm mất quyền) rồi khởi chạy ứng dụng.

**Kết quả mong đợi:** Cửa sổ **"IPGS Remote Control — Danh sách máy"** hiện ra ngay — đây là màn hình chính của phần mềm. Không có màn hình đăng nhập trung gian.

Nếu đây là lần đầu sử dụng, danh sách máy còn trống ("Chưa có máy nào trong danh sách — Bấm 'Thêm máy' hoặc 'Thêm nhiều máy' để thêm máy đích."):

![Màn hình chính khi chưa có máy nào](screenshots/connection-entry-empty.png)
*Hình 1: Màn hình chính lần đầu mở — danh sách trống, kèm gợi ý thêm máy mới*

### 3.2 Màn hình chính — Danh sách máy tính

**Mục đích:** Đây là nơi làm việc trung tâm — quản lý danh sách máy đích (Linux / Windows / ARM64), xem nhanh trạng thái kết nối, tài nguyên và mở mọi chức năng khác của phần mềm.

**Cách mở:** Tự mở khi khởi động ứng dụng.

#### 3.2.1 Bố cục màn hình

![Màn hình chính giao diện mới v2.0](screenshots/connection-entry-v2.png)
*Hình 2: Màn hình chính IPGS Remote Control (`ConnectionEntryWindow` v2.0) — thanh tiêu đề, thanh tìm kiếm/lọc, dòng nhắc SSH, bảng 5 cột, và thanh Kết nối nhanh*

Màn hình chính gồm các khu vực từ trên xuống dưới:

| Khu vực | Nội dung |
|---|---|
| **Thanh tiêu đề** (nền tím than) | Logo & tên **IPGS Remote Control** + 3 nút: **Remote nhiều máy**, **Thêm nhiều máy**, **+ Thêm máy** |
| **Thanh tìm kiếm & lọc** | Ô **Tìm theo tên hoặc IP…**, ô tick **Chọn tất cả**, bộ lọc **Tất cả máy** / **Gần đây** |
| **Dòng nhắc SSH** (nền xanh nhạt) | Nhắc nút **Cài remote** / **Thiết lập Kiosk** tự bật khi máy đích có SSH, kèm sẵn câu lệnh cài `openssh-server` |
| **Bảng danh sách máy** (5 cột) | Ô tick chọn + cột **MÁY** (tên, ghi chú), **ĐỊA CHỈ** (IP, cổng), **KẾT NỐI** (chấm SSH, Remote, `Lần cuối`), **TÀI NGUYÊN** (CPU/RAM/Disk), **THAO TÁC** |
| **Thanh thao tác hàng loạt** (nền tối, hiện khi có máy được tick) | "Đã chọn N máy tính" + nút **Xóa máy đã chọn** và **Thao tác hàng loạt…** |
| **Thanh "Kết nối nhanh"** (dưới cùng) | Nhập `IP (192.168.x.x)`, cổng `17600`, `Token`, ô tick **Lưu vào danh sách** và nút **Kết nối** |

#### 3.2.2 Ý nghĩa trạng thái máy

Trên mỗi thẻ máy có 2 chấm tròn trạng thái, phần mềm tự kiểm tra định kỳ:

| Chấm | Màu xanh | Màu đỏ | Màu xám |
|---|---|---|---|
| **SSH** | Máy có SSH, sẵn sàng cho quản lý file/lệnh/cài đặt | Không kết nối được SSH | Đang kiểm tra |
| **Remote** | ZcuAgent đang chạy, sẵn sàng kết nối màn hình | Không thấy ZcuAgent | Đang kiểm tra |

Khi máy online, cạnh tên máy còn hiển thị thêm các ô nhỏ CPU / RAM / Ổ cứng cập nhật tự động.

Khi máy **offline**, các nút thao tác cần kết nối (Kết nối, ⚡ Cài remote, 📁 Quản lý File...) bị mờ đi, không bấm được:

![Máy offline với các nút bị mờ](screenshots/connection-entry-offline.png)
*Hình 3: Máy không kết nối được — chấm trạng thái đỏ, các nút thao tác bị mờ (không bấm được)*

#### 3.2.3 Các nút thao tác trên từng máy

Mỗi dòng máy có cụm **THAO TÁC** ở bên phải gồm **1 nút chính + 2 nút biểu tượng + menu `⋯`**:

| Nút / Mục | Chức năng | Điều kiện bật |
|---|---|---|
| **Kết nối** *(hoặc **Cài remote**)* | Mở màn hình điều khiển từ xa (mục 5.1) khi Remote Agent đã chạy; tự chuyển thành **Cài remote** (mục 9.1) khi chưa có Agent | **Kết nối**: chấm **Remote** xanh; **Cài remote**: chấm **SSH** xanh |
| Icon **Terminal (`>_`)** | Mở **File (SFTP) & lệnh (SSH)** (chương 6) | Chấm **SSH** xanh |
| Icon **Biểu đồ** | Mở **Giám sát CPU / RAM / ổ đĩa** (mục 7.1) | Chấm **SSH** xanh |
| Menu **`⋯` (Thao tác khác)** | **Cài / gỡ app** (mục 9.2), **Thiết lập Kiosk** (mục 9.3), **Cấu hình IP**, **Cài lại remote**, **Khởi động lại Remote Agent**, **Gỡ remote**, **Sửa thông tin** (mục 4.1), **Xóa máy** (mục 4.4) | Nhóm quản trị cần chấm **SSH** xanh; Sửa/Xóa luôn bật |

> **Lưu ý:** Ngoài nút **Kết nối**, bạn cũng có thể **nhấp đúp** vào dòng máy để mở màn hình điều khiển từ xa.

#### 3.2.4 Tìm kiếm và lọc danh sách

**Bước 1:** Gõ tên máy hoặc địa chỉ IP vào ô **Tìm theo tên hoặc IP…** phía trên danh sách.

**Kết quả mong đợi:** Danh sách được lọc ngay khi gõ, chỉ hiển thị các máy khớp từ khóa.

![Tìm kiếm máy theo từ khóa](screenshots/connection-entry-search.png)
*Hình 4: Danh sách được lọc theo từ khóa đã gõ vào ô tìm kiếm*

**Bước 2 (tùy chọn):** Nhấp nút **Gần đây** để chỉ xem những máy đã kết nối gần nhất; nhấp **Tất cả máy** để quay về danh sách đầy đủ.

![Tab Lịch sử gần đây](screenshots/connection-entry-tab-recent.png)
*Hình 5: Bộ lọc Gần đây — hiển thị các máy đã kết nối gần nhất*

#### 3.2.5 Chọn nhiều máy để thao tác hàng loạt

**Bước 1:** Tick vào ô vuông ở đầu dòng của từng máy (hoặc tick **Chọn tất cả** trên thanh công cụ).

**Kết quả mong đợi:** Thanh màu tối hiện ra ở cạnh dưới, thông báo "Đã chọn N máy tính" cùng 2 nút **Xóa máy đã chọn** và **Thao tác hàng loạt…** (chi tiết tại mục 6.3).

![Đã chọn nhiều máy](screenshots/connection-entry-bulk-selected.png)
*Hình 6: Đã tick chọn 2 máy — thanh thao tác hàng loạt hiện ra ở cạnh dưới*

#### 3.2.6 Kết nối nhanh (không cần lưu trước)

Dùng khi muốn kết nối ngay tới một máy chưa có trong danh sách.

**Bước 1:** Ở thanh **Kết nối nhanh:** dưới cùng màn hình, gõ địa chỉ IP của máy (ví dụ `192.168.1.x`) vào ô đầu tiên.

**Bước 2:** Giữ nguyên cổng `17600` (hoặc sửa nếu máy đích dùng cổng khác).

**Bước 3:** Gõ Token của máy đích vào ô **Token**.

**Bước 4:** Muốn lưu máy này vào danh sách cho lần sau, giữ nguyên ô tick **Lưu danh sách** (mặc định đã bật).

**Bước 5:** Nhấn **Kết nối**.

![Thanh Kết nối nhanh đã điền thông tin](screenshots/connection-entry-quick-filled.png)
*Hình 7: Thanh Kết nối nhanh đã điền IP, cổng và Token, sẵn sàng bấm Kết nối*

**Kết quả mong đợi:** Cửa sổ điều khiển màn hình từ xa mở ra (xem mục 5.1).

> **Lưu ý:** Nếu bỏ trống ô IP rồi bấm **Kết nối**, phần mềm sẽ không làm gì (không có thông báo lỗi). Hãy kiểm tra đã điền IP trước khi bấm.

---

## 4. Quản lý danh sách máy tính

### 4.1 Thêm máy tính mới / Sửa thông tin máy

**Mục đích:** Nhập hoặc chỉnh sửa thông tin một máy đích: tên gợi nhớ, địa chỉ IP, tài khoản SSH (hỗ trợ kiểm tra SSH và lấy Token tự động), cổng TCP, Token và địa chỉ MAC.

**Cách mở:**
- Thêm mới: từ màn hình chính, nhấn **+ Thêm máy** (góc trên bên phải).
- Sửa: nhấn nút **`⋯`** trên dòng máy → chọn **Sửa thông tin**.

#### 4.1.1 Các trường thông tin

Cửa sổ **"Thông tin máy tính"** được chia thành 2 khối rõ ràng:

| Khối / Trường | Ý nghĩa | Bắt buộc? |
|---|---|---|
| **Khối 1 — Thông tin Máy tính & SSH (Lấy Token tự động)** | | |
| **Tên máy tính** | Tên gợi nhớ hiển thị trong danh sách (ví dụ: `Trạm P01`) | Nên điền |
| **Địa chỉ IP máy đích** | Địa chỉ IP của máy đích trong mạng LAN (ví dụ `192.168.1.x`) | Cần cho kết nối |
| **SSH user** / **SSH password** / **Cổng SSH** | Tài khoản SSH của máy đích (mặc định cổng `22`) | Cần cho quản trị & lấy token |
| **Kiểm tra SSH** | Thử đăng nhập SSH ngay (chưa cần Lưu) và tự nhận diện HĐH máy đích (Linux / Windows) | Tùy chọn |
| **Lấy token của máy đích** | Đọc tự động Token & Cổng TCP từ cấu hình Remote Agent đang cài trên máy đích qua SSH | Tùy chọn |
| **Khối 2 — Thông số Remote Agent & Cấu hình bổ sung** | | |
| **Token** | Shared-secret token — tự động điền qua SSH hoặc nhập tay | Cần cho kết nối |
| **Cổng TCP** | Cổng Remote Agent — mặc định `17600` | Có sẵn |
| **Địa chỉ MAC** | Dạng `XX:XX:XX:XX:XX:XX` — dùng cho Wake-on-LAN (mục 8.1) | Không |
| **Ghi chú** | Ghi chú vị trí, mô tả tùy ý | Không |

#### 4.1.2 Kiểm tra trùng địa chỉ IP khi Lưu

Khi bạn nhấn **Lưu**, phần mềm tự động kiểm tra xem địa chỉ IP vừa nhập đã tồn tại ở máy khác trong danh sách chưa (không phân biệt chữ hoa/thường). Nếu bị trùng, phần mềm **chặn lưu** và hiển thị cảnh báo đỏ ngay trong cửa sổ cùng hộp thoại **"Trùng địa chỉ IP"**:

> `IP "192.168.1.101" đã tồn tại trong danh sách máy (Trạm Cổng Vào 01) — vui lòng nhập IP khác.`

![Cảnh báo trùng địa chỉ IP khi thêm/sửa máy](screenshots/computer-edit-duplicate-ip.png)
*Hình 8: Cửa sổ Thông tin máy tính (`ComputerEditWindow`) hiển thị cảnh báo đỏ khi nhập trùng địa chỉ IP đã có trong danh sách*

#### 4.1.3 Các bước thêm & sửa máy

**Bước 1:** Nhấn **+ Thêm máy** (hoặc **`⋯` → Sửa thông tin**).
**Bước 2:** Nhập **Tên máy tính**, **Địa chỉ IP máy đích** và thông tin SSH (**SSH user**, **SSH password**, **Cổng SSH**).
**Bước 3 (khuyến nghị):** Nhấn **Kiểm tra SSH** để xác nhận kết nối SSH; nếu máy đích đã cài sẵn Remote Agent, nhấn **Lấy token của máy đích** để tự động điền **Token** và **Cổng TCP**.
**Bước 4:** Nhấn **Lưu** (hoặc **Hủy bỏ** để thoát).

### 4.2 Thêm nhiều máy theo dải IP (`BulkAddComputersWindow`)

**Mục đích:** Tạo nhanh danh sách nhiều máy theo dải IP liên tiếp (tối đa 254 máy/lượt, tự động bỏ qua `.0`/`.255` và tách riêng các IP đã có sẵn trong danh sách), quét kiểm tra cổng SSH/Remote, tự động đăng nhập SSH lấy Token hàng loạt và thêm vào danh sách chỉ trong 4 bước.

**Cách mở:** Màn hình chính → nhấn **Thêm nhiều máy** (góc trên bên phải).

![Cửa sổ Thêm nhiều máy theo dải IP](screenshots/bulk-add-computers-v2.png)
*Hình 9: Cửa sổ Thêm nhiều máy (`BulkAddComputersWindow`) với thanh 4 bước trên tiêu đề, cột trái cố định không cuộn và bảng máy bên phải*

Thanh bước ở góc trên bên phải hướng dẫn đúng **4 bước** (`1 Dải IP` › `2 Quét` › `3 SSH & token` › `4 Thêm`):

| Bước | Khu vực thao tác | Hướng dẫn chi tiết |
|---|---|---|
| **1. Dải IP** | Cột trái — thẻ **Dải IP** | Nhập **Tiền tố tên** (mặc định `PC`, tự đánh số nối tiếp các máy đã có), **IP bắt đầu**, chọn chế độ **Đến IP** hoặc **Số máy**, rồi nhấn **+ Tạo danh sách**. (Thẻ **Đăng nhập chung** ngay bên dưới cho phép nhập sẵn `SSH user`, `SSH password`, `Token` — bỏ trống = tự lấy, `Cổng TCP` rồi nhấn **Áp dụng cho các dòng**.) |
| **2. Quét** | Cột phải — nút **Quét** | Quét đồng thời cổng SSH (`22`) và cổng Remote (`17600`) của tất cả máy mới. **Các máy không phản hồi cả hai cổng sẽ tự động được loại bỏ khỏi bảng** và đánh số lại tên tự sinh. Dùng bộ lọc **Tất cả / SSH được / Đã cài remote** để xem nhanh. |
| **3. SSH & token** | Cột phải — nút **Kiểm tra & lấy token** | Đăng nhập SSH hàng loạt vào các máy thấy SSH để đọc Token & Cổng của Remote Agent đã cài (hoặc bấm icon làm mới từng dòng). |
| **4. Thêm** | Chân cửa sổ | Tick chọn các dòng muốn lưu rồi nhấn **Thêm máy đã chọn**, hoặc nhấn **Thêm tất cả** để lưu toàn bộ các máy đang hiển thị trong bảng. |

### 4.3 Quét mạng tìm máy tự động

**Mục đích:** Tự động dò cả dải mạng LAN để tìm những máy đã cài Remote Agent, thay vì gõ tay từng IP. Phần mềm xác nhận bằng "bắt tay" giao thức thật nên kết quả tin cậy (không chỉ dò cổng mở).

**Cách mở:** Màn hình chính → nhấn **🔍 Quét mạng...**

![Cửa sổ Quét mạng khi mở](screenshots/network-scan-default.png)
*Hình 11: Cửa sổ Quét mạng — nhập dải IP, cổng Agent mặc định 17600, trạng thái "Sẵn sàng quét."*

**Các bước thực hiện:**

**Bước 1:** Ở ô **Dải IP cần quét**, gõ **3 số đầu của dải IP kèm dấu chấm cuối** — ví dụ máy bạn có IP `192.168.1.101` thì gõ `192.168.1.` (phần mềm sẽ tự quét từ `.1` đến `.254`). Không gõ nguyên IP của một máy.

**Bước 2:** Giữ nguyên **Cổng Agent** `17600` (hoặc sửa theo hệ thống của bạn).

**Bước 3:** Nhấn **🔍 Bắt đầu quét**.

**Kết quả mong đợi:** Thanh tiến trình chạy, dòng trạng thái hiển thị tiến độ quét:

![Đang quét mạng](screenshots/network-scan-scanning.png)
*Hình 12: Thanh tiến trình đang chạy trong lúc quét dải mạng*

Khi tìm thấy máy, mỗi máy hiện thành một thẻ gồm tên máy, địa chỉ IP, độ phân giải màn hình và nút **Thêm**:

![Kết quả quét mạng tìm thấy máy ZCU](screenshots/network-scan-results.png)
*Hình 13: Quét xong — tìm thấy 1 máy đã cài ZcuAgent: thẻ kết quả hiển thị tên agent, địa chỉ IP và độ phân giải màn hình (máy đã có trong danh sách nên nút hiển thị "✓ Đã thêm")*

**Bước 4:** Nhấn **Thêm** trên máy muốn lưu → cửa sổ "Thông tin máy tính" (mục 4.1) mở ra với thông tin điền sẵn, bổ sung Token/SSH rồi **Lưu**.

**Bước 5:** Nhấn **Đóng** khi xong.

> **Lưu ý:** Nếu quét xong mà danh sách vẫn hiện "Chưa tìm thấy máy nào", hãy kiểm tra: máy ZCU đã bật chưa, đã cài ZcuAgent chưa (Phần 2), và cổng nhập ở Bước 2 có đúng không.

### 4.4 Xóa máy khỏi danh sách

**Bước 1:** Nhấn **`⋯` → Xóa máy** trên dòng máy cần loại bỏ (hoặc tick nhiều máy rồi bấm **Xóa máy đã chọn**).

**Kết quả:** Máy bị xóa khỏi danh sách **ngay lập tức**.

> ⚠️ **Cảnh báo:** Thao tác xóa máy **không có hộp thoại hỏi lại** — bấm là xóa ngay. Nếu lỡ xóa nhầm, bạn phải thêm lại máy bằng **+ Thêm máy tính** (mục 4.1) và nhập lại toàn bộ thông tin. Việc xóa chỉ ảnh hưởng danh sách trên máy CCU, không tác động gì đến máy ZCU.

---

## 5. Điều khiển màn hình từ xa

### 5.1 Kết nối và xem màn hình một máy

**Mục đích:** Xem trực tiếp màn hình máy ZCU và điều khiển bằng chuột, bàn phím của bạn; kèm các tiện ích chat, đồng bộ clipboard, ghi hình và che màn hình riêng tư.

**Cách mở:** Từ màn hình chính — một trong ba cách:
- Nhấn nút **Kết nối** trên thẻ máy (cần chấm **Remote** xanh), hoặc
- Nhấp đúp vào thẻ máy, hoặc
- Dùng thanh **Kết nối nhanh** (mục 3.2.6).

#### 5.1.1 Kết nối / ngắt kết nối

Ngay khi mở, cửa sổ hiển thị trạng thái đang kết nối ở thanh trên cùng:

![Cửa sổ điều khiển từ xa đang kết nối](screenshots/remote-screen-connecting.png)
*Hình 14: Cửa sổ điều khiển từ xa vừa mở — thanh trạng thái báo đang kết nối tới máy đích*

Khi kết nối thành công, màn hình máy ZCU hiện ra ở vùng giữa, chấm trạng thái chuyển xanh và các nút công cụ được bật:

![Đang xem màn hình máy ZCU](screenshots/remote-screen-streaming.png)
*Hình 15: Kết nối thành công — màn hình Ubuntu của máy ZCU hiển thị ở vùng giữa, chấm trạng thái xanh "Đã kết nối", các nút Privacy / SysInfo / Record / Ngắt kết nối đã bật*

**Ngắt kết nối:** Nhấn nút **Ngắt kết nối** (màu đỏ, góc trên bên phải).

![Cửa sổ sau khi ngắt kết nối](screenshots/remote-screen-disconnected.png)
*Hình 16: Sau khi bấm Ngắt kết nối — thanh trạng thái báo "Đã ngắt kết nối", các nút công cụ Privacy / Record mờ đi*

**Trường hợp máy chưa có SSH:** Nếu phần mềm phát hiện máy đích chưa cài SSH, một dòng nhắc màu xanh nhạt hiện dưới thanh trạng thái, kèm sẵn câu lệnh cài SSH để gõ trên máy đích:

![Dòng nhắc cài SSH](screenshots/remote-screen-ssh-help.png)
*Hình 17: Dòng nhắc "💡 Cài SSH (nếu máy chưa có)" kèm câu lệnh cài đặt có thể sao chép*

**Trường hợp lỗi kết nối:** Nếu không thể kết nối tới máy (sai địa chỉ, máy tắt, sai Token...), sau nhiều lần tự thử lại phần mềm hiển thị dải thông báo lỗi màu đỏ:

![Lỗi kết nối](screenshots/remote-screen-faulted.png)
*Hình 18: Không thể kết nối sau nhiều lần thử — dải đỏ báo lỗi kèm hướng khắc phục "Kiểm tra địa chỉ và kết nối mạng."*

> **Lưu ý:** Khi mất kết nối giữa chừng, phần mềm tự thử kết nối lại nhiều lần trước khi báo lỗi — hãy chờ trong giây lát. Nếu vẫn lỗi, kiểm tra máy ZCU còn bật không và Token có đúng không (mục 4.1).

#### 5.1.2 Vùng hiển thị & điều khiển chuột, bàn phím

Vùng giữa cửa sổ chính là màn hình máy ZCU truyền về theo thời gian thực:

- **Di chuột, nhấp chuột, nhấp đúp** trong vùng này → thao tác được thực hiện y hệt trên máy ZCU.
- **Cuộn chuột** (con lăn hoặc hai ngón trên touchpad) → cuộn nội dung trên máy ZCU, cả chiều dọc lẫn chiều ngang. Cuộn trong vùng này không làm cuộn cửa sổ trên máy CCU.
- **Gõ bàn phím** khi cửa sổ đang được chọn → ký tự được gửi sang máy ZCU. Nếu gõ ra sai ký tự (do hai máy khác kiểu bàn phím), xem mục 5.1.7.

> **Lưu ý:** Nếu trước đây cuộn chuột không hoạt động trong phiên remote, hãy cập nhật phần mềm CCU lên bản mới — chức năng này nằm ở phía CCU, không cần cập nhật agent.

*(Ảnh minh họa dùng chung với ảnh kết nối thành công ở mục 5.1.1.)*

#### 5.1.3 Chat với người dùng máy ZCU

Thanh **💬 Chat:** nằm ở cạnh dưới cửa sổ.

**Bước 1:** Gõ nội dung vào ô nhập tin nhắn.

**Bước 2:** Nhấn **Send** (hoặc phím Enter).

**Kết quả mong đợi:** Tin nhắn hiển thị trên màn hình máy ZCU để người ngồi tại máy đó đọc được.

![Thanh chat với tin nhắn đã soạn](screenshots/remote-screen-chat.png)
*Hình 19: Thanh 💬 Chat ở cạnh dưới với tin nhắn đã gõ — bấm Send để hiển thị lên màn hình máy ZCU*

#### 5.1.4 Đồng bộ clipboard hai chiều

Clipboard đồng bộ theo hai chiều (văn bản):

- **Từ CCU sang ZCU (tự động khi dán):** sao chép văn bản trên máy CCU (Ctrl+C), nhấp vào cửa sổ remote rồi nhấn **Ctrl+V** — phần mềm tự gửi nội dung sang máy ZCU trước khi dán. Không cần bấm nút. (Nút **📋 Sync Clipboard** vẫn dùng được để gửi thủ công, ví dụ khi dán bằng chuột phải.)
- **Từ ZCU sang CCU (tự động):** nhấn **Ctrl+C** trên màn hình ZCU, khoảng nửa giây sau nội dung nằm trong clipboard của máy CCU — dán (Ctrl+V) trên CCU. Nếu copy bằng chuột phải/menu, hệ thống đồng bộ trong vòng khoảng 2 giây. Cần agent 1.2 trở lên và `EnableDesktopIntegration` bật (mục 12.4).

> **Lưu ý — Terminal:** trong cửa sổ Terminal (dòng lệnh) của máy ZCU, Ctrl+V **không** phải lệnh dán. Hãy dùng **Ctrl+Shift+V** để dán và **Ctrl+Shift+C** để sao chép — phần mềm đồng bộ clipboard cho cả hai tổ hợp này.

Giới hạn: văn bản tối đa khoảng 260.000 ký tự mỗi lần. Sao chép/dán **file** xem mục 5.1.9.

![Nút Sync Clipboard trong phiên kết nối](screenshots/remote-screen-clipboard-sync.png)
*Hình 20: Nút 📋 Sync Clipboard ở góc dưới bên phải trong phiên đang kết nối — thao tác đồng bộ chạy ngầm, giao diện không thay đổi*

#### 5.1.5 Ghi hình phiên làm việc

**Bước 1:** Nhấn nút **🔴 Record** trên thanh công cụ (chỉ bật khi đang kết nối).

**Kết quả mong đợi:** Nút chuyển sang trạng thái đang ghi; toàn bộ hình ảnh phiên làm việc được ghi thành file video (định dạng AVI) trên máy CCU.

**Bước 2:** Nhấn **🔴 Record** lần nữa để dừng ghi.

![Đang ghi hình phiên làm việc](screenshots/remote-screen-record-on.png)
*Hình 21: Đang ghi hình — nút 🔴 Record chuyển thành nút Stop màu xanh trên thanh công cụ; bấm Stop để dừng ghi*

#### 5.1.6 Che màn hình riêng tư (Privacy)

**Bước 1:** Nhấn **🕶️ Privacy** trên thanh công cụ (chỉ bật khi đang kết nối).

**Kết quả mong đợi:** Màn hình vật lý của máy ZCU bị che tối — người đứng cạnh máy ZCU không nhìn thấy thao tác bạn đang làm; bạn vẫn thấy và điều khiển bình thường từ CCU.

**Bước 2:** Nhấn **🕶️ Privacy** lần nữa để mở lại màn hình cho máy ZCU.

![Chế độ Privacy đang bật](screenshots/remote-screen-privacy-on.png)
*Hình 22: Toggle 🕶️ Privacy đang bật (nút chuyển màu xanh) — màn hình vật lý của máy ZCU bị che, bạn vẫn xem và điều khiển bình thường*

> **Lưu ý:** Nút **📊 SysInfo** trên cùng thanh công cụ mở cửa sổ thông tin cấu hình máy — xem mục 7.2.

#### 5.1.7 Phím tắt, Phím ảo & chế độ phím vật lý

- **Ctrl+Alt+Del:** Nhấn nút **Ctrl+Alt+Del** trên thanh công cụ phía trên để gửi tổ hợp này thẳng tới máy đích (không bị hệ điều hành máy CCU chặn).
- **Phím ảo (`VirtualKeyboardWindow`):** Nhấn nút **Phím ảo** trên thanh công cụ để mở bàn phím ảo nổi trên màn hình. Dùng để gửi các phím hoặc tổ hợp mà hệ điều hành máy CCU chặn (như **Win**, **Alt+Tab**, **Ctrl+Shift+Esc**). Các phím **Ctrl**, **Alt**, **Win**, **Shift** hoạt động theo cơ chế **"dính"**: bật lên rồi bấm phím kế tiếp để gửi tổ hợp, sau đó tự nhả.
- **Chế độ phím vật lý (gửi theo vị trí phím):** Ngay bên dưới bàn phím ảo có ô tick **"Bàn phím thật: gửi theo vị trí phím (chế độ phím vật lý) — dùng khi layout hai máy khác nhau"**. Khi bật, bàn phím thật gửi *mã vị trí phím* thay vì ký tự (cần Remote Agent 1.2 trở lên). Nếu đang bật bộ gõ tiếng Việt (Unikey/EVKey…) trên máy CCU, hãy tắt bộ gõ trên CCU và gõ bằng bộ gõ của máy đích.

![Cửa sổ Bàn phím ảo và tùy chọn chế độ phím vật lý](screenshots/virtual-keyboard-v2.png)
*Hình 22b: Cửa sổ Bàn phím ảo (`VirtualKeyboardWindow`) với các phím dính Ctrl/Alt/Win/Shift và ô bật chế độ phím vật lý*

> **Lưu ý thanh công cụ tự ẩn & chỉ báo hiệu năng:** Trong cửa sổ `RemoteScreenWindow`, thanh công cụ trên cùng (`TopBar`) và thanh Chat/Clipboard dưới cùng (`BottomBar`) tự ẩn để màn hình remote phủ trọn khung — rê chuột sát mép trên hoặc mép dưới để hiện lại. Khi đang kết nối, thanh trên cùng hiển thị thêm huy hiệu **TLS** (rê chuột để xem SHA-256 fingerprint) và **HUD hiệu năng mạng** (FPS, độ trễ RTT, băng thông tải theo thời gian thực), cùng nút **Duyệt file** (mở trình duyệt file 2 khung, xem mục 6.1) và nút đổi chế độ hiển thị.

#### 5.1.8 Chọn màn hình (máy ZCU nhiều màn hình)

Khi máy ZCU có từ 2 màn hình trở lên, một danh sách chọn **🖥** xuất hiện trên thanh công cụ (không hiện nếu máy chỉ có 1 màn hình):

- **🖥 Tất cả màn hình:** xem toàn bộ vùng làm việc ghép lại (mặc định).
- **🖥 1: HDMI-1 (1920×1080), 🖥 2: …:** chỉ xem một màn hình. Hình rõ hơn và nhẹ băng thông hơn so với xem cả vùng ghép.

Chuột được ánh xạ đúng theo màn hình đang chọn. Cần agent 1.2 trở lên và máy ZCU có lệnh `xrandr` (mặc định có trên Ubuntu/Lubuntu; nếu thiếu: `sudo apt install x11-xserver-utils`).

#### 5.1.9 Gửi/nhận file

Nhấn nút **📁 File** trên thanh công cụ để mở cửa sổ **Truyền file** — gửi/nhận file ngay trong phiên remote, **không cần SSH**.

**Gửi file lên máy ZCU:** nhấn **⬆ Gửi file lên máy đích…**, chọn một hoặc nhiều file; thanh tiến độ hiển thị % hoàn thành. File nằm trong thư mục nhận `~/RemoteTransfer` của người dùng chạy agent trên máy ZCU. Nếu máy ZCU đã có file cùng tên, phần mềm **hỏi bạn**: **Ghi đè**, **Giữ cả hai** (file mới tự đổi tên, ví dụ `bao-cao (1).xlsx`) hoặc **Bỏ qua** (đóng hộp thoại cũng là bỏ qua).

**Tải file từ máy ZCU về:** chọn file trong danh sách (các file trong thư mục `~/RemoteTransfer`), nhấn **⬇ Tải file đã chọn về…**, chọn nơi lưu trên máy CCU. Nhấn **🔄 Làm mới** để cập nhật danh sách.

**Dán file/thư mục trực tiếp (Windows → máy ZCU):** trong Windows Explorer chọn file và/hoặc **thư mục**, nhấn **Ctrl+C**; nhấp vào cửa sổ remote, mở thư mục đích trong trình quản lý file của máy ZCU rồi nhấn **Ctrl+V**. Phần mềm gửi sang máy ZCU (thanh tiêu đề hiện tiến độ), giữ nguyên cấu trúc thư mục con và thư mục rỗng, rồi tự dán vào thư mục đang mở. Tối đa 5.000 mục mỗi lần (vượt thì nén .zip). Mỗi lần dán đặt vào một thư mục tạm riêng `~/RemoteTransfer/.paste-xxxx` (tự xoá sau 1 ngày) nên **giữ nguyên tên gốc**; nếu nơi dán đã có tên trùng, trình quản lý file của máy ZCU sẽ tự hỏi **Ghi đè / Bỏ qua**.

**Copy file/thư mục trực tiếp (máy ZCU → Windows):** trên máy ZCU, chọn file hoặc thư mục trong trình quản lý file và nhấn **Ctrl+C**. Phần mềm tự tải về thư mục tạm trên máy CCU (giữ cấu trúc thư mục con) rồi đưa vào clipboard Windows (thanh tiêu đề báo "Đã chép … vào clipboard"); mở Explorer và nhấn **Ctrl+V** để dán — Explorer tự hỏi ghi đè nếu trùng tên. Chỉ tải được đúng mục bạn vừa Copy trên ZCU, không đọc được file khác, không đi theo liên kết tượng trưng (symlink).

> **Giới hạn tự tải:** để tránh vô tình kéo dữ liệu lớn khi bạn bấm Ctrl+C, chỉ tự tải khi tổng dung lượng ≤ **200 MB**. Lớn hơn thì thanh tiêu đề báo và bạn dùng nút **📁 File** hoặc nén thành .zip.

> **Lưu ý:** Vì lý do bảo mật, nút **📁 File** chỉ đọc/ghi trong thư mục nhận, không duyệt được thư mục khác. Để quản lý file toàn hệ thống dùng Trình quản lý file SFTP (mục 6.1). Dung lượng tối đa mỗi file mặc định 1 GB; có thể đổi hoặc tắt tính năng trong `appsettings.json` (mục 12.4). Cần agent 1.2 trở lên.

#### 5.1.10 Chất lượng hình tự điều chỉnh

Từ agent 1.2, khi mạng nghẽn hoặc máy CCU xử lý không kịp, agent **tự hạ tốc độ khung hình (tối thiểu 5 khung/giây) và chất lượng ảnh (tối thiểu 40)** để hình vẫn mượt và không rớt kết nối; khi mạng ổn định trở lại, chất lượng tự tăng dần về mức cấu hình (`TargetFps`, `JpegQuality` — mục 12.4). Bạn không cần thao tác gì. Có thể tắt bằng `AdaptiveQuality: false`.

### 5.2 Điều khiển nhiều máy cùng lúc — Multi-Remote Dashboard

**Mục đích:** Theo dõi và điều khiển nhiều máy đích song song trên một cửa sổ: hỗ trợ lưới **Tự động**, **Lưới 2x2**, **Lưới 3x3**, lưới **Hàng × Cột** tùy chỉnh, **Thẻ Tab**, cùng **Sidebar Danh sách máy bên phải** để bật/tắt nhanh từng máy hoặc kéo-thả vào ô lưới.

**Cách mở:** Tick chọn các máy muốn mở trên màn hình chính rồi nhấn **Remote nhiều máy** (hoặc mở trực tiếp và chọn máy từ Sidebar bên phải).

#### 5.2.1 Bố cục, Chế độ xem & Phím tắt

![Multi-Remote Dashboard giao diện mới với Lưới Tự động và Sidebar Danh sách máy](screenshots/multi-remote-v2-grid-sidebar.png)
*Hình 23: Cửa sổ Remote nhiều máy (`MultiRemoteWindow` v2.0) — thanh công cụ chế độ xem (Tự động / Lưới 2x2 / Lưới 3x3 / Lưới tùy chỉnh / Thẻ Tab) và Sidebar Danh sách máy bên phải*

Thanh công cụ trên cùng gồm:
- **Bộ đếm phiên:** hiển thị số máy đang mở (`N máy`).
- **Chế độ xem:** **Tự động** (tự chia lưới tối ưu theo số máy đang mở), **Lưới 2x2**, **Lưới 3x3**, **Lưới `[Hàng]` x `[Cột]` + Áp dụng**, và **Thẻ Tab** (hiển thị từng máy toàn khung theo từng thẻ Tab).
- **Thanh hành động & phím tắt:**
  - **◧ Danh sách máy** (**`Ctrl+B`**): ẩn/hiện Sidebar danh sách máy bên phải.
  - **⛶ Toàn màn hình** (**`F11`**): bật/tắt chế độ toàn màn hình không viền (nhấn **`F11`** hoặc **`Esc`** để thoát).
  - **+ Thêm máy**: mở hộp thoại chọn thêm máy từ danh sách đã lưu.
  - **Ngắt tất cả**: đóng toàn bộ phiên remote đang mở.

![Chế độ Thẻ Tab kèm Sidebar Danh sách máy](screenshots/multi-remote-v2-tab-sidebar.png)
*Hình 24: Chế độ Thẻ Tab trên `MultiRemoteWindow` v2.0 — xem từng máy toàn khung và chuyển nhanh qua Sidebar*

#### 5.2.2 Sidebar Danh sách máy & 4 trạng thái phiên

Sidebar bên phải (`Danh sách máy`) hiển thị toàn bộ máy đã lưu với ô **Tìm theo tên hoặc IP…** và 3 nút lọc (**Tất cả** / **Đang remote** / **Chưa remote**). Mỗi thẻ máy hiển thị 1 trong **4 trạng thái**:

| Trạng thái | Ý nghĩa | Thao tác trên thẻ |
|---|---|---|
| **Đang remote** | Phiên đang kết nối và truyền hình ảnh bình thường | Bấm chọn để focus hoặc kéo thẻ sang ô lưới khác để đổi vị trí |
| **Đang kết nối** | Đang thiết lập kết nối tới Agent | Chờ hoàn tất hoặc đóng phiên |
| **Mất kết nối** | Phiên bị gián đoạn / faulted | Nhấn nút thử kết nối lại (biểu tượng Retry) |
| **Chưa remote** | Máy chưa mở phiên trong cửa sổ này | Nhấn **▶ Remote** hoặc kéo-thả thẻ vào ô trống trên lưới |

#### 5.2.3 Thêm phiên qua hộp thoại chọn máy

Khi nhấn **+ Thêm máy** trên thanh công cụ, hộp thoại chọn máy hiện ra để chọn nhiều máy cùng lúc:

![Hộp thoại chọn máy](screenshots/session-picker-default.png)
*Hình 25: Hộp thoại chọn máy thêm vào Dashboard — chọn một hoặc nhiều máy rồi bấm "+ Thêm vào Dashboard"*

![Lưới 2x2 với phiên đang hoạt động](screenshots/multi-remote-grid-2x2.png)
*Hình 26: Lưới 2x2 với các phiên đang hoạt động song song*

![Lưới tùy chỉnh 1x2](screenshots/multi-remote-custom-grid.png)
*Hình 27: Lưới tùy chỉnh 1×2 sau khi bấm Áp dụng*

---

## 6. Quản lý file & thực thi lệnh từ xa

### 6.1 Trình quản lý file qua SFTP (2 khung & 1 khung)

**Mục đích:** Duyệt thư mục, tải file lên/xuống, đồng bộ thư mục, sửa file văn bản trực tiếp và xóa file/thư mục trên máy đích qua kênh SFTP an toàn (hoạt động trên cả Linux và Windows).

#### 6.1.0 Duyệt & truyền file hai khung (`DualPaneFileWindow`)

**Cách mở:** Trong cửa sổ điều khiển màn hình (`RemoteScreenWindow`) → rê chuột vào thanh công cụ trên cùng → nhấn **Duyệt file** (cần đã nhập SSH user/password trong hồ sơ máy).

![Trình duyệt và truyền file hai khung](screenshots/dual-pane-file-v2.png)
*Hình 27b: Cửa sổ Duyệt & truyền file hai khung (`DualPaneFileWindow`) — khung trái là Máy này, khung phải là Máy đích với nút Gửi lên máy đích →, ← Tải về máy này và ✎ Mở/Sửa*

- Khung trái (**Máy này**) và khung phải (**Máy đích**): mỗi khung có nút **↑ Lên**, **⌂ Nhà**, **⟳** (làm mới) và ô nhập đường dẫn (nhấn Enter để đi tới).
- Chọn một hoặc nhiều file/thư mục bên trái rồi nhấn **Gửi lên máy đích →** để tải lên; hoặc chọn bên phải rồi nhấn **← Tải về máy này** để tải về.
- Nhấn **✎ Mở/Sửa** (hoặc nhấp đúp vào file văn bản bên khung Máy đích) để mở trình soạn thảo văn bản từ xa trực tiếp.

#### 6.1.1 Mở trình quản lý file SFTP từ màn hình chính

**Cách mở:** Màn hình chính → nhấn icon **Terminal (`>_`)** (*File (SFTP) & lệnh (SSH)*) trên dòng máy (cần chấm **SSH** xanh) → chọn tab Quản lý File.

#### 6.1.2 Bố cục và duyệt thư mục

![Cửa sổ Quản Lý File vừa mở](screenshots/file-manager-default.png)
*Hình 28: Cửa sổ Quản Lý File vừa mở — danh sách thư mục của máy đích trong bảng 4 cột (Tên File / Loại / Kích thước / Ngày sửa), thanh trạng thái báo "Đã tải xong 25 mục"*

Các thành phần chính:

| Thành phần | Chức năng |
|---|---|
| **⬆ Lên 1 cấp** | Quay lên thư mục cha |
| Ô đường dẫn + **Đi** | Gõ đường dẫn muốn tới rồi nhấn **Đi** |
| **🔄 Làm mới** | Tải lại danh sách file |
| **🔄 Đồng bộ** | Đồng bộ một thư mục trên máy bạn lên thư mục đang mở trên máy ZCU |
| **⬆ Upload File** | Chọn file từ máy bạn để tải lên |
| **🗑 Xóa** | Xóa file/thư mục đang chọn (có hộp thoại xác nhận) |
| Ô **Lọc file** | Gõ tên để lọc danh sách |
| Bảng danh sách | 4 cột: Tên File, Loại, Kích thước, Ngày sửa — nhấp để chọn, giữ Ctrl chọn nhiều |
| Thanh trạng thái (dưới cùng) | Hiển thị kết quả thao tác gần nhất |

**Duyệt vào thư mục con:** Nhấp đúp tên thư mục trong danh sách, hoặc gõ đường dẫn vào ô phía trên rồi nhấn **Đi**.

![Đã vào thư mục con](screenshots/file-manager-navigate.png)
*Hình 29: Đã vào thư mục con `/home/kztek/kztek-demo` — ô đường dẫn thay đổi, danh sách hiển thị nội dung thư mục*

**Lọc danh sách:** Gõ một phần tên file vào ô **Lọc file** — danh sách thu hẹp ngay khi gõ.

![Lọc danh sách file](screenshots/file-manager-filter.png)
*Hình 30: Gõ "bao" vào ô Lọc file — danh sách thu hẹp ngay, chỉ còn file khớp từ khóa*

**Tải file lên:**

**Bước 1:** Mở tới thư mục đích trên máy ZCU.

**Bước 2:** Nhấn **⬆ Upload File** và chọn file từ máy của bạn. (Cũng có thể **kéo-thả** file từ máy tính thẳng vào danh sách.)

**Kết quả mong đợi:** Thanh trạng thái báo tải lên thành công, file mới xuất hiện trong danh sách.

![Upload file thành công](screenshots/file-manager-upload-success.png)
*Hình 31: Sau khi Upload — file `demo-upload.txt` xuất hiện trong danh sách, thanh trạng thái cập nhật số mục*

**Đồng bộ thư mục:** Nhấn **🔄 Đồng bộ**, chọn một thư mục trên máy bạn — phần mềm đối chiếu và tải lên những file có thay đổi vào thư mục đang mở trên máy ZCU.

![Kết quả đồng bộ thư mục](screenshots/file-manager-sync-result.png)
*Hình 32: Sau khi Đồng bộ thư mục — các file mới (`du-lieu.txt`, `sync-config.txt`) đã được tải lên thư mục đang mở trên máy ZCU*

**Trường hợp lỗi:** Nếu mất kết nối tới máy ZCU giữa chừng, hoặc đi tới đường dẫn không có quyền truy cập / không tồn tại, thanh trạng thái hiển thị thông báo lỗi — kiểm tra lại đường dẫn, mạng và trạng thái SSH của máy rồi nhấn **🔄 Làm mới**.

![Thông báo lỗi ở thanh trạng thái](screenshots/file-manager-error-connect.png)
*Hình 33: Thanh trạng thái báo "Lỗi: Không có quyền truy cập hoặc thư mục không tồn tại" khi đi tới đường dẫn không truy cập được*

#### 6.1.3 Xóa file/thư mục — xác nhận trước khi xóa

**Bước 1:** Chọn một hoặc nhiều file/thư mục trong danh sách (giữ Ctrl để chọn nhiều).

**Bước 2:** Nhấn **🗑 Xóa**.

**Kết quả:** Hộp thoại **"Xác nhận xóa"** hiện ra, liệt kê đầy đủ các mục sắp bị xóa vĩnh viễn trên máy đích:

![Hộp thoại xác nhận xóa file](screenshots/confirm-delete-default.png)
*Hình 34: Hộp thoại Xác nhận xóa liệt kê các mục sắp bị xóa vĩnh viễn trên máy đích, kèm 2 nút Hủy / 🗑 Xóa vĩnh viễn*

**Bước 3:** Đọc kỹ danh sách, nhấn **🗑 Xóa vĩnh viễn** để thực hiện, hoặc **Hủy** để thoát.

> ⚠️ **Cảnh báo:** Nếu trong danh sách có **thư mục**, hộp thoại hiển thị thêm dòng cảnh báo đỏ: toàn bộ nội dung bên trong thư mục sẽ bị xóa đệ quy và **không thể khôi phục**. Hãy chắc chắn trước khi xác nhận.

![Cảnh báo xóa thư mục đệ quy](screenshots/confirm-delete-dir-warning.png)
*Hình 35: Khi danh sách xóa có THƯ MỤC — hộp thoại hiển thị thêm dòng cảnh báo đỏ: toàn bộ nội dung bên trong sẽ bị xóa đệ quy (rm -rf), KHÔNG thể khôi phục*

**Kết quả mong đợi sau khi xóa:** Danh sách được cập nhật, thanh trạng thái báo đã xóa xong.

![Danh sách sau khi xóa file](screenshots/file-manager-after-delete.png)
*Hình 36: Sau khi xóa — file biến mất khỏi danh sách, thanh trạng thái cập nhật còn 6 mục*

### 6.2 Chạy lệnh từ xa qua SSH ⚙️ nâng cao

**Mục đích:** Gửi lệnh cho máy ZCU thực hiện và xem kết quả trả về; kèm một tab truyền nhận file thứ hai. Dành cho kỹ thuật viên hoặc người vận hành được hướng dẫn cụ thể.

**Cách mở:** Màn hình chính → nhấn **>_ CMD Shell** trên thẻ máy (cần chấm **SSH** xanh).

Cửa sổ "Quản lý File & Lệnh (SFTP / SSH)" có 2 tab:

#### 6.2.1 Tab ">_ Console (CMD)" — chạy lệnh

![Tab Console vừa mở](screenshots/remote-command-console-default.png)
*Hình 37: Tab Console (CMD) vừa mở — ô Sudo password, ô nhập lệnh kèm ô gợi ý lệnh mẫu, khung Kết quả trả về còn trống*

**Bước 1 (nếu lệnh cần quyền quản trị):** Gõ mật khẩu sudo vào ô đầu tiên — để trống nếu giống mật khẩu SSH.

**Bước 2:** Gõ lệnh cần chạy vào ô lệnh. Có thể gõ từ khóa (ví dụ "RAM") vào ô gợi ý bên cạnh để chọn nhanh một lệnh mẫu có sẵn:

![Ô gợi ý lệnh mẫu](screenshots/remote-command-snippet.png)
*Hình 38: Gõ từ khóa "RAM" vào ô gợi ý — chọn lệnh mẫu tương ứng, lệnh đầy đủ sẽ được điền vào ô lệnh bên dưới*

**Bước 3:** Nhấn **🚀 Chạy lệnh**.

**Kết quả mong đợi:** Kết quả hiện trong khung **💻 Kết quả trả về (Console Output)**:

![Kết quả lệnh trong Console Output](screenshots/remote-command-console-output.png)
*Hình 39: Kết quả lệnh `uname -a && df -h` hiển thị trong khung Console Output, thanh trạng thái báo "Lệnh đã thực thi xong!"*

**Trường hợp lỗi:** Lệnh sai → khối cảnh báo **[STDERR / WARNING]** hiển thị ngay trong Console Output; mất kết nối → thông báo lỗi hiện ở thanh trạng thái dưới cùng.

![Lỗi khi chạy lệnh sai](screenshots/remote-command-error.png)
*Hình 40: Gõ lệnh không tồn tại — khối [STDERR / WARNING] "command not found" hiển thị ngay trong Console Output*

> ℹ️ **Lưu ý về lệnh khởi động lại / tắt máy:** Khi chạy các lệnh như `sudo reboot`, `sudo poweroff`, `sudo shutdown`... máy ZCU sẽ ngắt kết nối SSH ngay sau khi nhận lệnh — đây là hành vi **bình thường**, không phải lỗi. Ứng dụng sẽ hiển thị thông báo "ℹ️ Đã gửi lệnh khởi động lại/tắt máy — kết nối SSH sẽ ngắt trong giây lát." Hãy kết nối lại sau khoảng 1 phút (với lệnh tắt máy, cần bật lại máy trước).

> ⚠️ **Cảnh báo:** Lệnh chạy từ xa tác động trực tiếp lên máy ZCU. Chỉ chạy lệnh bạn hiểu rõ hoặc được kỹ thuật viên cung cấp.

#### 6.2.2 Tab "📁 Truyền nhận File (SFTP)"

Tab này cung cấp bộ công cụ file thứ hai ngay trong cửa sổ lệnh: **⬆️ Lên** (lên thư mục cha), ô đường dẫn, **🔄 Tải lại**, **🔄 Sync (Local > Remote)** (đồng bộ thư mục máy bạn lên máy đích), **📤 Upload File** (hỗ trợ kéo-thả nhiều file cùng lúc), **📥 Download** (tải file/thư mục đang chọn về máy bạn), **🗑️ Xóa** (có hộp thoại xác nhận như mục 6.1.2). Nhấp đúp thư mục để mở.

![Tab Truyền nhận File (SFTP)](screenshots/remote-command-sftp-tab.png)
*Hình 41: Tab Truyền nhận File — khung nhắc vàng, thanh công cụ Sync (Local > Remote) / Upload File / Download / Xóa và danh sách file thư mục `/home/kztek`*

> **Lưu ý:** Khác với mục 6.1, tab này có thêm nút **📥 Download** để tải file từ máy ZCU về máy của bạn.

### 6.3 Thao tác hàng loạt trên nhiều máy ⚙️ nâng cao

**Mục đích:** Chạy cùng một lệnh hoặc tải cùng một file lên **nhiều máy** cùng lúc, xem kết quả thành công/thất bại của từng máy.

**Cách mở:** Màn hình chính → tick chọn từ 1 máy trở lên (mục 3.2.5) → nhấn **🚀 Gửi lệnh / Upload File Hàng Loạt** ở thanh dưới.

![Cửa sổ Thực thi hàng loạt vừa mở](screenshots/bulk-action-default.png)
*Hình 42: Cửa sổ Thực thi hàng loạt (Mass Deploy) — lệnh đã nhập, 2 máy đã tick nằm trong danh sách ở trạng thái "Đang chờ..."*

**Các bước thực hiện:**

**Bước 1:** Gõ lệnh vào ô lệnh (hoặc chọn lệnh mẫu qua ô gợi ý như mục 6.2.1).

**Bước 2:** Nhấn **🚀 Chạy lệnh** — hoặc nhấn **📤 Upload File** nếu muốn gửi file thay vì chạy lệnh.

**Kết quả mong đợi:** Khung tiến trình hiện "Đang xử lý: n/N" trong lúc chạy lần lượt từng máy:

![Tiến trình chạy hàng loạt](screenshots/bulk-action-running.png)
*Hình 43: Thanh tiến trình "Đang xử lý: 2/2" trong lúc phần mềm chạy lệnh lần lượt trên từng máy*

Sau khi xong, danh sách kết quả hiển thị từng máy: biểu tượng xanh kèm kết quả trả về nếu thành công, biểu tượng đỏ nếu thất bại (máy tắt, sai SSH...):

![Kết quả từng máy sau khi chạy](screenshots/bulk-action-results.png)
*Hình 44: Kết quả từng máy — P01 Thành công (biểu tượng xanh kèm kết quả lệnh trả về), P02 Lỗi (biểu tượng đỏ kèm thông báo lỗi)*

> ⚠️ **Cảnh báo:** Lệnh hàng loạt tác động lên tất cả máy đã tick cùng lúc — kiểm tra kỹ danh sách máy và nội dung lệnh trước khi chạy.

### 6.4 Lập lịch công việc định kỳ — Cron ⚙️ nâng cao

**Mục đích:** Xem, thêm, xóa các công việc chạy tự động theo lịch (cron) trên máy ZCU — ví dụ tự sao lưu lúc 3 giờ sáng hằng ngày.

**Cách mở:** Màn hình chính → nhấn **⏰ Cron Jobs** trên thẻ máy (cần chấm **SSH** xanh).

![Cửa sổ Quản Lý Cron Jobs vừa mở](screenshots/cron-job-default.png)
*Hình 45: Cửa sổ Quản Lý Cron Jobs vừa mở — bảng lịch bên trái còn trống ("Không có cron job nào."), khung Thêm Cron Job Mới bên phải*

Cửa sổ gồm 2 phần: bên trái là bảng lịch hiện có (cột **Lịch trình** và **Lệnh**, kèm nút **🔄 Tải lại**, **🗑 Xóa mục chọn**); bên phải là khung **Thêm Cron Job Mới**.

**Thêm lịch mới:**

**Bước 1:** Điền 5 ô thời gian: **Phút**, **Giờ**, **Ngày**, **Tháng**, **Thứ**. Dấu `*` nghĩa là "mọi giá trị". Ví dụ chạy 3:00 sáng hằng ngày: Phút = `0`, Giờ = `3`, còn lại giữ `*`.

**Bước 2:** Gõ lệnh hoặc đường dẫn tập tin cần chạy vào ô **Lệnh (Command)**.

**Bước 3:** Nhấn **➕ Thêm Job**.

**Kết quả mong đợi:** Lịch mới xuất hiện trong bảng bên trái, thanh trạng thái báo thành công:

![Đã thêm lịch cron mới](screenshots/cron-job-added.png)
*Hình 46: Sau khi ➕ Thêm Job — lịch `0 3 * * *` chạy script sao lưu xuất hiện trong bảng bên trái, thanh trạng thái báo "Tải thành công 1 jobs."*

**Xóa lịch:** Nhấp chọn dòng trong bảng → nhấn **🗑 Xóa mục chọn**.

![Danh sách sau khi xóa lịch](screenshots/cron-job-after-delete.png)
*Hình 47: Sau khi 🗑 Xóa mục chọn — bảng trống trở lại, thanh trạng thái báo "Không có cron job nào."*

> ⚠️ **Cảnh báo:** Lịch cron chạy tự động lặp lại trên máy ZCU kể cả khi không ai theo dõi. Chỉ thêm lệnh đã được kiểm chứng; xóa lịch không dùng nữa để tránh máy chạy lệnh ngoài ý muốn.

---

## 7. Giám sát hệ thống

### 7.1 Theo dõi sức khỏe máy

**Mục đích:** Xem mức sử dụng CPU, RAM, ổ cứng và danh sách tiến trình chiếm tài nguyên nhiều nhất trên máy ZCU, số liệu tự cập nhật định kỳ.

**Cách mở:** Màn hình chính → nhấn **📊 Giám sát** trên thẻ máy (cần chấm **SSH** xanh).

Khi vừa mở, các ô số liệu hiển thị `--` và thanh trạng thái báo đang tải dữ liệu:

![Cửa sổ giám sát lúc vừa mở](screenshots/health-monitor-loading.png)
*Hình 48: Cửa sổ Giám Sát vừa mở — các ô CPU / RAM / Ổ cứng hiển thị "--", thanh trạng thái báo đang tải dữ liệu*

**Kết quả mong đợi:** Sau vài giây, 3 ô **CPU**, **RAM**, **Ổ cứng ( / )** hiển thị số liệu thật, kèm bảng **Top Process Đang Chạy** (các cột PID, Người dùng, CPU %, RAM %, Lệnh):

![Số liệu giám sát thật](screenshots/health-monitor-data.png)
*Hình 49: Số liệu thật của máy — CPU, RAM (MB đã dùng / tổng), Ổ cứng ( / ) kèm bảng Top Process Đang Chạy (PID, Người dùng, CPU %, RAM %, Lệnh)*

- Nhấn **🔄 Làm mới ngay** để cập nhật tức thì (ngoài chu kỳ tự động).
- Nhấn **Đóng** khi xong.

> **Lưu ý:** Nếu số liệu mãi không hiện, kiểm tra chấm **SSH** của máy trên màn hình chính còn xanh không.

### 7.2 Xem thông tin cấu hình máy ZCU

**Mục đích:** Xem nhanh cấu hình máy ZCU: bộ vi xử lý (CPU), dung lượng RAM, hệ điều hành và kiến trúc.

**Cách mở:** Trong cửa sổ điều khiển từ xa **đang kết nối** (mục 5.1) → nhấn **📊 SysInfo** trên thanh công cụ.

**Kết quả mong đợi:** Cửa sổ "System Inventory" hiện 4 mục: **CPU**, **Memory (RAM)**, **Operating System**, **Architecture** với thông tin thật của máy:

![Cửa sổ System Inventory](screenshots/system-inventory-data.png)
*Hình 50: Cửa sổ System Inventory — 4 mục CPU, Memory (RAM), Operating System, Architecture với thông tin thật của máy ZCU*

> **Lưu ý:** Cửa sổ này chỉ mở được từ phiên điều khiển từ xa đang kết nối — không có nút mở riêng ở màn hình chính.

---

## 8. Đánh thức & kiểm tra máy từ xa

### 8.1 Wake-on-LAN — bật máy ZCU từ xa

**Mục đích:** Bật nguồn máy ZCU đang tắt mà không cần đến tận nơi, bằng gói tin đặc biệt (Magic Packet) gửi qua mạng.

**Điều kiện:** Máy phải được điền **Địa chỉ MAC** trong thông tin máy (mục 4.1) và bo mạch máy ZCU có bật tính năng Wake-on-LAN trong BIOS (kỹ thuật viên thiết lập).

**Các bước thực hiện:**

**Bước 1:** Ở màn hình chính, nhấn **⚡ Bật nguồn** trên thẻ máy cần bật.

**Kết quả thành công:** Hộp thoại xác nhận đã gửi tín hiệu bật nguồn:

![Gửi tín hiệu bật nguồn thành công](screenshots/connection-entry-wol-success.png)
*Hình 51: Hộp thoại "Thành công" — đã gửi tín hiệu bật nguồn (Magic Packet) tới máy*

**Bước 2:** Chờ khoảng 1–2 phút để máy khởi động, quan sát chấm trạng thái trên thẻ máy chuyển xanh.

**Trường hợp lỗi — máy chưa có địa chỉ MAC:** Nếu máy chưa được điền MAC, phần mềm báo lỗi:

![Lỗi Wake-on-LAN khi thiếu MAC](screenshots/connection-entry-wol-error-no-mac.png)
*Hình 52: Hộp thoại "Lỗi Wake-on-LAN" khi máy chưa được điền địa chỉ MAC*

**Khắc phục:** Nhấn **Sửa** trên thẻ máy → điền **Địa chỉ MAC** (dạng `XX:XX:XX:XX:XX:XX`) → **Lưu** → thử lại.

### 8.2 Kiểm tra trạng thái kết nối

Phần mềm **tự động** kiểm tra định kỳ mọi máy trong danh sách — bạn không cần bấm gì:

- Chấm **SSH** và **Remote** trên từng thẻ máy đổi màu theo kết quả kiểm tra (ý nghĩa màu: mục 3.2.2).
- Máy online hiển thị thêm CPU / RAM / Ổ cứng ngay trên thẻ.
- Các nút thao tác tự bật/tắt theo trạng thái — nút mờ nghĩa là chức năng đó chưa sẵn sàng với máy này.

> **Lưu ý:** Sau khi máy ZCU vừa khởi động hoặc vừa sửa thông tin, có thể mất một chu kỳ kiểm tra (vài chục giây) để trạng thái cập nhật. Di chuột lên chấm trạng thái để xem chú giải chi tiết.

---

## 9. Triển khai & cài đặt từ xa ⚙️ nâng cao
*(dành cho Kỹ thuật viên)*

### 9.1 Trình hướng dẫn cài Remote Agent từ xa (`ZcuSetupWizardWindow`)

**Mục đích:** Tự động nhận diện hệ điều hành máy đích (**Linux x64 Ubuntu/Lubuntu**, **Windows 10/11 x64**, hoặc **Linux ARM64 DRM**) và cài đặt Remote Agent tương ứng hoàn toàn từ xa qua SSH — tự động cài thư viện phụ thuộc, cấu hình dịch vụ chạy nền, tường lửa và chống khóa màn hình. Đây là **cách cài khuyến nghị**.

**Cách mở:** Màn hình chính → nhấn **Cài remote** (hoặc **`⋯` → Cài lại remote**) trên dòng máy (cần chấm **SSH** xanh — thông tin SSH lấy từ hồ sơ máy, vào **`⋯` → Sửa thông tin** để thay đổi).

![Cửa sổ Cài đặt Remote Agent vừa mở](screenshots/zcu-setup-wizard-default.png)
*Hình 53: Cửa sổ Cài đặt Remote Agent — khung máy đích, cổng TCP 17600, FPS (5-30), Chất lượng (%), Số máy (0-5), AllowedClientIPs và khung Nhật ký Cài đặt*

**Tự động nhận diện 3 dòng máy đích & xử lý màn hình ảo `eDP-1`:**
- **Ubuntu / Lubuntu (x64):** Cài thư viện X11 (`libx11-6`, `libxext6`, `libxtst6`), .NET 8 Runtime (`~/.dotnet`), `ZcuAgent` vào `~/ipgs/remote-agent/`, tạo user service `ipgs-remote-agent.service`. **Đặc biệt (`LinuxVirtualDisplayCleaner`):** trình cài đặt tự động kiểm tra `/sys/class/drm` và `xrandr --query` — nếu phát hiện **màn hình ảo (`eDP-*`, `LVDS-*`, `Virtual-*`)** đang bật cùng lúc với **ít nhất 1 màn hình ngoài (`HDMI-*`, `DP-*`, `VGA-*`, `DVI-*`) đang `connected`**, hệ thống tự động tắt màn hình ảo (ví dụ `eDP-1`) để tránh tình trạng chuột/cửa sổ bị rơi sang màn hình ảo không tồn tại. *(Quy tắc an toàn: nếu không thấy màn hình ngoài nào `connected`, hệ thống giữ nguyên để không làm đen màn hình laptop/All-in-One.)*
- **Windows 10/11 (x64):** Tải gói `WinAgent` self-contained từ `Resources\win-agent\win-x64` qua SFTP và chạy `install-win-agent.ps1` đăng ký dịch vụ & worker phiên tương tác, mở tường lửa Windows. *(Lưu ý: do chép ~220 file qua SFTP nên trên mạng chậm sẽ lâu hơn Linux/ARM.)*
- **Linux ARM64 DRM:** Tải `ArmDrmAgent` từ `Resources\arm-drm-agent\linux-arm64`, cấu hình truy cập trực tiếp `/dev/dri/card*` (`libdrm`) và `/dev/input/event*` (`evdev`) — **không cần X11/Wayland**.

**Các bước thực hiện:**

**Bước 1:** Kiểm tra khung 🎯 hiển thị đúng máy đích.

**Bước 2:** Giữ hoặc chỉnh các tham số trong khung **1️⃣ Cấu hình tham số Remote Agent**:

| Tham số | Mặc định | Ý nghĩa |
|---|---|---|
| **Cổng TCP Agent** | `17600` | Cổng ZcuAgent lắng nghe |
| **Token Bảo mật (Shared Secret)** | (trống) | Mã bảo mật — nhập tay hoặc nhấn **🎲 Sinh Token** để tạo ngẫu nhiên |
| **Mạng/IP Cho Phép Kết Nối (AllowedClientIPs)** | `192.168.0.0/16,10.0.0.0/8,172.16.0.0/12` | Dải IP được phép kết nối tới agent — hỗ trợ nhiều dải cách nhau dấu phẩy |
| **FPS (5-30)** | `15` | Số khung hình/giây khi truyền màn hình |
| **Chất lượng JPEG (%)** | `70` | Chất lượng nén hình ảnh |

> ⚠️ **Cảnh báo:** Mặc định là 3 dải mạng LAN riêng (RFC 1918) — mọi máy trong mạng nội bộ vẫn kết nối bình thường, IP ngoài LAN bị chặn. Nếu nhập `0.0.0.0/0` (mở cho **mọi IP**), wizard sẽ ghi cảnh báo bảo mật vào Nhật ký Cài đặt; nên thu hẹp thành đúng dải mạng của bạn, ví dụ `192.168.1.0/24`. Token ngắn hơn 16 ký tự cũng bị cảnh báo — dùng nút **🎲 Sinh Token**. **Lưu ý VPN:** nếu máy CCU kết nối tới ZCU qua VPN/CGNAT có địa chỉ NGOÀI 3 dải LAN riêng (VD Tailscale `100.64.0.0/10`, ZeroTier), phải thêm dải VPN đó vào ô AllowedClientIPs (cách nhau dấu phẩy) — nếu không CCU sẽ bị agent chặn kết nối sau khi cài.

**Bước 3:** Nhấn **🎲 Sinh Token** nếu chưa có Token — ô Token được điền mã ngẫu nhiên. **Ghi lại Token này** để nhập vào thông tin máy (mục 4.1).

![Đã sinh Token ngẫu nhiên](screenshots/zcu-setup-wizard-token-generated.png)
*Hình 54: Sau khi bấm 🎲 Sinh Token — ô Token được điền mã ngẫu nhiên (giá trị trong ảnh chỉ là minh họa)*

**Bước 4:** Giữ ô tick **"Tự động lưu máy tính này vào danh sách quản lý sau khi cài đặt thành công"** (mặc định bật) nếu muốn phần mềm tự cập nhật danh sách.

**Bước 5:** Nhấn **🚀 Bắt đầu Cài đặt**.

**Kết quả mong đợi:** Thanh tiến trình chạy, khung **💻 Nhật ký Cài đặt (Console Output)** hiện log từng bước:

![Đang cài đặt Remote Agent](screenshots/zcu-setup-wizard-installing.png)
*Hình 55: Đang cài đặt — Nhật ký Cài đặt hiện log từng bước [3/7]…[6/7] (cài thư viện X11, .NET Runtime, tải agent, tạo service), tiến trình đạt 85%*

Khi hoàn tất, tiến trình đạt 100% và log báo cài đặt thành công:

![Cài đặt Remote Agent hoàn tất](screenshots/zcu-setup-wizard-success.png)
*Hình 56: Hoàn tất — tiến trình 100%, log kết thúc bằng dòng "CÀI ĐẶT THÀNH CÔNG! ZcuAgent service đang HOẠT ĐỘNG trên cổng 17600."*

**Trường hợp lỗi:** Hồ sơ máy thiếu thông tin (IP / SSH user / Token), sai mật khẩu SSH hoặc không tới được máy → thông báo lỗi đỏ ở thanh trạng thái dưới cùng. Kiểm tra lại thông tin trong hồ sơ máy (nút **Sửa**) rồi thử lại.

![Lỗi khi thiếu thông tin cài đặt](screenshots/zcu-setup-wizard-error.png)
*Hình 57: Thông báo lỗi đỏ ở thanh trạng thái khi hồ sơ máy thiếu thông tin (IP / SSH user / Token)*

### 9.2 Cài ứng dụng lên máy ZCU từ xa

**Mục đích:** Tải lên và cài đặt gói phần mềm (`.deb`, `.sh`, `.run`) lên máy ZCU, hoặc gỡ một phần mềm đã cài — không cần thao tác trực tiếp trên máy đích.

**Cách mở:** Màn hình chính → nhấn **`⋯` → Cài / gỡ app** trên dòng máy (cần chấm **SSH** xanh).

![Cửa sổ Cài đặt phần mềm từ xa](screenshots/remote-app-install-default.png)
*Hình 58: Cửa sổ Cài đặt phần mềm từ xa — khung máy đích, ô Sudo password, ô chọn file cài đặt (.deb/.sh/.run) và ô Gỡ cài đặt kèm nút 🗑️ Gỡ ứng dụng*

**Cài đặt phần mềm:**

**Bước 1 (nếu cần):** Gõ mật khẩu sudo — để trống nếu giống mật khẩu SSH.

**Bước 2:** Nhấn **Duyệt File...** và chọn gói cài đặt (`.deb`, `.sh` hoặc `.run`) trên máy của bạn.

![Đã chọn file cài đặt](screenshots/remote-app-install-file-selected.png)
*Hình 59: Sau khi Duyệt File... — đường dẫn gói cài đặt đã chọn hiển thị trong ô Cài đặt*

**Bước 3:** Nhấn **🚀 Bắt đầu Cài đặt**.

**Kết quả mong đợi:** Khung **💻 Nhật ký cài đặt (Console Output)** hiện tiến trình tải lên và cài đặt; kết thúc bằng thông báo thành công:

Log lần lượt hiển thị: kết nối SSH tới máy đích, tải gói cài đặt lên qua SFTP, chạy lệnh cài đặt trên máy ZCU, và kết thúc bằng dòng xác nhận cài đặt thành công ở cuối nhật ký.

**Gỡ phần mềm:**

**Bước 1:** Gõ tên gói vào ô **Gỡ cài đặt** (gõ để tìm), hoặc nhấn **▼** để mở danh sách các gói đã cài trên máy đích.

**Bước 2:** Nhấn **🗑️ Gỡ ứng dụng**.

![Danh sách package đã cài](screenshots/remote-app-install-uninstall.png)
*Hình 60: Bấm ▼ — danh sách các package đã cài trên máy đích mở ra để chọn gói cần gỡ*

**Trường hợp lỗi:** Thông báo lỗi màu đỏ ở thanh trạng thái dưới cùng (chưa chọn file cài đặt, sai SSH, gói không hợp lệ...).

![Lỗi ở thanh trạng thái](screenshots/remote-app-install-error.png)
*Hình 61: Thông báo lỗi đỏ ở thanh trạng thái — ví dụ bấm Bắt đầu Cài đặt khi chưa chọn file cài đặt*

> ⚠️ **Cảnh báo:** Chỉ cài gói phần mềm có nguồn gốc tin cậy (do KZTEK hoặc đơn vị quản lý cung cấp). Gỡ nhầm gói hệ thống có thể làm máy ZCU ngừng hoạt động.

### 9.3 Triển khai chế độ Kiosk (`KioskDeployWindow`)

**Mục đích:** Cấu hình máy đích thành máy trình chiếu chuyên dụng (kiosk) hoàn toàn từ xa qua SSH cho **3 hệ điều hành**: **Ubuntu Desktop (GNOME Shell)**, **Lubuntu (LXQt/Openbox)** và **Windows 10/11 (Desktop / Kiosk)**. Hỗ trợ **tự động đọc trạng thái hiện tại (Probe)** khi mở cửa sổ và **chỉ triển khai các mục có thay đổi (Diff-only deploy)** để tiết kiệm thời gian.

**Cách mở:** Màn hình chính → nhấn **`⋯` → Thiết lập Kiosk** trên dòng máy (cần chấm **SSH** xanh).

#### Chọn Hệ điều hành máy đích & Probe trạng thái hiện tại
Khi mở cửa sổ `KioskDeployWindow`, phần mềm tự động kết nối SSH để nhận diện hệ điều hành máy đích (**Ubuntu Desktop (GNOME Shell)**, **Lubuntu (LXQt/Openbox)**, hoặc **Windows 10/11 (Desktop / Kiosk)**) và đọc cấu hình Kiosk hiện tại để tick/bỏ tick sẵn các ô tương ứng.

- **Reset màu màn hình (Night Light / Gamma):** chỉ hiển thị cho **Ubuntu/Lubuntu** — dùng khi màn hình máy đích bị ám màu (xanh/tím) sau khi đổi phiên X11↔Wayland.
- **Sudo password:** chỉ hiển thị cho **Ubuntu/Lubuntu** (tự ẩn khi chọn Windows 10/11).

| Hệ điều hành | Giao diện & đặc điểm cấu hình Kiosk |
|---|---|
| **Ubuntu Desktop (GNOME Shell)** | Tab **Config máy tính** gồm: ① Ẩn giao diện GNOME (*Top Bar, Activities, Workspace Switcher, Dash, Ubuntu Dock, Desktop Icons*) và ② Hành vi máy (*unclutter, bàn phím ảo, hot corner/khóa màn hình, chặn sleep, gnome-initial-setup, Autologin GDM, khóa 1 workspace tĩnh, dconf lock, ufw*). |
| **Lubuntu (LXQt/Openbox)** | Tab **Config máy tính** gồm: ① Ẩn giao diện LXQt (*Ẩn thanh panel LXQt, Tắt icon trên desktop `pcmanfm-qt`*) và ② Hành vi máy (*unclutter, chặn sleep, Autologin SDDM/LightDM, khóa 1 desktop tĩnh Openbox, khóa phím tắt LXQt/Openbox, ufw*). **Lưu ý quan trọng:** *Ẩn thanh panel LXQt cũng ẩn luôn Start Menu nên phím Win sẽ không mở được menu.* |
| **Windows 10/11 (Desktop / Kiosk)** | Không cần Sudo password. Các tùy chọn 2 chiều: *Ẩn Taskbar, Tắt icon Desktop, Khóa phím tắt thoát (`Ctrl+Alt+Del`/Task Manager), Tắt Edge Swipe*. Các tùy chọn **1 chiều** (bỏ tick không tự hoàn tác): *Chặn Sleep, Tự động đăng nhập (AutoLogon), Chặn Windows Update tự khởi động lại, Bật tường lửa*. |

![Thiết lập Kiosk cho Ubuntu GNOME](screenshots/kiosk-deploy-ubuntu-v2.png)
*Hình 62: Cửa sổ Thiết lập Kiosk (`KioskDeployWindow` v2.0) — cấu hình cho Ubuntu Desktop (GNOME Shell)*

![Thiết lập Kiosk cho Lubuntu LXQt](screenshots/kiosk-deploy-lubuntu-v2.png)
*Hình 62b: Cửa sổ Thiết lập Kiosk cho Lubuntu (LXQt/Openbox) — lưu ý ẩn thanh panel LXQt cũng ẩn luôn Start Menu*

![Thiết lập Kiosk cho Windows 10/11](screenshots/kiosk-deploy-windows-v2.png)
*Hình 62c: Cửa sổ Thiết lập Kiosk cho Windows 10/11 — tự ẩn ô Sudo password và thẻ Reset màu màn hình*

#### Tab "Config máy tính" & Tab "Config phần mềm"
Mỗi tab có nút triển khai riêng (**Deploy Config máy tính** và **Deploy Config phần mềm**) để bạn có thể đổi ứng dụng Kiosk mà không cần chạy lại phần cấu hình hệ điều hành.

![Tab Config máy tính](screenshots/kiosk-deploy-tab-computer.png)
*Hình 62d: Chi tiết các nhóm tùy chọn trên Tab Config máy tính*

- **Kiosk user (autologin):** tài khoản trên máy ZCU sẽ được tự đăng nhập.
- **Cột ① Ẩn giao diện GNOME:** Ẩn Top Bar, Ẩn nút Activities, Ẩn Workspace Switcher, Ẩn Dash, **Tắt Ubuntu Dock (thanh icon bên cạnh)** (mặc định tick ON), **Tắt Desktop Icons (icon trên desktop)** (mặc định **không tick** — giữ bật để icon shortcut app trên desktop click được, xem ghi chú F14 bên dưới).
- **Cột ② Hành vi máy / màn hình:** Cài unclutter (tự ẩn con trỏ chuột), Tắt bàn phím ảo, Tắt hot corner / thông báo / khóa màn hình, Chặn ngủ khi cắm điện, Bỏ qua màn hình thiết lập ban đầu, Autologin, Khóa còn 1 workspace tĩnh, **Khoá lối thoát kiosk (dconf lock)**.

> **Lưu ý:** Mỗi ô tick là công tắc **2 chiều**: tick = ẩn/tắt, bỏ tick = hiện lại/bật lại như mặc định (không phải "bỏ qua"). Riêng "Cài unclutter" chỉ 1 chiều — bỏ tick không tự gỡ phần đã cài. Di chuột lên dấu **❓** cạnh từng dòng để xem giải thích chi tiết.

> **Ghi chú (F14 — Icon desktop không click được):** Trên Ubuntu GNOME, sau khi cài app kiosk, package thường tạo sẵn icon shortcut trong `~/Desktop/`. Tuy nhiên từ GNOME 41+, tiện ích Desktop Icons NG (`ding@rastersoft.com`) **từ chối chạy** bất kỳ file `.desktop` nào chưa được đánh dấu tin cậy (`metadata::trusted`). Kiosk Deploy đã tự động xử lý vấn đề này: khi deploy (Autostart bật), script tạo file `~/Desktop/ipgs-kiosk.desktop` và gọi `gio set metadata::trusted true` ngay — sau khi deploy thành công, người dùng có thể double-click icon trên desktop để mở app. Để icon hiển thị được, **cần giữ ô "Tắt Desktop Icons" không tick** (mặc định).

#### Tab "⚙️ Config phần mềm"

![Tab Config phần mềm](screenshots/kiosk-deploy-tab-software.png)
*Hình 63: Tab Config phần mềm — ô App exec (lệnh autostart app) và 2 ô tick: Tắt popup Software Updater, Autostart app + unclutter khi vào desktop*

- **App exec:** lệnh mở phần mềm kiosk khi máy khởi động.
- **Tắt popup + auto-download Software Updater:** chặn trình cập nhật hệ điều hành hiện thông báo che màn hình kiosk.
- **Autostart app + unclutter khi vào desktop:** tự mở phần mềm ngay khi máy vào màn hình chính.
- **Watchdog: tự khởi động lại app kiosk khi đóng/crash** *(mới — tick sẵn mặc định):* cài một dịch vụ nền (systemd) giám sát phần mềm kiosk. Nếu phần mềm bị đóng hoặc gặp sự cố (crash), dịch vụ sẽ **tự mở lại phần mềm sau khoảng 10 giây**, không để lộ màn hình nền trống. Dịch vụ **không bao giờ tự bỏ cuộc**: kể cả khi phần mềm lỗi liên tục hoặc chưa được cài, nó vẫn kiên trì thử lại mỗi 10 giây (máy kiosk không có người trực — thà thử mãi còn hơn dừng hẳn và bỏ trống màn hình); nhịp 10 giây đủ chậm để không làm đầy nhật ký hệ thống. Khi bật Watchdog, phần mềm được dịch vụ này quản lý — autostart `.desktop` của phần mềm được tự động gỡ bỏ (tránh chạy 2 bản cùng lúc), bất kể ô Autostart ở trên. Bỏ tick để gỡ dịch vụ (phần mềm quay về tự mở bằng autostart `.desktop` nếu còn tick ô ở trên).

> 📱 **Lưu ý cho máy MÀN HÌNH CẢM ỨNG (không có bàn phím):** ô tick **"Ẩn nút Activities"** (Tab "🖥️ Config máy tính") ngoài việc ẩn nút Activities còn cài thêm một tiện ích **được cấu hình để chặn** các **cử chỉ cảm ứng** mở màn hình Activities overview (vuốt nhiều ngón, vuốt từ mép, chạm-giữ, di góc màn hình). Trên GNOME, các cử chỉ này không thể tắt bằng cấu hình thông thường — tiện ích vô hiệu màn hình overview theo mọi cách gọi, trong khi **thao tác chạm 1 ngón để dùng phần mềm vẫn hoạt động bình thường**. Cần **khởi động lại máy** để tiện ích có hiệu lực, và nên **nghiệm thu trực tiếp tại máy** sau khi cài: thử vuốt nhiều ngón / chạm-giữ trên màn hình cảm ứng để xác nhận overview không còn mở được. Nếu là máy có bàn phím, kết hợp thêm ô **"Khoá lối thoát kiosk (dconf lock)"** để chặn các phím tắt.

#### Thực hiện Deploy & Thông báo "Reboot ngay / Để sau"

**Bước 1:** Kiểm tra kỹ các lựa chọn ở tab muốn triển khai.

**Bước 2:** Nhấn **Deploy Config máy tính** (hoặc **Deploy Config phần mềm**). Hệ thống tự so sánh với trạng thái đã đọc (Probe) và **chỉ thực thi các mục có thay đổi (Diff-only)**; nếu không có mục nào thay đổi, hệ thống thông báo bỏ qua để không mất thời gian.

**Bước 3 (Khởi động lại máy đích):** Khi có thay đổi liên quan đến **Autologin**, **Chặn Sleep** hoặc **Khóa lối thoát Kiosk (Lockdown)**, sau khi deploy xong phần mềm tự động hiển thị hộp thoại hỏi: **"Reboot ngay"** / **"Để sau"**.
- Chọn **Reboot ngay**: CCU gửi lệnh khởi động lại ngay tới máy đích qua SSH để cấu hình Kiosk có hiệu lực tức thì.
- Chọn **Để sau**: lưu cấu hình và tự khởi động lại máy đích thủ công sau.

**Kết quả mong đợi:** Khung **Nhật ký Deploy (Console Output)** hiện log từng bước cấu hình (ghi rõ đường dẫn bộ script `.../Resources/scripts/linux-kiosk` hoặc `lubuntu-kiosk`) cho tới khi hoàn tất.

**Trường hợp lỗi:** Thanh trạng thái dưới cùng hiển thị thông báo lỗi màu đỏ nêu rõ nguyên nhân (sai thông tin SSH, mất kết nối tới máy đích, hoặc script cấu hình trên máy ZCU chạy thất bại — ví dụ không áp dụng được Autologin do sai mật khẩu sudo). Deploy chỉ báo hoàn tất khi mọi bước cấu hình trên máy ZCU chạy thành công; riêng Autologin còn được đọc lại file cấu hình để xác nhận đã ghi đúng (log hiện dòng `AUTOLOGIN-VERIFIED`).

> 💡 **Ghi chú Autologin:** trình cài tự nhận diện trình quản lý đăng nhập của máy ZCU (GDM trên Ubuntu, hoặc LightDM/SDDM trên bản Linux khác) và ghi cấu hình tương ứng. Với GDM, ngoài chế độ tự đăng nhập ngay khi khởi động, trình cài còn đặt thêm cơ chế dự phòng: nếu vì lý do hiếm gặp (khởi động bất thường sau mất điện/crash) màn hình đăng nhập vẫn hiện ra, máy sẽ tự đăng nhập sau 5 giây — không cần thao tác.

**Khắc phục sự cố — đã cài Autologin nhưng máy vẫn hỏi đăng nhập sau khi khởi động lại:**

1. Xem lại Nhật ký Deploy lần cài gần nhất: phải có dòng `AUTOLOGIN-VERIFIED`. Nếu thấy `AUTOLOGIN-FAILED` hoặc trạng thái đỏ → thường do sai mật khẩu sudo; nhập lại và Deploy lại.
2. Trên máy ZCU chạy `grep -E '^(Automatic|Timed)' /etc/gdm3/custom.conf` — kết quả đúng phải có `AutomaticLoginEnable = true`, `AutomaticLogin = <tên user>`, `TimedLoginEnable = true`.
3. Nếu cấu hình đúng mà một lần khởi động cá biệt vẫn đứng ở màn hình đăng nhập quá 10 giây: đây là lỗi hiếm của GDM khi khởi động bất thường — với bản cài mới (có TimedLogin dự phòng) máy sẽ tự vào sau 5 giây; bản cài cũ cần chạy lại Kiosk Deploy để nhận cơ chế dự phòng này.

#### Khoá lối thoát kiosk (dconf lock) — chặn người dùng thoát khỏi phần mềm

Ô tick **"Khoá lối thoát kiosk (dconf lock)"** (tick sẵn mặc định) khoá các "lối thoát" mà người đứng máy có thể dùng để rời khỏi phần mềm kiosk. Khoá được áp ở **mức hệ thống kèm khoá (lock)** nên người dùng KHÔNG tự bật lại được, kể cả khi biết lệnh cấu hình. Cụ thể, sau khi Deploy và **khởi động lại máy**:

- Phím **Super** (phím Windows) không mở được Activities Overview / ô "Type to search" nữa; máy đăng nhập vào thẳng phần mềm, không vào màn hình overview.
- **Alt+F2** (Run a Command), **Ctrl+Alt+T** (Terminal), **Alt+Tab / Super+Tab** (chuyển cửa sổ), **Alt+F4** (đóng cửa sổ), các phím chuyển workspace: đều bị vô hiệu.
- **Super+1..9** (mở nhanh ứng dụng ghim trong Favorites — có thể gồm Terminal/Files), **Alt+`** (chuyển cửa sổ cùng ứng dụng), **Alt+Space** (menu cửa sổ có nút Close/Minimize), **Super+H** (thu nhỏ cửa sổ): đều bị vô hiệu *(bổ sung từ bản cập nhật 2026-07-27)*.
- Menu hệ thống không còn cho **Đăng xuất / Đổi người dùng**; chặn chạy lệnh, khoá màn hình, in ấn.
- Ô tìm kiếm trong overview bị ẩn hoàn toàn — không còn ô gõ tên ứng dụng để mở Terminal/Settings.

> 🔧 **Cập nhật 2026-07-27 — bổ sung cấu hình chặn cử chỉ cảm ứng:** với các bản cài mới, ô tick **"Ẩn nút Activities"** cài thêm tiện ích **được cấu hình để vô hiệu** màn hình Activities overview theo mọi cách gọi — kể cả khi mở bằng **cử chỉ cảm ứng** (vuốt nhiều ngón, vuốt mép, chạm-giữ) hay di góc màn hình. Cần **khởi động lại máy** để có hiệu lực. ⚠️ Cơ chế này **cần được nghiệm thu trực tiếp tại máy** (thử tay các cử chỉ trên màn cảm ứng thật) trước khi coi là đã chặn xong — không thể kiểm chứng từ xa. Đây là vá bổ sung cho khoá dconf (chỉ chặn được phím tắt). *Về lâu dài, cách bền vững nhất vẫn là dùng phiên kiosk chuyên dụng của hệ điều hành — sẽ cân nhắc khi nâng cấp Ubuntu.*

**Quản trị viên tạm mở khoá khi cần bảo trì (QUAN TRỌNG — cách vào lại máy):**

1. **Cách 1 (khuyến nghị):** trong cửa sổ Deploy Kiosk Setup, **bỏ tick** "Khoá lối thoát kiosk (dconf lock)" rồi nhấn 🚀 Deploy → khởi động lại máy ZCU. Các phím tắt/menu hoạt động trở lại. Bảo trì xong, tick lại và Deploy để khoá.
2. **Cách 2 (qua SSH — luôn dùng được vì SSH KHÔNG bị khoá):** chạy lệnh gỡ khoá cài sẵn:
   ```
   sudo ipgs-kiosk-unlock
   ```
   Lệnh này xoá cấu hình khoá (kể cả file backup cũ còn sót có thể tái áp khoá), chạy `dconf update` và **tự xác minh** đã gỡ thật — kết thúc phải thấy dòng `UNLOCK-VERIFIED: overlay-key writable=true`. Sau đó khởi động lại (hoặc đăng xuất/đăng nhập lại). Khoá lại bằng cách chạy Kiosk Deploy với ô tick bật.
   > ⚠️ Nếu máy cài bằng bản cũ chưa có lệnh `ipgs-kiosk-unlock`: chạy Kiosk Deploy lại một lần (tick khoá) để nhận lệnh này, hoặc gỡ tay rồi **bắt buộc kiểm tra lại**: `sudo rm /etc/dconf/db/local.d/00-kiosk-lockdown* /etc/dconf/db/local.d/locks/00-kiosk-lockdown* && sudo dconf update` (chú ý dấu `*` — xoá cả file `.bak` còn sót, vì dconf nạp mọi file trong thư mục đó bất kể tên), sau đó `gsettings writable org.gnome.mutter overlay-key` trong phiên user phải trả về `true`.
3. Mọi thao tác quản trị từ xa (Quản lý File, CMD Shell, Remote Desktop, cập nhật agent) **không bị ảnh hưởng** bởi khoá này — SSH và Remote Agent vẫn hoạt động bình thường.

> 💡 **Lưu ý kỹ thuật:** thay đổi khoá/mở khoá chỉ có hiệu lực đầy đủ sau khi **khởi động lại máy** (hoặc đăng xuất/đăng nhập lại) — phiên GNOME đang chạy vẫn dùng cấu hình cũ cho tới lúc đó.

#### Watchdog tự khởi động lại phần mềm kiosk — quản trị & bảo trì

Khi tick **"Watchdog: tự khởi động lại app kiosk khi đóng/crash"** (Tab "⚙️ Config phần mềm"), sau khi Deploy + khởi động lại máy, phần mềm kiosk sẽ được một dịch vụ nền giám sát và tự bật lại nếu bị đóng/crash.

- **Tạm dừng để bảo trì (ví dụ cần đóng phần mềm để thao tác trên máy):** qua SSH, chạy `systemctl --user stop ipgs-kiosk-app.service` để tạm dừng (phần mềm sẽ không tự bật lại cho tới khi start lại hoặc khởi động máy). Bật lại: `systemctl --user start ipgs-kiosk-app.service`.
- **Gỡ hẳn Watchdog:** trong cửa sổ Deploy Kiosk Setup, **bỏ tick** ô Watchdog rồi 🚀 Deploy; hoặc qua SSH: `systemctl --user disable --now ipgs-kiosk-app.service`.
- **Nếu phần mềm kiosk chưa được cài (chưa có file chạy):** dịch vụ vẫn kiên trì thử lại **mỗi 10 giây** (không bao giờ tự dừng hẳn — thiết kế cho máy không người trực); sau khi cài phần mềm, lần thử kế tiếp sẽ chạy thành công mà không cần thao tác gì thêm. Nhịp 10 giây đủ chậm để không làm đầy nhật ký hệ thống. Xem trạng thái: `systemctl --user status ipgs-kiosk-app.service`.
- Watchdog chạy dưới tài khoản kiosk theo phiên đồ hoạ — **không ảnh hưởng** tới SSH, Remote Agent hay các thao tác quản trị từ xa.

> ⚠️ **Cảnh báo:** Deploy thay đổi cấu hình hệ điều hành của máy ZCU (giao diện, tự đăng nhập, tự mở phần mềm). Chỉ thực hiện khi được phân công và đã thống nhất cấu hình với đơn vị quản lý. Muốn hoàn tác, bỏ tick các mục tương ứng rồi Deploy lại.

---

## 10. Bản quyền phần mềm

### 10.1 Nhập & kích hoạt bản quyền

**Mục đích:** Kích hoạt bản quyền phần mềm CCU bằng mã do KZTEK cấp, gắn với mã thiết bị (Hardware ID) của máy.

**Cách mở:** Cửa sổ kích hoạt bản quyền do KZTEK kích hoạt kèm theo bản phát hành khi có yêu cầu quản lý bản quyền — trong bản phần mềm hiện tại, cửa sổ này không có nút mở từ giao diện chính. Liên hệ KZTEK (chương 15) nếu bạn cần kích hoạt bản quyền.

![Cửa sổ Kích hoạt bản quyền](screenshots/license-default.png)
*Hình 64: Cửa sổ Kích hoạt bản quyền — ô Mã thiết bị (Hardware ID) hiển thị sẵn kèm nút 📋 Copy, ô Nhập mã kích hoạt còn trống*

**Các bước thực hiện:**

**Bước 1:** Nhấn **📋 Copy** cạnh ô **Mã thiết bị (Hardware ID)** để sao chép mã thiết bị.

**Bước 2:** Gửi Hardware ID cho KZTEK để nhận mã kích hoạt (License Key).

**Bước 3:** Dán mã nhận được vào ô **Nhập mã kích hoạt (License Key)**.

**Bước 4:** Nhấn **Kích hoạt**.

**Kết quả thành công:** Thông báo màu xanh "Kích hoạt thành công! Ứng dụng sẽ khởi động lại..." — chờ phần mềm tự mở lại.

![Kích hoạt bản quyền thành công](screenshots/license-success.png)
*Hình 65: Kích hoạt thành công — thông báo xanh "Kích hoạt thành công! Ứng dụng sẽ khởi động lại..."*

**Trường hợp lỗi:**

- Bỏ trống ô mã rồi bấm **Kích hoạt** → thông báo đỏ "Vui lòng nhập License Key."

![Lỗi khi chưa nhập mã](screenshots/license-error-empty.png)
*Hình 66: Bấm Kích hoạt khi ô mã còn trống — thông báo đỏ "Vui lòng nhập License Key."*

- Mã sai hoặc không khớp thiết bị → thông báo đỏ báo mã không hợp lệ.

![Lỗi mã không hợp lệ](screenshots/license-error-invalid.png)
*Hình 67: Nhập mã sai — thông báo đỏ "Chữ ký số License không hợp lệ (Bị giả mạo)."*

### 10.2 Câu hỏi khi bản quyền không hợp lệ

**Q: Nhập mã nhưng luôn báo không hợp lệ?**
A: Mã kích hoạt gắn với đúng một Hardware ID. Kiểm tra: (1) mã được cấp cho đúng máy này chưa (so lại Hardware ID đã gửi), (2) đã dán đủ toàn bộ mã, không thiếu ký tự đầu/cuối. Nếu vẫn lỗi, gửi lại Hardware ID cho KZTEK để cấp mã mới.

**Q: Đổi máy tính / cài lại Windows thì mã cũ còn dùng được không?**
A: Không — Hardware ID thay đổi theo máy. Liên hệ KZTEK để được cấp mã mới theo Hardware ID mới.

---

# PHẦN 2 — TRIỂN KHAI ZCU
*(dành cho Kỹ thuật viên)*

---

## 11. Chuẩn bị máy ZCU trước khi cài đặt

Chương này liệt kê những việc **bắt buộc kiểm tra** trên máy ZCU trước khi cài ZcuAgent. Bỏ qua bất kỳ mục nào cũng có thể khiến agent cài xong nhưng không chạy được.

### 11.1 Yêu cầu phần cứng & hệ điều hành

| Thành phần | Yêu cầu |
|---|---|
| Hệ điều hành | Ubuntu 22.04 (bản Desktop — cần môi trường đồ họa để truyền màn hình) |
| Phiên làm việc | **X11 (Ubuntu on Xorg)** — ZcuAgent không hoạt động trên Wayland |
| Tài khoản | Một tài khoản người dùng có quyền `sudo` (dùng để cài thư viện, mở tường lửa) |
| Mạng | Cắm cùng mạng LAN với máy CCU, có địa chỉ IP cố định hoặc DHCP reservation (khuyến nghị) |
| Dung lượng trống | ≥ 500 MB (cho .NET 8 Runtime + agent) |

> **Lưu ý:** Nên đặt IP tĩnh (hoặc gán IP cố định trên router) cho máy ZCU — nếu IP đổi sau mỗi lần khởi động, hồ sơ máy trên CCU sẽ sai địa chỉ và báo trạng thái đỏ.

### 11.2 Kiểm tra và chuyển phiên làm việc sang X11

ZcuAgent chụp màn hình và bơm chuột/bàn phím qua giao thức X11 (XShm/XTest). Khi khởi động, agent **tự kiểm tra biến môi trường `XDG_SESSION_TYPE` và từ chối chạy** nếu không phải `x11` — đây là hành vi có chủ đích, không phải lỗi.

**Bước 1:** Mở Terminal trên máy ZCU, kiểm tra loại phiên hiện tại:

```bash
echo $XDG_SESSION_TYPE
```

- Kết quả `x11` → đạt yêu cầu, sang mục 11.3.
- Kết quả `wayland` → làm tiếp Bước 2.

> **Lưu ý:** Nếu kiểm tra từ xa qua SSH (không ngồi trực tiếp tại máy), biến `XDG_SESSION_TYPE` của phiên SSH không phản ánh phiên đồ họa. Khi đó dùng `loginctl list-sessions` để xem số phiên, rồi `loginctl show-session <số phiên> -p Type` — kết quả phải là `Type=x11`:

![Kiểm tra loại phiên bằng loginctl](screenshots/zcu-terminal-session-x11.png)
*Hình 68: Kiểm tra qua SSH bằng `loginctl list-sessions` và `loginctl show-session <số> -p Type` — phiên đồ họa của người dùng trả về `Type=x11`, đạt yêu cầu*

**Bước 2 (nếu đang là Wayland):** Script `setup-zcu-agent.sh` trên Ubuntu dùng GDM sẽ **tự đặt `WaylandEnable=false`** trong `/etc/gdm3/custom.conf` — sau đó chỉ cần **khởi động lại máy ZCU** để vào phiên Xorg. Làm thủ công: đăng xuất khỏi phiên hiện tại. Tại màn hình đăng nhập, nhấp biểu tượng **bánh răng** (góc dưới bên phải, hiện sau khi chọn tên người dùng) và chọn **"Ubuntu on Xorg"**, rồi đăng nhập lại.

**Bước 3:** Chạy lại lệnh ở Bước 1 để xác nhận kết quả đã là `x11`.

### 11.3 Cài đặt & bật SSH server

SSH không bắt buộc để agent chạy, nhưng **bắt buộc** nếu muốn dùng: cài agent từ xa (mục 9.1), Quản lý File, chạy lệnh, giám sát, cài app và Kiosk từ CCU. Khuyến nghị luôn cài.

```bash
sudo apt update                     # cập nhật danh sách gói
sudo apt install -y openssh-server  # cài SSH server
sudo systemctl enable --now ssh     # bật ngay và tự chạy khi khởi động
systemctl status ssh                # kiểm tra: phải thấy "active (running)"
```

![Xác nhận openssh-server đã cài](screenshots/zcu-terminal-ssh-install.png)
*Hình 69: Xác nhận trên máy ZCU — `dpkg -l openssh-server` báo trạng thái `ii` (đã cài đặt) và gói đang ở phiên bản mới nhất*

### 11.4 Kiểm tra kết nối mạng giữa CCU và ZCU

Thực hiện từ **máy CCU** (Windows, mở Command Prompt):

```powershell
ping 192.168.1.x        # thay bằng IP máy ZCU — phải có phản hồi (Reply)
```

Sau khi cài SSH (mục 11.3), kiểm tra thêm cổng 22 từ máy CCU:

```powershell
Test-NetConnection 192.168.1.x -Port 22   # PowerShell — TcpTestSucceeded : True
```

Nếu ping không thông: kiểm tra hai máy có cùng dải mạng không, dây mạng/Wi-Fi của ZCU, và tường lửa giữa hai máy (cần mở cổng **22** và **17600** theo chiều CCU → ZCU, xem mục 2.3).

### 11.5 Checklist trước khi cài

- [ ] Ubuntu 22.04, phiên đăng nhập là **Ubuntu on Xorg** (`XDG_SESSION_TYPE` = `x11`)
- [ ] Có tài khoản với quyền `sudo`, biết mật khẩu
- [ ] `openssh-server` đang chạy (`systemctl status ssh` → active)
- [ ] Máy CCU ping được IP máy ZCU
- [ ] Đã ghi lại: IP máy ZCU, tên người dùng, mật khẩu — để nhập vào hồ sơ máy trên CCU (mục 4.1)

---

## 12. Cài đặt ZcuAgent

Có **2 cách cài** ZcuAgent. Cách 1 làm hoàn toàn từ máy CCU, không cần gõ lệnh trên máy ZCU — dùng khi SSH đã sẵn sàng (chương 11). Cách 2 thao tác trực tiếp trên máy ZCU — dùng khi chưa có SSH hoặc cần chủ động kiểm soát từng bước.

> **Lưu ý:** Gói `.deb` nhắc đến ở mục 9.2 là gói **phần mềm ứng dụng** (ví dụ IPGSUseCam) cài lên máy ZCU — không phải gói cài ZcuAgent. ZcuAgent được triển khai bằng 2 cách dưới đây.

### 12.1 Cách 1 — Cài từ xa bằng phần mềm CCU (khuyến nghị)

Toàn bộ thao tác màn hình đã mô tả chi tiết tại **mục 9.1** (nút **⚡ Cài remote** → Trình hướng dẫn cài Remote Agent). Về mặt kỹ thuật, trình hướng dẫn tự động làm trên máy ZCU qua SSH đúng những việc sau (để kỹ thuật viên biết chuyện gì xảy ra):

1. Cài các thư viện X11 cần thiết: `libx11-6`, `libxext6`, `libxtst6` (qua `apt-get`, cần mật khẩu sudo).
2. Cài .NET 8 Runtime vào `~/.dotnet` nếu máy chưa có.
3. Tải file thực thi `IPGS.RemoteControl.ZcuAgent` lên thư mục `~/ipgs/remote-agent/`.
4. Ghi file cấu hình `~/ipgs/remote-agent/appsettings.json` theo tham số đã nhập trên wizard (cổng, Token, AllowedClientIPs, FPS, JPEG).
5. Tạo **systemd user service** `ipgs-remote-agent.service`, bật `enable` + `loginctl enable-linger` để agent tự chạy cùng máy.
6. Khởi động service và kiểm tra trạng thái `active`.

Sau khi wizard báo hoàn tất, kiểm tra lại theo mục 12.5.

### 12.2 Cách 2 — Cài thủ công bằng script `setup-zcu-agent.sh`

Thực hiện trực tiếp trên máy ZCU (hoặc qua một phiên SSH tự mở).

**Bước 1:** Chép 2 thứ sang máy ZCU (bằng USB hoặc `scp`): script `setup-zcu-agent.sh` và file thực thi `IPGS.RemoteControl.ZcuAgent` (bản publish `linux-x64` do KZTEK cung cấp kèm bản phát hành).

```bash
# Ví dụ chép bằng scp từ một máy khác trong mạng:
scp setup-zcu-agent.sh IPGS.RemoteControl.ZcuAgent <tên người dùng>@192.168.1.x:~/
```

**Bước 2:** Trên máy ZCU, chạy script với các tham số theo thứ tự `[CỔNG] [TOKEN] [ALLOWED_IPS] [FPS] [JPEG]` — tham số nào bỏ trống sẽ dùng mặc định:

```bash
chmod +x ~/setup-zcu-agent.sh          # cấp quyền thực thi cho script
~/setup-zcu-agent.sh 17600 "<mã kết nối>" 192.168.1.0/24 15 70
```

| Tham số | Mặc định nếu bỏ trống | Ý nghĩa |
|---|---|---|
| CỔNG | `17600` | Cổng TCP agent lắng nghe |
| TOKEN | Sinh ngẫu nhiên bằng `openssl rand -hex 16` | Mã bảo mật — **ghi lại giá trị hiển thị cuối script** để nhập vào CCU |
| ALLOWED_IPS | `192.168.0.0/16,10.0.0.0/8,172.16.0.0/12` (các dải LAN riêng) | Dải IP được phép kết nối — nhiều dải cách nhau dấu phẩy; nên thu hẹp thành đúng dải mạng, ví dụ `192.168.1.0/24` |
| FPS | `15` | Số khung hình/giây |
| JPEG | `70` | Chất lượng nén ảnh (%) |

Script lần lượt: cảnh báo nếu phiên là Wayland → cài thư viện X11 → cài .NET 8 Runtime (nếu thiếu) → ghi `appsettings.json` → tạo + enable service `ipgs-remote-agent.service` → mở cổng trên tường lửa UFW → tắt tự khóa màn hình GNOME (tránh màn hình đen khi remote). Trong quá trình chạy, script hỏi mật khẩu `sudo` khi cần.

Trên màn hình terminal, script in tiến trình theo từng bước đánh số **[1/7] → [7/7]** (kiểm tra phiên, cài thư viện X11, cài .NET Runtime, ghi cấu hình, tạo service, mở tường lửa, tắt khóa màn hình) và kết thúc bằng khối **"HOÀN THÀNH CÀI ĐẶT"** — trong đó in ra giá trị Cổng và Token đã cài. **Ghi lại Token này** để khai báo máy trên CCU.

**Bước 3:** Chép file thực thi vào thư mục cài đặt và khởi động service (script đã tự làm nếu file có sẵn từ trước; nếu script báo "File ... chưa có" thì làm tay):

```bash
mkdir -p ~/ipgs/remote-agent
cp ~/IPGS.RemoteControl.ZcuAgent ~/ipgs/remote-agent/     # chép binary vào thư mục cài đặt
chmod +x ~/ipgs/remote-agent/IPGS.RemoteControl.ZcuAgent  # cấp quyền thực thi
systemctl --user start ipgs-remote-agent.service           # khởi động agent
```

**Bước 4:** Kiểm tra theo mục 12.5, rồi khai báo máy vào CCU (mục 4.1) với đúng IP + cổng + Token vừa cài.

### 12.3 Vị trí file sau khi cài

| Thành phần | Đường dẫn trên máy ZCU |
|---|---|
| File thực thi agent | `~/ipgs/remote-agent/IPGS.RemoteControl.ZcuAgent` |
| File cấu hình | `~/ipgs/remote-agent/appsettings.json` |
| Unit file systemd (user service) | `~/.config/systemd/user/ipgs-remote-agent.service` |
| .NET Runtime (nếu cài bởi script/wizard) | `~/.dotnet/` |
| Log | systemd journal (xem `journalctl`, mục 12.5) — agent không ghi file log riêng |

*(`~` là thư mục nhà của tài khoản đã dùng để cài, ví dụ `/home/<tên người dùng>`.)*

### 12.4 Cấu hình `appsettings.json`

File `~/ipgs/remote-agent/appsettings.json` do trình cài đặt **tự sinh** theo tham số bạn nhập — bình thường không cần sửa tay. Cấu trúc (khối `RemoteControl`):

```json
{
  "RemoteControl": {
    "Port": 17600,
    "Token": "<mã kết nối>",
    "AllowedClientIPs": [ "192.168.1.0/24" ],
    "TargetFps": 15,
    "JpegQuality": 70,
    "MaxFrameBytes": 8388608,
    "AdaptiveQuality": true,
    "RequireTls": false,
    "EnableFileTransfer": true
  }
}
```

| Khóa | Ý nghĩa | Ghi chú |
|---|---|---|
| `Port` | Cổng TCP agent lắng nghe | Mặc định 17600. **Giá trị thực tế là giá trị trình cài đặt đã ghi vào file này** — nếu tài liệu/bản mẫu nào đó ghi cổng khác (ví dụ bản cấu hình mẫu cũ dùng 5900), hãy lấy nội dung file trên máy làm chuẩn |
| `Token` | Mã bảo mật dùng chung với CCU | Bắt buộc — agent từ chối kết nối sai Token. Không gửi Token qua kênh không an toàn |
| `AllowedClientIPs` | Danh sách IP/dải CIDR được phép kết nối | **Danh sách rỗng = chặn tất cả** (mặc định an toàn). `0.0.0.0/0` = cho phép mọi IP — agent chấp nhận nhưng ghi cảnh báo lúc khởi động |
| `EnableDesktopIntegration` | Cho phép chat notification (`notify-send`) và đồng bộ clipboard (`xclip`) | Mặc định `true`; đặt `false` nếu muốn cấm agent gọi tiến trình ngoài |
| `TargetFps` | Khung hình/giây (5–30) | Giảm nếu mạng yếu |
| `JpegQuality` | Chất lượng nén (40–95) | Giảm nếu mạng yếu |
| `MaxFrameBytes` | Giới hạn kích thước 1 khung hình | Giữ mặc định 8388608 (8 MB) |
| `AdaptiveQuality` | Tự hạ/tăng FPS và chất lượng theo độ nghẽn (mục 5.1.10) | Mặc định `true`; `TargetFps`/`JpegQuality` là mức tối đa |
| `RequireTls` | `true` = chỉ nhận kết nối mã hóa TLS, từ chối client cũ (mục 13.6) | Mặc định `false` để tương thích CCU đời cũ |
| `TlsCertPath` | Đường dẫn file chứng chỉ TLS tự ký | Để trống = `agent-tls.pfx` cạnh agent, tự tạo lần đầu |
| `EnableFileTransfer` | Bật truyền file trong phiên remote (mục 5.1.9) | Mặc định `true` |
| `TransferDir` | Thư mục gửi/nhận file | Để trống = `~/RemoteTransfer` của người dùng chạy agent |
| `MaxTransferBytes` | Dung lượng tối đa mỗi file (byte) | Mặc định 1073741824 (1 GB) |

Xem nhanh cấu hình hiện tại trên máy:

```bash
cat ~/ipgs/remote-agent/appsettings.json
```

![Nội dung appsettings.json trên máy thật](screenshots/zcu-terminal-appsettings.png)
*Hình 70: Nội dung `appsettings.json` trên máy ZCU — khối RemoteControl với Port 17600, AllowedClientIPs, TargetFps 15, JpegQuality 70 (giá trị Token đã che)*

> ⚠️ **Cảnh báo:** Sau khi sửa tay `appsettings.json`, phải khởi động lại service (mục 12.5) thì thay đổi mới có hiệu lực. Nếu đổi `Port` hoặc `Token`, nhớ cập nhật lại hồ sơ máy trên CCU (mục 4.1) và tường lửa (`sudo ufw allow <cổng mới>/tcp`).

### 12.5 Quản lý dịch vụ systemd

ZcuAgent chạy dưới dạng **systemd user service** (gắn với tài khoản đã cài, không phải service hệ thống) — vì agent cần truy cập màn hình X11 của phiên đăng nhập. Các lệnh dưới đây chạy bằng chính tài khoản đó, **không dùng `sudo`**:

```bash
systemctl --user status  ipgs-remote-agent.service   # xem trạng thái — cần "active (running)"
systemctl --user restart ipgs-remote-agent.service   # khởi động lại (sau khi đổi cấu hình)
systemctl --user stop    ipgs-remote-agent.service   # dừng tạm
systemctl --user start   ipgs-remote-agent.service   # chạy lại
systemctl --user enable  ipgs-remote-agent.service   # tự chạy khi đăng nhập (trình cài đã bật sẵn)
systemctl --user disable ipgs-remote-agent.service   # bỏ tự chạy
```

![Trạng thái service ipgs-remote-agent](screenshots/zcu-terminal-service-status.png)
*Hình 71: `systemctl --user status ipgs-remote-agent` — service Loaded (enabled), Active: active (running), kèm các dòng log phiên kết nối gần nhất*

**Xem log của agent** (log ghi vào systemd journal):

```bash
journalctl --user -u ipgs-remote-agent.service -e     # nhảy tới log mới nhất
journalctl --user -u ipgs-remote-agent.service -f     # theo dõi log thời gian thực (Ctrl+C để thoát)
journalctl --user -u ipgs-remote-agent.service --since "1 hour ago"   # log 1 giờ gần nhất
```

![Log agent trong systemd journal](screenshots/zcu-terminal-journalctl.png)
*Hình 72: `journalctl --user -u ipgs-remote-agent` — log hoạt động của agent: TcpServer nhận kết nối từ máy CCU, các phiên mở/đóng*

**Để agent chạy cả khi chưa ai đăng nhập terminal:** trình cài đã bật *lingering* cho tài khoản (`sudo loginctl enable-linger <tên người dùng>`). Tuy nhiên phần truyền màn hình chỉ hoạt động khi phiên đồ họa X11 đang mở — với máy trạm không người trực, kết hợp **Autologin** (thiết lập được qua Kiosk Deploy, mục 9.3) để máy tự vào màn hình chính sau khi khởi động.

### 12.6 Kiểm tra sau cài đặt

Theo thứ tự từ máy ZCU ra tới máy CCU:

**1. Service đang chạy?** — `systemctl --user status ipgs-remote-agent.service` → `active (running)`.

**2. Agent đang lắng nghe đúng cổng?**

```bash
ss -tlnp | grep 17600      # phải thấy một dòng LISTEN trên cổng 17600
```

**3. Tường lửa có chặn cổng không?**

```bash
sudo ufw status            # xem trạng thái tường lửa UFW
```

- `Status: inactive` — tường lửa chưa bật (mặc định của Ubuntu), không chặn cổng nào nên agent kết nối được ngay. Vì lý do bảo mật, khi đưa máy vào vận hành nên bật tường lửa và chỉ mở đúng các cổng cần dùng: `sudo ufw allow 22/tcp && sudo ufw allow 17600/tcp && sudo ufw enable` (xem mục 13.5).
- `Status: active` — phải có luật `ALLOW` cho cổng agent; nếu thiếu, chạy `sudo ufw allow 17600/tcp`.

![Trạng thái tường lửa UFW](screenshots/zcu-terminal-ufw-status.png)
*Hình 73: `sudo ufw status verbose` trên máy thử nghiệm — `Status: inactive`: tường lửa chưa bật nên không chặn cổng nào (xem khuyến nghị bật UFW ở mục 13.5)*

**4. Từ máy CCU:** mở phần mềm CCU → chấm **Remote** của máy chuyển xanh (mục 3.2.2) → nhấn **Kết nối** thấy màn hình ZCU. Hoặc dùng **🔍 Quét mạng** (mục 4.2) — máy phải xuất hiện trong kết quả quét.

**Nếu chưa được:** xem FAQ mục 14.1.

### 12.7 Gỡ cài đặt / Nâng cấp

**Gỡ cài đặt** (chạy trên máy ZCU bằng tài khoản đã cài):

```bash
systemctl --user stop ipgs-remote-agent.service       # dừng agent
systemctl --user disable ipgs-remote-agent.service    # bỏ tự chạy
rm ~/.config/systemd/user/ipgs-remote-agent.service   # xóa unit file
systemctl --user daemon-reload                        # nạp lại cấu hình systemd
rm -rf ~/ipgs/remote-agent                            # xóa thư mục cài đặt (binary + cấu hình)
sudo ufw delete allow 17600/tcp                       # (tùy chọn) đóng cổng trên tường lửa
```

*(Hoặc trên màn hình chính CCU, nhấn **`⋯` → Gỡ remote** để gỡ tự động qua SSH.)*

### 12.8 Cài đặt WinAgent trên máy đích Windows 10/11 (`KztekWinSetup`)

Có **2 cách** cài `WinAgent` lên máy đích Windows 10/11 x64:
1. **Từ xa qua SSH (CCU):** Nếu máy đích Windows đã bật OpenSSH Server, nhấn **Cài remote** trên CCU — wizard tự nhận diện Windows, tải `Resources\win-agent\win-x64` (~82 MB, ~220 file) qua SFTP và chạy `install-win-agent.ps1`.
2. **Cài trực tiếp bằng USB (`KztekWinSetup`):**
   - Dùng cho máy Windows chưa có SSH. Chép **nguyên** thư mục `publish\KztekWinSetup\` vào USB (trước đó chỉnh `config.ini`: đổi `SshPassword`, thu hẹp `AllowedClientIPs` theo dải mạng CCU, cấu hình `AutoLogon`, `Token` để trống để tự sinh).
   - Trên máy đích Windows, chạy **`run.bat`** (tự xin quyền Administrator) để cài đồng thời OpenSSH Server + `WinAgent` (Windows Service + Session Worker).
   - Kiểm tra kết quả tại file **`ket-qua.txt`** và dùng IP, `SshUser`/`SshPassword`, cổng `22`/`17600` để thêm máy vào CCU.

### 12.9 Cài đặt ArmDrmAgent trên board Linux ARM64 DRM

Dành cho board nhúng Linux ARM64 không chạy X11/Wayland:
- Trên CCU, thêm board bằng IP + SSH user/password → nhấn **Cài remote**.
- CCU tự nhận diện kiến trúc `arm64` / môi trường DRM, tải `Resources\arm-drm-agent\linux-arm64` qua SFTP và cấu hình `ArmDrmAgent` (chụp màn hình trực tiếp qua `libdrm` `/dev/dri/card*`, điều khiển chuột/cảm ứng qua `evdev` `/dev/input/event*`).
- Không cần cài Xorg hay chuyển phiên X11 như trên Ubuntu/Lubuntu x64.

**Nâng cấp phiên bản:** chạy lại trình cài (Cách 1 mục 9.1 hoặc Cách 2 mục 12.2) — trình cài tự dừng service cũ, ghi đè binary và khởi động lại. Cấu hình sẽ được ghi lại theo tham số nhập lần này, vì vậy **nhập lại đúng Token/cổng đang dùng** nếu không muốn phải cập nhật lại hồ sơ máy trên CCU.

---

## 13. Khóa & bảo mật hệ thống

### 13.1 Khóa SSH

Kênh SSH là "chìa khóa quản trị" máy ZCU — mọi chức năng file/lệnh/cài đặt từ CCU đều đi qua đây. Phần mềm CCU đăng nhập SSH bằng **tên người dùng + mật khẩu** lưu trong hồ sơ máy (mục 4.1), vì vậy tối thiểu phải:

- Dùng mật khẩu mạnh cho tài khoản trên máy ZCU (không dùng mật khẩu mặc định/dễ đoán).
- Chỉ những người được phân công mới biết mật khẩu; đổi mật khẩu khi nhân sự thay đổi (`passwd` trên máy ZCU, sau đó cập nhật hồ sơ máy trên CCU).

**Dùng thêm khóa SSH (khuyến nghị cho kỹ thuật viên):** khi cần truy cập SSH thủ công (ngoài phần mềm CCU), nên xác thực bằng cặp khóa thay vì mật khẩu. Trên máy của kỹ thuật viên:

```bash
ssh-keygen -t ed25519 -C "kythuat@kztek"        # sinh cặp khóa (Enter để nhận mặc định, nên đặt passphrase)
ssh-copy-id <tên người dùng>@192.168.1.x         # cài khóa công khai lên máy ZCU (nhập mật khẩu lần cuối)
ssh <tên người dùng>@192.168.1.x                 # từ nay đăng nhập không cần mật khẩu
```

> **Lưu ý:** Trên Windows không có sẵn `ssh-copy-id` — thay bằng: `type $env:USERPROFILE\.ssh\<tên khóa>.pub | ssh <tên người dùng>@192.168.1.x "cat >> ~/.ssh/authorized_keys"` (PowerShell).

![Sinh và cài khóa SSH](screenshots/zcu-terminal-ssh-keygen.png)
*Hình 74: Sinh cặp khóa ed25519 trên máy kỹ thuật viên (Windows) rồi cài khóa công khai lên máy ZCU — dòng cuối xác nhận đã thêm vào `authorized_keys` (fingerprint đã che)*

> ⚠️ **Cảnh báo:** Không tắt xác thực mật khẩu SSH (`PasswordAuthentication no`) trên máy ZCU khi hệ thống vẫn dùng phần mềm CCU để quản trị — phiên bản hiện tại của phần mềm CCU đăng nhập SSH bằng mật khẩu, tắt đi sẽ làm mọi nút quản trị (📁, >_, ⚡ Cài remote...) ngừng hoạt động.

### 13.2 Token ZcuAgent

Token là mã bí mật dùng chung: CCU gửi Token khi kết nối, agent đối chiếu với giá trị trong `appsettings.json` — sai là từ chối. Quy tắc quản lý:

- **Sinh ngẫu nhiên, đủ dài:** dùng nút **🎲 Sinh Token** trên wizard (mục 9.1) hoặc `openssl rand -hex 16` — không tự nghĩ chuỗi ngắn dễ đoán.
- **Mỗi máy một Token riêng** — lộ một máy không ảnh hưởng máy khác.
- **Lưu trữ:** Token nằm trong `appsettings.json` trên máy ZCU và trong hồ sơ máy trên CCU. Không gửi Token qua chat/email không mã hóa.
- **Đổi Token định kỳ hoặc khi nghi lộ:** sửa `Token` trong `appsettings.json` (hoặc chạy lại trình cài với Token mới) → `systemctl --user restart ipgs-remote-agent.service` → cập nhật hồ sơ máy trên CCU (nút **Sửa**).

### 13.3 Sinh cặp khóa bản quyền bằng công cụ KeyGen ⚙️ nội bộ KZTEK

*(Mục này dành riêng cho bộ phận phát hành của KZTEK — kỹ thuật viên hiện trường không cần thực hiện.)*

Cơ chế bản quyền dùng chữ ký số RSA 2048: **khóa công khai** nhúng sẵn trong phần mềm CCU để kiểm tra chữ ký; **khóa bí mật** do KZTEK giữ, dùng để ký mã kích hoạt cấp cho khách.

Công cụ `KeyGen` (project console trong bộ mã nguồn) sinh cặp khóa:

```bash
cd KeyGen
dotnet run          # in ra "Public Key:" và "Private Key (Keep Secret):" dạng XML
```

![Kết quả chạy công cụ KeyGen](screenshots/keygen-output.png)
*Hình 75: Console KeyGen in ra hai khối Public Key (XML RSA) và Private Key — phần khóa bí mật đã được che hoàn toàn*

- **Public Key:** nhúng vào mã nguồn phần mềm CCU (thay giá trị trong `LicenseManagerService`) rồi build lại bản phát hành.
- **Private Key:** lưu trữ tuyệt mật tại KZTEK (không đưa vào mã nguồn, không gửi qua mạng) — dùng cho công cụ ký license nội bộ.

> ⚠️ **Cảnh báo:** Sinh cặp khóa mới đồng nghĩa **mọi mã kích hoạt đã cấp bằng khóa cũ trở nên không hợp lệ** với bản phần mềm nhúng khóa mới. Chỉ thay khóa khi có chủ trương, và quản lý phiên bản khóa ↔ phiên bản phần mềm cẩn thận.

### 13.4 Quy trình cấp & kích hoạt bản quyền

Thao tác kích hoạt trên máy CCU đã mô tả tại **mục 10.1**. Quy trình đầy đủ hai phía:

1. Khách/kỹ thuật viên lấy **Hardware ID** trên cửa sổ kích hoạt của máy CCU (mã sinh từ địa chỉ phần cứng mạng của máy, dạng `XXXX-XXXX-XXXX-XXXX`) và gửi cho KZTEK.
2. KZTEK tạo mã kích hoạt: gói thông tin *Tên khách hàng | Hardware ID | Ngày hết hạn* và **ký bằng khóa bí mật** (mục 13.3).
3. Khách dán mã vào cửa sổ kích hoạt → phần mềm kiểm tra chữ ký bằng khóa công khai, đối chiếu Hardware ID và hạn dùng → hợp lệ thì lưu vào máy (file `license.key` trong thư mục dữ liệu ứng dụng của Windows) và báo thành công.

> **Lưu ý về hiện trạng:** Ở phiên bản phần mềm hiện tại, cơ chế bản quyền đã có đầy đủ phần kiểm tra mã, nhưng **chưa khóa chức năng khi thiếu bản quyền** — phần mềm CCU vẫn dùng được bình thường khi chưa kích hoạt, và cửa sổ kích hoạt không có nút mở từ giao diện chính (xem mục 10.1). Việc bật ràng buộc bản quyền (nếu cần) do KZTEK quyết định theo từng bản phát hành — tài liệu này không cam kết hành vi khóa ứng dụng.

### 13.5 Khuyến nghị bảo mật khi triển khai

| Hạng mục | Khuyến nghị |
|---|---|
| `AllowedClientIPs` | Thu hẹp về dải mạng thật (ví dụ `192.168.1.0/24`) hoặc chỉ đúng IP máy CCU — không để `0.0.0.0/0` khi vận hành lâu dài |
| Tường lửa (UFW) | Bật UFW khi vận hành thực tế (Ubuntu mặc định để `inactive`): `sudo ufw allow 22/tcp && sudo ufw allow 17600/tcp && sudo ufw enable`; chỉ mở cổng 22 và cổng agent (17600); xóa các luật không dùng (`sudo ufw status numbered` → `sudo ufw delete <số>`) |
| Mật khẩu | Đổi mật khẩu mặc định của mọi tài khoản trên máy ZCU ngay khi triển khai; dùng mật khẩu khác nhau giữa các máy |
| Token | Mỗi máy một Token ngẫu nhiên; đổi khi nghi lộ (mục 13.2) |
| Mạng | Đặt các máy CCU/ZCU trong mạng LAN/VLAN nội bộ — **không** mở cổng agent ra Internet |
| Cập nhật | Cập nhật bảo mật Ubuntu định kỳ (`sudo apt update && sudo apt upgrade`) theo lịch bảo trì |
| Mã hóa | Sau khi mọi CCU đã lên bản mới, đặt `RequireTls: true` trên các máy ZCU (mục 13.6) |

### 13.6 Mã hóa kết nối (TLS)

Từ agent/CCU bản 1.2, kết nối giữa CCU và ZCU được mã hóa bằng TLS: Token, hình ảnh màn hình, phím gõ, clipboard và file đều không đọc được nếu bị nghe lén trên mạng LAN.

- **Tự động:** CCU luôn thử TLS trước. Agent tự nhận biết client dùng TLS hay không — CCU mới nối agent cũ (và ngược lại) vẫn hoạt động, kết nối sẽ ở dạng không mã hóa.
- **Chứng chỉ:** agent tự tạo chứng chỉ tự ký khi chạy lần đầu, lưu ở `agent-tls.pfx` cạnh agent (chỉ chủ sở hữu đọc được). Bạn không cần cấp chứng chỉ.
- **Bắt buộc mã hóa:** khi tất cả CCU đã cập nhật, đặt `"RequireTls": true` trong `appsettings.json` rồi khởi động lại service (mục 12.5). Từ đó agent từ chối mọi kết nối không mã hóa.
- **Giới hạn hiện tại:** chứng chỉ tự ký chưa được CCU kiểm tra/ghim, nên TLS bảo vệ chống nghe lén nhưng chưa chống kẻ giả mạo chủ động chen giữa đường truyền. Vẫn cần các biện pháp ở mục 13.5 (`AllowedClientIPs`, mạng nội bộ, Token riêng mỗi máy).

---

## 14. Câu hỏi thường gặp (FAQ)

### 14.1 FAQ triển khai ZCU

**Q: Cài xong nhưng service báo `failed` / agent không chạy?**
A: Xem lý do trong log: `journalctl --user -u ipgs-remote-agent.service -e`. Ba nguyên nhân hay gặp: (1) phiên đăng nhập là **Wayland** — agent in lỗi `XDG_SESSION_TYPE` và tự thoát, chuyển sang "Ubuntu on Xorg" (mục 11.2); (2) thiếu thư viện X11 — chạy `sudo apt install -y libx11-6 libxext6 libxtst6`; (3) file thực thi chưa có hoặc chưa có quyền chạy — kiểm tra `ls -l ~/ipgs/remote-agent/` và `chmod +x` (mục 12.2 Bước 3).

**Q: Agent đang `active (running)` nhưng CCU quét mạng/kết nối không thấy máy?**
A: Kiểm tra theo thứ tự: (1) `ss -tlnp | grep 17600` — agent có lắng nghe đúng cổng không, và cổng đó có khớp với cổng nhập trên CCU không; (2) `sudo ufw status` — tường lửa đã mở cổng chưa (`sudo ufw allow 17600/tcp` nếu thiếu); (3) từ máy CCU `ping` tới IP máy ZCU; (4) `AllowedClientIPs` trong `appsettings.json` có chứa IP/dải mạng của máy CCU không — **danh sách rỗng là chặn tất cả**; sửa xong nhớ restart service.

**Q: Kết nối bị từ chối dù mạng thông — nghi sai Token?**
A: Token hai bên phải trùng từng ký tự. So sánh giá trị `Token` trong `~/ipgs/remote-agent/appsettings.json` trên máy ZCU với ô Token trong hồ sơ máy trên CCU (nút **Sửa**). Lưu ý: nếu vừa chạy lại trình cài đặt với Token mới sinh, hồ sơ cũ trên CCU vẫn giữ Token cũ — cập nhật lại.

**Q: Máy ZCU khởi động lại xong là mất kết nối, phải vào máy bật lại agent?**
A: Kiểm tra 3 điều: (1) service đã `enable` chưa — `systemctl --user is-enabled ipgs-remote-agent.service` phải trả về `enabled`; (2) lingering đã bật chưa — `loginctl show-user <tên người dùng> | grep Linger` phải là `Linger=yes` (bật bằng `sudo loginctl enable-linger <tên người dùng>`); (3) máy có tự đăng nhập vào phiên đồ họa X11 không — agent cần phiên màn hình đang mở, thiết lập Autologin qua Kiosk Deploy (mục 9.3) cho máy không người trực.

**Q: Nghi ngờ firewall chặn cổng — kiểm tra thế nào?**
A: Trên máy ZCU: `sudo ufw status verbose` — nếu `Status: active` mà không có luật ALLOW cho cổng agent, chạy `sudo ufw allow 17600/tcp`. Kiểm tra chiều từ CCU: PowerShell `Test-NetConnection 192.168.1.x -Port 17600` — `TcpTestSucceeded : True` là thông. Đừng quên thiết bị mạng trung gian (router/switch có ACL) cũng có thể chặn.

**Q: Xem log của agent ở đâu? Có file log không?**
A: Agent không ghi file log riêng — toàn bộ log vào systemd journal. Dùng `journalctl --user -u ipgs-remote-agent.service -e` (mới nhất), thêm `-f` để theo dõi trực tiếp, hoặc `--since "1 hour ago"` để giới hạn thời gian (mục 12.5).

**Q: Kết nối được nhưng màn hình truyền về đen thui?**
A: Thường do máy ZCU đã tự khóa màn hình/tắt màn hình. Trình cài đặt đã tắt tự khóa GNOME, nhưng nếu máy cài tay hoặc ai đó bật lại: chạy `gsettings set org.gnome.desktop.screensaver lock-enabled false` và `gsettings set org.gnome.desktop.session idle-delay 0` trên máy ZCU. Cũng kiểm tra máy có đang đứng ở màn hình đăng nhập (chưa vào desktop) không — cần Autologin cho máy không người trực.

### 14.2 FAQ vận hành CCU

**Q: Nút "Kết nối" trên máy bị mờ, không bấm được?**
A: Chấm **Remote** của máy đang không xanh — ZcuAgent trên máy đích chưa chạy hoặc không tới được. Kiểm tra máy ZCU đã bật chưa; nếu máy đang bật mà vẫn đỏ, nhờ kỹ thuật viên kiểm tra ZcuAgent (Phần 2). Bạn vẫn có thể **nhấp đúp** vào thẻ máy để mở cửa sổ kết nối và quan sát phần mềm tự thử kết nối lại.

**Q: Các nút 📁 Quản lý File / >_ CMD Shell / ⚡ Cài remote bị mờ?**
A: Các chức năng này cần chấm **SSH** xanh. Kiểm tra: máy ZCU đã cài `openssh-server` chưa (câu lệnh gợi ý ngay trên dòng nhắc vàng của màn hình chính), và hồ sơ máy đã điền **Thông tin SSH** chưa (nút **Sửa** → khối 🔐).

**Q: Cửa sổ điều khiển hiện dải đỏ "Không thể kết nối sau nhiều lần thử"?**
A: Lần lượt kiểm tra: (1) máy ZCU còn bật không, (2) IP trong hồ sơ máy còn đúng không (máy có thể bị đổi IP), (3) Token hai bên có khớp không, (4) mạng LAN giữa hai máy có thông không. Sửa xong, đóng cửa sổ và kết nối lại.

**Q: Xem màn hình từ xa bị giật / chậm?**
A: Chất lượng phụ thuộc băng thông mạng và cấu hình FPS/JPEG đặt lúc cài agent (mục 9.1). Kỹ thuật viên có thể giảm FPS hoặc chất lượng JPEG để mượt hơn trên mạng yếu. Khi xem nhiều máy cùng lúc ở Multi-Remote, mỗi phiên đều tốn băng thông — đóng bớt phiên không cần thiết.

**Q: Cuộn chuột trong phiên remote không hoạt động?**
A: Cập nhật phần mềm CCU lên bản mới nhất (từ phiên bản 1.1 của tài liệu này) — chức năng cuộn chuột đã được bổ sung phía CCU. Không cần cập nhật agent.

**Q: Gõ tiếng Việt / ký tự đặc biệt bị sai trong phiên remote?**
A: Bật nút **⌨ Phím vật lý** (mục 5.1.7) và tắt bộ gõ tiếng Việt trên máy CCU, gõ bằng bộ gõ của máy ZCU. Cần agent 1.2 trở lên.

**Q: Nút 📁 File, ⌨ Phím vật lý hoặc danh sách chọn màn hình báo "Agent chưa hỗ trợ"?**
A: Agent trên máy ZCU là bản cũ (dưới 1.2). Cập nhật qua nút **⚡ Cài remote** của máy đó (mục 9.1).

**Q: Bấm ⚡ Bật nguồn nhưng máy không lên?**
A: Kiểm tra: (1) máy đã điền đúng địa chỉ MAC chưa (mục 4.1), (2) tính năng Wake-on-LAN đã bật trong BIOS máy ZCU chưa (kỹ thuật viên thiết lập), (3) máy ZCU còn cắm điện và cắm dây mạng không — WoL không hoạt động khi rút điện.

**Q: Lỡ bấm "Xóa" nhầm một máy trong danh sách?**
A: Thao tác xóa không hỏi lại và không hoàn tác được — thêm lại máy bằng **+ Thêm máy** với thông tin cũ (hoặc dùng **Thêm nhiều máy** nếu cần khôi phục cả dải IP). Việc xóa không ảnh hưởng máy đích thật.

**Q: Chạy CCU trên Linux báo lỗi không có quyền thực thi hoặc mất danh sách máy khi chép từ Windows sang?**
A: Luôn khởi chạy bằng `bash ./run-ccu.sh` để script tự cấp `chmod +x` cho `IPGS.RemoteControl.CcuUI`. Không chép `profiles.json` từ Windows sang Linux vì mật khẩu SSH/Token mã hóa DPAPI chỉ giải mã được trên máy Windows cũ — hãy thêm lại máy hoặc dùng nút **Lấy token của máy đích** / **Kiểm tra & lấy token** trong cửa sổ Thêm nhiều máy.

**Q: Sau khi ẩn thanh panel LXQt trên Lubuntu, bấm phím Win không mở được Start Menu?**
A: Đây là hành vi đúng của LXQt/Openbox khi triển khai Kiosk: thanh panel LXQt chứa cả Start Menu, nên khi chọn *Ẩn thanh panel LXQt* thì Start Menu cũng ẩn theo để khóa lối thoát Kiosk. Khi cần bảo trì, bỏ tick ô này và Deploy lại.

**Q: Máy Ubuntu/Lubuntu hiển thị màn hình phụ ảo `eDP-1` dù chỉ cắm 1 màn hình HDMI?**
A: Khi chạy **Cài remote** từ CCU (v2.0), `LinuxVirtualDisplayCleaner` tự động dò `/sys/class/drm` và `xrandr` để tắt `eDP-1` / `LVDS-*` / `Virtual-*` nếu phát hiện có màn hình ngoài (`HDMI-*`, `DP-*`, `VGA-*`, `DVI-*`) đang `connected`.

**Q: Khi thêm/sửa máy báo lỗi `IP "..." đã tồn tại trong danh sách máy`?**
A: Hệ thống chặn trùng IP để tránh xung đột hồ sơ kết nối. Kiểm tra lại máy đang có trong danh sách hoặc sửa trực tiếp hồ sơ máy đó thay vì tạo mới.

**Q: Máy ZCU mất điện đột ngột / hỏng phần cứng thì phần mềm báo gì?**
A: Các chấm trạng thái của máy chuyển đỏ ở chu kỳ kiểm tra kế tiếp; phiên điều khiển đang mở (nếu có) tự thử kết nối lại rồi báo lỗi đỏ. Đây là tình huống phần cứng — cần kiểm tra trực tiếp tại máy.

---

## 15. Liên hệ hỗ trợ

| Kênh | Thông tin |
|---|---|
| Email | sales@kztek.net |
| Hotline | 0988 637 099 |
| Điện thoại | 0243 99 88 033 |
| Website | kztek.net |

**CÔNG TY CỔ PHẦN ĐẦU TƯ VÀ PHÁT TRIỂN KZTEK**
VP Hà Nội: Tầng 1, Tòa nhà CT3, KĐT Dream Town, Xuân Phương, TP. Hà Nội
VP HCM: 6B11 Đường số 9, Khu phố 4, Phường An Khánh, TP. HCM

---

## Phụ lục A — Ghi chú về ảnh minh họa

Tài liệu phiên bản 2.0 kết hợp bộ ảnh chụp thực tế từ phần mềm và ảnh kết xuất trực tiếp từ giao diện Avalonia (`IPGS.RemoteControl.CcuUI` v2.0) cho các cửa sổ mới/nâng cấp (`ConnectionEntryWindow`, `ComputerEditWindow` cảnh báo trùng IP, `BulkAddComputersWindow` 4 bước, `MultiRemoteWindow` Auto-Grid/Tab/Sidebar, `KioskDeployWindow` 3 HĐH, `DualPaneFileWindow`, `VirtualKeyboardWindow`), cùng sơ đồ kiến trúc tổng quan `.png` (`architecture-overview-v2.png`). Một số log console chi tiết khi thao tác trên thiết bị thật được mô tả bằng lời để không làm thay đổi cấu hình máy đang vận hành:

| Thao tác | Vị trí trong tài liệu |
|---|---|
| Log console khi chạy script `setup-zcu-agent.sh` trên máy ZCU | Mục 12.2 |
| Log console khi cài gói phần mềm từ xa hoàn tất | Mục 9.2 |
| Hộp thoại xác nhận "Reboot ngay / Để sau" sau Deploy Kiosk | Mục 9.3 |

---

*© 2026 CÔNG TY CỔ PHẦN ĐẦU TƯ VÀ PHÁT TRIỂN KZTEK — kztek.net*
