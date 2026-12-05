namespace DisplaySwitcher.Core;

/// <summary>Access to the per-user Run key (HKCU\Software\Microsoft\Windows\CurrentVersion\Run).</summary>
public interface IRunKey
{
    string? Get(string name);
    void Set(string name, string value);
    void Delete(string name);
}

public sealed class Autostart(IRunKey key, string exePath)
{
    public const string ValueName = "DisplaySwitcher";

    private string Command => "\"" + exePath + "\" --tray";

    public bool IsEnabled => string.Equals(key.Get(ValueName), Command, StringComparison.OrdinalIgnoreCase);

    public void Set(bool enabled)
    {
        if (enabled) key.Set(ValueName, Command);
        else key.Delete(ValueName);
    }
}
