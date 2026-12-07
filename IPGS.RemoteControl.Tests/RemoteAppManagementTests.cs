using System.ComponentModel;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Sockets;
using IPGS.RemoteControl.CcuClient;
using IPGS.RemoteControl.CcuUI.Views;
using Renci.SshNet.Common;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// Cụm C06 — Quản lý ứng dụng / cài đặt từ xa: kiểm tra thư mục ứng dụng trước khi backup + ghi đè (chống rm -rf nhầm),
/// thư mục mount NFS/CIFS, đóng gói thư mục update.
/// </summary>
[Trait("Cluster", "C06-ProvisioningInstall")]
public class RemoteAppManagementTests
{
    private const string Home = "/home/kztek";

    [Theory]
    [InlineData("~/apps/kiosk", "/home/kztek/apps/kiosk")]
    [InlineData("~/apps/kiosk/", "/home/kztek/apps/kiosk")]
    [InlineData("/opt/kztek", "/opt/kztek")]
    [InlineData("/opt/kztek/parking-app", "/opt/kztek/parking-app")]
    [InlineData("/home/kztek/app", "/home/kztek/app")]
    [InlineData("/data/apps/x", "/data/apps/x")]
    public void ResolveAppDir_AcceptsAppSpecificFolders(string input, string expected)
    {
        Assert.Equal(expected, RemoteAppUpdateService.ResolveAppDir(input, Home));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("~")]
    [InlineData("~/")]
    [InlineData("/opt")]
    [InlineData("/home/kztek")]
    [InlineData("/usr/lib/app")]
    [InlineData("/etc/systemd/system")]
    [InlineData("/var/lib/app")]
    [InlineData("/boot/grub/x")]
    [InlineData("/opt/../etc/x")]
    [InlineData("~/a/../../..")]
    [InlineData("/opt//kztek")]
    [InlineData("/opt/kztek; rm -rf /")]
    [InlineData("/opt/$(reboot)/x")]
    [InlineData("relative/path/x")]
    public void ResolveAppDir_RejectsDangerousOrInvalid(string input)
    {
        Assert.Throws<ArgumentException>(() => RemoteAppUpdateService.ResolveAppDir(input, Home));
    }

    [Theory]
    [InlineData("/mnt/share", "/mnt/share")]
    [InlineData("/mnt/share/", "/mnt/share")]
    [InlineData("/media/usb1", "/media/usb1")]
    [InlineData("/srv/nfs/data", "/srv/nfs/data")]
    [InlineData("/data/kztek", "/data/kztek")]
    public void ValidateMountPoint_AcceptsAllowedRoots(string input, string expected)
    {
        Assert.Equal(expected, RemoteMountService.ValidateMountPoint(input));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/mnt")]
    [InlineData("/mnt/")]
    [InlineData("/etc/x")]
    [InlineData("/usr/share/x")]
    [InlineData("/mnt/../etc")]
    [InlineData("/mnt/my share")]
    [InlineData("/mnt/x;reboot")]
    [InlineData("mnt/x")]
    [InlineData("")]
    public void ValidateMountPoint_RejectsSystemOrInvalid(string input)
    {
        Assert.Throws<ArgumentException>(() => RemoteMountService.ValidateMountPoint(input));
    }

    [Fact]
    public void PackFolder_EmptyOrMissingFolder_Throws()
    {
        Assert.Throws<DirectoryNotFoundException>(() => RemoteAppUpdateService.PackFolder(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())));
        var empty = Directory.CreateTempSubdirectory("ipgs-pack-empty-").FullName;
        try { Assert.Throws<InvalidOperationException>(() => RemoteAppUpdateService.PackFolder(empty)); }
        finally { Directory.Delete(empty, true); }
    }

