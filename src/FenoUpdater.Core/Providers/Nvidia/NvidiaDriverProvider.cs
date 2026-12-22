using System.Globalization;
using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Providers.Nvidia;

/// <summary>
/// GeForce drivers from the lookup service behind NVIDIA's driver search (docs/providers/nvidia.md).
/// NVIDIA publishes no hash, so candidates are informational only: shown with a link to NVIDIA's
/// page and used to recognise the installed driver's source, never downloaded or installed.
/// Requests: product tables (cached 7 days) and one driver list per GPU (cached 24 hours).
/// </summary>
public sealed class NvidiaDriverProvider(ICatalogFetcher fetcher) : IDriverProvider
{
    public static readonly IReadOnlyList<string> Hosts = ["www.nvidia.com", "gfwsl.geforce.com"];

    internal static readonly Uri SeriesUri = new("https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=2&ParentID=1");
    internal static readonly Uri ProductsUri = new("https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=3");

    private static readonly TimeSpan LookupMaxAge = TimeSpan.FromDays(7);
    private static readonly TimeSpan DriversMaxAge = TimeSpan.FromHours(24);
    private const long MaxBytes = 4L * 1024 * 1024;
    private const int Windows11 = 135;
    private const int Windows10X64 = 57;

    public DriverSource Source => DriverSource.Nvidia;

    public bool IsApplicable(SystemInfo system) => true;

    public async Task<IReadOnlyList<DriverCandidate>> GetCandidatesAsync(
        SystemInfo system,
        IReadOnlyList<Device> devices,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(devices);
        if (!system.Architecture.Equals("x64", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        // Only GeForce GPUs with an NVIDIA driver installed: its DriverVer is what we compare with.
        var gpus = devices.Where(d => d.ClassName.Equals("Display", StringComparison.OrdinalIgnoreCase)
            && d.HardwareIds.Any(id => id.StartsWith(@"PCI\VEN_10DE&", StringComparison.OrdinalIgnoreCase))
            && d.InstalledDriver is { } driver && NvidiaVersion.ToMarketing(driver.Version) is not null).ToList();
        if (gpus.Count == 0)
        {
            return [];
        }

        var series = await LookupAsync(SeriesUri, cancellationToken).ConfigureAwait(false);
        var products = await LookupAsync(ProductsUri, cancellationToken).ConfigureAwait(false);
        var osId = system.OsVersion.Build >= 22000 ? Windows11 : Windows10X64;

        var candidates = new List<DriverCandidate>();
        foreach (var gpu in gpus)
        {
            if (NvidiaProductMatcher.Find(gpu.Name, system.IsPortable, series, products) is not { } product)
            {
                continue;
            }

            var installed = gpu.InstalledDriver!.Version;
            foreach (var driver in await DriversAsync(product.SeriesId, product.ProductId, osId, cancellationToken).ConfigureAwait(false))
            {
                if (driver.IsBeta || driver.DetailsUri is null || NvidiaVersion.ToDriverVersion(driver.Version, installed) is not { } version)
                {
                    continue;
                }

                candidates.Add(new DriverCandidate(
                    DeviceInstanceId: gpu.InstanceId,
                    Source: DriverSource.Nvidia,
                    Version: version,
                    ReleaseDate: driver.ReleaseDate,
                    PackageId: driver.Id,
                    Title: $"{driver.Name} {driver.Version}",
                    DownloadUri: null,
                    Sha256: null,
                    SizeBytes: null,
                    MatchedId: gpu.HardwareIds[0],
                    IsFirmware: false,
                    RequiresReboot: false,
                    InfoUri: driver.DetailsUri,
                    IsInformational: true));
            }
        }

        return candidates;
    }

    private async Task<IReadOnlyList<NvidiaLookupValue>> LookupAsync(Uri uri, CancellationToken cancellationToken)
    {
        var file = await fetcher.FetchAsync(new CatalogRequest(uri, null, LookupMaxAge, MaxBytes), cancellationToken).ConfigureAwait(false);
        var stream = File.OpenRead(file.Path);
        await using (stream.ConfigureAwait(false))
        {
            return NvidiaCatalogParser.ParseLookup(stream);
        }
    }

    private async Task<IReadOnlyList<NvidiaDriver>> DriversAsync(int seriesId, int productId, int osId, CancellationToken cancellationToken)
    {
        var uri = DriversUri(seriesId, productId, osId);
        var file = await fetcher.FetchAsync(new CatalogRequest(uri, null, DriversMaxAge, MaxBytes), cancellationToken).ConfigureAwait(false);
        var stream = File.OpenRead(file.Path);
        await using (stream.ConfigureAwait(false))
        {
            return NvidiaCatalogParser.ParseDrivers(stream);
        }
    }

    /// <summary>DCH, WHQL Game Ready drivers in US English; the 10 newest are enough to place the installed one.</summary>
    internal static Uri DriversUri(int seriesId, int productId, int osId) => new(string.Create(CultureInfo.InvariantCulture,
        $"https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&psid={seriesId}&pfid={productId}&osID={osId}&languageCode=1033&beta=0&isWHQL=0&dltype=-1&dch=1&upCRD=0&qnf=0&sort1=0&numberOfResults=10"));
}
