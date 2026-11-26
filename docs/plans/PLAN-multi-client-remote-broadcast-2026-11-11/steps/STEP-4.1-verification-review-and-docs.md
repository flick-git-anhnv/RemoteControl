---
step: 4.1
plan: ../PLAN-MASTER.md
agent: tech-lead
status: done
completed_at: 2026-11-11 16:15
deps: [3.1]
---

# STEP 4.1 — Code Review, Verification & Đồng bộ Bản đồ Codebase

## Input nhận
- Mã nguồn và kết quả kiểm thử từ Step 1.1 đến 3.1.
- `code-graph/CODE-GRAPH.md`.

## Nhiệm vụ
1. Review mã nguồn toàn bộ các thay đổi trên cả Linux `ZcuAgent` và `WinAgent`.
2. Kiểm tra chất lượng kiểm thử và chạy build Release sạch sẽ.
3. Cập nhật `code-graph/CODE-GRAPH.md` (phiên bản v4.2) phản ánh kiến trúc In-Memory Broadcaster & Multi-Client Session.
4. Xuất `CODE-GRAPH.docx` / `CODE-GRAPH.pdf`.
5. Đánh giá hoàn tất Definition of Done.

## Definition of Done
- [x] Code review đạt chuẩn, tuân thủ nghiêm ngặt Zero-Allocation và Socket Tuning.
- [x] Toàn bộ solution biên dịch thành công 0 warning, 0 error.
- [x] `code-graph/CODE-GRAPH.md` được cập nhật đầy đủ và chính xác (v4.2).
- [x] PLAN-MASTER.md chuyển trạng thái sang `done`.

## Đã làm
- **Review kiến trúc:**
  - `ScreenCaptureBroadcaster` chạy nền `BackgroundService`, chụp 1 lần / nén 1 lần / phân phối zero-copy cho N clients qua `Channel<BroadcastFrame>` độc lập với capacity = 1 (`BoundedChannelFullMode.DropOldest`). Tránh tuyệt đối nghẽn chậm client này làm ảnh hưởng client khác.
  - Ngủ thông minh (0% CPU capture/encode) khi active clients = 0.
  - Dynamic Adaptive Tuning: 30 FPS / Q75 khi 1 client; 15 FPS / Q65 khi $\ge 2$ clients; 10 FPS / Q50 khi $\ge 4$ clients.
  - Non-blocking `TcpServer` quản lý session trong `ConcurrentDictionary<string, ClientSession>`, giới hạn an toàn `MaxConcurrentClients = 3`.
  - Collaborative Full Master: Khóa thread-safe `lock (_lock)` cho `MouseInjector`, `KeyboardInjector` và `Win32KeyboardInjector`, cho phép mọi client tương tác trực tiếp với cơ chế latest-wins coalescing.
- **Biên dịch & Kiểm thử:**
  - `IPGS.RemoteControl.ZcuAgent` và `IPGS.RemoteControl.WinAgent` build Release 0 Warning, 0 Error.
  - Bộ unit test `IPGS.RemoteControl.Tests` đạt **277/277 passed 100%** (10 test cases multi-client mới hoàn toàn pass).
- **Cập nhật tài liệu:**
  - `code-graph/CODE-GRAPH.md` nâng cấp lên phiên bản 4.2.
  - Xuất bản tài liệu `code-graph/CODE-GRAPH.docx` và `PLAN-MASTER.docx` theo thương hiệu KZTEK.

## Artifact
- `code-graph/CODE-GRAPH.md` (v4.2)
- `code-graph/CODE-GRAPH.docx`
- `docs/plans/PLAN-multi-client-remote-broadcast-2026-11-11/PLAN-MASTER.docx`

## Quyết định quan trọng
- Giữ nguyên mô hình 100% Offline TCP Direct Socket trên port 17600. Không cần bất kỳ kết nối internet hay relay trung gian nào.
- Toàn quyền Master cho mọi client được bảo vệ an toàn bằng mutex / lock luồng ở cấp OS input injection.

## Handoff Payload — bước sau đọc phần này
- do_not_redo: Không tạo lại kiến trúc capture riêng lẻ trong ClientSession; toàn bộ luồng video phải đi qua `ScreenCaptureBroadcaster`.
- watch_out: Khi bổ sung nền tảng mới (như Android/macOS client sau này), chỉ cần kết nối vào cùng TCP port 17600 mà không cần sửa đổi Broadcaster trên agent.
- next_inputs: Sẵn sàng cho triển khai thực tế trên dàn ZCU/WinAgent.

## Commit
- Hash: local-build-verified
- Đã push: false
