using DisplaySwitcher.Core;

namespace DisplaySwitcher.Tests;

public class InputPortsTests
{
    [Theory]
    [InlineData(0x0F, "DisplayPort 1")]
    [InlineData(0x10, "DisplayPort 2")]
    [InlineData(0x11, "HDMI 1")]
    [InlineData(0x12, "HDMI 2")]
    [InlineData(0x1B, "USB-C")]
    [InlineData(0x01, "VGA 1")]
    [InlineData(0x03, "DVI 1")]
    public void Describe_names_known_mccs_values(int value, string expected)
    {
        Assert.Equal(expected, InputPorts.Describe(value));
    }

    [Fact]
    public void Describe_falls_back_to_hex_for_unknown_value()
    {
        Assert.Equal("Eingang 0x13", InputPorts.Describe(0x13));
    }

    [Fact]
    public void Known_lists_each_value_once_in_order()
    {
        var values = InputPorts.Known.Select(p => p.Value).ToList();
        Assert.Equal(values.Distinct().Order().ToList(), values);
        Assert.Contains(InputPorts.Known, p => p.Value == 0x11 && p.Name == "HDMI 1");
    }

    [Fact]
    public void ForSelection_appends_unknown_values_from_settings()
    {
        var ports = InputPorts.ForSelection([0x0F, 0x13]);
        Assert.Equal(InputPorts.Known.Count + 1, ports.Count);
        Assert.Equal(new InputPort(0x13, "Eingang 0x13"), ports[^1]);
    }

    [Fact]
    public void ForSelection_adds_nothing_for_known_values()
    {
        Assert.Equal(InputPorts.Known, InputPorts.ForSelection([0x0F, 0x11]));
    }
}
