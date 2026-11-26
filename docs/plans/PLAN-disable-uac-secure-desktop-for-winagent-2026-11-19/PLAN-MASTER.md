---
task: disable-uac-secure-desktop-for-winagent
created: 2026-11-19
updated: 2026-11-19
status: done
workflow: WF-FASTTRACK
priority: P2
---

# PLAN MASTER: Tắt UAC Secure Desktop (`PromptOnSecureDesktop = 0`) Cho WinAgent Remote

## 1. Mục tiêu
- Đảm bảo hộp thoại UAC (khi mở file cài đặt / `.exe` yêu cầu Admin) hiển thị ngay trên Desktop tương tác thay vì chuyển sang Secure Desktop (`Winlogon`), giúp `WinAgent` nhìn thấy và bấm Yes/No qua remote bình thường (Cách 1).

## 2. Phases & Steps
| # | Bước | Agent | Status | Step file | Hoàn thành lúc |
|---|------|-------|--------|-----------|-----------------|
| 1 | Cập nhật `bootstrap-windows-ssh.ps1`, `install-win-agent.ps1` (và đồng bộ sang `CcuUI/Resources`), `KioskDeployService.cs` đặt `PromptOnSecureDesktop = 0` | senior-developer | ✅ | `steps/STEP-1-uac-prompt-desktop.md` | 2026-11-19 16:54:00 |
| 2 | Bổ sung unit test trong `WindowsKioskDeployTests.cs` & `WindowsRemoteProvisioningTests.cs`, chạy toàn bộ test liên quan & build solution | qa-engineer | ✅ | `steps/STEP-2-tests-and-verify.md` | 2026-11-19 16:55:00 |
