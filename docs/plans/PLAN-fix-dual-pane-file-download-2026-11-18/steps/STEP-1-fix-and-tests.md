---
step: 1
task: fix-dual-pane-file-download
agent: senior-developer
status: done
completed_at: 2026-11-18 10:58:00
---

# STEP 1: Sửa Lỗi Tải File Về Máy Trung Tâm (`DualPaneFileWindow.cs`) & Thêm Unit Test

## Đã Thực Hiện
1. **`CreateWritableFile(string localPath)`:**
   - Gỡ bỏ thuộc tính `ReadOnly | Hidden | System` trước khi gọi `File.Create(localPath)` khi ghi đè file tồn tại sẵn trên Windows (khắc phục lỗi `UnauthorizedAccessException` với `desktop.ini` hoặc file ẩn/hệ thống).
2. **`ConfigureSftpClient(SftpClient client)` & `EnsureSftpConnectedAsync()`:**
   - Cấu hình `OperationTimeout = 30s` (thay vì mặc định `-1` vô hạn) và `KeepAliveInterval = 15s` để tránh treo vĩnh viễn ở `0 B / total`.
   - Tự động kết nối lại SFTP nếu phiên bị ngắt trước khi bắt đầu Upload / Download / LoadRemote.
3. **`_transferGeneration` Guard:**
   - Chặn triệt để race condition `Dispatcher.UIThread.Post` của `ReportProgress` ghi đè trạng thái lỗi/hoàn tất cuối cùng của `SetStatus`.
4. **Unit Tests (`RemoteFileItemTests.cs`):**
   - Bổ sung `CreateWritableFile_OverwritesHiddenSystemReadOnlyFileWithoutAccessDenied` và `ConfigureSftpClient_SetsOperationTimeoutAndKeepAlive`.
