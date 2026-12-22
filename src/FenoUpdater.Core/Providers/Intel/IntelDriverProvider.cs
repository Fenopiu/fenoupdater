using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Providers.Intel;

/// <summary>
/// Intel component drivers from the Intel Driver &amp; Support Assistant data bundle
/// (docs/providers/intel.md). The bundle has only SHA-1 package hashes and no signature, so every
/// candidate is informational: it is shown with a link to Intel's page and used to recognise the
/// installed driver's source, but never downloaded or installed.
/// </summary>
public sealed class IntelDriverProvider(ICatalogFetcher fetcher) : IDriverProvider
{
    public static readonly Uri BundleUri = new("https://dsadata.intel.com/data/en/");

    /// <summary>Hosts the fetcher must allow for this provider.</summary>
    public static readonly IReadOnlyList<string> Hosts = ["dsadata.intel.com"];

    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);
    private const long MaxBundleBytes = 8L * 1024 * 1024;

    public DriverSource Source => DriverSource.Intel;

    /// <summary>Any machine; the catalog is fetched only when an Intel PCI/USB device is present.</summary>
    public bool IsApplicable(SystemInfo system) => true;

    public async Task<IReadOnlyList<DriverCandidate>> GetCandidatesAsync(
        SystemInfo system,
        IReadOnlyList<Device> devices,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(devices);
        if (IntelCandidateMapper.OsId(system) is null || !devices.Any(HasIntelId))
        {
            return [];
        }

        var bundle = await fetcher.FetchAsync(new CatalogRequest(BundleUri, null, MaxAge, MaxBundleBytes), cancellationToken).ConfigureAwait(false);
        var stream = File.OpenRead(bundle.Path);
        await using (stream.ConfigureAwait(false))
        {
            return IntelCandidateMapper.Map(IntelCatalogParser.ParseBundle(stream), system, devices);
        }
    }

    private static bool HasIntelId(Device device) =>
        device.HardwareIds.Any(id => id.Contains("VEN_8086", StringComparison.OrdinalIgnoreCase)
            || id.Contains("VID_8087", StringComparison.OrdinalIgnoreCase));
}
