using DisplaySwitcher.Core;

namespace DisplaySwitcher.Tests;

public class MonitorResolverTests
{
    private static MonitorDescriptor Mon(string device, string? edid) => new(device, edid, "", 1920, 1080, false);

    private static AppSettings Settings(string edid, string device) => new()
    {
        MonitorEdidId = edid,
        MonitorDeviceName = device,
        Sources = [new InputSource("PC", 0x0F)],
    };

    [Fact]
    public void Exact_edid_and_device_match_wins_over_earlier_edid_only_match()
    {
        var list = new[] { Mon(@"\\.\DISPLAY1", "AOCB437"), Mon(@"\\.\DISPLAY3", "AOCB437") };
        var m = MonitorResolver.Resolve(list, Settings("AOCB437", @"\\.\DISPLAY3"));
        Assert.Equal(@"\\.\DISPLAY3", m?.DeviceName);
    }

    [Fact]
    public void Falls_back_to_edid_when_device_name_changed()
    {
        var list = new[] { Mon(@"\\.\DISPLAY1", "AOC2701"), Mon(@"\\.\DISPLAY4", "AOCB437") };
        var m = MonitorResolver.Resolve(list, Settings("AOCB437", @"\\.\DISPLAY3"));
        Assert.Equal(@"\\.\DISPLAY4", m?.DeviceName);
    }

    [Fact]
    public void Edid_compare_ignores_case()
    {
        var list = new[] { Mon(@"\\.\DISPLAY3", "AOCB437") };
        Assert.NotNull(MonitorResolver.Resolve(list, Settings("aocb437", @"\\.\display3")));
    }

    [Fact]
    public void Returns_null_when_no_edid_matches()
    {
        var list = new[] { Mon(@"\\.\DISPLAY3", "AOC2701"), Mon(@"\\.\DISPLAY5", null) };
        Assert.Null(MonitorResolver.Resolve(list, Settings("AOCB437", @"\\.\DISPLAY3")));
    }

    [Fact]
    public void Two_monitors_with_same_edid_are_told_apart_by_device_name()
    {
        var list = new[] { Mon(@"\\.\DISPLAY1", "AOC2701"), Mon(@"\\.\DISPLAY2", "AOC2701") };
        var m = MonitorResolver.Resolve(list, Settings("AOC2701", @"\\.\DISPLAY2"));
        Assert.Equal(@"\\.\DISPLAY2", m?.DeviceName);
    }

    [Fact]
    public void FindSource_returns_matching_source()
    {
        var sources = new[] { new InputSource("PC", 0x0F), new InputSource("Switch 2", 0x11) };
        Assert.Equal("Switch 2", MonitorResolver.FindSource(sources, 0x11)?.Name);
    }

    [Fact]
    public void FindSource_returns_null_for_unknown_value()
    {
        var sources = new[] { new InputSource("PC", 0x0F) };
        Assert.Null(MonitorResolver.FindSource(sources, 0x12));
    }
}
