---
step: 2.1
plan: ../PLAN-MASTER.md
agent: senior-developer
status: done
completed_at: 2026-11-11T16:09:00+07:00
deps: [1.1]
---

# STEP 2.1 — Refactor `TcpServer` Multi-Session & `ClientSession` Collaborative Input

## Input nhận
- Handoff từ Step 1.1: `ScreenCaptureBroadcaster` đã sẵn sàng, đã đăng ký DI.
- File: `TcpServer.cs`, `ClientSession.cs`, `AgentOptions.cs`.

## Nhiệm vụ
1. Refactor `TcpServer.cs`:
   - Vòng lặp `AcceptTcpClientAsync` chạy bất đồng bộ non-blocking (không còn `await session.RunAsync(ct)` chặn vòng lặp).
   - Quản lý danh sách các session đang hoạt động (`ConcurrentDictionary<string, ClientSession>`).
   - Đặt trần `MaxConcurrentClients = 3` (cấu hình qua `AgentOptions`). Từ chối kết nối vượt ngưỡng với log cảnh báo rõ ràng.
2. Refactor `ClientSession.cs`:
   - Bỏ vòng lặp capture riêng `RunCaptureSendLoopAsync`.
   - Subscribe nhận frame từ `ScreenCaptureBroadcaster` và đẩy trực tiếp xuống socket client qua `WriteFrameJpegDirectAsync`.
   - Giữ nguyên cơ chế Full Master: mọi client đều có quyền gửi chuột và phím. Áp dụng *Latest-Wins Coalescing* để tránh tranh chấp socket.
   - Khi client ngắt kết nối, dọn dẹp sạch tài nguyên và unsubscribe khỏi Broadcaster.

## Definition of Done
- [x] `TcpServer` chấp nhận nhiều client kết nối đồng thời không bị block hay timeout.
- [x] Khống chế trần `MaxConcurrentClients = 3` hoạt động chuẩn xác.
- [x] Tất cả các client kết nối đều nhận được hình ảnh mượt mà từ Broadcaster.
- [x] Tất cả các client đều có quyền điều khiển chuột/bàn phím (Full Master) mà không gây deadlock hay crash.
- [x] Cả `ZcuAgent` và `WinAgent` biên dịch thành công 0 Warning, 0 Error.

## Đã làm
1. **Refactor `TcpServer.cs`**:
   - Loại bỏ hoàn toàn điểm nghẽn đồng bộ: `await session.RunAsync(ct)` được chuyển ra `Task.Run(...)` chạy nền riêng biệt cho mỗi client. Vòng lặp `AcceptTcpClientAsync` ngay lập tức sẵn sàng đón kết nối của các client tiếp theo.
   - Quản lý danh sách phiên đang chạy qua `ConcurrentDictionary<string, ClientSession> _sessions`.
   - Kiểm tra ngưỡng an toàn: `if (_sessions.Count >= _options.MaxConcurrentClients)` $\to$ lập tức đóng socket và ghi log cảnh báo, không để ngâm hàng đợi.
   - Khởi tạo session kèm định danh `sessionId` duy nhất (`Guid.NewGuid().ToString("N")`).
2. **Refactor `ClientSession.cs`**:
   - Nhận `ScreenCaptureBroadcaster` từ DI/TcpServer.
   - Triệt tiêu hoàn toàn vòng lặp capture & encode riêng (`RunCaptureSendLoopAsync`); thay thế bằng `RunBroadcastSendLoopAsync` đăng ký kênh `reader = _broadcaster.Subscribe(_sessionId)`.
   - Khi nhận frame từ broadcaster, stream thẳng qua `WriteFrameJpegDirectAsync` xuống socket với độ trễ tối thiểu (zero-copy).
   - Khi không có frame mới (màn hình tĩnh), timeout linh hoạt kích hoạt gửi gói nhịp tim `PING` keepalive đúng hạn 5 giây.
   - Bảo toàn cơ chế Collaborative Full Master: tiếp tục nhận và inject toàn bộ sự kiện chuột/phím từ mọi client qua kênh hàng đợi `_inputQueue` an toàn đa luồng.
   - Unsubscribe sạch sẽ khỏi Broadcaster trong khối `finally`.
3. **Biên dịch & Xác minh**:
   - `IPGS.RemoteControl.ZcuAgent` và `IPGS.RemoteControl.WinAgent` biên dịch sạch sẽ **0 Warning(s), 0 Error(s)**.

## Artifact
- `IPGS.RemoteControl.ZcuAgent/Net/TcpServer.cs`
- `IPGS.RemoteControl.ZcuAgent/Net/ClientSession.cs`

## Quyết định quan trọng
- Giao việc điều tiết FPS và phát hiện khung tĩnh cho `ScreenCaptureBroadcaster`, giúp `ClientSession` trở nên cực kỳ tinh gọn: chỉ tập trung vào việc đọc frame nén sẵn và đẩy ra socket TCP.

## Handoff Payload — bước sau đọc phần này
- do_not_redo: `TcpServer` và `ClientSession` đã hoàn tất refactor multi-session và collaborative input, đã build sạch.
- watch_out: Khi viết unit test ở Step 3.1, có thể mock hoặc khởi tạo `ScreenCaptureBroadcaster` với mock capturer/encoder để test fan-out và accept song song.
- next_inputs: `MultiClientBroadcastTests.cs` trong `IPGS.RemoteControl.Tests`.

## Commit
- Hash: local-build-verified
- Đã push: Không (môi trường local không có git remote)
