namespace DisplaySwitcher.Core;

public sealed record SwitchState(MonitorDescriptor? Monitor, int? CurrentValue, InputSource? CurrentSource, string? Error);

public sealed record SwitchResult(bool Success, string Message);

/// <summary>Reads and switches the input of the configured monitor. Never throws on hardware errors.</summary>
public sealed class SwitchService(IMonitorControl control, Func<AppSettings> settings)
{
    public const string MonitorNotFound = "Monitor nicht gefunden";

    public SwitchState GetState()
    {
        var s = settings();
        MonitorDescriptor? monitor;
        try
        {
            monitor = MonitorResolver.Resolve(control.ListMonitors(), s);
        }
        catch (Exception e)
        {
            return new SwitchState(null, null, null, e.Message);
        }
        if (monitor is null) return new SwitchState(null, null, null, MonitorNotFound);

        try
        {
            var value = control.ReadInput(monitor);
            return new SwitchState(monitor, value, MonitorResolver.FindSource(s.Sources, value), null);
        }
        catch (Exception e)
        {
            return new SwitchState(monitor, null, null, e.Message);
        }
    }

    public SwitchResult SwitchTo(InputSource source)
    {
        var state = GetState();
        if (state.Monitor is null) return new SwitchResult(false, state.Error ?? MonitorNotFound);
        if (state.CurrentValue == source.Value) return new SwitchResult(true, $"Schon auf {source.Name}.");

        try
        {
            control.WriteInput(state.Monitor, source.Value);
            return new SwitchResult(true, $"Umgeschaltet auf {source.Name} ({InputPorts.Describe(source.Value)}).");
        }
        catch (Exception e)
        {
            return new SwitchResult(false, e.Message);
        }
    }
}
