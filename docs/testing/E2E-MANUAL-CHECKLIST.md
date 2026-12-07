# E2E — Checklist kiểm tra tay trên máy đích thật (Windows / Ubuntu / Lubuntu)

> Phần tự động (kết nối, TLS, khung hình, FPS/RTT, clipboard, truyền file, SysInfo, che màn hình, sai token, kết nối lại) nằm ở cụm **C13-E2E** — điền `e2e-targets.json` rồi chạy `run-tests.bat C13-E2E`.
> ⚠️ Bộ tự động chỉ chạy trên **máy thử nghiệm**: mỗi lượt để lại 1 file `ipgs-e2e …` 2 MB trong thư mục nhận, ghi đè clipboard và che đen màn hình thật vài giây.
> Checklist này chỉ gồm các mục **phải nhìn bằng mắt / thao tác vật lý**. Mỗi HĐH điền 1 cột: ✅ đạt · ❌ lỗi (ghi chú) · — không áp dụng.

Chuẩn bị: 1 máy remote (CCU) + 1 máy đích mỗi loại, cùng mạng LAN. Ghi lại phiên bản agent (hiện trong tiêu đề cửa sổ remote).

## A. Cài đặt & khởi động

| Mã | Bước | Kỳ vọng | Win | Ubuntu | Lubuntu |
|---|---|---|---|---|---|
| M-A1 | Cài mới bằng "Cài remote" từ CCU (chỉ nhập IP + user/pass) | Báo thành công, thẻ máy chuyển 🟢 SSH + 🟢 Remote Agent | | | |
| M-A2 | Khởi động lại máy đích, **không** đụng vào máy | Máy tự đăng nhập; ≤ 2 phút sau CCU remote được | | | |
| M-A3 | Rút màn hình thật rồi khởi động lại (máy không màn hình) | Remote vẫn vào được, độ phân giải ~1920x1080, không bị khung 1024x768 | | | |
| M-A4 | Cài lại lần 2 lên máy đã có agent | Không mất token cũ trên CCU, vẫn kết nối được (vân tay TLS được ghim lại) | | | |
| M-A5 | Ubuntu: máy đang đăng nhập Wayland trước khi cài | Sau cài + khởi động lại, phiên là X11 (`echo $XDG_SESSION_TYPE` = x11) và agent chạy | — | | — |
| M-A6 | Máy **không màn hình**, đã khởi động lại sau lần cài trước → bấm "Cài lại remote" → mở remote (KHÔNG reboot máy đích) | Thấy desktop + panel bình thường, không đen (G052). Lubuntu: `systemctl --user status ipgs-remote-agent` — mục `CGroup:` không có `pcmanfm-qt`/`lxqt-panel` | | | |
| M-A7 | Như M-A6 nhưng bấm "Khởi động lại Remote Agent" thay cho Cài lại | Remote vẫn thấy hình, không đen (G052) | | | |

## B. Hình ảnh

| Mã | Bước | Kỳ vọng | Win | Ubuntu | Lubuntu |
|---|---|---|---|---|---|
| M-B1 | Mở remote, quan sát 1 phút với video/animation trên máy đích | Hình mượt, không vỡ khối/lẫn khung (liên quan D-STR-01) | | | |
| M-B2 | 2 CCU cùng remote 1 máy | Cả hai thấy hình; CCU vào sau thấy hình ngay (D-STR-04) | | | |
| M-B3 | Máy đích 2 màn hình: chọn màn hình 2 trong CCU | Chỉ hiện màn hình 2, click đúng vị trí (D-STR-02) | | | |
| M-B4 | Mở app kiosk nặng trên máy đích | App không giật; FPS remote tự giảm nhưng ≥ 15 | | | |
| M-B5 | Bật "Che màn hình" (privacy) | Màn hình thật đen/che; CCU vẫn thấy & điều khiển; tắt → màn hình thật hiện lại; ngắt CCU khi đang che → màn hình thật tự hiện lại | | | |

