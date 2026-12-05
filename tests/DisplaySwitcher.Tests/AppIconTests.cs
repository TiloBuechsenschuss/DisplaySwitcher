using System.Drawing;
using DisplaySwitcher.Ui;

namespace DisplaySwitcher.Tests;

public class AppIconTests
{
    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    public void Load_returns_exact_size_from_embedded_icon(int size)
    {
        using var icon = AppIcon.Load(new Size(size, size));
        Assert.Equal(new Size(size, size), icon.Size);
    }

    [Fact]
    public void LoadAll_returns_icon()
    {
        using var icon = AppIcon.LoadAll();
        Assert.True(icon.Width > 0);
    }
}
