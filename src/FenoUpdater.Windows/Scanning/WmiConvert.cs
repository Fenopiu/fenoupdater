using System.Globalization;

namespace FenoUpdater.Windows.Scanning;

internal static class WmiConvert
{
    /// <summary>
    /// Converts a CIM datetime ("20250312000000.******+000") to a date. Driver dates are
    /// calendar dates without a meaningful time zone, so only the first 8 characters are used.
    /// </summary>
    public static DateOnly? ToDate(string? cimDateTime) =>
        cimDateTime is { Length: >= 8 }
        && DateOnly.TryParseExact(cimDateTime[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}
