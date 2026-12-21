using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Tests;

public class DriverVersionTests
{
    [Theory]
    [InlineData("23.40.0.5", 23, 40, 0, 5)]
    [InlineData("31.0.15.5123", 31, 0, 15, 5123)]
    [InlineData("23.40", 23, 40, 0, 0)]
    [InlineData(" 1.2.3 ", 1, 2, 3, 0)]
    public void Parses_one_to_four_parts(string text, int major, int minor, int build, int revision)
    {
        var version = DriverVersion.Parse(text);

        Assert.Equal(new DriverVersion(major, minor, build, revision), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.2.3.4.5")]
    [InlineData("1..2")]
    [InlineData("-1.0")]
    [InlineData("1.0a")]
    public void Rejects_invalid_text(string text) =>
        Assert.False(DriverVersion.TryParse(text, out _));

    [Theory]
    [InlineData("23.100.0.0", "23.40.0.0")] // numeric, not string, comparison
    [InlineData("10.0.0.1", "10.0.0.0")]
    [InlineData("2.0", "1.99.99.99")]
    public void Compares_numerically(string higher, string lower)
    {
        Assert.True(DriverVersion.Parse(higher) > DriverVersion.Parse(lower));
        Assert.True(DriverVersion.Parse(lower) < DriverVersion.Parse(higher));
    }

    [Fact]
    public void Missing_parts_equal_zero() =>
        Assert.Equal(DriverVersion.Parse("23.40"), DriverVersion.Parse("23.40.0.0"));

    [Fact]
    public void Formats_as_four_parts() =>
        Assert.Equal("23.40.0.0", DriverVersion.Parse("23.40").ToString());
}
