using System.Runtime.Versioning;
using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Providers.Dell;
using FenoUpdater.Core.Providers.Intel;
using FenoUpdater.Core.Providers.Nvidia;
using FenoUpdater.Windows.Catalogs;

namespace FenoUpdater.Windows;

/// <summary>Builds the real driver providers, shared by the CLI and the GUI so both behave the same.</summary>
[SupportedOSPlatform("windows")]
public static class ProviderFactory
{
    /// <summary>Per-user catalog cache: <c>%LOCALAPPDATA%\FenoUpdater\cache</c>. Scans run unelevated.</summary>
    public static string CacheDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FenoUpdater", "cache");

    public static IReadOnlyList<IDriverProvider> CreateAll(HttpClient http)
    {
        var catalogs = Path.Combine(CacheDirectory, "catalogs");
        var work = Path.Combine(CacheDirectory, "work");

        // One fetcher per provider, each allowed only its own vendor's hosts.
        HttpCatalogFetcher Fetcher(IEnumerable<string> hosts) => new(http, catalogs, hosts);
        return
        [
            new DellDriverProvider(Fetcher(DellDriverProvider.Hosts), new ExpandCabExtractor(), new AuthenticodeVerifier(), work),
            new IntelDriverProvider(Fetcher(IntelDriverProvider.Hosts)),
            new NvidiaDriverProvider(Fetcher(NvidiaDriverProvider.Hosts)),
        ];
    }
}
