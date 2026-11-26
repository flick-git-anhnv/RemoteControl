using System;
using System.IO;
using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C07-Kiosk")]
public class WindowsKioskDeployTests
{
    [Fact]
    public void KioskDeployOptions_WindowsProperties_HaveExpectedDefaults()
    {
        var options = new KioskDeployOptions();
        Assert.False(options.IsWindows);
        Assert.False(options.CustomShellKiosk);
        Assert.Equal(KioskTargetOs.Unknown, options.TargetOs);
    }

    [Fact]
    public void GenerateWindowsDeployScript_MachineScope_AllEnabled_ContainsAllPolicies()
    {
        var options = new KioskDeployOptions
        {
            Scope = DeployScope.MachineOnly,
            Username = "kztek",
            Password = "password123",
            KioskUser = "kztek",
            DisableDesktopIcons = true,
            HideTopBar = true,
            LockdownShell = true,
            LockSingleWorkspace = true,
            HideActivities = true,
            DisableUbuntuDock = true,
            DisableHotCorner = true,
            HideDash = true,
            HideWorkspaceSwitcher = true,
            BlockSleep = true,
            EnableAutologin = true,
            SkipInitialSetup = true,
            EnableFirewall = true
        };

        string script = KioskDeployService.GenerateWindowsDeployScript(options);

        // 1. NoDesktop
        Assert.Contains("Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoDesktop' -Value 1", script);

        // 2. StuckRects3 (Auto-hide Taskbar byte 8 = 0x03)
        Assert.Contains("$val[8] = 3", script);

        // 3. DisableTaskMgr
        Assert.Contains("Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System' -Name 'DisableTaskMgr' -Value 1", script);

        // 4. DisableLockWorkstation
        Assert.Contains("Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System' -Name 'DisableLockWorkstation' -Value 1", script);

        // 5. NoWinKeys
        Assert.Contains("Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoWinKeys' -Value 1", script);

        // 6. NoRun
        Assert.Contains("Set-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoRun' -Value 1", script);

        // 7. DisableNotificationCenter
        Assert.Contains("Set-ItemProperty -Path 'HKCU:\\Software\\Policies\\Microsoft\\Windows\\Explorer' -Name 'DisableNotificationCenter' -Value 1", script);

        // 8. AllowEdgeSwipe = 0
        Assert.Contains("Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\EdgeUI' -Name 'AllowEdgeSwipe' -Value 0", script);

        // 9. BlockSleep (powercfg)
        Assert.Contains("powercfg /change standby-timeout-ac 0", script);
        Assert.Contains("powercfg /change monitor-timeout-ac 0", script);

        // 10. EnableAutologin
        Assert.Contains("Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon' -Name 'AutoAdminLogon' -Value '1'", script);
        Assert.Contains("Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon' -Name 'DefaultUserName' -Value 'kztek'", script);
        Assert.Contains("Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon' -Name 'DefaultPassword' -Value 'password123'", script);

        // 11. DisableWindowsUpdateReboot
        Assert.Contains("Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU' -Name 'NoAutoRebootWithLoggedOnUsers' -Value 1", script);

        // 12. Firewall
        Assert.Contains("netsh advfirewall firewall add rule name='Kztek-WinAgent' dir=in action=allow protocol=TCP localport=17600", script);
        Assert.Contains("netsh advfirewall firewall add rule name='Kztek-SSH' dir=in action=allow protocol=TCP localport=22", script);

        // Explorer restart via schtasks
        Assert.Contains("schtasks /create /tn 'RstExpKiosk'", script);
        Assert.Contains("schtasks /run /tn 'RstExpKiosk'", script);
    }

    [Fact]
    public void GenerateWindowsDeployScript_MachineScope_AllDisabled_RevertsAllPolicies()
    {
        var options = new KioskDeployOptions
        {
            Scope = DeployScope.MachineOnly,
            Username = "kztek",
            DisableDesktopIcons = false,
            HideTopBar = false,
            LockdownShell = false,
            LockSingleWorkspace = false,
            HideActivities = false,
            DisableUbuntuDock = false,
            DisableHotCorner = false,
            HideDash = false,
            HideWorkspaceSwitcher = false,
            BlockSleep = false,
            EnableAutologin = false,
            SkipInitialSetup = false,
            EnableFirewall = false
        };

        string script = KioskDeployService.GenerateWindowsDeployScript(options);

        // Revert NoDesktop
        Assert.Contains("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoDesktop'", script);

        // Revert Taskbar (StuckRects3 byte 8 = 0x02)
        Assert.Contains("$val[8] = 2", script);

        // Revert DisableTaskMgr
        Assert.Contains("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System' -Name 'DisableTaskMgr'", script);

        // Revert DisableLockWorkstation
        Assert.Contains("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System' -Name 'DisableLockWorkstation'", script);

        // Revert NoWinKeys
        Assert.Contains("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoWinKeys'", script);

        // Revert NoRun
        Assert.Contains("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer' -Name 'NoRun'", script);

        // Revert DisableNotificationCenter
        Assert.Contains("Remove-ItemProperty -Path 'HKCU:\\Software\\Policies\\Microsoft\\Windows\\Explorer' -Name 'DisableNotificationCenter'", script);

        // Revert AllowEdgeSwipe
        Assert.Contains("Remove-ItemProperty -Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\EdgeUI' -Name 'AllowEdgeSwipe'", script);
    }

