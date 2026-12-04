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

    [Fact]
    public void RebootCommands_UseDelayedForcedWindowsShutdown_AndSafeLinuxNohup()
    {
        string winCmd = KioskDeployService.BuildWindowsRebootCommand();
        Assert.Equal("shutdown /r /t 1 /f", winCmd);

        string linuxNoPass = KioskDeployService.BuildLinuxRebootCommand(null);
        Assert.Contains("sudo -n sh -c", linuxNoPass);
        Assert.Contains("</dev/null &", linuxNoPass);
        Assert.Contains("reboot", linuxNoPass);

        string linuxWithPass = KioskDeployService.BuildLinuxRebootCommand("-e 'p@ss'");
        Assert.Contains("printf '%s\\n'", linuxWithPass);
        Assert.Contains("sudo -S -p '' sh -c", linuxWithPass);
        Assert.Contains("</dev/null &", linuxWithPass);
        Assert.Contains("'-e '\\''p@ss'\\'''", linuxWithPass);
    }

    [Theory]
    [InlineData(true,  true,  true,  false, false, false, false, false, true)]
    [InlineData(true,  true,  false, true,  true,  false, false, false, false)]
    [InlineData(true,  false, false, false, false, true,  false, false, true)]
    [InlineData(true,  false, false, false, false, false, true,  false, true)]
    [InlineData(true,  false, false, false, false, false, false, false, false)]
    [InlineData(false, true,  true,  false, false, false, false, false, true)]
    [InlineData(false, true,  false, true,  false, false, false, false, true)]
    [InlineData(false, true,  false, false, true,  false, false, false, true)]
    [InlineData(false, true,  false, false, false, false, false, false, false)]
    [InlineData(false, false, false, false, false, false, false, true,  true)]
    [InlineData(false, false, false, false, false, false, false, false, false)]
    public void ShouldPromptRebootAfterDeploy_MatchesRequiredOptions(
        bool isWindows, bool isMachineTab,
        bool autologin, bool blockSleep, bool lockdownShell,
        bool autostart, bool watchdog, bool swUpdate, bool expected)
    {
        Assert.Equal(expected, IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ShouldPromptRebootAfterDeploy(
            isWindows, isMachineTab, autologin, blockSleep, lockdownShell, autostart, watchdog, swUpdate));
    }

    [Theory]
    [InlineData(true,  false, false, true,  false, false, false, false)] // Lubuntu: LockdownShell / HideTopBar áp dụng ngay -> không hỏi reboot
    [InlineData(true,  false, false, false, false, false, false, false)] // Lubuntu: chỉ đổi panel/desktop/unclutter/firewall -> không hỏi reboot
    [InlineData(true,  true,  false, false, false, false, false, true)]  // Lubuntu: Autologin -> hỏi reboot
    [InlineData(true,  false, true,  false, false, false, false, true)]  // Lubuntu: BlockSleep -> hỏi reboot
    [InlineData(false, false, false, false, false, false, true,  false)] // Lubuntu tab phần mềm: chỉ swUpdate -> không hỏi reboot
    [InlineData(false, false, false, false, true,  false, false, true)]  // Lubuntu tab phần mềm: autostart -> hỏi reboot
    [InlineData(false, false, false, false, false, true,  false, true)]  // Lubuntu tab phần mềm: watchdog -> hỏi reboot
    public void ShouldPromptRebootAfterDeploy_Lubuntu_OnlyPromptsForRebootRequiredChanges(
        bool isMachineTab,
        bool autologin, bool blockSleep, bool lockdownShell,
        bool autostart, bool watchdog, bool swUpdate, bool expected)
    {
        Assert.Equal(expected, IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ShouldPromptRebootAfterDeploy(
            isWindows: false, isLubuntu: true, isMachineTab,
            autologin, blockSleep, lockdownShell, autostart, watchdog, swUpdate));
    }

    [Fact]
    public void ParseMachineStateProbeOutput_Lubuntu_ParsesAllFlagsAndIgnoresNoise()
    {
        string output =
            "HIDE_PANEL=1\r\n" +
            "HIDE_DESKTOP=0\r\n" +
            "UNCLUTTER = 1\r\n" +
            "BLOCK_SLEEP=1\r\n" +
            "AUTOLOGIN=0\r\n" +
            "LOCK_DESKTOP=1\r\n" +
            "LOCKDOWN_SHELL=1\r\n" +
            "FIREWALL=0\r\n" +
            "INVALID_LINE_NO_EQUALS\r\n" +
            "UNKNOWN_KEY=1\r\n" +
            "BAD_VAL=maybe\r\n";

        var result = KioskDeployService.ParseMachineStateProbeOutput(KioskTargetOs.Lubuntu, output);

        Assert.True(result.HideTopBar);
        Assert.False(result.DisableDesktopIcons);
        Assert.True(result.InstallUnclutter);
        Assert.True(result.BlockSleep);
        Assert.False(result.EnableAutologin);
        Assert.True(result.LockSingleWorkspace);
        Assert.True(result.LockdownShell);
        Assert.False(result.EnableFirewall);
        Assert.Null(result.HideActivities);
        Assert.Null(result.SkipInitialSetup);
        Assert.True(IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.HasAnyProbedValue(result));
    }

    [Fact]
    public void ParseMachineStateProbeOutput_UbuntuGnome_ParsesAllGnomeFlags_AndPartialLeavesNull()
    {
        string output = string.Join("\n",
            "HIDE_PANEL=1",
            "HIDE_ACTIVITIES=0",
            "HIDE_WORKSPACE=1",
            "HIDE_DASH=1",
            "UNCLUTTER=1",
            "HIDE_KEYBOARD=0",
            "HOT_CORNER=1",
            "DISABLE_UBUNTU_DOCK=1",
            "HIDE_DESKTOP=0",
            "BLOCK_SLEEP=1",
            "SKIP_INITIAL_SETUP=1",
            "AUTOLOGIN=1",
            "LOCK_DESKTOP=0",
            "LOCKDOWN_SHELL=1",
            "FIREWALL=1");

        var full = KioskDeployService.ParseMachineStateProbeOutput(KioskTargetOs.UbuntuGnome, output);
        Assert.True(full.HideTopBar);
        Assert.False(full.HideActivities);
        Assert.True(full.HideWorkspaceSwitcher);
        Assert.True(full.HideDash);
        Assert.True(full.InstallUnclutter);
        Assert.False(full.HideVirtualKeyboard);
        Assert.True(full.DisableHotCorner);
        Assert.True(full.DisableUbuntuDock);
        Assert.False(full.DisableDesktopIcons);
        Assert.True(full.BlockSleep);
        Assert.True(full.SkipInitialSetup);
        Assert.True(full.EnableAutologin);
        Assert.False(full.LockSingleWorkspace);
        Assert.True(full.LockdownShell);
        Assert.True(full.EnableFirewall);

        var partial = KioskDeployService.ParseMachineStateProbeOutput(KioskTargetOs.UbuntuGnome, "BLOCK_SLEEP=0\nAUTOLOGIN=1\n");
        Assert.Null(partial.HideTopBar);
        Assert.Null(partial.HideWorkspaceSwitcher);
        Assert.False(partial.BlockSleep);
        Assert.True(partial.EnableAutologin);
    }

    [Fact]
    public void ParseMachineStateProbeOutput_Windows_ParsesPolicies_AndEmptyReturnsAllNull()
    {
        string output = string.Join("\r\n",
            "HIDE_PANEL=1",
            "HIDE_DESKTOP=1",
            "HIDE_ACTIVITIES=1",
            "DISABLE_UBUNTU_DOCK=0",
            "HIDE_DASH=1",
            "LOCKDOWN_SHELL=1",
            "LOCK_DESKTOP=0",
            "HIDE_WORKSPACE=1",
            "AUTOLOGIN=1",
            "SKIP_INITIAL_SETUP=1",
            "FIREWALL=1",
            "BLOCK_SLEEP=0");

        var win = KioskDeployService.ParseMachineStateProbeOutput(KioskTargetOs.Windows, output);
        Assert.True(win.HideTopBar);
        Assert.True(win.DisableDesktopIcons);
        Assert.True(win.HideActivities);
        Assert.False(win.DisableUbuntuDock);
        Assert.True(win.HideDash);
        Assert.True(win.LockdownShell);
        Assert.False(win.LockSingleWorkspace);
        Assert.True(win.HideWorkspaceSwitcher);
        Assert.True(win.EnableAutologin);
        Assert.True(win.SkipInitialSetup);
        Assert.True(win.EnableFirewall);
        Assert.False(win.BlockSleep);
        Assert.Null(win.InstallUnclutter);

        var empty = KioskDeployService.ParseMachineStateProbeOutput(KioskTargetOs.Windows, "   \n  ");
        Assert.False(IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.HasAnyProbedValue(empty));
        Assert.False(IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.HasAnyProbedValue(null));
    }

    [Fact]
    public void BuildProbeCommands_TargetCorrectGnomeKeysAndEncodedWindowsPowerShell()
    {
        string gnomeCmd = KioskDeployService.BuildUbuntuGnomeProbeCommand();
        Assert.Contains("workspace-switcher-should-show", gnomeCmd);
        Assert.DoesNotContain("workspace-switcher-size", gnomeCmd);
        Assert.Contains("/etc/dconf/db/local.d/locks/00-kiosk-lockdown", gnomeCmd);
        Assert.Contains("AutomaticLoginEnable[[:space:]]*=[[:space:]]*true", gnomeCmd);

        string winCmd = KioskDeployService.BuildWindowsProbeCommand();
        const string prefix = "powershell.exe -NoProfile -NonInteractive -EncodedCommand ";
        Assert.StartsWith(prefix, winCmd);
        string decoded = System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(winCmd[prefix.Length..]));
        Assert.Equal(KioskDeployService.WindowsProbeScript, decoded);
        Assert.Contains("StuckRects3", decoded);
        Assert.Contains("AutoAdminLogon", decoded);
    }

    [Fact]
    public void BuildSkipEnvVars_IncludesOnlyEnabledSkipFlags()
    {
        Assert.Equal(string.Empty, KioskDeployService.BuildSkipEnvVars(new KioskDeployOptions()));

        var partial = new KioskDeployOptions
        {
            SkipPanel = true,
            SkipAutologin = true,
            SkipLockdown = true
        };
        Assert.Equal("SKIP_PANEL=1 SKIP_AUTOLOGIN=1 SKIP_LOCKDOWN=1", KioskDeployService.BuildSkipEnvVars(partial));

        var all = new KioskDeployOptions
        {
            SkipPanel = true,
            SkipDesktopIcons = true,
            SkipUnclutter = true,
            SkipSleep = true,
            SkipLockDesktop = true,
            SkipAutologin = true,
            SkipLockdown = true,
            SkipFirewall = true
        };
        Assert.Equal(
            "SKIP_PANEL=1 SKIP_DESKTOP_ICONS=1 SKIP_UNCLUTTER=1 SKIP_SLEEP=1 SKIP_LOCK_DESKTOP=1 SKIP_AUTOLOGIN=1 SKIP_LOCKDOWN=1 SKIP_FIREWALL=1",
            KioskDeployService.BuildSkipEnvVars(all));
    }

    [Fact]
    public void ComputeMachineDiff_Lubuntu_HandlesNoChanges_PartialChanges_AndNullInitialState()
    {
        var initial = new KioskMachineProbeResult
        {
            HideTopBar = true,
            DisableDesktopIcons = false,
            InstallUnclutter = true,
            BlockSleep = true,
            EnableAutologin = true,
            LockSingleWorkspace = true,
            LockdownShell = false,
            EnableFirewall = true
        };

        var same = new KioskDeployOptions
        {
            IsLubuntu = true,
            HideTopBar = true,
            DisableDesktopIcons = false,
            InstallUnclutter = true,
            BlockSleep = true,
            EnableAutologin = true,
            LockSingleWorkspace = true,
            LockdownShell = false,
            EnableFirewall = true
        };

        var noDiff = IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ComputeMachineDiff(KioskTargetOs.Lubuntu, initial, same);
        Assert.False(noDiff.AnyChanged);
        Assert.False(noDiff.NeedInstallSoftware);
        Assert.False(noDiff.NeedConfigureSystem);
        Assert.True(noDiff.SkipPanel);
        Assert.True(noDiff.SkipLockdown);
        Assert.False(noDiff.AutologinChanged);
        Assert.False(noDiff.BlockSleepChanged);
        Assert.False(noDiff.LockdownChanged);

        // Partial change in part 1 only (HideTopBar)
        var onlyPanel = new KioskDeployOptions
        {
            IsLubuntu = true,
            HideTopBar = false,
            DisableDesktopIcons = false,
            InstallUnclutter = true,
            BlockSleep = true,
            EnableAutologin = true,
            LockSingleWorkspace = true,
            LockdownShell = false,
            EnableFirewall = true
        };
        var panelDiff = IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ComputeMachineDiff(KioskTargetOs.Lubuntu, initial, onlyPanel);
        Assert.True(panelDiff.AnyChanged);
        Assert.True(panelDiff.NeedInstallSoftware);
        Assert.False(panelDiff.NeedConfigureSystem);
        Assert.False(panelDiff.SkipPanel);
        Assert.True(panelDiff.SkipDesktopIcons);
        Assert.True(panelDiff.SkipUnclutter);
        Assert.False(panelDiff.AutologinChanged);

        // Partial change in part 2 only (LockdownShell)
        var onlyLockdown = new KioskDeployOptions
        {
            IsLubuntu = true,
            HideTopBar = true,
            DisableDesktopIcons = false,
            InstallUnclutter = true,
            BlockSleep = true,
            EnableAutologin = true,
            LockSingleWorkspace = true,
            LockdownShell = true,
            EnableFirewall = true
        };
        var lockDiff = IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ComputeMachineDiff(KioskTargetOs.Lubuntu, initial, onlyLockdown);
        Assert.True(lockDiff.AnyChanged);
        Assert.False(lockDiff.NeedInstallSoftware);
        Assert.True(lockDiff.NeedConfigureSystem);
        Assert.False(lockDiff.SkipLockdown);
        Assert.True(lockDiff.SkipSleep);
        Assert.True(lockDiff.SkipAutologin);
        Assert.True(lockDiff.LockdownChanged);
        Assert.False(lockDiff.AutologinChanged);

        // Null initial state -> deploys everything
        var nullDiff = IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ComputeMachineDiff(KioskTargetOs.Lubuntu, null, same);
        Assert.True(nullDiff.AnyChanged);
        Assert.True(nullDiff.NeedInstallSoftware);
        Assert.True(nullDiff.NeedConfigureSystem);
        Assert.False(nullDiff.SkipPanel);
        Assert.False(nullDiff.SkipAutologin);
        Assert.True(nullDiff.AutologinChanged);
        Assert.True(nullDiff.BlockSleepChanged);
        Assert.True(nullDiff.LockdownChanged);
    }

    [Fact]
    public void ComputeMachineDiff_UbuntuGnomeAndWindows_HandleNoChanges_Partial_AndNullInitial()
    {
        var gnomeInitial = new KioskMachineProbeResult
        {
            HideTopBar = true,
            HideActivities = true,
            HideWorkspaceSwitcher = true,
            HideDash = true,
            DisableUbuntuDock = true,
            DisableDesktopIcons = false,
            InstallUnclutter = true,
            HideVirtualKeyboard = true,
            DisableHotCorner = true,
            BlockSleep = true,
            SkipInitialSetup = true,
            EnableAutologin = true,
            LockSingleWorkspace = true,
            LockdownShell = true,
            EnableFirewall = true
        };
        var gnomeOptions = new KioskDeployOptions();
        Assert.False(IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ComputeMachineDiff(KioskTargetOs.UbuntuGnome, gnomeInitial, gnomeOptions).AnyChanged);

        gnomeOptions.HideActivities = false;
        var gnomePart1 = IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ComputeMachineDiff(KioskTargetOs.UbuntuGnome, gnomeInitial, gnomeOptions);
        Assert.True(gnomePart1.AnyChanged);
        Assert.True(gnomePart1.NeedInstallSoftware);
        Assert.False(gnomePart1.NeedConfigureSystem);

        var gnomeNull = IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ComputeMachineDiff(KioskTargetOs.UbuntuGnome, null, gnomeOptions);
        Assert.True(gnomeNull.AnyChanged);
        Assert.True(gnomeNull.NeedInstallSoftware);
        Assert.True(gnomeNull.NeedConfigureSystem);

        // Windows ignores InstallUnclutter (hidden on Windows) and never uses NeedInstallSoftware
        var winOptions = new KioskDeployOptions { IsWindows = true, InstallUnclutter = false };
        Assert.False(IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ComputeMachineDiff(KioskTargetOs.Windows, gnomeInitial, winOptions).AnyChanged);

        winOptions.HideTopBar = false;
        var winPartial = IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ComputeMachineDiff(KioskTargetOs.Windows, gnomeInitial, winOptions);
        Assert.True(winPartial.AnyChanged);
        Assert.False(winPartial.NeedInstallSoftware);
        Assert.True(winPartial.NeedConfigureSystem);
        Assert.False(winPartial.SkipPanel);
        Assert.True(winPartial.SkipUnclutter);

        var winNull = IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.ComputeMachineDiff(KioskTargetOs.Windows, null, winOptions);
        Assert.True(winNull.AnyChanged);
        Assert.False(winNull.NeedInstallSoftware);
        Assert.True(winNull.NeedConfigureSystem);
    }

    [Theory]
    [InlineData(DisplayRotation.Normal,   "normal",   "1 0 0 0 1 0 0 0 1")]
    [InlineData(DisplayRotation.Right,    "right",    "0 1 0 -1 0 1 0 0 1")]
    [InlineData(DisplayRotation.Inverted, "inverted", "-1 0 1 0 -1 1 0 0 1")]
    [InlineData(DisplayRotation.Left,     "left",     "0 -1 1 1 0 0 0 0 1")]
    public void GetTouchTransformationMatrix_ReturnsStandardXorgMatrices(
        DisplayRotation rotation, string expectedXrandr, string expectedMatrix)
    {
        Assert.Equal(expectedXrandr, KioskDeployService.GetXrandrRotateValue(rotation));
        string matrix = KioskDeployService.GetTouchTransformationMatrix(rotation);
        Assert.Equal(expectedMatrix, matrix);
        Assert.Equal(rotation, KioskDeployService.ParseTouchTransformationMatrix(matrix));
    }

    [Theory]
    [InlineData("  0.0  1.0  0.0  -1.0  0.0  1.0  0.0  0.0  1.0 ", DisplayRotation.Right)]
    [InlineData("-1 0 1   0 -1 1 0 0 1", DisplayRotation.Inverted)]
    [InlineData("1.5 0 0 0 1 0 0 0 1", null)]
    [InlineData("1 0 0 0 1", null)]
    [InlineData("", null)]
    public void ParseTouchTransformationMatrix_HandlesFormattingAndRejectsCustomMatrices(
        string matrix, DisplayRotation? expected)
    {
        Assert.Equal(expected, KioskDeployService.ParseTouchTransformationMatrix(matrix));
    }

    [Fact]
    public void BuildXorgMonitorConf_ValidatesOutputName_AndFormatsSection()
    {
        string conf = KioskDeployService.BuildXorgMonitorConf("  HDMI-1  ", DisplayRotation.Right);
        Assert.Contains("Section \"Monitor\"", conf);
        Assert.Contains("    Identifier \"HDMI-1\"", conf);
        Assert.Contains("    Option \"Rotate\" \"right\"", conf);
        Assert.Contains("EndSection", conf);

        string dpConf = KioskDeployService.BuildXorgMonitorConf("DP_1.2", DisplayRotation.Left);
        Assert.Contains("    Identifier \"DP_1.2\"", dpConf);
        Assert.Contains("    Option \"Rotate\" \"left\"", dpConf);

        foreach (string bad in new[] { "", "   ", "HDMI-1; rm -rf /", "HDMI-1\" && whoami", "HDMI 1", "HDMI-1$(id)", "HDMI-1`id`" })
        {
            Assert.Throws<ArgumentException>(() => KioskDeployService.ValidateOutputName(bad));
            Assert.Throws<ArgumentException>(() => KioskDeployService.BuildXorgMonitorConf(bad, DisplayRotation.Normal));
        }
    }

    [Theory]
    [InlineData(DisplayRotation.Normal,   "1 0 0 0 1 0 0 0 1")]
    [InlineData(DisplayRotation.Right,    "0 1 0 -1 0 1 0 0 1")]
    [InlineData(DisplayRotation.Inverted, "-1 0 1 0 -1 1 0 0 1")]
    [InlineData(DisplayRotation.Left,     "0 -1 1 1 0 0 0 0 1")]
    public void BuildXorgTouchCalibrationConf_FormatsInputClassSection(
        DisplayRotation rotation, string expectedMatrix)
    {
        string conf = KioskDeployService.BuildXorgTouchCalibrationConf(rotation);
        Assert.Contains("Section \"InputClass\"", conf);
        Assert.Contains("    Identifier \"calibration\"", conf);
        Assert.Contains("    MatchIsTouchscreen \"on\"", conf);
        Assert.Contains($"    Option \"TransformationMatrix\" \"{expectedMatrix}\"", conf);
        Assert.Contains("EndSection", conf);
    }

    [Fact]
    public void ParseDisplayProbeOutput_ParsesOutputs_MonitorConf_AndTouchMatrix()
    {
        string raw = string.Join("\n",
            "===XRANDR===",
            "Screen 0: minimum 320 x 200, current 1080 x 1920, maximum 16384 x 16384",
            "HDMI-1 connected primary 1080x1920+0+0 right (normal left inverted right x axis y axis) 527mm x 296mm",
            "   1920x1080     60.00*+",
            "DP-1 connected 1920x1080+0+0 (normal left inverted right x axis y axis) 480mm x 270mm",
            "eDP-1 disconnected (normal left inverted right x axis y axis)",
            "===MONITOR_CONF===",
            "# generated by kiosk tool",
            "Section \"Monitor\"",
            "    Identifier \"HDMI-1\"",
            "    Option \"Rotate\" \"right\"",
            "EndSection",
            "===TOUCH_CONF===",
            "EXISTS",
            "# Option \"TransformationMatrix\" \"1 0 0 0 1 0 0 0 1\"",
            "Section \"InputClass\"",
            "    Identifier \"calibration\"",
            "    MatchIsTouchscreen \"on\"",
            "    Option \"TransformationMatrix\" \"0 -1 1 1 0 0 0 0 1\"",
            "EndSection");

        DisplayProbeResult parsed = KioskDeployService.ParseDisplayProbeOutput(raw);

        Assert.Equal(2, parsed.Outputs.Count);
        Assert.Equal("HDMI-1", parsed.Outputs[0].Name);
        Assert.True(parsed.Outputs[0].IsPrimary);
        Assert.Equal("right", parsed.Outputs[0].CurrentRotation);
        Assert.Equal("DP-1", parsed.Outputs[1].Name);
        Assert.False(parsed.Outputs[1].IsPrimary);
        Assert.Equal("normal", parsed.Outputs[1].CurrentRotation);
        Assert.Equal("HDMI-1", parsed.ConfiguredOutput);
        Assert.Equal("right", parsed.ConfiguredRotation);
        Assert.True(parsed.HasTouchCalibration);
        Assert.Equal(DisplayRotation.Left, parsed.ProbedTouchRotation);

        // Inverted & Normal & Right touch matrices also round-trip; empty/missing returns defaults
        var invertedOnly = KioskDeployService.ParseDisplayProbeOutput(
            "===TOUCH_CONF===\nEXISTS\nOption \"TransformationMatrix\" \"-1 0 1 0 -1 1 0 0 1\"\n");
        Assert.True(invertedOnly.HasTouchCalibration);
        Assert.Equal(DisplayRotation.Inverted, invertedOnly.ProbedTouchRotation);

        var empty = KioskDeployService.ParseDisplayProbeOutput("   \n ");
        Assert.Empty(empty.Outputs);
        Assert.Null(empty.ConfiguredOutput);
        Assert.Null(empty.ConfiguredRotation);
        Assert.False(empty.HasTouchCalibration);
        Assert.Null(empty.ProbedTouchRotation);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, DisplayRotation.Normal)]
    [InlineData(2, DisplayRotation.Right)]
    [InlineData(3, DisplayRotation.Inverted)]
    [InlineData(4, DisplayRotation.Left)]
    public void TouchRotationComboMapping_SupportsAutoAndIndependentAngles(int comboIndex, DisplayRotation? expected)
    {
        Assert.Equal(expected, IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.TouchRotationFromIndex(comboIndex));
    }

    [Fact]
    public void GetTouchRotationComboIndex_AndPreview_UseIndependentTouchAngleWhenDifferentFromDisplay()
    {
        // Matching or null -> Auto (index 0); different -> exact 0/90/180/270 item
        Assert.Equal(0, IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.GetTouchRotationComboIndex(null, DisplayRotation.Right));
        Assert.Equal(0, IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.GetTouchRotationComboIndex(DisplayRotation.Right, DisplayRotation.Right));
        Assert.Equal(1, IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.GetTouchRotationComboIndex(DisplayRotation.Normal, DisplayRotation.Right));
        Assert.Equal(2, IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.GetTouchRotationComboIndex(DisplayRotation.Right, DisplayRotation.Normal));
        Assert.Equal(3, IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.GetTouchRotationComboIndex(DisplayRotation.Inverted, DisplayRotation.Right));
        Assert.Equal(4, IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.GetTouchRotationComboIndex(DisplayRotation.Left, DisplayRotation.Right));

        // Preview uses DisplayRotation when TouchRotation is null (Auto), and TouchRotation when explicitly chosen
        string autoPreview = IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.BuildDisplayConfigPreview(
            "HDMI-1", DisplayRotation.Right, touchRotation: null, persistXorg: true, rotateTouch: true);
        Assert.Contains("Option \"Rotate\" \"right\"", autoPreview);
        Assert.Contains("Option \"TransformationMatrix\" \"0 1 0 -1 0 1 0 0 1\"", autoPreview);

        string independentPreview = IPGS.RemoteControl.CcuUI.Views.KioskDeployWindow.BuildDisplayConfigPreview(
            "HDMI-1", DisplayRotation.Right, touchRotation: DisplayRotation.Left, persistXorg: true, rotateTouch: true);
        Assert.Contains("Option \"Rotate\" \"right\"", independentPreview);
        Assert.Contains("Option \"TransformationMatrix\" \"0 -1 1 1 0 0 0 0 1\"", independentPreview);

        // DisplayConfigOptions defaults TouchRotation to null
        var opts = new DisplayConfigOptions();
        Assert.Null(opts.TouchRotation);
    }

    [Fact]
    public void BuildRuntimeX11RotationCommand_UsesEffectiveTouchRotation_AndGuardsTouchpadAndReset()
    {
        var autoOpts = new DisplayConfigOptions { OutputName = "HDMI-1", Rotation = DisplayRotation.Right };
        Assert.Equal(DisplayRotation.Right, KioskDeployService.ResolveEffectiveTouchRotation(autoOpts));

        var independentOpts = new DisplayConfigOptions
        {
            OutputName = "HDMI-1",
            Rotation = DisplayRotation.Right,
            TouchRotation = DisplayRotation.Left
        };
        DisplayRotation effective = KioskDeployService.ResolveEffectiveTouchRotation(independentOpts);
        Assert.Equal(DisplayRotation.Left, effective);

        string cmd = KioskDeployService.BuildRuntimeX11RotationCommand(
            "HDMI-1", DisplayRotation.Right, effective, applyTouchMatrix: true, isReset: false);
        Assert.Contains("xrandr --output 'HDMI-1' --rotate right", cmd);
        Assert.Contains("'Coordinate Transformation Matrix' 0 -1 1 1 0 0 0 0 1", cmd);
        Assert.Contains("TouchClass", cmd);
        Assert.Contains("libinput Calibration Matrix", cmd);
        Assert.Contains("[Tt][Oo][Uu][Cc][Hh][Pp][Aa][Dd]", cmd);

        // When applyTouchMatrix is false -> identity matrix
        string noTouchCmd = KioskDeployService.BuildRuntimeX11RotationCommand(
            "HDMI-1", DisplayRotation.Right, effective, applyTouchMatrix: false, isReset: false);
        Assert.Contains("'Coordinate Transformation Matrix' 1 0 0 0 1 0 0 0 1", noTouchCmd);

        // Reset with invalid/empty output falls back safely to resetting all connected outputs
        string resetFallback = KioskDeployService.BuildRuntimeX11RotationCommand(
            "bad;input", DisplayRotation.Normal, DisplayRotation.Normal, applyTouchMatrix: true, isReset: true);
        Assert.Contains("for out in $(xrandr --query", resetFallback);
        Assert.Contains("--rotate normal", resetFallback);
        Assert.Contains("'Coordinate Transformation Matrix' 1 0 0 0 1 0 0 0 1", resetFallback);
    }
}
