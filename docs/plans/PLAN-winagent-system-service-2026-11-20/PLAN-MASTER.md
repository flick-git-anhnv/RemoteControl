---
task: winagent-system-service
created: 2026-11-20
updated: 2026-11-20
status: done
workflow: WF-FEATURE
priority: P1
---

# PLAN MASTER: Chuyển `WinAgent` Sang Windows Service (`LocalSystem`) + Auto Session & Desktop Switcher

## 1. Mục tiêu
- Chạy `WinAgent` dưới dạng **Windows Service (`KztekWinAgent`, `LocalSystem`)** ở Session 0 làm broker, tự động spawn worker `IPGS.RemoteControl.WinAgent.exe` vào Console Session đang active với token `SYSTEM`.
- Worker `SYSTEM` tự động đồng bộ thread sang Input Desktop hiện hành (`Default` ↔ `Winlogon`) trước khi `BitBlt` chụp màn hình và trước khi `SendInput` tiêm chuột/phím.
- **Kết quả:** Giữ nguyên UAC hỏi Yes/No (kể cả Secure Desktop), click Yes/No qua remote bình thường, đồng thời điều khiển được cả màn hình Lock Screen.

## 2. Phases & Steps
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1 | Thêm P/Invoke + `InputDesktopSwitcher` + tích hợp vào `GdiScreenCapturer` & `InputSender` | senior-developer | ✅ | `steps/STEP-1-desktop-switcher.md` | 2026-11-20 09:13:00 |
| 2 | Thêm `SessionWorkerBroker` (`--service` mode) + `UseWindowsService` trong `Program.cs` & `.csproj` | senior-developer | ✅ | `steps/STEP-2-service-broker.md` | 2026-11-20 09:14:00 |
| 3 | Cập nhật `install-win-agent.ps1`, `CcuUI/Resources`, `ZcuRemoteInstallerService.cs`, hoàn tác `PromptOnSecureDesktop = 0` | senior-developer | ✅ | `steps/STEP-3-installer-and-ccu.md` | 2026-11-20 09:16:00 |
| 4 | Bổ sung unit test mới & kiểm thử toàn bộ test liên quan + build solution | qa-engineer | ✅ | `steps/STEP-4-tests-and-verify.md` | 2026-11-20 09:19:00 |
