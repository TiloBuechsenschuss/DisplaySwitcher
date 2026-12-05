using System.Globalization;

namespace DisplaySwitcher.Core;

/// <summary>Parses and formats VCP values as one hex byte (00-FF).</summary>
public static class HexValue
{
    public static bool TryParse(string? text, out int value)
    {
        value = 0;
        if (text is null) return false;

        var t = text.Trim();
        if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) t = t[2..];
        if (t.Length is 0 or > 2) return false;

        return int.TryParse(t, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }

    public static string Format(int value) => value.ToString("X2", CultureInfo.InvariantCulture);
}