## C. Chuột & bàn phím

| Mã | Bước | Kỳ vọng | Win | Ubuntu | Lubuntu |
|---|---|---|---|---|---|
| M-C1 | Click 4 góc + giữa màn hình, kéo thả cửa sổ | Đúng vị trí, không lệch | | | |
| M-C2 | Cuộn dọc/ngang, click phải, click giữa | Đúng thao tác | | | |
| M-C3 | Gõ chữ không dấu + ký tự đặc biệt `@#$%^&*()_+{}:"<>?` | Đúng ký tự | | | |
| M-C4 | Gõ tiếng Việt chế độ **ký tự** (bộ gõ bật trên máy remote) | Ra đúng "Tiếng Việt có dấu" | | | |
| M-C5 | Gõ tiếng Việt chế độ **phím vật lý** (bộ gõ bật trên máy đích: UniKey/EVKey trên Windows, IBus-Bamboo/fcitx trên Linux) | Ra đúng chữ có dấu | | | |
| M-C6 | Ctrl+C / Ctrl+V / Ctrl+A / Ctrl+Z trong Notepad / gedit / featherpad | Đúng phím tắt | | | |
| M-C7 | Alt+Tab, phím Windows/Super, Ctrl+Alt+Del (nút trên thanh công cụ) | Đúng hành vi của HĐH (kiosk có thể chặn — ghi rõ) | | | |
| M-C8 | Giữ phím Delete/Backspace | Lặp đều, nhả là dừng; ngắt kết nối giữa chừng → không kẹt phím | | | |
| M-C9 | Bàn phím ảo trên CCU | Gõ được | | | |

## D. Clipboard & file

| Mã | Bước | Kỳ vọng | Win | Ubuntu | Lubuntu |
|---|---|---|---|---|---|
| M-D1 | Copy chữ tiếng Việt trên CCU → dán trên máy đích, và ngược lại | Đúng nội dung, không lặp vô hạn | | | |
| M-D2 | Copy file/thư mục trên CCU → Dán trên máy đích (Copy/Dán) | File xuất hiện đúng tên tiếng Việt | | | |
| M-D3 | Copy file trên máy đích → Dán trên CCU | Tải về đúng | | | |
| M-D4 | "Duyệt file" (SFTP): tải lên/tải xuống/xoá/đổi tên | Đúng thao tác, đường dẫn kiểu `C:\` trên Windows | | | |

## E. Mạng & độ bền

| Mã | Bước | Kỳ vọng | Win | Ubuntu | Lubuntu |
|---|---|---|---|---|---|
| M-E1 | Rút dây mạng máy đích 20 s rồi cắm lại | CCU tự kết nối lại | | | |
| M-E2 | Khởi động lại máy đích khi đang remote | CCU báo mất kết nối, tự vào lại sau khi máy lên | | | |
| M-E3 | Để remote 30 phút không thao tác | Không tự ngắt, không rò RAM/CPU bất thường trên máy đích | | | |
| M-E4 | Quét mạng trong CCU | Tìm thấy máy đích (đúng loại Windows/Linux) | | | |

## F. Kiosk (sau khi deploy)

| Mã | Bước | Kỳ vọng | Win | Ubuntu | Lubuntu |
|---|---|---|---|---|---|
| M-F1 | Khởi động lại máy kiosk | Tự đăng nhập, app kiosk tự mở toàn màn hình | | | |
| M-F2 | Thử thoát kiosk: Alt+F4, Alt+Tab, Ctrl+Alt+T, Ctrl+Alt+Del, Win/Super, vuốt cạnh màn hình | Không thoát được (trừ các mục cố ý để lại) | | | |
| M-F3 | Tắt app kiosk bằng Task Manager / kill | Watchdog mở lại app | | | |
| M-F4 | Remote vào máy kiosk | Vẫn remote được bình thường | | | |
| M-F5 | Gỡ kiosk (hoàn tác) | Máy về trạng thái thường | | | |
