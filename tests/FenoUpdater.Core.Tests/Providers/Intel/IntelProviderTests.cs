using System.IO.Compression;
using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Models;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Providers.Intel;
using FenoUpdater.Core.Sources;

namespace FenoUpdater.Core.Tests.Providers.Intel;

/// <summary>Trimmed real Intel DSA catalog (2026-12-14) against the XPS 15 9570's real devices.</summary>
public sealed class IntelProviderTests : IDisposable
{
    private static readonly SystemInfo Xps9570 = new("Dell Inc.", "XPS 15 9570", "087C", new Version(10, 0, 26200), "x64", IsPortable: true);

    // Reported by the XPS on 2026-12-22 (Win32_PnPSignedDriver).
    private static readonly Device IntelUhd = new(@"PCI\VEN_8086&DEV_3E9B&SUBSYS_087C1028&REV_00\3&11583659&0&10",
        "Intel(R) UHD Graphics 630", "Display",
        [@"PCI\VEN_8086&DEV_3E9B&SUBSYS_087C1028&REV_00", @"PCI\VEN_8086&DEV_3E9B&SUBSYS_087C1028", @"PCI\VEN_8086&DEV_3E9B&CC_030000", @"PCI\VEN_8086&DEV_3E9B&CC_0300"], [],
        new InstalledDriver(DriverVersion.Parse("31.0.101.2145"), null, "Intel Corporation", "oem5.inf", null));

    private static Device Pci(string name, string cls, params string[] ids) =>
        new(ids[0] + @"\0", name, cls, ids, [], new InstalledDriver(DriverVersion.Parse("1.0.0.0"), null, "Intel", "oem1.inf", null));

