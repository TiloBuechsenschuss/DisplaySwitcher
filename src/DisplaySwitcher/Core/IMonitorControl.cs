namespace DisplaySwitcher.Core;

/// <summary>Hardware access. ReadInput and WriteInput throw when DDC/CI fails.</summary>
public interface IMonitorControl
{
    IReadOnlyList<MonitorDescriptor> ListMonitors();
    int ReadInput(MonitorDescriptor monitor);
    void WriteInput(MonitorDescriptor monitor, int value);
}
