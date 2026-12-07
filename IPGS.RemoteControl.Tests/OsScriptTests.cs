using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Input;
using IPGS.RemoteControl.CcuClient;
using IPGS.RemoteControl.CcuUI;
using Xunit;

namespace IPGS.RemoteControl.Tests;

internal static class Scripts
{
    public static string Root => Path.Combine(Wait.RepoRoot(), "scripts");
    public static string Bundled => Path.Combine(Wait.RepoRoot(), "IPGS.RemoteControl.CcuUI", "Resources", "scripts");
    /// <summary>
    /// Đọc script và BỎ các dòng comment (# …, khối &lt;# … #&gt; của PowerShell) — kiểm nội dung trên code thật, tránh test
    /// "đạt giả" vì chuỗi cần tìm chỉ nằm trong chú thích.
    /// </summary>
    public static string Read(string rel)
    {
        var text = File.ReadAllText(Path.Combine(Root, rel)).Replace("\r\n", "\n");
        if (rel.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
            text = Regex.Replace(text, @"<#[\s\S]*?#>", "");
        return string.Join("\n", text.Split('\n').Where(l => !l.TrimStart().StartsWith('#')));
    }

    /// <summary>Gộp nhiều dấu cách/tab liên tiếp thành 1 — test không vỡ khi script chỉ được căn lề lại.</summary>
    public static string Norm(string s) => Regex.Replace(s, @"[ \t]+", " ");

    /// <summary>Số tham số vị trí lớn nhất script đọc dạng <c>VAR="${N:-...}"</c>.</summary>
    public static int MaxPositionalParam(string rel) =>
        Regex.Matches(Read(rel), @"^\s*[A-Z_]+=""?\$\{(\d+)", RegexOptions.Multiline).Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max();
}

/// <summary>
/// Cụm C10 — Windows: script cài WinAgent (install-win-agent.ps1) — cài đúng "một lần, sau đó remote từ CCU":
/// token ngẫu nhiên, mở firewall, scheduled task quyền cao, autologon chỉ khi được yêu cầu, gỡ sạch.
/// </summary>
[Trait("Cluster", "C10-Windows")]
public class WindowsInstallScriptTests
{
    private static readonly string Ps1 = Scripts.Norm(Scripts.Read("windows-agent/install-win-agent.ps1"));

    [Fact]
    public void Token_IsGeneratedRandomly_WhenEmptyOrPlaceholder()
    {
        Assert.Contains("$rc.Token -like 'REPLACE_WITH*'", Ps1);
        Assert.Contains("RandomNumberGenerator", Ps1);
        Assert.Matches(@"New-Object byte\[\] (1[6-9]|[2-9]\d)", Ps1); // ≥ 16 byte = ≥ 32 ký tự hex
    }

    [Fact]
    public void Firewall_OpensAgentPort_AndPing()
    {
        Assert.Matches(@"New-NetFirewallRule[^\n]*-Protocol TCP -LocalPort \$Port", Ps1);
        Assert.Matches(@"New-NetFirewallRule[^\n]*-Protocol ICMPv4", Ps1);
    }

    /// <summary>
    /// Từ G043 agent chạy dạng Windows Service (LocalSystem, vào được UAC/Lock Screen) thay cho Scheduled Task lúc đăng nhập.
    /// Thay test cũ ScheduledTask_StartsAtLogon_WithHighestPrivileges_AndAllUsersUsesBuiltinUsersGroup.
    /// </summary>
    [Fact]
    public void WindowsService_AutoStart_RestartsOnFailure_AndReplacesOldScheduledTask()
    {
        Assert.Contains("New-Service -Name $TaskName", Ps1);
        Assert.Contains("-StartupType Automatic", Ps1);
        Assert.Contains("--service", Ps1);                                         // exe chạy chế độ service (broker spawn worker vào phiên console)
        Assert.Contains("sc.exe failure $TaskName", Ps1);                         // tự khởi động lại khi agent chết
        Assert.Contains("Start-Service -Name $TaskName", Ps1);
        Assert.DoesNotContain("New-ScheduledTaskTrigger", Ps1);                   // không còn đăng ký Scheduled Task
        var unregister = Ps1.IndexOf("Unregister-ScheduledTask -TaskName $TaskName", StringComparison.Ordinal);
        var newService = Ps1.IndexOf("New-Service -Name $TaskName", StringComparison.Ordinal);
        Assert.True(unregister >= 0 && unregister < newService, "phải gỡ Scheduled Task cũ trước khi tạo service (nâng cấp từ bản cũ)");
    }

