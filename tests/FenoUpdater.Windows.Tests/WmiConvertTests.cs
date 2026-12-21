using FenoUpdater.Windows.Scanning;

namespace FenoUpdater.Windows.Tests;

public class WmiConvertTests
{
    [Theory]
    [InlineData("20250312000000.******+000", 2025, 3, 12)]
    [InlineData("20061021000000.000000-000", 2006, 10, 21)]
    public void Parses_cim_driver_dates(string cim, int year, int month, int day) =>
        Assert.Equal(new DateOnly(year, month, day), WmiConvert.ToDate(cim));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    public void Returns_null_for_missing_or_invalid_dates(string? cim) =>
        Assert.Null(WmiConvert.ToDate(cim));
}
