---
task: fix-dual-pane-file-download
created: 2026-11-18
updated: 2026-11-18
status: done
workflow: WF-BUGFIX
priority: P2
---

# PLAN MASTER: Sửa Lỗi Tải File Từ Máy Đích Về Máy Trung Tâm (`DualPaneFileWindow`)

## 1. Mô tả sự cố
- Khi tải file từ máy đích về máy trung tâm (đặc biệt file trùng tên có thuộc tính `Hidden`/`System`/`ReadOnly` như `desktop.ini`, hoặc phiên SFTP bị ngắt/treo ngầm), giao diện bị kẹt ở trạng thái `Đang tải desktop.ini — 0 B / 282 B`.

## 2. Nguyên nhân gốc
1. `File.Create(localPath)` ném `UnauthorizedAccessException` khi ghi đè file cục bộ đang có thuộc tính `Hidden` / `System` / `ReadOnly` (như `C:\Users\tam01\Downloads\desktop.ini`).
2. `SftpClient` thiếu `OperationTimeout` (mặc định `-1` vô hạn) và `KeepAliveInterval`, dễ gây treo vô thời hạn khi kênh SFTP bị stall.
3. `ReportProgress` dùng `Dispatcher.UIThread.Post` không có generation guard nên có thể ghi đè trạng thái `SetStatus` cuối cùng khi lỗi xảy ra tức thì.

## 3. Phases & Steps
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1 | Sửa `DualPaneFileWindow.cs` (helper `CreateWritableFile`, `OperationTimeout`/`KeepAliveInterval`, `EnsureSftpConnectedAsync`, `_transferGeneration` guard) & thêm unit test | senior-developer | ✅ | `steps/STEP-1-fix-and-tests.md` | 2026-11-18 10:58:00 |
| 2 | Tech Lead Review & QA Engineer chạy toàn bộ unit test liên quan | tech-lead | ✅ | `steps/STEP-2-review-and-qa.md` | 2026-11-18 10:59:00 |