    [Fact]
    public void AutoLogon_IsWrittenOnlyWhenAutoLogonUserGiven()
    {
        var guard = Ps1.IndexOf("if (-not [string]::IsNullOrWhiteSpace($AutoLogonUser))", StringComparison.Ordinal);
        var write = Ps1.IndexOf("-Name 'AutoAdminLogon'", StringComparison.Ordinal);
        Assert.True(guard >= 0 && write > guard, "AutoAdminLogon phải nằm trong nhánh kiểm tra -AutoLogonUser");
        Assert.Contains("$AutoLogonUser = ''", Ps1); // mặc định không bật
    }

    [Fact]
    public void Uninstall_RemovesTaskFirewallAndFiles()
    {
        var start = Ps1.IndexOf("if ($Uninstall) {", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var block = Ps1[start..Ps1.IndexOf("return", start, StringComparison.Ordinal)];
        Assert.Contains("Unregister-ScheduledTask", block);
        Assert.Contains("Remove-NetFirewallRule", block);
        Assert.Contains("Remove-Item $InstallDir", block);
    }

    [Fact]
    public void Reinstall_PreservesExistingConfigAndMigratesTlsCertToDataDir()
    {
        Assert.Contains("$keepCfg = Test-Path (Join-Path $InstallDir 'appsettings.json')", Ps1);
        Assert.Contains("$keepCert = Test-Path $existingCertPath", Ps1);
        Assert.Contains("Join-Path $env:ProgramData 'KztekWinAgent'", Ps1);
        Assert.Contains("icacls.exe $DataDir /grant '*S-1-5-32-545:(OI)(CI)M'", Ps1);
        Assert.Contains("Copy-Item $existingCertPath $dataCertPath -Force", Ps1);
        Assert.Contains("[Math]::Min(5, $MaxConcurrentClients)", Ps1);
    }

    [Fact]
    public void GoldenImageAndUsbScripts_ExistWithExpectedEncoding()
    {
        var winDir = Path.Combine(Scripts.Root, "windows-agent");
        foreach (var bat in new[] { "prepare-usb.bat", "capture-golden-image.bat", Path.Combine("win-setup", "build-win-setup.bat"), Path.Combine("win-setup", "run.bat") })
        {
            var path = Path.Combine(winDir, bat);
            Assert.True(File.Exists(path), $"Thiếu script {bat}");
            Assert.True(File.ReadAllBytes(path).All(b => b < 0x80), $"{bat} chứa ký tự ngoài ASCII");
        }

        foreach (var ps1 in new[] { "build-golden-iso.ps1", "prepare-golden-image.ps1", Path.Combine("win-setup", "setup-windows.ps1") })
        {
            var path = Path.Combine(winDir, ps1);
            Assert.True(File.Exists(path), $"Thiếu script {ps1}");
            var bytes = File.ReadAllBytes(path);
            var hasNonAscii = bytes.Any(b => b >= 0x80);
            var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            Assert.True(!hasNonAscii || hasBom, $"{ps1} có tiếng Việt nhưng thiếu UTF-8 BOM");
        }
    }
}

/// <summary>Cụm C11 — Ubuntu (GNOME/GDM): agent bắt buộc phiên X11 nên phải tắt Wayland; kiosk GNOME nhận đúng tham số.</summary>
[Trait("Cluster", "C11-Ubuntu")]
public class UbuntuTargetTests
{
    [Fact]
    public void CcuInstaller_UbuntuGnome_AlwaysForcesXorg_EvenWithoutVirtualOrExternalDisplay()
    {
        var headless = new VirtualDisplayAnalysis(false, "headless", [], [], null, []);
        var script = LinuxVirtualDisplayCleaner.BuildPersistentDisableSudoScript(headless, KioskTargetOs.UbuntuGnome);
        Assert.NotNull(script);
        Assert.Contains("WaylandEnable=false", script);
        Assert.Contains("/etc/gdm3/custom.conf", script);
    }

