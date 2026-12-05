namespace DisplaySwitcher.Core;

public static class MonitorResolver
{
    /// <summary>
    /// Finds the configured monitor: EDID ID and device name first, then the first EDID match.
    /// Device name matters because identical monitors share one EDID ID.
    /// </summary>
    public static MonitorDescriptor? Resolve(IReadOnlyList<MonitorDescriptor> monitors, AppSettings settings)
    {
        var byEdid = monitors
            .Where(m => string.Equals(m.EdidId, settings.MonitorEdidId, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return byEdid.FirstOrDefault(m => string.Equals(m.DeviceName, settings.MonitorDeviceName, StringComparison.OrdinalIgnoreCase))
               ?? byEdid.FirstOrDefault();
    }

    public static InputSource? FindSource(IReadOnlyList<InputSource> sources, int value) =>
        sources.FirstOrDefault(s => s.Value == value);
}
