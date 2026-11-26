---
task: multi-client-remote-broadcast
created: 2026-11-11
updated: 2026-11-11
status: done
workflow: WF-FEATURE
priority: P1
---

# PLAN MASTER: Triển khai Tính năng Nhiều Máy Cùng Remote 1 Máy Đích (In-Memory Video Broadcaster & Collaborative Full Master Control)

> File này CHỈ chứa tổng quan + trạng thái. Chi tiết từng bước (mô tả đầy đủ, Handoff Log, artifact chi tiết) nằm ở `steps/STEP-[N.M]-[tên].md` tương ứng — xem cột "Step file" bên dưới.

## Mô tả
Triển khai giải pháp **In-Memory Video Broadcaster** và **Multi-Session Management** cho cả `ZcuAgent` (Linux) và `WinAgent` (Windows), cho phép nhiều máy CCU Client cùng lúc remote vào 1 máy đích trong mạng LAN nội bộ (100% offline, không cần Internet). Tất cả các máy kết nối đều có **Full quyền Master** (điều khiển cộng tác theo cơ chế lệnh mới nhất chiếm ưu thế), với chi phí CPU máy đích gần như không đổi (chỉ tăng ~2-5% cho I/O mạng) nhờ chụp 1 lần và nén 1 lần duy nhất cho mọi client.

## Nguồn yêu cầu
- Yêu cầu gốc: "tôi muốn có thể nhiều máy cùng remote 1 máy đích được, htai nó đang kh hoạt động... tức là chỉ cần chung LAN là được, kh cần kết nối internet đúng kh và quyền sẽ là full quyền master, còn lại thì theo bro... oke, z triển khai đi"
- Workflow: WF-FEATURE — Triển khai tính năng mới
- Agent chain: task-planner → TECH LEAD → SENIOR DEVELOPER → QA ENGINEER → TECH LEAD (Review)

## Phases & Steps

> **Session isolation (GEMINI.md §16.5):** Mỗi bước ⬜/🔄 PHẢI chạy tách session — LOCAL dùng `Agent` subagent, WEB dùng `RemoteTrigger`. Agent/trigger tự tạo/cập nhật step file riêng, commit+push, rồi cập nhật đúng 1 dòng status ở bảng dưới đây.

### Phase 1: Kiến trúc Bộ Phát Video Tập Trung (ScreenCaptureBroadcaster)
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1.1 | Thiết kế & xây dựng `ScreenCaptureBroadcaster` (Hosted Service chụp 1 lần, nén 1 lần, phân phối zero-copy và điều tiết FPS động) | senior-developer | ✅ | `steps/STEP-1.1-screen-capture-broadcaster.md` | 2026-11-11 16:05 |

### Phase 2: Refactor `TcpServer` Multi-Session & `ClientSession` Collaborative Input
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 2.1 | Refactor `TcpServer.cs` chấp nhận kết nối non-blocking, quản lý danh sách multi-client, khống chế trần `MaxConcurrentClients = 3`, và chuyển `ClientSession` sang nhận frame từ Broadcaster | senior-developer | ✅ | `steps/STEP-2.1-tcp-server-multi-session-and-collaborative-input.md` | 2026-11-11 16:09 |

### Phase 3: Kiểm thử Tự động Multi-Client (xUnit Test Suite)
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 3.1 | Bổ sung `MultiClientBroadcastTests.cs` kiểm thử fan-out nhiều client, accept song song, connection cap và collaborative input | qa-engineer | ✅ | `steps/STEP-3.1-unit-tests-multi-client.md` | 2026-11-11 16:12 |

### Phase 4: Code Review, Verification & Đồng bộ Bản đồ Codebase
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 4.1 | Code review toàn diện, chạy `/verify-pr`, cập nhật `code-graph/CODE-GRAPH.md` và xuất tài liệu | tech-lead | ✅ | `steps/STEP-4.1-verification-review-and-docs.md` | 2026-11-11 16:15 |

## Artifacts dự kiến (tổng)
- [x] `IPGS.RemoteControl.ZcuAgent/Capture/ScreenCaptureBroadcaster.cs`
- [x] `IPGS.RemoteControl.ZcuAgent/AgentOptions.cs` (bổ sung `MaxConcurrentClients`)
- [x] `IPGS.RemoteControl.ZcuAgent/Net/TcpServer.cs` (refactor multi-session)
- [x] `IPGS.RemoteControl.ZcuAgent/Net/ClientSession.cs` (refactor subscription)
- [x] `IPGS.RemoteControl.ZcuAgent/Input/MouseInjector.cs` & `KeyboardInjector.cs` & `Win32KeyboardInjector.cs` (thread-safety locks)
- [x] `IPGS.RemoteControl.ZcuAgent/Program.cs` & `IPGS.RemoteControl.WinAgent/Program.cs` (DI registration)
- [x] `IPGS.RemoteControl.Tests/MultiClientBroadcastTests.cs` (10 unit tests)
- [x] `code-graph/CODE-GRAPH.md` & `code-graph/CODE-GRAPH.docx` (v4.2)
- [x] `docs/plans/PLAN-multi-client-remote-broadcast-2026-11-11/PLAN-MASTER.docx`

## Blockers
Không có

## Quyết định / Ghi chú tổng
- **In-Memory Broadcaster:** Tách độc lập chu trình chụp/nén ra khỏi `ClientSession`. Máy đích chỉ chụp 1 lần và nén 1 lần duy nhất cho mỗi frame bất kể số lượng client kết nối, loại bỏ hoàn toàn bùng nổ CPU.
- **Offline LAN 100%:** Giữ nguyên mô hình Direct TCP Socket qua cổng 17600, tuyệt đối không phụ thuộc internet hay server trung gian.
- **Collaborative Full Master:** Cả 3 máy đều có quyền tương tác chuột/bàn phím. Áp dụng cơ chế *Latest-Wins Coalescing* để chống nghẽn luồng.
- **Trần an toàn:** Mặc định `MaxConcurrentClients = 3` (tối đa 5), tự động hạ FPS xuống 15 khi có từ 2 máy trở lên để bảo vệ băng thông mạng LAN.

## Lịch sử cập nhật
| Ngày | Cập nhật | Agent |
|------|----------|-------|
| 2026-11-11 | Khởi tạo plan triển khai Multi-Client Remote Broadcast | task-planner |

---
**Status icons:** ⬜ Todo | 🔄 In Progress | ✅ Done | 🛑 Blocked | ⏭️ Skipped