    /// <summary>
    /// DEFECT D-UBU-01: bộ cài tay cho Ubuntu (scripts/setup-zcu-agent.sh) KHÔNG tắt Wayland, trong khi Ubuntu 22.04 mặc định
    /// đăng nhập Wayland và agent từ chối chạy — thông báo lỗi của agent (Program.cs) còn ghi "script setup-zcu-agent.sh tự làm
    /// việc này". Kỳ vọng: script đặt WaylandEnable=false trong /etc/gdm3/custom.conf.
    /// </summary>
    [Fact]
    [Trait("Status", "KnownDefect")]
    public void ManualSetupScript_Ubuntu_DisablesWaylandInGdm()
    {
        var sh = Scripts.Read("setup-zcu-agent.sh");
        Assert.Contains("WaylandEnable=false", sh);
        Assert.Contains("/etc/gdm3/custom.conf", sh);
    }

    [Fact]
    public void ManualSetupScript_Ubuntu_InstallsUserServiceThatStartsAtBoot()
    {
        var sh = Scripts.Read("setup-zcu-agent.sh");
        Assert.Contains("systemctl --user enable ipgs-remote-agent.service", sh);
        Assert.Contains("loginctl enable-linger", sh);
        Assert.Contains("Environment=DISPLAY=:0", sh);
        Assert.Contains("ufw allow", sh);
        Assert.Contains("ALLOWED_IPS=\"${3:-192.168.0.0/16,10.0.0.0/8,172.16.0.0/12}\"", sh);
    }

    [Fact]
    public void KioskArgs_Ubuntu_MatchScriptParameterCount()
    {
        var o = new KioskDeployOptions { IsLubuntu = false };
        Assert.Equal(Scripts.MaxPositionalParam("linux-kiosk/1-install-software.sh"),
            KioskDeployService.BuildInstallSoftwareArgs(o).Split(' ').Length);
        Assert.Equal(Scripts.MaxPositionalParam("linux-kiosk/2-configure-system.sh"),
            2 + KioskDeployService.BuildConfigureSystemArgs(o).Split(' ').Length); // $1 user, $2 app_exec
    }

    [Fact]
    public void KioskArgs_Ubuntu_PositionsMatchMeaning()
    {
        // Chỉ bật đúng 1 cờ → phải rơi đúng vị trí tham số của script GNOME.
        var o = new KioskDeployOptions
        {
            IsLubuntu = false, DisableHotCorner = false, DisableUbuntuDock = false, DisableDesktopIcons = false, BlockSleep = false,
            SkipInitialSetup = false, EnableAutologin = true, DisableSoftwareUpdate = false, EnableAutostart = false,
            LockSingleWorkspace = false, LockdownShell = false, EnableWatchdog = false, EnableFirewall = false,
        };
        var args = KioskDeployService.BuildConfigureSystemArgs(o).Split(' ');
        Assert.Equal("1", args[8 - 3]); // ENABLE_AUTOLOGIN="${8:-1}"
        Assert.Equal(1, args.Count(a => a == "1"));
    }

    [Fact]
    public void GnomeKioskScripts_UseGnomeMechanisms()
    {
        var all = Scripts.Read("linux-kiosk/1-install-software.sh") + Scripts.Read("linux-kiosk/2-configure-system.sh");
        Assert.Contains("gsettings", all);
        Assert.Contains("dconf", all);
        Assert.Contains("gdm3", all);
    }

    [Fact]
    public void UbuntuKioskScripts_ConfigureWatchdogAutostartAndLockdown()
    {
        var cfg = Scripts.Read("linux-kiosk/2-configure-system.sh");
        Assert.Contains("Restart=always", cfg);
        Assert.Contains("RestartSec=10", cfg);
        Assert.Contains("StartLimitIntervalSec=0", cfg);
        Assert.Contains("$DCONF_LOCAL_D/locks", cfg);
        Assert.Contains(".config/autostart", cfg);
    }
}

/// <summary>Cụm C12 — Lubuntu (LXQt/Openbox/SDDM): bộ script riêng, không dùng cơ chế GNOME; tham số khớp CCU.</summary>
[Trait("Cluster", "C12-Lubuntu")]
public class LubuntuTargetTests
{
    [Fact]
    public void KioskArgs_Lubuntu_MatchScriptParameterCount()
    {
        var o = new KioskDeployOptions { IsLubuntu = true };
        Assert.Equal(Scripts.MaxPositionalParam("lubuntu-kiosk/1-install-software.sh"),
            KioskDeployService.BuildInstallSoftwareArgs(o).Split(' ').Length);
        Assert.Equal(Scripts.MaxPositionalParam("lubuntu-kiosk/2-configure-system.sh"),
            2 + KioskDeployService.BuildConfigureSystemArgs(o).Split(' ').Length);
    }

