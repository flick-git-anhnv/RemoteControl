using System.Collections.Generic;
using System.Linq;
using IPGS.RemoteControl.CcuUI.Views;
using Xunit;
using static IPGS.RemoteControl.CcuUI.Views.HealthMonitorWindow;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C08-DeviceMgmt")]
public class HealthMonitorSortTests
{
    private static List<ProcessItem> SampleProcesses() =>
    [
        new() { Pid = "100", User = "root",   Cpu = "2.5",  Mem = "12.0", Command = "systemd" },
        new() { Pid = "2",   User = "kztek",  Cpu = "15.2", Mem = "4.5",  Command = "ZcuAgent" },
        new() { Pid = "15",  User = "Admin",  Cpu = "0.1",  Mem = "0.8",  Command = "bash" },
    ];

    [Fact]
    public void NextSortState_CyclesNoneAscDescNone_AndResetsOnNewColumn()
    {
        var s1 = NextSortState(ProcessSortColumn.None, ProcessSortDirection.None, ProcessSortColumn.Cpu);
        Assert.Equal((ProcessSortColumn.Cpu, ProcessSortDirection.Ascending), s1);

        var s2 = NextSortState(s1.Column, s1.Direction, ProcessSortColumn.Cpu);
        Assert.Equal((ProcessSortColumn.Cpu, ProcessSortDirection.Descending), s2);

        var s3 = NextSortState(s2.Column, s2.Direction, ProcessSortColumn.Cpu);
        Assert.Equal((ProcessSortColumn.None, ProcessSortDirection.None), s3);

        var sOther = NextSortState(ProcessSortColumn.Cpu, ProcessSortDirection.Descending, ProcessSortColumn.Pid);
        Assert.Equal((ProcessSortColumn.Pid, ProcessSortDirection.Ascending), sOther);
    }

    [Fact]
    public void SortProcesses_NumericColumns_SortByNumberNotLexicographical()
    {
        var items = SampleProcesses();

        var pidAsc = SortProcesses(items, ProcessSortColumn.Pid, ProcessSortDirection.Ascending)
            .Select(p => p.Pid).ToArray();
        Assert.Equal(new[] { "2", "15", "100" }, pidAsc);

        var cpuDesc = SortProcesses(items, ProcessSortColumn.Cpu, ProcessSortDirection.Descending)
            .Select(p => p.Cpu).ToArray();
        Assert.Equal(new[] { "15.2", "2.5", "0.1" }, cpuDesc);

        var memAsc = SortProcesses(items, ProcessSortColumn.Mem, ProcessSortDirection.Ascending)
            .Select(p => p.Mem).ToArray();
        Assert.Equal(new[] { "0.8", "4.5", "12.0" }, memAsc);
    }

    [Fact]
    public void SortProcesses_TextColumns_SortAlphabeticallyIgnoreCase()
    {
        var items = SampleProcesses();

        var cmdAsc = SortProcesses(items, ProcessSortColumn.Command, ProcessSortDirection.Ascending)
            .Select(p => p.Command).ToArray();
        Assert.Equal(new[] { "bash", "systemd", "ZcuAgent" }, cmdAsc);

        var userDesc = SortProcesses(items, ProcessSortColumn.User, ProcessSortDirection.Descending)
            .Select(p => p.User).ToArray();
        Assert.Equal(new[] { "root", "kztek", "Admin" }, userDesc);
    }

    [Fact]
    public void SortProcesses_None_PreservesOriginalOrder()
    {
        var items = SampleProcesses();
        var result = SortProcesses(items, ProcessSortColumn.None, ProcessSortDirection.None)
            .Select(p => p.Pid).ToArray();
        Assert.Equal(new[] { "100", "2", "15" }, result);
    }
}
