using DisplaySwitcher.Core;

namespace DisplaySwitcher.Tests;

public class HexValueTests
{
    [Theory]
    [InlineData("11", 0x11)]
    [InlineData("0x0F", 0x0F)]
    [InlineData("0X0F", 0x0F)]
    [InlineData(" 0f ", 0x0F)]
    [InlineData("FF", 0xFF)]
    [InlineData("0", 0)]
    public void TryParse_accepts_valid_hex_bytes(string text, int expected)
    {
        Assert.True(HexValue.TryParse(text, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("100")]
    [InlineData("G1")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("-1")]
    [InlineData("0x")]
    public void TryParse_rejects_invalid_input(string? text)
    {
        Assert.False(HexValue.TryParse(text, out _));
    }

    [Theory]
    [InlineData(0x0F, "0F")]
    [InlineData(0x11, "11")]
    [InlineData(0xFF, "FF")]
    public void Format_writes_two_uppercase_digits(int value, string expected)
    {
        Assert.Equal(expected, HexValue.Format(value));
    }
}