    [Fact]
    public void KioskArgs_Lubuntu_PositionsMatchMeaning()
    {
        var o = new KioskDeployOptions
        {
            IsLubuntu = true, BlockSleep = false, EnableAutologin = false, DisableSoftwareUpdate = false, EnableAutostart = false,
            LockSingleWorkspace = false, LockdownShell = false, EnableWatchdog = true, EnableFirewall = false,
        };
        var args = KioskDeployService.BuildConfigureSystemArgs(o).Split(' ');
        Assert.Equal("1", args[9 - 3]); // ENABLE_WATCHDOG="${9:-1}"
        Assert.Equal(1, args.Count(a => a == "1"));
    }

    [Fact]
    public void LubuntuKioskScripts_UseSddmAndOpenbox_NotGnome()
    {
        var cfg = Scripts.Read("lubuntu-kiosk/2-configure-system.sh");
        Assert.Contains("/etc/sddm.conf.d", cfg);
        Assert.Contains("Session=lxqt.desktop", cfg);
        Assert.Contains("openbox", cfg);
        Assert.Contains("lxqt-globalkeyshortcuts", cfg);

        var code = string.Join("\n", Directory.GetFiles(Path.Combine(Scripts.Root, "lubuntu-kiosk"), "*.sh")
            .SelectMany(File.ReadAllLines).Select(l => l.Trim()).Where(l => !l.StartsWith('#')));
        Assert.DoesNotMatch(@"(^|\s)gsettings set org\.gnome", code);
        Assert.DoesNotContain("gnome-extensions", code);
    }

    [Fact]
    public void ManualSetupScript_Lubuntu_InstallsUserService_AndDisablesBlankingWithoutGnome()
    {
        var sh = Scripts.Read("lubuntu-kiosk/setup-zcu-agent.sh");
        Assert.Contains("systemctl --user enable ipgs-remote-agent.service", sh);
        Assert.Contains("loginctl enable-linger", sh);
        Assert.Contains("PORT=\"${1:-17600}\"", sh);
        Assert.Contains("ExecStart=$INSTALL_DIR/IPGS.RemoteControl.ZcuAgent", sh);
        Assert.Contains("xset s off", sh);
        Assert.DoesNotContain("gsettings set", sh);
    }

    [Fact]
    public void LubuntuKioskScripts_ConfigureWatchdogAutostartAndLockdown()
    {
        var cfg = Scripts.Read("lubuntu-kiosk/2-configure-system.sh");
        Assert.Contains("Restart=always", cfg);
        Assert.Contains("RestartSec=10", cfg);
        Assert.Contains("StartLimitIntervalSec=0", cfg);
        Assert.Contains("lxqt/globalkeyshortcuts.conf", cfg);
        Assert.Contains("rc.xml", cfg);
        Assert.Contains(".config/autostart", cfg);
    }

    [Fact]
    public void LubuntuKioskScripts_ApplyPanelAndDesktopIconsImmediately_WithUserSessionAndSystemdScope()
    {
        var inst = Scripts.Read("lubuntu-kiosk/1-install-software.sh");
        Assert.Contains("systemd-run --user --scope", inst);
        Assert.Contains("lxqt-panel", inst);
        Assert.Contains("pcmanfm-qt --desktop --profile=lxqt", inst);
        Assert.Contains("pgrep -u \"$_uid\" -x lxqt-session", inst);
        Assert.DoesNotContain("pgrep -x Xorg", inst);
        Assert.Contains("/proc/$p/cmdline", inst);
        Assert.Contains("XDG_CONFIG_DIRS", inst);
        Assert.Contains("XDG_MENU_PREFIX", inst);
    }

