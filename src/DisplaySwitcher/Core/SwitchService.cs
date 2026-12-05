namespace DisplaySwitcher.Core;

public sealed record SwitchState(MonitorDescriptor? Monitor, int? CurrentValue, InputSource? CurrentSource, string? Error);

/// <param name="Written">True when the value was actually sent to the monitor (not already on target).</param>
public sealed record SwitchResult(bool Success, string Message, bool Written = false);

public enum VerifyOutcome
{
    /// <summary>The monitor stayed on the target input for the whole window.</summary>
    Held,
    /// <summary>The monitor left the target again or never reached it (e.g. source in standby).</summary>
    FellBack,
    /// <summary>No read succeeded during the window.</summary>
    Unconfirmed,
}

public sealed record VerifyResult(VerifyOutcome Outcome, int? LastValue, string Message);

/// <summary>Reads and switches the input of the configured monitor. Never throws on hardware errors.</summary>
public sealed class SwitchService(
    IMonitorControl control,
    Func<AppSettings> settings,
    Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    public const string MonitorNotFound = "Monitor nicht gefunden";

    /// <summary>How long and how often <see cref="VerifyAsync"/> re-reads the input after a switch.</summary>
    public static readonly TimeSpan VerifyWindow = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan VerifyInterval = TimeSpan.FromMilliseconds(500);

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;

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
            return new SwitchResult(true, $"Umgeschaltet auf {source.Name} ({InputPorts.Describe(source.Value)}).", Written: true);
        }
        catch (Exception e)
        {
            return new SwitchResult(false, e.Message);
        }
    }

    /// <summary>
    /// Re-reads the input for <see cref="VerifyWindow"/> after a switch, without switching again.
    /// A monitor with automatic input selection jumps back when the new source sends no signal.
    /// An old value before the target was seen does not count: the monitor needs a moment to switch.
    /// </summary>
    public async Task<VerifyResult> VerifyAsync(InputSource target, CancellationToken ct = default)
    {
        var polls = (int)(VerifyWindow / VerifyInterval);
        var seenTarget = false;
        int? last = null;
        string? lastError = null;

        for (var i = 0; i < polls; i++)
        {
            await _delay(VerifyInterval, ct);
            var state = GetState();
            if (state.CurrentValue is not { } value)
            {
                lastError = state.Error;
                continue;
            }

            last = value;
            if (value == target.Value) seenTarget = true;
            else if (seenTarget) return FellBack(target, value);
        }

        if (last is null)
            return new VerifyResult(VerifyOutcome.Unconfirmed, null,
                $"Wechsel auf {target.Name} nicht bestätigt: {lastError ?? "keine Antwort"}.");
        return last == target.Value
            ? new VerifyResult(VerifyOutcome.Held, last, $"{target.Name} aktiv.")
            : FellBack(target, last.Value);
    }

    private VerifyResult FellBack(InputSource target, int value)
    {
        var name = MonitorResolver.FindSource(settings().Sources, value)?.Name ?? InputPorts.Describe(value);
        return new VerifyResult(VerifyOutcome.FellBack, value,
            $"{target.Name} sendet kein Signal (Standby?). Monitor ist zurück auf {name}.");
    }
}
