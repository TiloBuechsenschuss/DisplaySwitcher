namespace DisplaySwitcher.Core;

/// <summary>A monitor connector with its VCP 0x60 value.</summary>
public sealed record InputPort(int Value, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Readable names for VCP 0x60 values (MCCS standard).</summary>
public static class InputPorts
{
    public static IReadOnlyList<InputPort> Known { get; } =
    [
        new(0x01, "VGA 1"),
        new(0x02, "VGA 2"),
        new(0x03, "DVI 1"),
        new(0x04, "DVI 2"),
        new(0x0F, "DisplayPort 1"),
        new(0x10, "DisplayPort 2"),
        new(0x11, "HDMI 1"),
        new(0x12, "HDMI 2"),
        new(0x1B, "USB-C"),
    ];

    public static string Describe(int value) =>
        Known.FirstOrDefault(p => p.Value == value)?.Name ?? $"Eingang 0x{HexValue.Format(value)}";

    /// <summary>All known ports plus any value in use that has no name, so it stays selectable.</summary>
    public static IReadOnlyList<InputPort> ForSelection(IEnumerable<int> valuesInUse) =>
        Known.Concat(valuesInUse
                .Distinct()
                .Where(v => Known.All(p => p.Value != v))
                .Order()
                .Select(v => new InputPort(v, Describe(v))))
            .ToList();
}