    [Fact]
    public void PackFolder_KeepsRelativePaths_AndSetsExecutableModes()
    {
        var dir = Directory.CreateTempSubdirectory("ipgs-pack-").FullName;
        string? tarball = null;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "lib"));
            File.WriteAllText(Path.Combine(dir, "App.dll"), "dll");
            File.WriteAllText(Path.Combine(dir, "App"), "elf");
            File.WriteAllText(Path.Combine(dir, "run.sh"), "#!/bin/sh");
            File.WriteAllText(Path.Combine(dir, "lib", "libx.so.1"), "so");

            tarball = RemoteAppUpdateService.PackFolder(dir);

            var modes = new Dictionary<string, UnixFileMode>();
            using (var fs = File.OpenRead(tarball))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            using (var tar = new TarReader(gz))
                while (tar.GetNextEntry() is { } e) modes[e.Name] = e.Mode;

            var exec = (UnixFileMode)Convert.ToInt32("755", 8);
            var plain = (UnixFileMode)Convert.ToInt32("644", 8);
            Assert.Equal(plain, modes["App.dll"]);
            Assert.Equal(exec, modes["App"]);
            Assert.Equal(exec, modes["run.sh"]);
            Assert.Equal(exec, modes["lib/libx.so.1"]);
            Assert.Equal(4, modes.Count);
        }
        finally
        {
            Directory.Delete(dir, true);
            if (tarball is not null) File.Delete(tarball);
        }
    }

    // ── RemoteAppInstallService (Linux root / non-root & ilocker) & RemoteAppInstallWindow ──

    [Fact]
    public void TC_APP_01_LinuxListAppsCommand_IncludesIlockerAlongsideKztekIpgsKiosk()
    {
        string cmd = RemoteAppInstallService.LinuxListAppsCommand;

        Assert.Contains("ilocker", cmd);
        Assert.Contains("kztek", cmd);
        Assert.Contains("ipgs", cmd);
        Assert.Contains("kiosk", cmd);
        Assert.Contains(".desktop", cmd);
        Assert.Contains("sort -u", cmd);
    }

    [Theory]
    [InlineData("/root", "ilocker_1.0_arm64.deb", "/root/ilocker_1.0_arm64.deb")]
    [InlineData("/home/kztek/", "setup.sh", "/home/kztek/setup.sh")]
    [InlineData(null, "ilocker.deb", "/tmp/ilocker.deb")]
    [InlineData("", "ilocker.deb", "/tmp/ilocker.deb")]
    [InlineData("/", "ilocker.deb", "/tmp/ilocker.deb")]
    [InlineData(".", "ilocker.deb", "/tmp/ilocker.deb")]
    [InlineData("relative/path", "ilocker.deb", "/tmp/ilocker.deb")]
    [InlineData("/home/has space", "ilocker.deb", "/tmp/ilocker.deb")]
    [InlineData("/home/../etc", "ilocker.deb", "/tmp/ilocker.deb")]
    [InlineData("/C:/Users/kztek", "ilocker.deb", "/tmp/ilocker.deb")]
    public void TC_APP_02_ResolveLinuxUploadPath_UsesWorkingDirOrFallsBackToTmp(
        string? workingDir, string fileName, string expected)
    {
        Assert.Equal(expected, RemoteAppInstallService.ResolveLinuxUploadPath(workingDir, fileName));
    }

    [Theory]
    [InlineData("a;id.deb")]
    [InlineData("../x.deb")]
    [InlineData("bad space.deb")]
    public void TC_APP_02_ResolveLinuxUploadPath_RejectsDangerousFileNames(string maliciousFileName)
    {
        Assert.Throws<ArgumentException>(() =>
            RemoteAppInstallService.ResolveLinuxUploadPath("/root", maliciousFileName));
    }

    [Fact]
    public void TC_APP_03_BuildLinuxInstallCommand_RootVsNonRoot_NonInteractiveConffileSafe()
    {
        string debRoot = RemoteAppInstallService.BuildLinuxInstallCommand("/root/ilocker.deb", ".deb", isRoot: true);
        Assert.Contains("env DEBIAN_FRONTEND=noninteractive", debRoot);
        Assert.Contains("--force-confdef", debRoot);
        Assert.Contains("--force-confold", debRoot);
        Assert.Contains("dpkg", debRoot);
        Assert.Contains("-i \"/root/ilocker.deb\"", debRoot);
        Assert.DoesNotContain("sudo", debRoot);

        string debUser = RemoteAppInstallService.BuildLinuxInstallCommand("/home/kztek/ilocker.deb", ".deb", isRoot: false);
        Assert.StartsWith("sudo -S -p '' env DEBIAN_FRONTEND=noninteractive dpkg --force-confdef --force-confold -i \"/home/kztek/ilocker.deb\"", debUser);

        foreach (string ext in new[] { ".sh", ".run" })
        {
            string scriptRoot = RemoteAppInstallService.BuildLinuxInstallCommand($"/tmp/setup{ext}", ext, isRoot: true);
            Assert.Contains($"chmod +x \"/tmp/setup{ext}\"", scriptRoot);
            Assert.Contains("env DEBIAN_FRONTEND=noninteractive", scriptRoot);
            Assert.DoesNotContain("sudo", scriptRoot);

            string scriptUser = RemoteAppInstallService.BuildLinuxInstallCommand($"/tmp/setup{ext}", ext, isRoot: false);
            Assert.Contains($"chmod +x \"/tmp/setup{ext}\" && sudo -S -p '' env DEBIAN_FRONTEND=noninteractive \"/tmp/setup{ext}\"", scriptUser);
        }
    }

    [Fact]
    public void TC_APP_04_BuildLinuxCleanupUploadedFileCommand_OnlyDeletesWhenUploaded()
    {
        string? uploadedCmd = RemoteAppInstallService.BuildLinuxCleanupUploadedFileCommand("/root/ilocker.deb", useRemoteFile: false);
        Assert.NotNull(uploadedCmd);
        Assert.Contains("rm -f", uploadedCmd);
        Assert.Contains("'/root/ilocker.deb'", uploadedCmd);

        Assert.Null(RemoteAppInstallService.BuildLinuxCleanupUploadedFileCommand("/opt/installers/ilocker.deb", useRemoteFile: true));
        Assert.Null(RemoteAppInstallService.BuildLinuxCleanupUploadedFileCommand("", useRemoteFile: false));
        Assert.Null(RemoteAppInstallService.BuildLinuxCleanupUploadedFileCommand(null, useRemoteFile: false));
    }

    [Fact]
    public void TC_APP_05_BuildLinuxUninstallCommands_RootVsNonRoot()
    {
        string purgeRoot = RemoteAppInstallService.BuildLinuxUninstallPurgeCommand("ilocker", isRoot: true);
        Assert.Contains("DEBIAN_FRONTEND=noninteractive", purgeRoot);
        Assert.Contains("dpkg -P ilocker", purgeRoot);
        Assert.DoesNotContain("sudo", purgeRoot);

        string purgeUser = RemoteAppInstallService.BuildLinuxUninstallPurgeCommand("ilocker", isRoot: false);
        Assert.Equal("sudo -S -p '' env DEBIAN_FRONTEND=noninteractive dpkg -P ilocker", purgeUser);

        Assert.Equal("find /usr/share/applications", RemoteAppInstallService.BuildPrivilegedShellCommand("find /usr/share/applications", isRoot: true));
        Assert.Equal("sudo -S -p '' find /usr/share/applications", RemoteAppInstallService.BuildPrivilegedShellCommand("find /usr/share/applications", isRoot: false));

        string checkCmd = RemoteAppInstallService.BuildLinuxPackageInstalledCheckCommand("ilocker");
        Assert.Contains("dpkg-query", checkCmd);
        Assert.Contains("ilocker", checkCmd);
        Assert.DoesNotContain("sudo", checkCmd);

        Assert.Equal(string.Empty, RemoteAppInstallService.ResolveEffectiveSudoPassword("secret", "ssh", isRoot: true));
        Assert.Equal("secret", RemoteAppInstallService.ResolveEffectiveSudoPassword("secret", "ssh", isRoot: false));
        Assert.Equal("ssh", RemoteAppInstallService.ResolveEffectiveSudoPassword("", "ssh", isRoot: false));
    }

    [Fact]
    public void TC_APP_06_LinuxLaunchProbeAndServiceRestart_PrioritizesEnabledUnitAndHandlesRoot()
    {
        string probe = RemoteAppInstallService.BuildLinuxLaunchProbeCommand("ilocker");
        Assert.Contains("dpkg -L ilocker", probe);
        Assert.Contains("(etc|lib|usr/lib)/systemd/system/", probe);
        Assert.Contains("systemctl list-unit-files --type=service", probe);
        Assert.Contains("enabled|enabled-runtime", probe);
        Assert.Contains("svc_enabled_active", probe);
        Assert.Contains("svc_enabled", probe);
        Assert.Contains("svc_active", probe);
        Assert.Contains("masked*", probe);
        Assert.Contains("@\\.service", probe);
        Assert.Contains("share/applications/.*\\.desktop", probe);
        Assert.Contains("(/usr/bin|/usr/games|/opt)/", probe);
        Assert.Contains("exit 3", probe);
        Assert.Contains("exit 4", probe);

        var svc = RemoteAppInstallService.ParseLinuxLaunchProbeResult("KIND=service\nTARGET=ilocker-fb.service\n");
        Assert.Equal(new RemoteAppInstallService.LinuxLaunchTarget(RemoteAppInstallService.LinuxLaunchKind.Service, "ilocker-fb.service"), svc);

        var desk = RemoteAppInstallService.ParseLinuxLaunchProbeResult("KIND=desktop\r\nTARGET=/usr/share/applications/kztek.desktop\r\n");
        Assert.Equal(new RemoteAppInstallService.LinuxLaunchTarget(RemoteAppInstallService.LinuxLaunchKind.Desktop, "/usr/share/applications/kztek.desktop"), desk);

        var exec = RemoteAppInstallService.ParseLinuxLaunchProbeResult("KIND=exec\nTARGET=/opt/kztek/app\n");
        Assert.Equal(new RemoteAppInstallService.LinuxLaunchTarget(RemoteAppInstallService.LinuxLaunchKind.Executable, "/opt/kztek/app"), exec);

        Assert.Null(RemoteAppInstallService.ParseLinuxLaunchProbeResult(null));
        Assert.Null(RemoteAppInstallService.ParseLinuxLaunchProbeResult(""));
        Assert.Null(RemoteAppInstallService.ParseLinuxLaunchProbeResult("KIND=service"));
        Assert.Null(RemoteAppInstallService.ParseLinuxLaunchProbeResult("KIND=invalid\nTARGET=x"));

        string restartRoot = RemoteAppInstallService.BuildLinuxServiceRestartCommand("ilocker-fb.service", isRoot: true);
        Assert.Equal("systemctl restart 'ilocker-fb.service'", restartRoot);
        Assert.DoesNotContain("sudo", restartRoot);

        string restartUser = RemoteAppInstallService.BuildLinuxServiceRestartCommand("ilocker-fb.service", isRoot: false);
        Assert.Equal("sudo -S -p '' systemctl restart 'ilocker-fb.service'", restartUser);

        string desktopCmd = RemoteAppInstallService.BuildLinuxDesktopLaunchCommand("/usr/share/applications/kztek.desktop");
        Assert.Contains("/tmp/xauth_*", desktopCmd);
        Assert.Contains("setsid nohup gtk-launch", desktopCmd);
        Assert.DoesNotContain("sudo", desktopCmd);

        string execCmd = RemoteAppInstallService.BuildLinuxExecLaunchCommand("/opt/kztek/app");
        Assert.Contains("/tmp/xauth_*", execCmd);
        Assert.Contains("setsid nohup '/opt/kztek/app'", execCmd);
        Assert.DoesNotContain("sudo", execCmd);

        Assert.Equal("ilocker-fb.service", RemoteAppInstallService.ValidateSystemdUnitName("ilocker-fb.service", "unit"));
        Assert.Throws<ArgumentException>(() => RemoteAppInstallService.ValidateSystemdUnitName("ilocker.service; rm -rf /", "unit"));
        Assert.Throws<ArgumentException>(() => RemoteAppInstallService.ValidateSystemdUnitName("bad@.service", "unit"));
        Assert.Throws<ArgumentException>(() => RemoteAppInstallService.ValidateSystemdUnitName("ilocker", "unit"));
    }

    [Fact]
    public void TC_APP_07_RemoteAppInstallWindow_ResolveSudoPassword_MatchesDeployUninstallAndLaunch()
    {
        Assert.Equal("sshPass123", RemoteAppInstallWindow.ResolveSudoPassword("", "sshPass123"));
        Assert.Equal("sshPass123", RemoteAppInstallWindow.ResolveSudoPassword(null, "sshPass123"));
        Assert.Equal("customSudo", RemoteAppInstallWindow.ResolveSudoPassword("customSudo", "sshPass123"));
        Assert.Equal(string.Empty, RemoteAppInstallWindow.ResolveSudoPassword("", null));

        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "IPGS.RemoteControl.sln")))
            dir = Directory.GetParent(dir)?.FullName;

        Assert.NotNull(dir);
        string windowCs = File.ReadAllText(Path.Combine(dir!, "IPGS.RemoteControl.CcuUI", "Views", "RemoteAppInstallWindow.axaml.cs"));
        int launchIdx = windowCs.IndexOf("private async void OnLaunchClick", StringComparison.Ordinal);
        int deployIdx = windowCs.IndexOf("private async void OnDeployClick", StringComparison.Ordinal);
        Assert.True(launchIdx >= 0 && deployIdx > launchIdx);
        string launchBlock = windowCs[launchIdx..deployIdx];
        Assert.Contains("ResolveSudoPassword(PART_SudoPassword.Text, _sshPassword)", launchBlock);
        Assert.Contains("SudoPassword = sudoPass", launchBlock);
    }

    [Fact]
    public void TC_APP_08_BuildLinuxPmtudMtuClampCommand_ClampsDefaultInterfaceAbove1400To1400()
    {
        string cmd = RemoteAppInstallService.BuildLinuxPmtudMtuClampCommand();

        Assert.Contains("ip -4 route show default", cmd);
        Assert.Contains("/sys/class/net/$iface/mtu", cmd);
        Assert.Contains("-gt 1400", cmd);
        Assert.Contains("ip link set dev \"$iface\" mtu 1400", cmd);
        Assert.Contains("|| true", cmd);
        Assert.DoesNotContain("sudo", cmd);
    }

    [Fact]
    public void TC_APP_09_BuildLinuxPreUninstallStopServicesCommand_StopsPackageSystemdUnitsBeforePurge()
    {
        string cmd = RemoteAppInstallService.BuildLinuxPreUninstallStopServicesCommand("ilocker");

        Assert.Contains("dpkg -L ilocker", cmd);
        Assert.Contains("systemctl list-units --type=service --state=running", cmd);
        Assert.Contains("ilocker.service|ilocker[-_.]*.service", cmd);
        Assert.Contains("@\\.service$", cmd);
        Assert.Contains("systemctl stop \"$u\" 2>/dev/null || true", cmd);
        Assert.Contains("sync 2>/dev/null || true", cmd);

        Assert.Throws<ArgumentException>(() =>
            RemoteAppInstallService.BuildLinuxPreUninstallStopServicesCommand("ilocker; rm -rf /"));
    }

    [Fact]
    public void TC_APP_10_BuildLinuxPostUninstallCleanupCommand_BatchesDesktopAndOptCleanupSafely()
    {
        string ilockerCmd = RemoteAppInstallService.BuildLinuxPostUninstallCleanupCommand("ilocker");
        Assert.Contains("find /usr/share/applications /etc/xdg/autostart ~/.local/share/applications ~/Desktop -iname \"*ilocker*.desktop\" -delete", ilockerCmd);
        Assert.Contains("rm -rf /opt/kztek/ilocker /opt/kztek/ilocker 2>/dev/null || true", ilockerCmd);
        Assert.Contains("rm -rf /opt/ilocker 2>/dev/null || true", ilockerCmd);
        Assert.Contains("update-desktop-database ~/.local/share/applications", ilockerCmd);
        Assert.Contains("update-desktop-database /usr/share/applications", ilockerCmd);

        string kztekCmd = RemoteAppInstallService.BuildLinuxPostUninstallCleanupCommand("kztek-ipgsv4");
        Assert.Contains("-iname \"*kztek-ipgsv4*.desktop\" -delete", kztekCmd);
        Assert.Contains("-iname \"*ipgsv4*.desktop\" -delete", kztekCmd);
        Assert.Contains("rm -rf /opt/kztek/ipgsv4 /opt/kztek/kztek-ipgsv4 2>/dev/null || true", kztekCmd);
        Assert.DoesNotContain("/opt/ilocker", kztekCmd);

        Assert.Throws<ArgumentException>(() =>
            RemoteAppInstallService.BuildLinuxPostUninstallCleanupCommand("bad;rm -rf /"));
    }

    [Fact]
    public void TC_APP_11_IsTransientSshOrNetworkException_MatchesWinsock10054And10060_AndRejectsAuthOrValidationErrors()
    {
        var winsock10054 = new SocketException(10054); // An existing connection was forcibly closed by the remote host.
        var winsock10060 = new SocketException(10060); // A connection attempt failed because the connected party did not properly respond...
        var wrappedIo10054 = new IOException("Unable to write data to the transport connection: An existing connection was forcibly closed by the remote host.", winsock10054);
        var sshConnEx = new SshConnectionException("Client not connected.");
        var sshTimeoutEx = new SshOperationTimeoutException("Session operation has timed out");
        var msgOnly10060 = new Exception("A connection attempt failed because the connected party did not properly respond after a period of time, or established connection failed because connected host has failed to respond.");
        var msgOnly10054 = new Exception("An existing connection was forcibly closed by the remote host.");

        Assert.True(RemoteAppInstallService.IsTransientSshOrNetworkException(winsock10054));
        Assert.True(RemoteAppInstallService.IsTransientSshOrNetworkException(winsock10060));
        Assert.True(RemoteAppInstallService.IsTransientSshOrNetworkException(wrappedIo10054));
        Assert.True(RemoteAppInstallService.IsTransientSshOrNetworkException(sshConnEx));
        Assert.True(RemoteAppInstallService.IsTransientSshOrNetworkException(sshTimeoutEx));
        Assert.True(RemoteAppInstallService.IsTransientSshOrNetworkException(msgOnly10060));
        Assert.True(RemoteAppInstallService.IsTransientSshOrNetworkException(msgOnly10054));

        Assert.False(RemoteAppInstallService.IsTransientSshOrNetworkException(null));
        Assert.False(RemoteAppInstallService.IsTransientSshOrNetworkException(new SftpPermissionDeniedException("Permission denied")));
        Assert.False(RemoteAppInstallService.IsTransientSshOrNetworkException(new SftpPathNotFoundException("No such file")));
        Assert.False(RemoteAppInstallService.IsTransientSshOrNetworkException(new SshAuthenticationException("Permission denied (password).")));
        Assert.False(RemoteAppInstallService.IsTransientSshOrNetworkException(new ArgumentException("Bad package")));
        Assert.False(RemoteAppInstallService.IsTransientSshOrNetworkException(new FileNotFoundException("Missing file")));
        Assert.False(RemoteAppInstallService.IsTransientSshOrNetworkException(new OperationCanceledException()));
    }

    [Fact]
    public void TC_APP_12_ExecuteUploadWithRetry_RetriesOnWinsock10054_AndSucceedsOnSubsequentAttempt()
    {
        var seenBuffers = new List<uint>();
        var retryCallbacks = new List<int>();
        var logs = new List<string>();

        RemoteAppInstallService.ExecuteUploadWithRetry(
            uploadAttempt: (bufferSize, attempt) =>
            {
                seenBuffers.Add(bufferSize);
                if (attempt == 1)
                {
                    throw new SocketException(10054); // An existing connection was forcibly closed by the remote host.
                }
            },
            beforeRetryAction: (nextAttempt, _) => retryCallbacks.Add(nextAttempt),
            log: logs.Add,
            maxAttempts: 3);

        Assert.Equal(new uint[] { SshClientFactory.DefaultSftpBufferSize, SshClientFactory.PmtudSafeSftpBufferSize }, seenBuffers);
        Assert.Equal(new[] { 2 }, retryCallbacks);
        Assert.Contains(logs, l => l.Contains("2/3") && l.Contains("1024 B"));

        // Lỗi không phải mạng (SftpPermissionDeniedException) → thất bại ngay lập tức ở lần 1, không retry thừa
        int nonTransientCalls = 0;
        Assert.Throws<SftpPermissionDeniedException>(() =>
            RemoteAppInstallService.ExecuteUploadWithRetry(
                uploadAttempt: (_, _) =>
                {
                    nonTransientCalls++;
                    throw new SftpPermissionDeniedException("Permission denied");
                },
                beforeRetryAction: null,
                log: null,
                maxAttempts: 3));
        Assert.Equal(1, nonTransientCalls);
    }

    [Fact]
    public void TC_APP_13_ExecuteUninstallWorkflow_WhenPostPurgeCleanupThrowsWinsock10060_StillSucceedsBecausePurgeCompleted()
    {
        var executedCommands = new List<string>();
        var logs = new List<string>();

        bool ok = RemoteAppInstallService.ExecuteLinuxUninstallCore(
            packageName: "ilocker",
            isRoot: true,
            runCommand: (cmdText, silent, isRoot, timeout) =>
            {
                executedCommands.Add(cmdText);
                if (cmdText.Contains("dpkg-query", StringComparison.Ordinal))
                    return 0; // Package đang cài
                if (cmdText.Contains("systemctl stop", StringComparison.Ordinal))
                    return 0; // Pre-stop ilocker-fb.service thành công
                if (cmdText.Contains("dpkg -P ilocker", StringComparison.Ordinal))
                    return 0; // Purge thành công 100%!
                if (cmdText.Contains("find /usr/share/applications", StringComparison.Ordinal))
                {
                    // Mô phỏng đúng lỗi thực tế lúc 11:50:52 -> 11:51:11 trên 192.168.21.33:
                    // sau khi dpkg -P xong, bước dọn shortcut bị timeout Winsock 10060
                    throw new SocketException(10060);
                }
                return 0;
            },
            verifyPurgedAfterDrop: _ => false,
            log: logs.Add);

        Assert.True(ok);
        Assert.Equal(4, executedCommands.Count);
        Assert.Contains("dpkg-query", executedCommands[0]);
        Assert.Contains("systemctl stop", executedCommands[1]);
        Assert.Contains("dpkg -P ilocker", executedCommands[2]);
        Assert.Contains("find /usr/share/applications", executedCommands[3]);
        Assert.Contains(logs, l => l.Contains("Đã gỡ xong package 'ilocker'") && l.Contains("bỏ qua bước dọn shortcut phụ"));
        Assert.Contains(logs, l => l.Contains("=== HOÀN THÀNH GỠ CÀI ĐẶT ==="));
    }

    [Fact]
    public void TC_APP_14_ExecuteUninstallWorkflow_WhenDpkgPurgeDropsConnectionAtEnd_VerifiesPackageRemovedOnReconnect()
    {
        var logs = new List<string>();
        int verifyCalls = 0;

        bool ok = RemoteAppInstallService.ExecuteLinuxUninstallCore(
            packageName: "ilocker",
            isRoot: true,
            runCommand: (cmdText, _, _, _) =>
            {
                if (cmdText.Contains("dpkg-query", StringComparison.Ordinal))
                    return 0;
                if (cmdText.Contains("systemctl stop", StringComparison.Ordinal))
                    return 0;
                if (cmdText.Contains("dpkg -P ilocker", StringComparison.Ordinal))
                    throw new SocketException(10060); // Đứt kết nối ở giây cuối của dpkg -P
                return 0;
            },
            verifyPurgedAfterDrop: pkg =>
            {
                verifyCalls++;
                Assert.Equal("ilocker", pkg);
                return true; // Reconnect kiểm tra thấy package đã được gỡ sạch (not-installed)
            },
            log: logs.Add);

        Assert.True(ok);
        Assert.Equal(1, verifyCalls);
        Assert.Contains(logs, l => l.Contains("đã xác nhận package 'ilocker' được gỡ sạch trên máy đích"));
        Assert.Contains(logs, l => l.Contains("=== HOÀN THÀNH GỠ CÀI ĐẶT ==="));

        // Ngược lại: nếu reconnect kiểm tra mà package VẪN CÒN trên máy đích (verifyPurgedAfterDrop == false) → phải ném lỗi thật
        Assert.Throws<SocketException>(() =>
            RemoteAppInstallService.ExecuteLinuxUninstallCore(
                packageName: "ilocker",
                isRoot: true,
                runCommand: (cmdText, _, _, _) =>
                {
                    if (cmdText.Contains("dpkg-query", StringComparison.Ordinal))
                        return 0;
                    if (cmdText.Contains("dpkg -P ilocker", StringComparison.Ordinal))
                        throw new SocketException(10060);
                    return 0;
                },
                verifyPurgedAfterDrop: _ => false,
                log: null));
    }

    [Fact]
    public void TC_APP_16_ExecuteLinuxUploadWithFallback_UsesScpFirst_AndSkipsSftpWhenScpSucceeds()
    {
        int scpCalls = 0;
        int sftpCalls = 0;
        int retryCallbackCalls = 0;
        string? scpTargetPath = null;

        string result = RemoteAppInstallService.ExecuteLinuxUploadWithFallback(
            resolveRemotePath: () => "/root/ilocker_latest_arm64_1.deb",
            scpUpload: path =>
            {
                scpCalls++;
                scpTargetPath = path;
            },
            sftpUpload: (_, _) => sftpCalls++,
            beforeRetryAction: (_, _) => retryCallbackCalls++);

        Assert.Equal("/root/ilocker_latest_arm64_1.deb", result);
        Assert.Equal("/root/ilocker_latest_arm64_1.deb", scpTargetPath);
        Assert.Equal(1, scpCalls);
        Assert.Equal(0, sftpCalls);
        Assert.Equal(0, retryCallbackCalls);
    }

    [Fact]
    public void TC_APP_17_ExecuteLinuxUploadWithFallback_WhenScpFails_FallsBackToSftpWithMtuReclampAndRetry()
    {
        // Kịch bản A: SCP lỗi (ScpException) → gọi beforeRetryAction(0) re-clamp MTU → SFTP lần 1 (32768u) gặp 10054 → retry SFTP lần 2 (1024u) thành công
        var sftpBuffers = new List<uint>();
        var retrySteps = new List<int>();
        var logs = new List<string>();

        string result = RemoteAppInstallService.ExecuteLinuxUploadWithFallback(
            resolveRemotePath: () => "/root/ilocker_latest_arm64_1.deb",
            scpUpload: _ => throw new ScpException("scp: /root/ilocker_latest_arm64_1.deb: No space left or stream dropped"),
            sftpUpload: (path, bufferSize) =>
            {
                Assert.Equal("/root/ilocker_latest_arm64_1.deb", path);
                sftpBuffers.Add(bufferSize);
                if (sftpBuffers.Count == 1)
                    throw new SocketException(10054);
            },
            beforeRetryAction: (step, _) => retrySteps.Add(step),
            log: logs.Add);

        Assert.Equal("/root/ilocker_latest_arm64_1.deb", result);
        Assert.Equal(new uint[] { SshClientFactory.DefaultSftpBufferSize, SshClientFactory.PmtudSafeSftpBufferSize }, sftpBuffers);
        Assert.Equal(new uint[] { 32768u, 1024u }, sftpBuffers);
        Assert.Equal(new[] { 0, 2 }, retrySteps);
        Assert.Contains(logs, l => l.Contains("chuyển sang kênh dự phòng SFTP"));

        // Kịch bản B: Lỗi xác thực (SshAuthenticationException) hoặc hủy (OperationCanceledException) → ném thẳng, KHÔNG fallback SFTP
        int sftpAuthFallbackCalls = 0;
        int retryAuthCalls = 0;
        Assert.Throws<SshAuthenticationException>(() =>
            RemoteAppInstallService.ExecuteLinuxUploadWithFallback(
                resolveRemotePath: () => "/root/ilocker_latest_arm64_1.deb",
                scpUpload: _ => throw new SshAuthenticationException("Permission denied"),
                sftpUpload: (_, _) => sftpAuthFallbackCalls++,
                beforeRetryAction: (_, _) => retryAuthCalls++));
        Assert.Equal(0, sftpAuthFallbackCalls);
        Assert.Equal(0, retryAuthCalls);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        int sftpCancelFallbackCalls = 0;
        Assert.Throws<OperationCanceledException>(() =>
            RemoteAppInstallService.ExecuteLinuxUploadWithFallback(
                resolveRemotePath: () => "/root/ilocker_latest_arm64_1.deb",
                scpUpload: _ => throw new OperationCanceledException(),
                sftpUpload: (_, _) => sftpCancelFallbackCalls++,
                cancellationToken: cts.Token));
        Assert.Equal(0, sftpCancelFallbackCalls);
    }
}

