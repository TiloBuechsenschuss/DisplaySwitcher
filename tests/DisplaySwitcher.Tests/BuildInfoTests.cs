using DisplaySwitcher.Core;

namespace DisplaySwitcher.Tests;

public class BuildInfoTests
{
    [Fact]
    public void Parse_splits_version_and_short_commit()
    {
        var info = BuildInfo.Parse("0.1.0+2fdee0a1234567890abcdef", null, null);
        Assert.Equal("0.1.0", info.Version);
        Assert.Equal("2fdee0a", info.Commit);
    }

    [Fact]
    public void Parse_without_commit()
    {
        var info = BuildInfo.Parse("0.1.0", null, null);
        Assert.Equal("0.1.0", info.Version);
        Assert.Null(info.Commit);
    }

    [Fact]
    public void Parse_reads_utc_timestamp()
    {
        var info = BuildInfo.Parse("1.0.0", "2026-12-05T16:03:12.0000000Z", null);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 16, 3, 12, TimeSpan.Zero), info.BuildTime);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("gestern")]
    public void Parse_tolerates_missing_or_bad_timestamp(string? timestamp)
    {
        Assert.Null(BuildInfo.Parse("1.0.0", timestamp, null).BuildTime);
    }

    [Fact]
    public void Parse_missing_version_shows_unknown()
    {
        Assert.Equal("unbekannt", BuildInfo.Parse(null, null, null).Version);
    }

    [Fact]
    public void FromAssembly_reads_metadata_of_app()
    {
        var info = BuildInfo.FromAssembly(typeof(BuildInfo).Assembly);
        Assert.Matches(@"^\d+\.\d+\.\d+", info.Version);
        Assert.NotNull(info.BuildTime);
        Assert.InRange(info.BuildTime!.Value, DateTimeOffset.UtcNow.AddDays(-7), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Equal("https://github.com/TiloBuechsenschuss/DisplaySwitcher", info.RepositoryUrl);
    }
}
