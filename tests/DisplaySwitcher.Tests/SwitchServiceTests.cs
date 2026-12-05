using DisplaySwitcher.Core;

namespace DisplaySwitcher.Tests;

public class SwitchServiceTests
{
    private static readonly MonitorDescriptor Monitor3 = new(@"\\.\DISPLAY3", "AOCB437", "Q27G42XE", 2560, 1440, false);
    private static readonly InputSource Pc = new("PC", 0x0F);
    private static readonly InputSource Switch2 = new("Switch 2", 0x11);

    private readonly FakeMonitorControl _fake = new();
    private readonly SwitchService _service;

    public SwitchServiceTests()
    {
        _fake.Monitors.Add(Monitor3);
        _fake.Inputs[Monitor3.DeviceName] = 0x0F;
        _service = new SwitchService(_fake, AppSettings.Defaults);
    }

    [Fact]
    public void GetState_reports_monitor_and_known_source()
    {
        var state = _service.GetState();
        Assert.Equal(Monitor3, state.Monitor);
        Assert.Equal(0x0F, state.CurrentValue);
        Assert.Equal(Pc, state.CurrentSource);
        Assert.Null(state.Error);
    }

    [Fact]
    public void GetState_reports_unknown_value_without_source()
    {
        _fake.Inputs[Monitor3.DeviceName] = 0x12;
        var state = _service.GetState();
        Assert.Equal(0x12, state.CurrentValue);
        Assert.Null(state.CurrentSource);
        Assert.Null(state.Error);
    }

    [Fact]
    public void GetState_reports_missing_monitor()
    {
        _fake.Monitors.Clear();
        var state = _service.GetState();
        Assert.Null(state.Monitor);
        Assert.Null(state.CurrentValue);
        Assert.Equal("Monitor nicht gefunden", state.Error);
    }

    [Fact]
    public void GetState_reports_read_error_message()
    {
        _fake.ReadError = new InvalidOperationException("VCP lesen fehlgeschlagen.");
        var state = _service.GetState();
        Assert.Equal(Monitor3, state.Monitor);
        Assert.Null(state.CurrentValue);
        Assert.Equal("VCP lesen fehlgeschlagen.", state.Error);
    }

    [Fact]
    public void GetState_reports_list_error_message()
    {
        _fake.ListError = new InvalidOperationException("WMI nicht verfuegbar");
        var state = _service.GetState();
        Assert.Null(state.Monitor);
        Assert.Equal("WMI nicht verfuegbar", state.Error);
    }

    [Fact]
    public void SwitchTo_fails_without_write_when_listing_throws()
    {
        _fake.ListError = new InvalidOperationException("WMI nicht verfuegbar");
        var result = _service.SwitchTo(Switch2);
        Assert.False(result.Success);
        Assert.Equal("WMI nicht verfuegbar", result.Message);
        Assert.Empty(_fake.Writes);
    }

    [Fact]
    public void SwitchTo_writes_value_to_resolved_monitor()
    {
        var result = _service.SwitchTo(Switch2);
        Assert.True(result.Success);
        Assert.Equal("Umgeschaltet auf Switch 2 (HDMI 1).", result.Message);
        Assert.Equal([(Monitor3.DeviceName, 0x11)], _fake.Writes);
    }

    [Fact]
    public void SwitchTo_skips_write_when_already_on_target()
    {
        var result = _service.SwitchTo(Pc);
        Assert.True(result.Success);
        Assert.Empty(_fake.Writes);
    }

    [Fact]
    public void SwitchTo_writes_even_when_current_value_unreadable()
    {
        _fake.ReadError = new InvalidOperationException("VCP lesen fehlgeschlagen.");
        var result = _service.SwitchTo(Switch2);
        Assert.True(result.Success);
        Assert.Single(_fake.Writes);
    }

    [Fact]
    public void SwitchTo_fails_without_monitor()
    {
        _fake.Monitors.Clear();
        var result = _service.SwitchTo(Switch2);
        Assert.False(result.Success);
        Assert.Equal("Monitor nicht gefunden", result.Message);
        Assert.Empty(_fake.Writes);
    }

    [Fact]
    public void SwitchTo_reports_write_error_message()
    {
        _fake.WriteError = new InvalidOperationException("VCP schreiben fehlgeschlagen.");
        var result = _service.SwitchTo(Switch2);
        Assert.False(result.Success);
        Assert.Equal("VCP schreiben fehlgeschlagen.", result.Message);
    }

    [Fact]
    public void Uses_current_settings_on_every_call()
    {
        var settings = AppSettings.Defaults();
        var service = new SwitchService(_fake, () => settings);
        settings = new AppSettings { MonitorEdidId = "XXX", MonitorDeviceName = "", Sources = [Pc] };
        Assert.Null(service.GetState().Monitor);
    }

    private sealed class FakeMonitorControl : IMonitorControl
    {
        public List<MonitorDescriptor> Monitors { get; } = [];
        public Dictionary<string, int> Inputs { get; } = [];
        public List<(string Device, int Value)> Writes { get; } = [];
        public Exception? ReadError { get; set; }
        public Exception? WriteError { get; set; }
        public Exception? ListError { get; set; }

        public IReadOnlyList<MonitorDescriptor> ListMonitors() => ListError is null ? Monitors : throw ListError;

        public int ReadInput(MonitorDescriptor m) => ReadError is null ? Inputs[m.DeviceName] : throw ReadError;

        public void WriteInput(MonitorDescriptor m, int value)
        {
            if (WriteError is not null) throw WriteError;
            Writes.Add((m.DeviceName, value));
            Inputs[m.DeviceName] = value;
        }
    }
}
