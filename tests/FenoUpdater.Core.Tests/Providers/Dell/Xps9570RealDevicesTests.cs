using FenoUpdater.Core.Models;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Providers.Dell;
using FenoUpdater.Core.Sources;

namespace FenoUpdater.Core.Tests.Providers.Dell;

/// <summary>
/// The project's Dell XPS 15 9570 test machine (Windows 11, SystemSKUNumber 087C), with the
/// drivers it reported on 2026-12-22 (Win32_PnPSignedDriver), against its real Dell catalog.
/// Less specific ids are the ones Windows lists after the most specific one.
/// </summary>
public class Xps9570RealDevicesTests
{
    private static readonly SystemInfo Xps9570 = new("Dell Inc.", "XPS 15 9570", "087C", new Version(10, 0, 26100), "x64");

    private static Device Dev(string name, string cls, string version, string provider, string inf, params string[] hardwareIds) =>
        new($@"{hardwareIds[0]}\0", name, cls, hardwareIds, [],
            new InstalledDriver(DriverVersion.Parse(version), null, provider, inf, null));

    private static readonly Device Realtek = Dev("Realtek Audio", "MEDIA", "6.0.8991.1", "Realtek Semiconductor Corp.", "oem161.inf",
        @"INTELAUDIO\FUNC_01&VEN_10EC&DEV_0298&SUBSYS_1028087C&REV_1001", @"INTELAUDIO\FUNC_01&VEN_10EC&DEV_0298&SUBSYS_1028087C");

    private static readonly Device Killer = Dev("Killer Wireless-n/a/ac 1535 Wireless Network Adapter", "Net", "12.0.0.1118", "Qualcomm Communications Inc.", "oem98.inf",
        @"PCI\VEN_168C&DEV_003E&SUBSYS_15351A56&REV_32", @"PCI\VEN_168C&DEV_003E&SUBSYS_15351A56");

    private static readonly Device IntelUhd = Dev("Intel(R) UHD Graphics 630", "Display", "31.0.101.2145", "Intel Corporation", "oem5.inf",
        @"PCI\VEN_8086&DEV_3E9B&SUBSYS_087C1028&REV_00", @"PCI\VEN_8086&DEV_3E9B&SUBSYS_087C1028");

    private static readonly Device Nvidia = Dev("NVIDIA GeForce GTX 1050 Ti with Max-Q Design", "Display", "32.0.15.8278", "NVIDIA", "oem40.inf",
        @"PCI\VEN_10DE&DEV_1C8C&SUBSYS_087C1028&REV_A1", @"PCI\VEN_10DE&DEV_1C8C&SUBSYS_087C1028");

    private static DeviceAnalysis Analyze(Device device)
    {
        var candidates = DellCandidateMapper.Map(DellCatalogParserTests.LoadXps9570(), Xps9570, [device]);
        return new UpdatePlanner(new SourceDetector(NoWindowsUpdateHistory.Instance)).Analyze(device, candidates);
    }

    [Fact]
    public void Realtek_audio_is_the_dell_legacy_package_and_up_to_date()
    {
        var analysis = Analyze(Realtek);

        Assert.Equal(DriverSource.Dell, analysis.Detection.Source);
        Assert.Equal(SourceConfidence.Certain, analysis.Detection.Confidence);
        Assert.False(analysis.HasUpdates);
    }

    [Fact]
    public void Killer_wifi_is_the_dell_dch_package_and_up_to_date()
    {
        var analysis = Analyze(Killer);

        Assert.Equal(DriverSource.Dell, analysis.Detection.Source);
        Assert.False(analysis.HasUpdates);
    }

    [Theory]
    [InlineData("intel", "27.20.100.9664")]
    [InlineData("nvidia", "30.0.14.9649")]
    public void Graphics_newer_than_dell_are_unknown_source_with_dell_as_rollback_option(string which, string dellVersion)
    {
        var analysis = Analyze(which == "intel" ? IntelUhd : Nvidia);

        Assert.Equal(SourceConfidence.Unknown, analysis.Detection.Confidence);
        Assert.False(analysis.HasUpdates);
        var previous = Assert.Single(analysis.PreviousVersions);
        Assert.Equal(dellVersion, previous.Candidate.Version.ToString());
        Assert.Equal(DriverSource.Dell, previous.Candidate.Source);
    }

    [Fact]
    public void Windows_10_only_packages_are_not_offered_on_windows_11()
    {
        // 88CX0 (Realtek 6.0.1.8656) lists only Windows 10 codes.
        var candidates = DellCandidateMapper.Map(DellCatalogParserTests.LoadXps9570(), Xps9570, [Realtek]);

        Assert.DoesNotContain(candidates, c => c.PackageId == "88CX0");
        Assert.Contains(candidates, c => c.PackageId == "T2GDD");
    }

    [Fact]
    public void Update_all_has_nothing_to_do_on_this_machine()
    {
        var plan = UpdatePlanner.PlanUpdateAll([Analyze(Realtek), Analyze(Killer), Analyze(IntelUhd), Analyze(Nvidia)]);

        Assert.Empty(plan.Items);
        Assert.Empty(plan.PendingConfirmation);
    }
}