    [Fact]
    public void GenerateWindowsDeployScript_SoftwareScope_AutostartAndWatchdog_GeneratesProperScript()
    {
        var options = new KioskDeployOptions
        {
            Scope = DeployScope.SoftwareOnly,
            Username = "kztek",
            Password = "123",
            AppExec = @"C:\Program Files\Kztek\MyKioskApp.exe",
            EnableAutostart = true,
            EnableWatchdog = true,
            CustomShellKiosk = false
        };

        string script = KioskDeployService.GenerateWindowsDeployScript(options);

        // Run key autostart
        Assert.Contains(@"Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'KioskApp' -Value 'C:\Program Files\Kztek\MyKioskApp.exe'", script);

        // Watchdog task creation
        Assert.Contains("kiosk_watchdog.ps1", script);
        Assert.Contains("schtasks /create /tn 'KztekKioskWatchdog'", script);
        Assert.Contains("Start-Process 'C:\\Program Files\\Kztek\\MyKioskApp.exe'", script);

        // Custom Shell is false -> remove shell property
        Assert.Contains(@"Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Winlogon' -Name 'Shell'", script);
    }

    [Fact]
    public void GenerateWindowsDeployScript_SoftwareScope_CustomShell_SetsWinlogonShell()
    {
        var options = new KioskDeployOptions
        {
            Scope = DeployScope.SoftwareOnly,
            Username = "kztek",
            AppExec = @"C:\Kiosk\KioskShell.exe",
            EnableAutostart = false,
            EnableWatchdog = false,
            CustomShellKiosk = true
        };

        string script = KioskDeployService.GenerateWindowsDeployScript(options);

        // Winlogon shell set
        Assert.Contains(@"Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Winlogon' -Name 'Shell' -Value 'C:\Kiosk\KioskShell.exe'", script);

        // Autostart false -> remove Run entry
        Assert.Contains(@"Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'KioskApp'", script);

        // Watchdog false -> delete scheduled task
        Assert.Contains("schtasks /delete /tn 'KztekKioskWatchdog'", script);
    }

    [Fact]
    public void KioskAppEntry_PropertiesAndEquality_WorkCorrectly()
    {
        var entry1 = new KioskAppEntry("Kztek Kiosk", @"C:\Program Files\Kztek\Kiosk.exe", true, true);
        var entry2 = new KioskAppEntry("Kztek Kiosk", @"C:\Program Files\Kztek\Kiosk.exe", true, true);
        var entry3 = new KioskAppEntry("Notepad", @"C:\Windows\notepad.exe", false, true);

        Assert.Equal(entry1, entry2);
        Assert.NotEqual(entry1, entry3);
        Assert.True(entry1.IsRecommended);
        Assert.True(entry1.ExistsOnSystem);
        Assert.Equal("Kztek Kiosk", entry1.Name);
        Assert.Equal(@"C:\Program Files\Kztek\Kiosk.exe", entry1.ExecCommand);
    }

