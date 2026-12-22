using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Models;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Providers.Nvidia;
using FenoUpdater.Core.Sources;

namespace FenoUpdater.Core.Tests.Providers.Nvidia;

/// <summary>Trimmed real NVIDIA lookup data (2026-12-22) against the XPS 15 9570's real GPU.</summary>
public class NvidiaProviderTests
{
    private static readonly SystemInfo Xps9570 = new("Dell Inc.", "XPS 15 9570", "087C", new Version(10, 0, 26200), "x64", IsPortable: true);

    private static readonly Device Gtx1050Ti = new(@"PCI\VEN_10DE&DEV_1C8C&SUBSYS_087C1028&REV_A1\4&1",
        "NVIDIA GeForce GTX 1050 Ti with Max-Q Design", "Display",
        [@"PCI\VEN_10DE&DEV_1C8C&SUBSYS_087C1028&REV_A1", @"PCI\VEN_10DE&DEV_1C8C&SUBSYS_087C1028"], [],
        new InstalledDriver(DriverVersion.Parse("32.0.15.8278"), null, "NVIDIA", "oem40.inf", null));

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", "nvidia", name);

    private static IReadOnlyList<NvidiaLookupValue> Lookup(string name)
    {
        using var stream = File.OpenRead(Fixture(name));
        return NvidiaCatalogParser.ParseLookup(stream);
    }

    private static IReadOnlyList<NvidiaLookupValue> Series => Lookup("lookup-series-geforce.trimmed.xml");

    private static IReadOnlyList<NvidiaLookupValue> Products => Lookup("lookup-products.trimmed.xml");

    [Theory]
    [InlineData("32.0.15.8278", "582.78")]
    [InlineData("32.0.15.6636", "566.36")]
    [InlineData("30.0.14.7141", "471.41")]
    [InlineData("10.0.26100.1", null)]
    public void Driver_version_maps_to_the_marketing_version(string driverVer, string? marketing) =>
        Assert.Equal(marketing, NvidiaVersion.ToMarketing(DriverVersion.Parse(driverVer)));

    [Fact]
    public void Marketing_version_maps_back_comparable_with_the_installed_one()
    {
        var installed = DriverVersion.Parse("32.0.15.8278");
        Assert.Equal(installed, NvidiaVersion.ToDriverVersion("582.78", installed));
        Assert.True(NvidiaVersion.ToDriverVersion("582.66", installed) < installed);
        Assert.True(NvidiaVersion.ToDriverVersion("591.10", installed) > installed);
        Assert.Null(NvidiaVersion.ToDriverVersion("582.78 beta", installed));
    }

    [Theory]
    [InlineData("NVIDIA GeForce GTX 1050 Ti with Max-Q Design", true, 102, 836)]
    [InlineData("NVIDIA GeForce GTX 1050 Ti with Max-Q Design", null, 102, 836)]
    [InlineData("NVIDIA GeForce GTX 1050 Ti", false, 101, 825)]
    [InlineData("NVIDIA GeForce GTX 1050 Ti", null, 101, 825)]
    [InlineData("NVIDIA GeForce RTX 4060 Laptop GPU", null, 129, 1007)]
    public void Finds_the_product_by_name_and_chassis(string name, bool? portable, int series, int product) =>
        Assert.Equal((series, product), NvidiaProductMatcher.Find(name, portable, Series, Products));

    [Fact]
    public void Unknown_product_gives_nothing() =>
        Assert.Null(NvidiaProductMatcher.Find("NVIDIA GeForce GTX 1050 Ti Super", true, Series, Products));

    [Fact]
    public void Parses_the_real_driver_list()
    {
        using var stream = File.OpenRead(Fixture("driver-lookup-gtx1050ti-notebook.trimmed.json"));
        var drivers = NvidiaCatalogParser.ParseDrivers(stream);

        Assert.Equal(5, drivers.Count);
        Assert.Equal("582.78", drivers[0].Version);
        Assert.Equal("GeForce Security Update Driver", drivers[0].Name);
        Assert.Equal(new DateOnly(2026, 9, 30), drivers[0].ReleaseDate);
        Assert.Equal("www.nvidia.com", drivers[0].DetailsUri!.Host);
    }

    [Fact]
    public async Task Xps_gtx_1050_ti_is_recognised_as_nvidia_and_up_to_date()
    {
        var fetcher = new FixtureFetcher();
        var candidates = await new NvidiaDriverProvider(fetcher).GetCandidatesAsync(Xps9570, [Gtx1050Ti], TestContext.Current.CancellationToken);
        var analysis = new UpdatePlanner(new SourceDetector(NoWindowsUpdateHistory.Instance)).Analyze(Gtx1050Ti, candidates);

        Assert.Equal(DriverSource.Nvidia, analysis.Detection.Source);
        Assert.Equal(SourceConfidence.Certain, analysis.Detection.Confidence);
        Assert.Empty(analysis.Updates);
        Assert.Equal(4, analysis.PreviousVersions.Count);
        Assert.All(candidates, c => Assert.True(c.IsInformational));
        Assert.Contains(fetcher.Requests, r => r.Query.Contains("psid=102&pfid=836&osID=135", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Gpu_on_the_microsoft_basic_driver_is_not_looked_up()
    {
        var basic = Gtx1050Ti with { InstalledDriver = new InstalledDriver(DriverVersion.Parse("10.0.26100.1"), null, "Microsoft", "display.inf", null) };
        var fetcher = new FixtureFetcher();
        Assert.Empty(await new NvidiaDriverProvider(fetcher).GetCandidatesAsync(Xps9570, [basic], TestContext.Current.CancellationToken));
        Assert.Empty(fetcher.Requests);
    }

    private sealed class FixtureFetcher : ICatalogFetcher
    {
        public List<Uri> Requests { get; } = [];

        public Task<FetchedFile> FetchAsync(CatalogRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request.Uri);
            var name = request.Uri == NvidiaDriverProvider.SeriesUri ? "lookup-series-geforce.trimmed.xml"
                : request.Uri == NvidiaDriverProvider.ProductsUri ? "lookup-products.trimmed.xml"
                : request.Uri.Host == "gfwsl.geforce.com" ? "driver-lookup-gtx1050ti-notebook.trimmed.json"
                : throw new InvalidOperationException($"Unexpected request {request.Uri}");
            return Task.FromResult(new FetchedFile(Fixture(name), new string('a', 64), false));
        }
    }
}
