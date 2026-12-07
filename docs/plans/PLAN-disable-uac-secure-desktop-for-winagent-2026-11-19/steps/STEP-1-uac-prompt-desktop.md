---
step: 1
task: disable-uac-secure-desktop-for-winagent
agent: senior-developer
status: done
completed_at: 2026-11-19 16:54:00
---

# STEP 1: Tắt UAC Secure Desktop (`PromptOnSecureDesktop = 0`)

## Đã Thực Hiện
1. **`scripts/windows-agent/bootstrap-windows-ssh.ps1`:**
   - Đặt `PromptOnSecureDesktop = 0` tại `HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System` (cạnh `LocalAccountTokenFilterPolicy`).
2. **`scripts/windows-agent/install-win-agent.ps1`:**
   - Đặt `PromptOnSecureDesktop = 0` tại `HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System` khi cài đặt/cài lại WinAgent.
3. **Đồng bộ sang `IPGS.RemoteControl.CcuUI/Resources/scripts/windows-agent/`:**
   - Copy cả `bootstrap-windows-ssh.ps1` và `install-win-agent.ps1` giữ nguyên UTF-8 BOM.
4. **`IPGS.RemoteControl.CcuClient/KioskDeployService.cs` (`GenerateWindowsDeployScript`):**
   - Trong `isMachineScope`, bổ sung lệnh đặt `PromptOnSecureDesktop = 0` (có guard `Test-Path` trước `New-Item`).
5. **`IPGS.RemoteControl.Tests/WindowsKioskDeployTests.cs`:**
   - Bổ sung `GenerateWindowsDeployScript_MachineScope_DisablesUacSecureDesktop` và `WindowsAgentScripts_SetPromptOnSecureDesktopZero_AndKeepUtf8Bom`.
