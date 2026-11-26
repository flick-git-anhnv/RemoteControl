using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C07-Kiosk")]
public class KioskTargetDetectorTests
{
    private static string Probe(string gRun, string lRun, string gPkg, string lPkg, string uname = "Linux") =>
        $"uname={uname}\ngnome_run={gRun}\nlxqt_run={lRun}\ngnome_pkg={gPkg}\nlxqt_pkg={lPkg}\npretty=Ubuntu 22.04.5 LTS\n";

    [Theory]
    [InlineData("1", "0", "1", "0", KioskTargetOs.UbuntuGnome)] // GNOME đang chạy
    [InlineData("0", "1", "0", "1", KioskTargetOs.Lubuntu)]     // LXQt đang chạy
    [InlineData("0", "0", "1", "0", KioskTargetOs.UbuntuGnome)] // chưa đăng nhập, chỉ cài GNOME
    [InlineData("0", "0", "0", "1", KioskTargetOs.Lubuntu)]     // chưa đăng nhập, chỉ cài LXQt
    [InlineData("1", "0", "1", "1", KioskTargetOs.UbuntuGnome)] // cài cả hai nhưng GNOME đang chạy
    [InlineData("0", "1", "1", "1", KioskTargetOs.Lubuntu)]     // cài cả hai nhưng LXQt đang chạy
    [InlineData("0", "0", "1", "1", KioskTargetOs.Unknown)]     // cài cả hai, không ai đăng nhập → không đoán
    [InlineData("0", "0", "0", "0", KioskTargetOs.Unknown)]     // Ubuntu Server / desktop khác
    [InlineData("1", "1", "1", "1", KioskTargetOs.Unknown)]     // cả hai cùng chạy → không đoán
    public void ParseLinuxProbe_DecidesOnlyWhenEvidenceIsUnambiguous(
        string gRun, string lRun, string gPkg, string lPkg, KioskTargetOs expected)
    {
        Assert.Equal(expected, KioskTargetDetector.ParseLinuxProbe(Probe(gRun, lRun, gPkg, lPkg)).Os);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("uname=\ngnome_run=1\n")]
    public void ParseLinuxProbe_MissingOrNonLinuxOutput_IsUnknown(string? output)
    {
        Assert.Equal(KioskTargetOs.Unknown, KioskTargetDetector.ParseLinuxProbe(output).Os);
    }

    [Fact]
    public void ParseLinuxProbe_ToleratesCrlfAndKeepsOsName()
    {
        var info = KioskTargetDetector.ParseLinuxProbe(Probe("1", "0", "1", "0").Replace("\n", "\r\n"));
        Assert.Equal(KioskTargetOs.UbuntuGnome, info.Os);
        Assert.Contains("Ubuntu 22.04.5 LTS", info.Detail);
    }
}