    [Fact]
    public void LubuntuKioskScripts_ReloadsOpenboxAndGlobalKeysDaemonSafely_Without15CharCommBug()
    {
        var cfg = Scripts.Read("lubuntu-kiosk/2-configure-system.sh");
        Assert.Contains("openbox --reconfigure", cfg);
        Assert.Contains("^lxqt-globalkeys", cfg);
        Assert.Contains("/proc/$p/cmdline", cfg);
        Assert.Contains("lxqt-globalkeysd", cfg);
        Assert.Contains("systemd-run --user --scope", cfg);
        Assert.Contains("XDG_CONFIG_DIRS", cfg);
        Assert.Contains("XDG_MENU_PREFIX", cfg);
        // Linux /proc/<pid>/comm cắt 15 ký tự ("lxqt-globalkeys"), nên -x lxqt-globalkeysd luôn trượt.
        Assert.DoesNotContain("-x lxqt-globalkeysd", cfg);
        Assert.DoesNotContain("lxqt-globalkeyshortcutsd", cfg);
    }

    [Fact]
    public void LubuntuKioskScripts_SupportSkipEnvVars_AndVerifyLxqtPanelWithLfOnly()
    {
        var inst = Scripts.Read("lubuntu-kiosk/1-install-software.sh");
        Assert.Contains("SKIP_PANEL", inst);
        Assert.Contains("SKIP_DESKTOP_ICONS", inst);
        Assert.Contains("SKIP_UNCLUTTER", inst);
        Assert.Contains("pgrep -u \"$_uid\" -x lxqt-panel", inst);

        var cfg = Scripts.Read("lubuntu-kiosk/2-configure-system.sh");
        Assert.Contains("SKIP_SLEEP", cfg);
        Assert.Contains("SKIP_LOCK_DESKTOP", cfg);
        Assert.Contains("SKIP_AUTOLOGIN", cfg);
        Assert.Contains("SKIP_LOCKDOWN", cfg);
        Assert.Contains("SKIP_FIREWALL", cfg);
        Assert.Contains("chattr +i \"$OB_RC\"", cfg);

        foreach (string name in new[] { "1-install-software.sh", "2-configure-system.sh" })
        {
            foreach (string root in new[] { Scripts.Root, Scripts.Bundled })
            {
                byte[] bytes = File.ReadAllBytes(Path.Combine(root, "lubuntu-kiosk", name));
                Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, $"{name} có BOM");
                Assert.False(bytes.Contains((byte)'\r'), $"{name} chứa CRLF");
            }
        }
    }
}

/// <summary>
/// Cụm C11/C12 — Phím gửi tới máy đích Linux (XTest): keysym CCU tạo ra phải là keysym X11 hợp lệ, kể cả khi giữ Ctrl
/// và với chữ tiếng Việt. (Việc X server có phím tương ứng hay không chỉ kiểm được trên máy thật — xem E2E.)
/// </summary>
[Trait("Cluster", "C11-Ubuntu")]
public class LinuxKeysymTests
{
    private static bool IsValidX11Keysym(uint k) =>
        k is >= 0x20 and <= 0x7E or >= 0xA0 and <= 0xFF or >= 0xFF00 and <= 0xFFFF or >= 0x01000100 and <= 0x0110FFFF;

    [Fact]
    public void EveryKeyCcuSends_IsAValidX11Keysym()
    {
        foreach (var key in Enum.GetValues<Key>().Distinct())
            if (KeyboardMapper.Resolve(key, null) is { } ks)
                Assert.True(IsValidX11Keysym(ks), $"{key} → 0x{ks:X} không phải keysym X11 hợp lệ");
    }

    [Theory]
    [InlineData(Key.C, "\u0003", 'c')]
    [InlineData(Key.V, "\u0016", 'v')]
    [InlineData(Key.Z, "\u001A", 'z')]
    public void CtrlShortcuts_SendLetterKeysym_NotControlCode(Key key, string controlCharFromWindows, char expected)
    {
        Assert.Equal((uint)expected, KeyboardMapper.Resolve(key, controlCharFromWindows, KeyModifiers.Control));
    }

