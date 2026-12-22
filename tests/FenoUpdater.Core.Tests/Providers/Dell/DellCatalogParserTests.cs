using System.Text;
using FenoUpdater.Core.Providers.Dell;

namespace FenoUpdater.Core.Tests.Providers.Dell;

public class DellCatalogParserTests
{
    internal static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", "dell", name);

    internal static IReadOnlyList<DellComponent> LoadCatalog(string name = "XPS_Notebook_0C87.trimmed.xml")
    {
        using var stream = File.OpenRead(Fixture(name));
        return DellCatalogParser.ParseCatalog(stream);
    }

    internal static IReadOnlyList<DellComponent> LoadXps9570() => LoadCatalog("XPS_Notebook_087C.trimmed.xml");

    [Fact]
    public void Legacy_supported_devices_are_read_when_there_is_no_dch_list()
    {
        var realtek = LoadXps9570().Single(c => c.ReleaseId == "T2GDD");

        var inf = Assert.Single(realtek.Inf);
        Assert.Equal(DellInf.Legacy, inf.InfType);
        Assert.Null(inf.Version);
        Assert.Contains(@"PCI\VEN_10EC&DEV_0298&SUBSYS_087C1028", inf.HardwareIds);
        // HD Audio codecs: same PCIInfo, reversed SUBSYS order, as Windows reports them.
        Assert.Contains(@"INTELAUDIO\FUNC_01&VEN_10EC&DEV_0298&SUBSYS_1028087C", inf.HardwareIds);
        Assert.Contains(@"HDAUDIO\FUNC_01&VEN_10EC&DEV_0298&SUBSYS_1028087C", inf.HardwareIds);
    }

    [Fact]
    public void Dch_packages_never_get_legacy_entries()
    {
        var killer = LoadXps9570().Single(c => c.ReleaseId == "4FFJF");

        Assert.NotEmpty(killer.Inf);
        Assert.DoesNotContain(killer.Inf, i => i.InfType == DellInf.Legacy);
    }

    [Fact]
    public void Legacy_entry_without_pci_info_has_no_ids()
    {
        var usbAudio = LoadXps9570().Single(c => c.ReleaseId == "CCGX7");

        Assert.All(usbAudio.Inf, i => Assert.Empty(i.HardwareIds));
    }

    [Fact]
    public void Index_finds_the_per_model_catalog_by_system_id()
    {
        using var stream = File.OpenRead(Fixture("CatalogIndexPC.trimmed.xml"));

        var index = DellCatalogParser.ParseIndex(stream);
        var entry = index.FindBySystemId("0c87");

        Assert.Equal("2026.12.18", index.Version);
        Assert.Equal(3, index.Entries.Count);
        Assert.Equal("9570", index.FindBySystemId("087C")?.ModelName); // name alone is not enough to find a model
        Assert.NotNull(entry);
        Assert.Equal("XPS 13 9340", entry.ModelName);
        Assert.Equal(new Uri("https://downloads.dell.com/FOLDER15361626M/1/XPS_Notebook_0C87.cab"), entry.CatalogUri);
        Assert.Equal("31e99a09e0cd39b82b194eab6c691efc16042a3fd99b80fefcdc93a20e82eaba", entry.Sha256);
        Assert.Null(index.FindBySystemId("FFFF"));
    }

    [Fact]
    public void Parses_all_components_of_the_real_catalog()
    {
        var components = LoadCatalog();

        Assert.Equal(["D8XNH", "K2KXT", "W37H4", "G98DW", "7366F", "441PD"], components.Select(c => c.ReleaseId));
    }

    [Fact]
    public void Bios_component_is_firmware_with_hash_size_and_url()
    {
        var bios = LoadCatalog().Single(c => c.ReleaseId == "D8XNH");

        Assert.True(bios.IsFirmware);
        Assert.Equal("BIOS", bios.ComponentType);
        Assert.Equal("1.12.0", bios.VendorVersion);
        Assert.Equal(27_432_064, bios.Size);
        Assert.Equal("59c67910da5932058432f03e8140e1da5e1e110e92048f7e14e245ee9c1ed9ef", bios.Sha256);
        Assert.Equal(new Uri("https://downloads.dell.com/FOLDER12359549M/1/XPS_9340_1.12.0.exe"), bios.DownloadUri);
        Assert.Empty(bios.OperatingSystems);
    }

