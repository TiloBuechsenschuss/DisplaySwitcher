namespace DisplaySwitcher.Core;

/// <summary>One selectable monitor input: display name and VCP 0x60 value.</summary>
public sealed record InputSource(string Name, int Value);

public sealed class AppSettings
{
    public string MonitorEdidId { get; set; } = "";
    public string MonitorDeviceName { get; set; } = "";
    public List<InputSource> Sources { get; set; } = [];
    public bool CloseToTray { get; set; } = true;

    public static AppSettings Defaults() => new()
    {
        MonitorEdidId = "AOCB437",
        MonitorDeviceName = @"\\.\DISPLAY3",
        Sources = [new InputSource("PC", 0x0F), new InputSource("Switch 2", 0x11)],
        CloseToTray = true,
    };
}