    [Theory]
    [InlineData("ế", 0x01001EBFu)]
    [InlineData("ư", 0x010001B0u)]
    [InlineData("đ", 0x01000111u)]
    [InlineData("é", 0x000000E9u)]
    public void VietnameseCharacters_UseXkbUnicodeKeysyms(string ch, uint expected)
    {
        Assert.Equal(expected, KeyboardMapper.Resolve(Key.None, ch));
    }
}

/// <summary>
/// Cụm C10/C11/C12 — Đóng gói script đi kèm CCU: bản trong Resources (được publish) phải giống bản nguồn; định dạng file
/// đúng cho HĐH chạy nó (bash cần LF, PowerShell 5.1 cần BOM khi có tiếng Việt, cmd.exe cần ASCII).
/// </summary>
[Trait("Cluster", "C12-Lubuntu")]
public class ScriptPackagingTests
{
    public static IEnumerable<object[]> BundledShellScripts() =>
        Directory.GetFiles(Scripts.Bundled, "*.sh", SearchOption.AllDirectories)
            .Select(f => new object[] { Path.GetRelativePath(Scripts.Bundled, f).Replace('\\', '/') });

    [Fact]
    public void BundledScripts_AreIdenticalToSourceScripts()
    {
        var diffs = new List<string>();
        foreach (var f in Directory.GetFiles(Scripts.Bundled, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(Scripts.Bundled, f);
            var src = Path.Combine(Scripts.Root, rel);
            if (!File.Exists(src)) { diffs.Add("thiếu bản nguồn: " + rel); continue; }
            if (!File.ReadAllBytes(f).AsSpan().SequenceEqual(File.ReadAllBytes(src))) diffs.Add("khác nội dung: " + rel);
        }
        Assert.True(diffs.Count == 0, string.Join("\n", diffs));
    }

    /// <summary>
    /// DEFECT D-LNX-01: nhiều file .sh trong gói CCU có xuống dòng CRLF (.gitattributes chỉ ép LF cho scripts/linux-kiosk).
    /// Kiosk upload qua CCU thì đã tự đổi CRLF→LF, nhưng các script dùng tay (setup-zcu-agent.sh cho Ubuntu/Lubuntu,
    /// lubuntu-kiosk/*.sh chạy tay, build-deb.sh) mang sang máy Linux sẽ lỗi "$'\r': command not found".
    /// </summary>
    [Theory]
    [Trait("Status", "KnownDefect")]
    [MemberData(nameof(BundledShellScripts))]
    public void ShellScript_UsesLfLineEndings_AndNoBom(string rel)
    {
        var bytes = File.ReadAllBytes(Path.Combine(Scripts.Bundled, rel));
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "có BOM UTF-8");
        Assert.False(bytes.Contains((byte)'\r'), "có ký tự CR (CRLF)");
        Assert.StartsWith("#!", Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 2)));
    }

    [Fact]
    public void PowerShellScriptsWithVietnamese_HaveUtf8Bom_ForWindowsPowerShell51()
    {
        // Quét cả scripts\ nguồn: gói CCU chỉ còn install-win-agent.ps1 trong windows-agent, các script USB/KztekWinSetup lấy từ nguồn.
        foreach (var f in new[] { Scripts.Root, Scripts.Bundled }.SelectMany(d => Directory.GetFiles(d, "*.ps1", SearchOption.AllDirectories)))
        {
            var b = File.ReadAllBytes(f);
            var hasNonAscii = b.Any(x => x >= 0x80);
            var hasBom = b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF;
            Assert.True(!hasNonAscii || hasBom, $"{Path.GetFileName(f)} có tiếng Việt nhưng thiếu BOM — PowerShell 5.1 đọc sai");
        }
    }

    [Fact]
    public void BatchFiles_AreAsciiOnly()
    {
        foreach (var f in new[] { Scripts.Root, Scripts.Bundled }.SelectMany(d => Directory.GetFiles(d, "*.*", SearchOption.AllDirectories))
                     .Where(f => f.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)))
            Assert.True(File.ReadAllBytes(f).All(x => x < 0x80), $"{Path.GetFileName(f)} chứa ký tự ngoài ASCII — cmd.exe hiển thị/chạy sai");
    }
}
