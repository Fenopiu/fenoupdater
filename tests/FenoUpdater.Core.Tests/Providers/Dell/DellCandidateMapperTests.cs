using FenoUpdater.Core.Models;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Providers.Dell;
using FenoUpdater.Core.Sources;

namespace FenoUpdater.Core.Tests.Providers.Dell;

public class DellCandidateMapperTests
{
    private static readonly SystemInfo Xps9340Win11 = new("Dell Inc.", "XPS 13 9340", "0C87", new Version(10, 0, 26100), "x64");

    // Hardware ids as Windows reports them for an Intel AX211 with Dell subsystem 1651/1A56.
    private static Device Wifi(string installedVersion) => new(
        @"PCI\VEN_8086&DEV_51F0&SUBSYS_16511A56&REV_01\3&11583659&0&A3",
        "Intel(R) Wi-Fi 6E AX211 160MHz",
        "Net",
        [@"PCI\VEN_8086&DEV_51F0&SUBSYS_16511A56&REV_01", @"PCI\VEN_8086&DEV_51F0&SUBSYS_16511A56", @"PCI\VEN_8086&DEV_51F0&CC_028000", @"PCI\VEN_8086&DEV_51F0&CC_0280"],
        [@"PCI\VEN_8086&DEV_51F0&REV_01", @"PCI\VEN_8086&DEV_51F0", @"PCI\VEN_8086&CC_028000", @"PCI\VEN_8086"],
        new InstalledDriver(DriverVersion.Parse(installedVersion), new DateOnly(2025, 3, 1), "Intel", "oem42.inf", null));

    [Fact]
    public void Maps_wifi_packages_by_pci_hardware_id_using_inf_versions()
    {
        var candidates = DellCandidateMapper.Map(DellCatalogParserTests.LoadCatalog(), Xps9340Win11, [Wifi("23.30.0.6")]);

        Assert.Equal(
            [("W37H4", "23.30.0.6"), ("G98DW", "23.60.1.2")],
            candidates.Select(c => (c.PackageId, c.Version.ToString())));
        Assert.All(candidates, c => Assert.Equal(@"PCI\VEN_8086&DEV_51F0&SUBSYS_16511A56", c.MatchedId));
        Assert.All(candidates, c => Assert.False(c.IsFirmware));
    }

    [Fact]
    public void Windows_10_x64_is_supported_but_arm64_windows_10_is_not()
    {
        var win10 = Xps9340Win11 with { OsVersion = new Version(10, 0, 19045) };
        var arm10 = win10 with { Architecture = "arm64" };

        Assert.NotEmpty(DellCandidateMapper.Map(DellCatalogParserTests.LoadCatalog(), win10, [Wifi("23.30.0.6")]));
        Assert.Empty(DellCandidateMapper.Map(DellCatalogParserTests.LoadCatalog(), arm10, [Wifi("23.30.0.6")]));
    }

    [Theory]
    [InlineData("Dell Inc.", null)]
    [InlineData("Dell Inc.", "")]
    [InlineData("HP", "0C87")]
    public void Unidentified_or_non_dell_machines_get_nothing(string manufacturer, string? sku)
    {
        var system = Xps9340Win11 with { Manufacturer = manufacturer, SystemSku = sku };

        Assert.Empty(DellCandidateMapper.Map(DellCatalogParserTests.LoadCatalog(), system, [Wifi("23.30.0.6")]));
    }

    [Fact]
    public void Other_dell_models_get_nothing()
    {
        var latitude = Xps9340Win11 with { SystemSku = "0C0B" };

        Assert.Empty(DellCandidateMapper.Map(DellCatalogParserTests.LoadCatalog(), latitude, [Wifi("23.30.0.6")]));
    }

    [Fact]
    public void End_to_end_installed_dell_wifi_is_detected_as_dell_and_updated_from_dell()
    {
        var device = Wifi("23.30.0.6");
        var candidates = DellCandidateMapper.Map(DellCatalogParserTests.LoadCatalog(), Xps9340Win11, [device]);
        var planner = new UpdatePlanner(new SourceDetector(NoWindowsUpdateHistory.Instance));

        var analysis = planner.Analyze(device, candidates);
        var item = Assert.Single(UpdatePlanner.PlanUpdateAll([analysis]).Items);

        Assert.Equal(DriverSource.Dell, analysis.Detection.Source);
        Assert.Equal(SourceConfidence.Certain, analysis.Detection.Confidence);
        Assert.Equal("23.60.1.2", item.Target.Version.ToString());
        Assert.Equal("G98DW", item.Target.PackageId);
        Assert.False(item.ChangesSource);
    }
}
