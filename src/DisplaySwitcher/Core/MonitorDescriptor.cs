namespace DisplaySwitcher.Core;

/// <summary>Hardware-independent view of one active monitor.</summary>
public sealed record MonitorDescriptor(string DeviceName, string? EdidId, string Model, int Width, int Height, bool Primary);
