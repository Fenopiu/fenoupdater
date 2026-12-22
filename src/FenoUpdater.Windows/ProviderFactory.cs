using System.Runtime.Versioning;
using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Providers.Dell;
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
        var fetcher = new HttpCatalogFetcher(http, Path.Combine(CacheDirectory, "catalogs"), DellDriverProvider.Hosts);
        var work = Path.Combine(CacheDirectory, "work");
        return
        [
            new DellDriverProvider(fetcher, new ExpandCabExtractor(), new AuthenticodeVerifier(), work),
        ];
    }
}
