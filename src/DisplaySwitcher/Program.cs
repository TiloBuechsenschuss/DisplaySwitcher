using DisplaySwitcher.Core;
using DisplaySwitcher.Platform;
using DisplaySwitcher.Ui;

namespace DisplaySwitcher;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(initiallyOwned: true, @"Local\DisplaySwitcher.SingleInstance", out var createdNew);
        if (!createdNew) return;

        ApplicationConfiguration.Initialize();

        var startHidden = args.Contains("--tray", StringComparer.OrdinalIgnoreCase);
        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;

        Application.Run(new MainForm(
            new SettingsStore(SettingsStore.DefaultPath),
            new DdcMonitorControl(),
            new Autostart(new RegistryRunKey(), exePath),
            startHidden));
    }
}
