using DisplaySwitcher.Core;

namespace DisplaySwitcher.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "DisplaySwitcherTests", Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Defaults_match_spec()
    {
        var d = AppSettings.Defaults();
        Assert.Equal("AOCB437", d.MonitorEdidId);
        Assert.Equal(@"\\.\DISPLAY3", d.MonitorDeviceName);
        Assert.Equal(new[] { new InputSource("PC", 0x0F), new InputSource("Switch 2", 0x11) }, d.Sources);
        Assert.True(d.CloseToTray);
    }

    [Fact]
    public void Save_then_Load_round_trips_values()
    {
        var store = new SettingsStore(FilePath);
        var s = new AppSettings
        {
            MonitorEdidId = "AOC2701",
            MonitorDeviceName = @"\\.\DISPLAY1",
            Sources = [new InputSource("Konsole", 0x12)],
            CloseToTray = false,
        };

        store.Save(s);
        var loaded = store.Load();

        Assert.Equal("AOC2701", loaded.MonitorEdidId);
        Assert.Equal(@"\\.\DISPLAY1", loaded.MonitorDeviceName);
        Assert.Equal(new[] { new InputSource("Konsole", 0x12) }, loaded.Sources);
        Assert.False(loaded.CloseToTray);
    }

    [Fact]
    public void Save_creates_missing_directory()
    {
        new SettingsStore(FilePath).Save(AppSettings.Defaults());
        Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public void Load_returns_defaults_when_file_missing()
    {
        AssertIsDefaults(new SettingsStore(FilePath).Load());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{\"MonitorEdidId\":\"X\",\"Sources\":[]}")]
    [InlineData("{\"MonitorEdidId\":\"X\"}")]
    [InlineData("{\"Sources\":[null]}")]
    [InlineData("{\"Sources\":[{\"Name\":null,\"Value\":15}]}")]
    [InlineData("{\"Sources\":[{\"Name\":\"  \",\"Value\":15}]}")]
    [InlineData("{\"Sources\":[{\"Name\":\"PC\",\"Value\":-1}]}")]
    [InlineData("{\"Sources\":[{\"Name\":\"PC\",\"Value\":256}]}")]
    public void Load_returns_defaults_for_unusable_file(string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, content);
        AssertIsDefaults(new SettingsStore(FilePath).Load());
    }

    [Fact]
    public void Load_maps_null_monitor_fields_to_empty_strings()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{\"MonitorEdidId\":null,\"MonitorDeviceName\":null,\"Sources\":[{\"Name\":\"PC\",\"Value\":15}]}");
        var s = new SettingsStore(FilePath).Load();
        Assert.Equal("", s.MonitorEdidId);
        Assert.Equal("", s.MonitorDeviceName);
        Assert.Equal(new[] { new InputSource("PC", 0x0F) }, s.Sources);
    }

    [Fact]
    public void DefaultPath_is_in_appdata()
    {
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DisplaySwitcher", "settings.json");
        Assert.Equal(expected, SettingsStore.DefaultPath);
    }

    private static void AssertIsDefaults(AppSettings s)
    {
        var d = AppSettings.Defaults();
        Assert.Equal(d.MonitorEdidId, s.MonitorEdidId);
        Assert.Equal(d.MonitorDeviceName, s.MonitorDeviceName);
        Assert.Equal(d.Sources, s.Sources);
        Assert.Equal(d.CloseToTray, s.CloseToTray);
    }
}
