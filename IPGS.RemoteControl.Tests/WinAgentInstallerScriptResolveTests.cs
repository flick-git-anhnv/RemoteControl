using System;
using System.IO;
using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>
/// Vùng: chọn install-win-agent.ps1 khi "Cài remote" cho máy đích Windows.
/// Cùng lỗi gốc với script kiosk: máy bàn giao còn thư mục scripts\ cũ ở thư mục cha → cài nhầm script cũ.
/// </summary>
[Trait("Cluster", "C06-ProvisioningInstall")]
public class WinAgentInstallerScriptResolveTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kz-winagent-resolve-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* dọn dẹp best-effort */ }
    }

    private static string MakeScript(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "install-win-agent.ps1");
        File.WriteAllText(path, "# test\n");
        return path;
    }

    [Fact]
    public void StaleScriptsFolderInParent_IsIgnored_BundledScriptWins()
    {
        MakeScript(Path.Combine(_root, "Desktop", "scripts", "windows-agent"));
        string exeDir = Path.Combine(_root, "Desktop", "SetupTool", "net8.0");
        string bundled = MakeScript(Path.Combine(exeDir, "Resources", "scripts", "windows-agent"));

        Assert.Equal(bundled, ZcuRemoteInstallerService.ResolveWinAgentInstallerScriptPath(exeDir, exeDir));
    }

    [Fact]
    public void StaleScriptsFolderInCurrentDirectory_IsIgnored_BundledScriptWins()
    {
        string startIn = Path.Combine(_root, "Old");
        MakeScript(Path.Combine(startIn, "scripts", "windows-agent"));
        string exeDir = Path.Combine(_root, "Tool");
        string bundled = MakeScript(Path.Combine(exeDir, "Resources", "scripts", "windows-agent"));

        Assert.Equal(bundled, ZcuRemoteInstallerService.ResolveWinAgentInstallerScriptPath(exeDir, startIn));
    }

    [Fact]
    public void NoBundledScript_StaleFolderWithoutSolution_IsNotUsed()
    {
        MakeScript(Path.Combine(_root, "Desktop", "scripts", "windows-agent"));
        string exeDir = Path.Combine(_root, "Desktop", "SetupTool", "net8.0");
        Directory.CreateDirectory(exeDir);

        Assert.Null(ZcuRemoteInstallerService.ResolveWinAgentInstallerScriptPath(exeDir, exeDir));
    }

    [Fact]
    public void NoBundledScript_RunningInsideSourceRepo_UsesRepoScript()
    {
        string repo = Path.Combine(_root, "RemoteControl");
        Directory.CreateDirectory(repo);
        File.WriteAllText(Path.Combine(repo, "IPGS.RemoteControl.sln"), "");
        string repoScript = MakeScript(Path.Combine(repo, "scripts", "windows-agent"));
        string exeDir = Path.Combine(repo, "IPGS.RemoteControl.CcuUI", "bin", "Debug", "net8.0");
        Directory.CreateDirectory(exeDir);

        Assert.Equal(repoScript, ZcuRemoteInstallerService.ResolveWinAgentInstallerScriptPath(exeDir, exeDir));
    }
}
