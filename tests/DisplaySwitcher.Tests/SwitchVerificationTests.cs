using DisplaySwitcher.Core;

namespace DisplaySwitcher.Tests;

public class SwitchVerificationTests
{
    private static readonly MonitorDescriptor Monitor3 = new(@"\\.\DISPLAY3", "AOCB437", "Q27G42XE", 2560, 1440, false);
    private static readonly InputSource Switch2 = new("Switch 2", 0x11);

    private readonly ScriptedMonitorControl _control = new();
    private readonly List<TimeSpan> _delays = [];
    private readonly SwitchService _service;

    public SwitchVerificationTests()
    {
        _control.Monitors.Add(Monitor3);
        _service = new SwitchService(_control, AppSettings.Defaults, FakeDelay);
    }

    private Task FakeDelay(TimeSpan span, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _delays.Add(span);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Held_when_target_stays_for_whole_window()
    {
        _control.Then(0x11, times: 20);
        var result = await _service.VerifyAsync(Switch2);
        Assert.Equal(VerifyOutcome.Held, result.Outcome);
        Assert.Equal("Switch 2 aktiv.", result.Message);
    }

    [Fact]
    public async Task Polls_every_500_ms_for_10_seconds()
    {
        _control.Then(0x11, times: 20);
        await _service.VerifyAsync(Switch2);
        Assert.Equal(20, _delays.Count);
        Assert.All(_delays, d => Assert.Equal(TimeSpan.FromMilliseconds(500), d));
    }

    [Fact]
    public async Task FellBack_as_soon_as_monitor_leaves_target_after_reaching_it()
    {
        _control.Then(0x11, times: 3).Then(0x0F, times: 1);
        var result = await _service.VerifyAsync(Switch2);
        Assert.Equal(VerifyOutcome.FellBack, result.Outcome);
        Assert.Equal(0x0F, result.LastValue);
        Assert.Equal("Switch 2 sendet kein Signal (Standby?). Monitor ist zurück auf PC.", result.Message);
        Assert.Equal(4, _delays.Count);
    }

    [Fact]
    public async Task Old_value_right_after_switching_is_not_a_fallback()
    {
        _control.Then(0x0F, times: 2).Then(0x11, times: 18);
        var result = await _service.VerifyAsync(Switch2);
        Assert.Equal(VerifyOutcome.Held, result.Outcome);
    }

    [Fact]
    public async Task FellBack_when_target_never_reported()
    {
        _control.Then(0x0F, times: 20);
        var result = await _service.VerifyAsync(Switch2);
        Assert.Equal(VerifyOutcome.FellBack, result.Outcome);
        Assert.Equal(20, _delays.Count);
    }

    [Fact]
    public async Task FellBack_names_unknown_input_by_port()
    {
        _control.Then(0x11, times: 1).Then(0x12, times: 1);
        var result = await _service.VerifyAsync(Switch2);
        Assert.Equal("Switch 2 sendet kein Signal (Standby?). Monitor ist zurück auf HDMI 2.", result.Message);
    }

    [Fact]
    public async Task Read_errors_in_between_are_ignored()
    {
        _control.ThenError(times: 3).Then(0x11, times: 17);
        var result = await _service.VerifyAsync(Switch2);
        Assert.Equal(VerifyOutcome.Held, result.Outcome);
    }

    [Fact]
    public async Task Unconfirmed_when_no_read_succeeds()
    {
        _control.ThenError(times: 20);
        var result = await _service.VerifyAsync(Switch2);
        Assert.Equal(VerifyOutcome.Unconfirmed, result.Outcome);
        Assert.Null(result.LastValue);
        Assert.StartsWith("Wechsel auf Switch 2 nicht bestätigt", result.Message);
    }

    [Fact]
    public async Task Missing_monitor_during_window_is_ignored()
    {
        _control.ThenMissing(times: 2).Then(0x11, times: 18);
        var result = await _service.VerifyAsync(Switch2);
        Assert.Equal(VerifyOutcome.Held, result.Outcome);
    }

    [Fact]
    public async Task Cancellation_stops_verification()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _service.VerifyAsync(Switch2, cts.Token));
    }

    [Fact]
    public void SwitchTo_reports_written_only_when_value_was_sent()
    {
        var control = new ScriptedMonitorControl();
        control.Monitors.Add(Monitor3);
        control.Then(0x0F, times: 1).Then(0x11, times: 1);
        var service = new SwitchService(control, AppSettings.Defaults, FakeDelay);

        Assert.True(service.SwitchTo(Switch2).Written);
        Assert.False(service.SwitchTo(Switch2).Written);
    }

    /// <summary>Returns scripted read results in order; the last step repeats.</summary>
    private sealed class ScriptedMonitorControl : IMonitorControl
    {
        private enum Kind { Value, Error, Missing }
        private readonly Queue<(Kind Kind, int Value)> _steps = new();
        private (Kind Kind, int Value) _last = (Kind.Error, 0);
        private (Kind Kind, int Value)? _current;

        public List<MonitorDescriptor> Monitors { get; } = [];

        public ScriptedMonitorControl Then(int value, int times) => Add(Kind.Value, value, times);
        public ScriptedMonitorControl ThenError(int times) => Add(Kind.Error, 0, times);
        public ScriptedMonitorControl ThenMissing(int times) => Add(Kind.Missing, 0, times);

        private ScriptedMonitorControl Add(Kind kind, int value, int times)
        {
            for (var i = 0; i < times; i++) _steps.Enqueue((kind, value));
            return this;
        }

        // One step per GetState call: ListMonitors advances, ReadInput uses the same step.
        public IReadOnlyList<MonitorDescriptor> ListMonitors()
        {
            _last = _steps.Count > 0 ? _steps.Dequeue() : _last;
            _current = _last;
            return _current.Value.Kind == Kind.Missing ? [] : Monitors;
        }

        public int ReadInput(MonitorDescriptor monitor) =>
            _current is { Kind: Kind.Value } step ? step.Value : throw new InvalidOperationException("VCP lesen fehlgeschlagen.");

        public void WriteInput(MonitorDescriptor monitor, int value) { }
    }
}
