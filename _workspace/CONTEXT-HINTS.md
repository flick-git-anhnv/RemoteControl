# CONTEXT-HINTS: multi-client-remote-broadcast
- Task: Triển khai Nhiều Máy Cùng Remote 1 Máy Đích (In-Memory Video Broadcaster & Collaborative Master)
- Modules liên quan:
  * `IPGS.RemoteControl.ZcuAgent/Net/TcpServer.cs` (Accept loop non-blocking, multi-session management, connection cap)
  * `IPGS.RemoteControl.ZcuAgent/Net/ClientSession.cs` (Subscription vào video broadcast channel, collaborative input injection)
  * `IPGS.RemoteControl.ZcuAgent/Capture/ScreenCaptureBroadcaster.cs` (HostedService / Background Worker chụp 1 lần, nén 1 lần, fanout zero-alloc)
  * `IPGS.RemoteControl.ZcuAgent/Capture/JpegEncoder.cs` (Đảm bảo thread-safety hoặc chuyển thành single-caller trong Broadcaster)
  * `IPGS.RemoteControl.CcuClient/` & `IPGS.RemoteControl.Tests/` (Unit tests cho multi-client accept, shared broadcaster, input handling)
- Skills/Commands nên dùng:
  * `/verify-pr` (`.gemini/commands/verify-pr.md`) sau khi hoàn thành code
- Watch out (Gotchas):
  * G009 & G017: Zero-Allocation Frame Streaming — frame JPEG phát cho nhiều client phải dùng chung bộ đệm, cấm `new byte[]` per-client
  * G014: Socket TCP NoDelay = true và SendBufferSize = 256KB cho mọi client socket
  * G025: Heartbeat PONG watchdog độc lập từng session