    [Fact]
    public void Pci_info_is_rebuilt_as_hardware_ids_and_inf_versions_differ_from_package_version()
    {
        var wifi = LoadCatalog().Single(c => c.ReleaseId == "W37H4");
        var baseInf = wifi.Inf.First(i => i.InfType == "base");

        Assert.Equal("35.24.1298", wifi.VendorVersion); // package version
        Assert.Equal("23.30.0.6", baseInf.Version);     // what Windows reports as DriverVersion
        Assert.Contains(@"PCI\VEN_8086&DEV_51F0&SUBSYS_16511A56", baseInf.HardwareIds);
        Assert.Contains(wifi.Inf, i => i.HardwareIds.Contains(@"SWC\VID_8086&PID_PIE&SID_0001"));
    }

    [Fact]
    public void Pci_info_alone_is_enough_for_hardware_ids()
    {
        // Realtek Audio has no <Generic> ids at all: its ids come only from <PCIInfo>.
        var audio = LoadCatalog().Single(c => c.ReleaseId == "441PD");

        var inf = Assert.Single(audio.Inf);
        Assert.Contains(@"PCI\VEN_025D&DEV_1318&SUBSYS_0C871028", inf.HardwareIds);
    }

    [Fact]
    public void Utf16_catalog_as_published_by_dell_is_parsed()
    {
        var utf8 = File.ReadAllText(Fixture("XPS_Notebook_0C87.trimmed.xml"))
            .Replace("encoding=\"utf-8\"", "encoding=\"utf-16\"", StringComparison.Ordinal);
        using var stream = new MemoryStream(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(utf8)).ToArray());

        Assert.Equal(6, DellCatalogParser.ParseCatalog(stream).Count);
    }

    [Fact]
    public void Payloads_on_other_hosts_are_dropped()
    {
        const string xml = """
            <Manifest baseLocation="evil.example.com" xmlns="openmanage/cm/dm">
              <SoftwareComponent releaseID="X" vendorVersion="1.0" path="a/b.exe" />
            </Manifest>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

        Assert.Empty(DellCatalogParser.ParseCatalog(stream));
    }

    [Theory]
    [InlineData("downloads.dell.com", "FOLDER1/1/a.exe", true)]
    [InlineData("downloads.dell.com", "/FOLDER1/1/a.exe", true)]
    [InlineData("evil.example.com", "a.exe", false)]
    [InlineData("downloads.dell.com:8080", "a.exe", false)]
    [InlineData("downloads.dell.com/#", "a.exe", false)]
    [InlineData("evil.com@downloads.dell.com", "a.exe", false)]
    [InlineData("downloads.dell.com", "//evil.com/a.exe", true)] // becomes downloads.dell.com/evil.com/a.exe
    [InlineData("downloads.dell.com", "../../a.exe", false)]
    [InlineData("downloads.dell.com", "a.exe?x=1", false)]
    [InlineData("downloads.dell.com", "a.exe#x", false)]
    [InlineData("downloads.dell.com", "%2F%2Fevil.com/a.exe", false)]
    [InlineData("downloads.dell.com", @"\\evil.com\a.exe", false)]
    [InlineData("downloads.dell.com", "a\tb.exe", false)]
    [InlineData("downloads.dell.com", "", false)]
    public void Download_urls_are_pinned_to_dell_over_https(string baseLocation, string path, bool allowed)
    {
        var uri = DellCatalogParser.BuildUri(baseLocation, path);

        Assert.Equal(allowed, uri is not null);
        if (uri is not null)
        {
            Assert.Equal("https", uri.Scheme);
            Assert.Equal("downloads.dell.com", uri.Host);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("<Cryptography><Hash algorithm=\"MD5\">5b9ccaa5e9fa17e787ec04dc2c5813c9</Hash></Cryptography>")]
    [InlineData("<Cryptography><Hash algorithm=\"SHA256\">not-a-hash</Hash></Cryptography>")]
    public void Components_without_a_valid_sha256_are_dropped(string cryptography)
    {
        var xml = $"""
            <Manifest baseLocation="downloads.dell.com" xmlns="openmanage/cm/dm">
              <SoftwareComponent releaseID="X" vendorVersion="1.0" path="a/b.exe">{cryptography}</SoftwareComponent>
            </Manifest>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

        Assert.Empty(DellCatalogParser.ParseCatalog(stream));
    }

    [Fact]
    public void Dtd_is_rejected()
    {
        const string xml = """<?xml version="1.0"?><!DOCTYPE x [<!ENTITY e "boom">]><Manifest xmlns="openmanage/cm/dm" />""";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

        Assert.ThrowsAny<System.Xml.XmlException>(() => DellCatalogParser.ParseCatalog(stream));
    }
}