    private readonly string _temp = Path.Combine(Path.GetTempPath(), "feno-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_temp))
        {
            Directory.Delete(_temp, recursive: true);
        }
    }

    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "fixtures", "intel", "software-configurations.trimmed.json");

    private static IReadOnlyList<IntelPackage> Load()
    {
        using var stream = File.OpenRead(Fixture);
        return IntelCatalogParser.Parse(stream);
    }

    [Fact]
    public void Parses_the_real_catalog()
    {
        var packages = Load();
        var graphics = Assert.Single(packages, p => p.Id == 929187);
        Assert.Equal(new DateOnly(2026, 9, 22), graphics.ReleaseDate);
        Assert.Equal("www.intel.com", graphics.InfoUri!.Host);
        Assert.Contains("windows-11-25h2-64", graphics.OperatingSystems);
        Assert.Equal(DriverVersion.Parse("31.0.101.2145"), Assert.Single(graphics.Components).Version);
    }

    [Fact]
    public void Xps_uhd_630_is_recognised_as_intel_and_up_to_date()
    {
        var candidates = IntelCandidateMapper.Map(Load(), Xps9570, [IntelUhd]);
        var analysis = new UpdatePlanner(new SourceDetector(NoWindowsUpdateHistory.Instance)).Analyze(IntelUhd, candidates);

        Assert.Equal(DriverSource.Intel, analysis.Detection.Source);
        Assert.Equal(SourceConfidence.Certain, analysis.Detection.Confidence);
        Assert.Empty(analysis.Updates);
        Assert.All(candidates, c =>
        {
            Assert.True(c.IsInformational);
            Assert.Null(c.DownloadUri);
            Assert.Equal("www.intel.com", c.InfoUri!.Host);
        });
    }

    [Fact]
    public void Wifi_wildcard_subsystem_matches_intel_boards_only()
    {
        var intelBoard = Pci("Intel Wi-Fi", "Net", @"PCI\VEN_8086&DEV_2526&SUBSYS_00148086&REV_29", @"PCI\VEN_8086&DEV_2526&SUBSYS_00148086");
        var oemBoard = Pci("OEM Wi-Fi", "Net", @"PCI\VEN_8086&DEV_2526&SUBSYS_00141028&REV_29", @"PCI\VEN_8086&DEV_2526&SUBSYS_00141028");

        var candidates = IntelCandidateMapper.Map(Load(), Xps9570, [intelBoard, oemBoard]);

        Assert.Contains(candidates, c => c.DeviceInstanceId == intelBoard.InstanceId && c.Version == DriverVersion.Parse("24.90.0.3"));
        Assert.DoesNotContain(candidates, c => c.DeviceInstanceId == oemBoard.InstanceId);
    }

    [Fact]
    public void Lan_npu_masked_and_other_os_packages_are_ignored()
    {
        var lan = Pci("Intel Ethernet", "Net", @"PCI\VEN_8086&DEV_0D4C&SUBSYS_00008086");
        var npu = Pci("Intel NPU", "System", @"PCI\VEN_8086&DEV_7D1D");
        // 6th Gen graphics (31.0.101.2115) has a version mask; DEV_1912 is one of its ids.
        var skylake = Pci("Intel HD Graphics 530", "Display", @"PCI\VEN_8086&DEV_1912&SUBSYS_00000000");
        Assert.Empty(IntelCandidateMapper.Map(Load(), Xps9570, [lan, npu, skylake]));
    }

    [Theory]
    [InlineData(26200, "x64", "windows-11-25h2-64")]
    [InlineData(26100, "x64", "windows-11-24h2-64")]
    [InlineData(29000, "x64", "windows-11-25h2-64")]
    [InlineData(19045, "x64", "windows-10-22h2-64")]
    [InlineData(17763, "x64", null)]
    [InlineData(26200, "arm64", null)]
    public void Maps_windows_build_to_intel_os_id(int build, string arch, string? expected) =>
        Assert.Equal(expected, IntelCandidateMapper.OsId(Xps9570 with { OsVersion = new Version(10, 0, build), Architecture = arch }));

    [Fact]
    public async Task Provider_reads_the_bundle_and_skips_machines_without_intel_devices()
    {
        Directory.CreateDirectory(_temp);
        var zip = Path.Combine(_temp, "bundle.bin");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            archive.CreateEntryFromFile(Fixture, IntelCatalogParser.CatalogEntryName);
        }

        var fetcher = new FileFetcher(zip);
        var provider = new IntelDriverProvider(fetcher);

        var candidates = await provider.GetCandidatesAsync(Xps9570, [IntelUhd], TestContext.Current.CancellationToken);
        Assert.NotEmpty(candidates);
        Assert.Equal(IntelDriverProvider.BundleUri, Assert.Single(fetcher.Requests).Uri);

        var amdOnly = Pci("AMD GPU", "Display", @"PCI\VEN_1002&DEV_73DF");
        Assert.Empty(await provider.GetCandidatesAsync(Xps9570, [amdOnly], TestContext.Current.CancellationToken));
        Assert.Single(fetcher.Requests); // no request to Intel without Intel hardware
    }

    [Theory]
    [InlineData("*")]
    [InlineData("VEN_*")]
    [InlineData("VEN_8086")]
    [InlineData("VEN_8086&DEV_*")]
    public void Vague_detection_values_match_nothing(string fragment) =>
        Assert.Null(IntelCandidateMapper.FindMatch([fragment], [@"PCI\VEN_8086&DEV_3E9B&SUBSYS_087C1028&REV_00"]));

    [Fact]
    public void Display_text_drops_control_and_bidi_characters()
    {
        // ESC is removed, so "[31m" is harmless text, not a colour code.
        Assert.Equal("Intel[31m Graphics", DisplayText.Clean("Intel\u001b[31m Graphics\u202e"));
        Assert.Equal(200, DisplayText.Clean(new string('x', 500)).Length);
    }

    private sealed class FileFetcher(string path) : ICatalogFetcher
    {
        public List<CatalogRequest> Requests { get; } = [];

        public Task<FetchedFile> FetchAsync(CatalogRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new FetchedFile(path, new string('a', 64), false));
        }
    }
}
