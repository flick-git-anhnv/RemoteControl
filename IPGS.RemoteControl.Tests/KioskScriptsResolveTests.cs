using System;
using System.IO;
using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// Vùng: chọn bộ script kiosk khi deploy (tab "Config máy tính" + "Config phần mềm").
/// Lỗi gốc: máy bàn giao có thư mục scripts/ cũ ở thư mục cha của tool → tool lấy nhầm bộ script cũ
/// (gọi sudo trực tiếp) → "sudo: a terminal is required to read the password".
/// </summary>
[Trait("Cluster", "C07-Kiosk")]
public class KioskScriptsResolveTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kz-kiosk-resolve-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* dọn dẹp best-effort */ }
    }

    private string MakeScripts(string dir)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "1-install-software.sh"), "#!/bin/bash\n");
        File.WriteAllText(Path.Combine(dir, "2-configure-system.sh"), "#!/bin/bash\n");
        return dir;
    }

    [Theory]
    [InlineData("linux-kiosk")]
    [InlineData("lubuntu-kiosk")]
    public void StaleScriptsFolderInParent_IsIgnored_BundledScriptsWin(string sub)
    {
        // Máy bàn giao: Desktop\scripts\<sub> (bộ cũ) + Desktop\SetupTool\net8.0\Resources\scripts\<sub> (bộ đi kèm tool)
        MakeScripts(Path.Combine(_root, "Desktop", "scripts", sub));
        string exeDir = Path.Combine(_root, "Desktop", "SetupTool", "net8.0");
        string bundled = MakeScripts(Path.Combine(exeDir, "Resources", "scripts", sub));

        Assert.Equal(bundled, KioskDeployService.ResolveKioskScriptsDir(sub, exeDir, exeDir));
    }

    [Fact]
    public void StaleScriptsFolderInCurrentDirectory_IsIgnored_BundledScriptsWin()
    {
        // Mở tool bằng shortcut có "Start in" trỏ vào thư mục chứa bộ script cũ.
        string startIn = Path.Combine(_root, "Old");
        MakeScripts(Path.Combine(startIn, "scripts", "linux-kiosk"));
        string exeDir = Path.Combine(_root, "Tool");
        string bundled = MakeScripts(Path.Combine(exeDir, "Resources", "scripts", "linux-kiosk"));

        Assert.Equal(bundled, KioskDeployService.ResolveKioskScriptsDir("linux-kiosk", exeDir, startIn));
    }

    [Fact]
    public void NoBundledScripts_StaleFolderWithoutSolution_IsNotUsed()
    {
        MakeScripts(Path.Combine(_root, "Desktop", "scripts", "linux-kiosk"));
        string exeDir = Path.Combine(_root, "Desktop", "SetupTool", "net8.0");
        Directory.CreateDirectory(exeDir);

        Assert.Null(KioskDeployService.ResolveKioskScriptsDir("linux-kiosk", exeDir, exeDir));
    }

    [Fact]
    public void NoBundledScripts_RunningInsideSourceRepo_UsesRepoScripts()
    {
        string repo = Path.Combine(_root, "RemoteControl");
        Directory.CreateDirectory(repo);
        File.WriteAllText(Path.Combine(repo, "IPGS.RemoteControl.sln"), "");
        string repoScripts = MakeScripts(Path.Combine(repo, "scripts", "linux-kiosk"));
        string exeDir = Path.Combine(repo, "IPGS.RemoteControl.CcuUI", "bin", "Debug", "net8.0");
        Directory.CreateDirectory(exeDir);

        Assert.Equal(repoScripts, KioskDeployService.ResolveKioskScriptsDir("linux-kiosk", exeDir, exeDir));
    }

    [Fact]
    public void IncompleteBundledFolder_IsSkipped()
    {
        string exeDir = Path.Combine(_root, "Tool");
        string half = Path.Combine(exeDir, "Resources", "scripts", "linux-kiosk");
        Directory.CreateDirectory(half);
        File.WriteAllText(Path.Combine(half, "1-install-software.sh"), "#!/bin/bash\n"); // thiếu 2-configure-system.sh

        Assert.Null(KioskDeployService.ResolveKioskScriptsDir("linux-kiosk", exeDir, exeDir));
    }

    [Theory]
    [InlineData("linux-kiosk")]
    [InlineData("lubuntu-kiosk")]
    public void BundledScripts_UseSudoHelper_NeverBareSudo(string sub)
    {
        // Bộ script đi kèm tool phải truyền mật khẩu qua KIOSK_SUDO_PASS | sudo -S (SSH không có TTY).
        string dir = Path.Combine(Wait.RepoRoot(), "IPGS.RemoteControl.CcuUI", "Resources", "scripts", sub);
        string s1 = File.ReadAllText(Path.Combine(dir, "1-install-software.sh"));
        Assert.Contains("sudo -S", s1);
        Assert.Contains("KIOSK_SUDO_PASS", s1);
        Assert.DoesNotContain("sudo apt install -y python3-pip", s1); // dòng của bộ script cũ gây lỗi
    }
}
