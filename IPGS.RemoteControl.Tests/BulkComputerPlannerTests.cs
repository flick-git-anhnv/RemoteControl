using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

/// <summary>Cửa sổ "Thêm nhiều máy": sinh dải IP và đánh số tên máy (<see cref="BulkComputerPlanner"/>).</summary>
[Trait("Cluster", "C08-DeviceMgmt")]
public class BulkComputerPlannerTests
{
    [Fact]
    public void ExpandRange_StartToEnd_IsInclusive()
    {
        var ips = BulkComputerPlanner.ExpandRange("192.168.1.100", "192.168.1.104", "", out string err);
        Assert.Equal("", err);
        Assert.Equal(new[] { "192.168.1.100", "192.168.1.101", "192.168.1.102", "192.168.1.103", "192.168.1.104" }, ips);
    }

    [Fact]
    public void ExpandRange_Count_WinsOverEndIp()
    {
        var ips = BulkComputerPlanner.ExpandRange("192.168.1.100", "192.168.1.200", "3", out _);
        Assert.Equal(new[] { "192.168.1.100", "192.168.1.101", "192.168.1.102" }, ips);
    }

    [Fact]
    public void ExpandRange_NoEndNoCount_IsSingleMachine()
    {
        var ips = BulkComputerPlanner.ExpandRange(" 10.0.0.5 ", null, null, out _);
        Assert.Equal(new[] { "10.0.0.5" }, ips);
    }

    [Fact]
    public void ExpandRange_CrossingSubnet_SkipsNetworkAndBroadcast()
    {
        var ips = BulkComputerPlanner.ExpandRange("192.168.1.253", null, "4", out _);
        Assert.Equal(new[] { "192.168.1.253", "192.168.1.254", "192.168.2.1", "192.168.2.2" }, ips);

        var range = BulkComputerPlanner.ExpandRange("192.168.1.254", "192.168.2.1", null, out _);
        Assert.Equal(new[] { "192.168.1.254", "192.168.2.1" }, range);
    }

    [Fact]
    public void ExpandRange_FullSlash24_Is254Machines()
    {
        var ips = BulkComputerPlanner.ExpandRange("192.168.1.1", "192.168.1.254", null, out string err);
        Assert.Equal("", err);
        Assert.Equal(254, ips!.Count);
    }

    [Theory]
    [InlineData("192.168.1", null, null)]          // thiếu octet
    [InlineData("192.168.1.256", null, null)]      // octet > 255
    [InlineData("192.168.1.-1", null, null)]
    [InlineData("192.168.1.x", null, null)]
    [InlineData("192.168.1.0", null, null)]        // địa chỉ mạng
    [InlineData("192.168.1.255", null, null)]      // broadcast
    [InlineData("192.168.1.10", "192.168.1.5", null)]   // kết thúc < bắt đầu
    [InlineData("192.168.1.10", "abc", null)]
    [InlineData("192.168.1.10", null, "0")]
    [InlineData("192.168.1.10", null, "255")]      // vượt 254
    [InlineData("192.168.1.10", null, "nhiều")]
    [InlineData("10.0.0.1", "10.0.2.1", null)]     // dải > 254 máy
    [InlineData("255.255.255.254", null, "2")]     // vượt 255.255.255.255
    public void ExpandRange_InvalidInput_ReturnsNullWithMessage(string start, string? end, string? count)
    {
        var ips = BulkComputerPlanner.ExpandRange(start, end, count, out string err);
        Assert.Null(ips);
        Assert.False(string.IsNullOrWhiteSpace(err));
    }

    [Fact]
    public void NextNameNumber_ContinuesAfterHighestExisting_CaseInsensitive()
    {
        var names = new[] { "PC1", "pc5", "PC3", "PC-9", "PC 7", "PCX", "Trạm 2", null, "" };
        Assert.Equal(6, BulkComputerPlanner.NextNameNumber("PC", names));
    }

    [Fact]
    public void NextNameNumber_NoMatchOrEmptyPrefix_StartsAtOne()
    {
        Assert.Equal(1, BulkComputerPlanner.NextNameNumber("PC", new[] { "Máy A", "PC" }));
        Assert.Equal(1, BulkComputerPlanner.NextNameNumber("", new[] { "1", "2" }));
    }

    [Fact]
    public void NextNameNumber_PrefixWithTrailingSpace_IsKept()
    {
        Assert.Equal(3, BulkComputerPlanner.NextNameNumber("Trạm ", new[] { "Trạm 2", "Trạm1" }));
        Assert.Equal("Trạm 3", BulkComputerPlanner.BuildName("Trạm ", 3));
    }

    [Fact]
    public void BuildName_EmptyPrefix_IsEmpty()
    {
        Assert.Equal("PC6", BulkComputerPlanner.BuildName("PC", 6));
        Assert.Equal("", BulkComputerPlanner.BuildName("  ", 6));
    }
}
