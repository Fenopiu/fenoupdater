using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Matching;

/// <summary>Matches catalog PnP ids to a device, hardware ids first, then compatible ids.</summary>
public static class HardwareIdMatcher
{
    /// <summary>
    /// Returns the device id that matches one of <paramref name="catalogIds"/>, or null.
    /// Comparison is exact and case-insensitive: Windows lists every level of specificity
    /// (e.g. with and without SUBSYS/REV), so no prefix matching is needed.
    /// </summary>
    public static string? FindMatch(Device device, IEnumerable<string> catalogIds)
    {
        ArgumentNullException.ThrowIfNull(device);
        var wanted = new HashSet<string>(catalogIds, StringComparer.OrdinalIgnoreCase);
        return device.HardwareIds.FirstOrDefault(wanted.Contains)
            ?? device.CompatibleIds.FirstOrDefault(wanted.Contains);
    }
}
