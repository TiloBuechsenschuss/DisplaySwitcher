using System.Globalization;
using System.Reflection;

namespace DisplaySwitcher.Core;

/// <summary>Version, commit, build time and repository, written into the assembly by the csproj.</summary>
public sealed record BuildInfo(string Version, string? Commit, DateTimeOffset? BuildTime, string? RepositoryUrl)
{
    public static BuildInfo FromAssembly(Assembly assembly)
    {
        var metadata = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .GroupBy(a => a.Key)
            .ToDictionary(g => g.Key, g => g.First().Value);
        return Parse(
            assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            metadata.GetValueOrDefault("BuildTimestamp"),
            metadata.GetValueOrDefault("RepositoryUrl"));
    }

    /// <param name="informationalVersion">e.g. "0.1.0+2fdee0a..." (the SDK appends the git commit).</param>
    /// <param name="timestamp">ISO 8601 UTC time of the build.</param>
    public static BuildInfo Parse(string? informationalVersion, string? timestamp, string? repositoryUrl)
    {
        var parts = (informationalVersion ?? "").Split('+', 2);
        var version = parts[0].Length > 0 ? parts[0] : "unbekannt";
        var commit = parts.Length > 1 && parts[1].Length > 0 ? parts[1][..Math.Min(7, parts[1].Length)] : null;

        DateTimeOffset? buildTime = DateTimeOffset.TryParse(timestamp, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out var t) ? t : null;

        return new BuildInfo(version, commit, buildTime, string.IsNullOrWhiteSpace(repositoryUrl) ? null : repositoryUrl);
    }
}