/// <summary>
/// Cụm C08 — Quản lý danh sách máy: trạng thái kết nối của 1 máy đích (ComputerProfile) hiển thị trên thẻ máy.
/// </summary>
[Trait("Cluster", "C08-DeviceMgmt")]
public class ComputerProfileTests
{
    [Fact]
    public void DisplayName_FallsBackToHostPort_WhenNameEmpty()
    {
        Assert.Equal("10.0.0.5:17600", new ComputerProfile { Host = "10.0.0.5" }.DisplayName);
        Assert.Equal("Quầy 1", new ComputerProfile { Name = "Quầy 1", Host = "10.0.0.5" }.DisplayName);
    }

    [Fact]
    public void MarkChecking_ResetsReachability_AndRaisesTooltipChanges()
    {
        var p = new ComputerProfile { Host = "h" };
        p.ApplyStatusResult(new ComputerStatusProbeResult(true, true));
        var changed = new List<string?>();
        p.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        p.MarkChecking();

        Assert.Equal(ComputerConnectivityStatus.Checking, p.Status);
        Assert.Null(p.SshReachable);
        Assert.Null(p.AgentReachable);
        Assert.Contains("🔄", p.SshStatusTooltip);
        Assert.Contains(nameof(ComputerProfile.StatusTooltip), changed);
        Assert.Contains(nameof(ComputerProfile.SshStatusTooltip), changed);
        Assert.Contains(nameof(ComputerProfile.AgentStatusTooltip), changed);
    }