    [Fact]
    public void Utf8WithBom_StartsWithBomAndKeepsVietnameseText()
    {
        // Regression: Encoding.GetBytes() không chèn BOM → PowerShell 5.1 đọc script theo ANSI
        // và báo "AmpersandNotAllowed" / "The string is missing the terminator".
        string text = "Write-Output 'Cấu hình Registry & Policies máy tính'";
        byte[] bytes = KioskDeployService.Utf8WithBom(text);

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        Assert.Equal(text, System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
    }

    [Fact]
    public void GenerateWindowsDeployScript_SetsUtf8OutputBeforeFirstOutput()
    {
        // Regression: sshd chạy powershell với stdout theo code page OEM → log tiếng Việt vỡ thành "C?u h�nh".
        // Script PHẢI ép UTF-8 trước dòng Write-Output đầu tiên.
        var options = new KioskDeployOptions { Scope = DeployScope.MachineOnly, Username = "kztek", Password = "x", KioskUser = "kztek" };

        string script = KioskDeployService.GenerateWindowsDeployScript(options);

        int enc = script.IndexOf("[Console]::OutputEncoding", StringComparison.Ordinal);
        int firstOut = script.IndexOf("Write-Output", StringComparison.Ordinal);
        Assert.True(enc >= 0, "Thiếu ép [Console]::OutputEncoding = UTF-8");
        Assert.True(enc < firstOut, "Phải ép UTF-8 trước Write-Output đầu tiên");
    }

    [Fact]
    public void GenerateWindowsDeployScript_NewItemOnRegistryKey_IsGuardedByTestPath()
    {
        // Regression: New-Item -Force trên khoá registry ĐÃ TỒN TẠI sẽ xoá sạch mọi giá trị của khoá đó
        // (Microsoft Learn, New-Item). Nhiều policy dùng chung Policies\Explorer / Policies\System nên
        // NoDesktop, NoWinKeys, DisableTaskMgr bị các lệnh sau xoá mất → icon desktop không ẩn.
        var options = new KioskDeployOptions
        {
            Scope = DeployScope.MachineOnly,
            Username = "kztek",
            Password = "x",
            KioskUser = "kztek",
            DisableDesktopIcons = true,
            HideActivities = true,   // NoWinKeys
        };

        string script = KioskDeployService.GenerateWindowsDeployScript(options);

        foreach (string line in script.Split('\n'))
        {
            if (line.Contains("New-Item -Path 'HK"))
                Assert.StartsWith("if (-not (Test-Path 'HK", line.TrimStart());
        }
    }

    [Fact]
    public void GenerateWindowsDeployScript_SoftwareScope_EmptyAppExec_DeletesWatchdogAndAutostart()
    {
        // Regression test: Khi AppExec rỗng (người dùng bỏ tích cả Autostart và Watchdog),
        // script PHẢI sinh lệnh xóa Task KztekKioskWatchdog và xóa Registry Run KioskApp.
        var options = new KioskDeployOptions
        {
            Scope = DeployScope.SoftwareOnly,
            Username = "kztek",
            AppExec = "",
            EnableAutostart = false,
            EnableWatchdog = false,
            CustomShellKiosk = false
        };

        string script = KioskDeployService.GenerateWindowsDeployScript(options);

        Assert.Contains(@"Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'KioskApp'", script);
        Assert.Contains("schtasks /delete /tn 'KztekKioskWatchdog'", script);
        Assert.Contains("kiosk_watchdog.ps1", script);
        Assert.Contains(@"Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Winlogon' -Name 'Shell'", script);
    }

    [Theory]
    [InlineData("bootstrap-windows-ssh.ps1")]
    [InlineData("install-win-agent.ps1")]
    public void WindowsAgentScripts_KeepUtf8BomAndSyncWithCcuResources(string scriptName)
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string srcPath = Path.Combine(repoRoot, "scripts", "windows-agent", scriptName);
        string resPath = Path.Combine(repoRoot, "IPGS.RemoteControl.CcuUI", "Resources", "scripts", "windows-agent", scriptName);

        // Gói CCU (Resources\scripts\windows-agent) chỉ mang install-win-agent.ps1 — build-all.ps1 bước 1/7 chỉ đồng bộ file này
        // (CCU không dùng bootstrap-windows-ssh.ps1; script đó đi theo gói USB KztekWinSetup, lấy từ scripts\ nguồn).
        bool bundled = scriptName == "install-win-agent.ps1";
        foreach (string path in bundled ? new[] { srcPath, resPath } : new[] { srcPath })
        {
            Assert.True(File.Exists(path), $"Thiếu script: {path}");
            byte[] raw = File.ReadAllBytes(path);
            // Gotcha G033: Script .ps1 có tiếng Việt PHẢI lưu UTF-8 có BOM
            Assert.True(raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF,
                $"Script thiếu UTF-8 BOM: {path}");
        }

        if (bundled) Assert.Equal(File.ReadAllBytes(srcPath), File.ReadAllBytes(resPath));
    }

    [Fact]
    public void InstallWinAgentScript_RegistersLocalSystemWindowsService_AndCleansLegacyTask()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string path = Path.Combine(repoRoot, "scripts", "windows-agent", "install-win-agent.ps1");
        string text = File.ReadAllText(path);

        Assert.Contains("New-Service -Name $TaskName", text);
        Assert.Contains("-BinaryPathName $binPath", text);
        Assert.Contains("-StartupType Automatic", text);
        Assert.Contains("--service --log", text);
        Assert.Contains("Start-Service -Name $TaskName", text);
        Assert.Contains("Unregister-ScheduledTask -TaskName $TaskName", text);
    }
}
