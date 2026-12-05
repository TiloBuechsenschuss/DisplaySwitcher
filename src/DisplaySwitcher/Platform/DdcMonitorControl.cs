using System.Management;
using DisplaySwitcher.Core;

namespace DisplaySwitcher.Platform;

/// <summary>Real hardware access through MonDdc (DDC/CI, VCP 0x60) and WMI model names.</summary>
public sealed class DdcMonitorControl : IMonitorControl
{
    private const byte InputSourceCode = 0x60;
    private Dictionary<string, string>? _modelNames;

    public IReadOnlyList<MonitorDescriptor> ListMonitors()
    {
        var models = _modelNames ??= LoadModelNames();
        return MonDdc.List()
            .Select(m => new MonitorDescriptor(
                m.DeviceName,
                m.EdidId,
                m.EdidId is not null && models.TryGetValue(m.EdidId, out var name) ? name : "",
                m.Width, m.Height, m.Primary))
            .ToList();
    }

    public int ReadInput(MonitorDescriptor monitor) => (int)(MonDdc.Read(Handle(monitor), InputSourceCode) & 0xFF);

    public void WriteInput(MonitorDescriptor monitor, int value) => MonDdc.Write(Handle(monitor), InputSourceCode, (uint)value);

    // HMONITOR handles change when the display layout changes, so look the handle up on every call.
    private static IntPtr Handle(MonitorDescriptor monitor)
    {
        var info = MonDdc.List().FirstOrDefault(m =>
            string.Equals(m.DeviceName, monitor.DeviceName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(m.EdidId, monitor.EdidId, StringComparison.OrdinalIgnoreCase));
        return info?.HMonitor ?? throw new InvalidOperationException(SwitchService.MonitorNotFound);
    }

    // EDID ID ("AOCB437") -> model name ("Q27G42XE") from WMI. Empty when WMI is unavailable.
    private static Dictionary<string, string> LoadModelNames()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, UserFriendlyName FROM WmiMonitorID");
            foreach (var o in searcher.Get().Cast<ManagementObject>())
            {
                var parts = (o["InstanceName"] as string)?.Split('\\');
                var codes = o["UserFriendlyName"] as ushort[];
                if (parts is not { Length: > 1 } || codes is null) continue;
                var name = new string(codes.TakeWhile(c => c != 0).Select(c => (char)c).ToArray());
                if (name.Length > 0) names[parts[1]] = name;
            }
        }
        catch (Exception)
        {
            // Model names are optional. WMI may be stopped or blocked (COMException, ManagementException, ...).
        }
        return names;
    }
}
