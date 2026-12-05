using DisplaySwitcher.Core;

namespace DisplaySwitcher.Tests;

public class AutostartTests
{
    private const string Exe = @"C:\Tools\DisplaySwitcher\DisplaySwitcher.exe";
    private readonly FakeRunKey _key = new();

    [Fact]
    public void Enable_writes_quoted_path_with_tray_argument()
    {
        new Autostart(_key, Exe).Set(true);
        Assert.Equal("\"" + Exe + "\" --tray", _key.Values["DisplaySwitcher"]);
    }

    [Fact]
    public void Disable_deletes_entry()
    {
        _key.Values["DisplaySwitcher"] = "x";
        new Autostart(_key, Exe).Set(false);
        Assert.False(_key.Values.ContainsKey("DisplaySwitcher"));
    }

    [Fact]
    public void IsEnabled_false_when_entry_missing()
    {
        Assert.False(new Autostart(_key, Exe).IsEnabled);
    }

    [Fact]
    public void IsEnabled_true_when_entry_points_to_this_exe()
    {
        var autostart = new Autostart(_key, Exe);
        autostart.Set(true);
        Assert.True(autostart.IsEnabled);
    }

    [Fact]
    public void IsEnabled_false_when_entry_points_to_other_exe()
    {
        _key.Values["DisplaySwitcher"] = "\"D:\\Old\\DisplaySwitcher.exe\" --tray";
        Assert.False(new Autostart(_key, Exe).IsEnabled);
    }

    private sealed class FakeRunKey : IRunKey
    {
        public Dictionary<string, string> Values { get; } = [];
        public string? Get(string name) => Values.GetValueOrDefault(name);
        public void Set(string name, string value) => Values[name] = value;
        public void Delete(string name) => Values.Remove(name);
    }
}