    [Theory]
    [InlineData(true, true, ComputerConnectivityStatus.Online)]
    [InlineData(true, false, ComputerConnectivityStatus.Offline)]
    [InlineData(false, true, ComputerConnectivityStatus.Offline)]
    [InlineData(false, false, ComputerConnectivityStatus.Offline)]
    public void ApplyStatusResult_SetsStatusAndPerPortTooltips(bool ssh, bool agent, ComputerConnectivityStatus expected)
    {
        var p = new ComputerProfile { Host = "h", SshPort = 2222, Port = 17601 };
        p.ApplyStatusResult(new ComputerStatusProbeResult(ssh, agent));

        Assert.Equal(expected, p.Status);
        Assert.Equal(ssh, p.SshReachable);
        Assert.Equal(agent, p.AgentReachable);
        Assert.Contains("2222", p.SshStatusTooltip);
        Assert.Contains("17601", p.AgentStatusTooltip);
        Assert.StartsWith(ssh ? "🟢" : "🔴", p.SshStatusTooltip);
        Assert.StartsWith(agent ? "🟢" : "🔴", p.AgentStatusTooltip);
    }

    [Fact]
    public void NewProfile_IsUnknown_WithNeutralTooltips()
    {
        var p = new ComputerProfile();
        Assert.Equal(ComputerConnectivityStatus.Unknown, p.Status);
        Assert.StartsWith("⚪", p.SshStatusTooltip);
        Assert.StartsWith("⚪", p.AgentStatusTooltip);
    }
}
