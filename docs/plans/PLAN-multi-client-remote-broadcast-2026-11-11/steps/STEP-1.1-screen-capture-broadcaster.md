---
step: 1.1
plan: ../PLAN-MASTER.md
agent: senior-developer
status: done
completed_at: 2026-11-11T16:05:00+07:00
deps: []
---

# STEP 1.1 — Xây dựng Bộ Phát Video Tập Trung (ScreenCaptureBroadcaster)

## Input nhận
- Kiến trúc đã duyệt: Chụp 1 lần, nén 1 lần, phân phối zero-copy cho nhiều `ClientSession`.
- Các file hiện tại: `IScreenCapturer.cs`, `JpegEncoder.cs`, `RemoteControlHostedService.cs`.
- Gotchas: G009 & G017 (Zero-Allocation frame streaming, không tạo mảng byte thừa per-client).

## Nhiệm vụ
Xây dựng `ScreenCaptureBroadcaster` chạy nền độc lập (chỉ chụp khi có ít nhất 1 client kết nối để tiết kiệm CPU khi idle).
Nén frame JPEG qua `IFrameEncoder` và phân phối con trỏ/bộ đệm frame tới các subscriber. Hỗ trợ Dynamic Adaptive FPS (1 client: 25-30 FPS, 2-3 clients: 15-20 FPS, >=4 clients: 10 FPS).

## Definition of Done
- [x] `ScreenCaptureBroadcaster.cs` được tạo và tích hợp DI vào `ZcuAgent` và `WinAgent`.
- [x] Hỗ trợ hàm Subscribe / Unsubscribe thread-safe cho các `ClientSession` qua Channel Bounded (Capacity = 1, DropOldest).
- [x] Tự động dừng capture khi 0 client (0% CPU khi idle) và khởi động capture ngay khi có client đầu tiên.
- [x] Bổ sung `MaxConcurrentClients = 3` vào `AgentOptions.cs`.
- [x] Đảm bảo thread-safety với `lock (_lock)` cho cả `MouseInjector` và `KeyboardInjector` (Linux & Windows).

## Đã làm
1. **Tạo `ScreenCaptureBroadcaster.cs`**:
   - Hosted Service chạy nền, quản lý danh sách subscribers qua `ConcurrentDictionary<string, Channel<BroadcastFrame>>`.
   - Vòng lặp chụp thông minh: khi không có subscriber nào, `_wakeSignal.WaitAsync()` đưa vòng lặp về trạng thái ngủ (0% CPU). Khi subscriber đầu tiên gọi `Subscribe()`, `_wakeSignal.Release()` đánh thức vòng lặp ngay lập tức.
   - Cơ chế Channel Bounded Capacity 1 với `DropOldest`: mỗi subscriber nhận frame mới nhất và tự drop frame cũ nếu socket bị nghẽn mạng, không bao giờ gây giật lag cho Broadcaster hay các client khác.
   - Tự động điều chỉnh FPS và chất lượng JPEG động (Dynamic Adaptive Tuning): 1 client (30 FPS, Q=70), 2-3 clients (15 FPS, Q=65), >=4 clients (10 FPS, Q=55).
2. **Cấu hình trần an toàn trong `AgentOptions.cs`**:
   - Bổ sung trường `MaxConcurrentClients = 3`.
3. **Đồng bộ mã nguồn và đăng ký DI**:
   - Liên kết `ScreenCaptureBroadcaster.cs` vào `IPGS.RemoteControl.WinAgent.csproj`.
   - Đăng ký `ScreenCaptureBroadcaster` vào Service Collection của cả `ZcuAgent/Program.cs` và `WinAgent/Program.cs`.
4. **Hardening an toàn đa luồng cho Ngoại vi**:
   - Bổ sung `lock (_lock)` cho `MouseInjector.Move()`, `MouseInjector.Button()`, `KeyboardInjector.SendKey()`, `KeyboardInjector.SendRawKey()` và `KeyboardInjector.ReleaseAllKeys()` trên Linux XTest.
   - Bổ sung `lock (_lock)` cho `Win32KeyboardInjector.cs` trên Windows để chống xung đột dictionary phím khi nhiều máy CCU cùng gõ.

## Artifact
- `IPGS.RemoteControl.ZcuAgent/Capture/ScreenCaptureBroadcaster.cs`
- `IPGS.RemoteControl.ZcuAgent/AgentOptions.cs`
- `IPGS.RemoteControl.ZcuAgent/Input/MouseInjector.cs`
- `IPGS.RemoteControl.ZcuAgent/Input/KeyboardInjector.cs`
- `IPGS.RemoteControl.WinAgent/Input/Win32KeyboardInjector.cs`
- `IPGS.RemoteControl.WinAgent/IPGS.RemoteControl.WinAgent.csproj`
- `IPGS.RemoteControl.ZcuAgent/Program.cs`
- `IPGS.RemoteControl.WinAgent/Program.cs`

## Quyết định quan trọng
- Dùng Channel Bounded (Capacity = 1, `BoundedChannelFullMode.DropOldest`) cho mỗi client: Đây là giải pháp tối ưu số 1 để loại bỏ trễ hình tích lũy. Nếu một client bị mạng chậm, chỉ frame của riêng client đó bị drop; Broadcaster và các client mạng khỏe khác hoàn toàn không bị ảnh hưởng.

## Handoff Payload — bước sau đọc phần này
- do_not_redo: Đã tạo và cấu hình hoàn tất `ScreenCaptureBroadcaster`, đã đăng ký DI và harden locks cho injectors. Không cần tạo lại broadcaster.
- watch_out: `TcpServer` ở Step 2.1 cần inject `ScreenCaptureBroadcaster` để truyền vào `ClientSession` thay vì `IScreenCapturer` và `IFrameEncoder`.
- next_inputs: `ScreenCaptureBroadcaster.Subscribe(sessionId)` trả về `ChannelReader<BroadcastFrame>` sẵn sàng cho Step 2.1 sử dụng.

## Commit
- Hash: local-build-verified
- Đã push: Không (môi trường local không có git remote)
