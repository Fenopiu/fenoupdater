using FenoUpdater.Core.Models;
using FenoUpdater.Core.Sources;
using static FenoUpdater.Core.Tests.TestData;

namespace FenoUpdater.Core.Tests;

public class SourceDetectorTests
{
    private static SourceDetector Detector(params string[] wuHistory) => new(new FakeWindowsUpdateHistory(wuHistory));

    [Fact]
    public void Single_catalog_match_is_certain()
    {
        var result = Detector().Detect(Wifi("23.30.0.0"), [Candidate(DriverSource.Dell, "23.30.0.0"), Candidate(DriverSource.Dell, "23.40.0.0")]);

        Assert.Equal(DriverSource.Dell, result.Source);
        Assert.Equal(SourceConfidence.Certain, result.Confidence);
    }

    [Fact]
    public void Same_version_in_pc_maker_and_component_maker_is_probable_pc_maker()
    {
        var result = Detector().Detect(Wifi("23.30.0.0"), [Candidate(DriverSource.Intel, "23.30.0.0"), Candidate(DriverSource.Dell, "23.30.0.0")]);

        Assert.Equal(DriverSource.Dell, result.Source);
        Assert.Equal(SourceConfidence.Probable, result.Confidence);
        Assert.Equal([DriverSource.Intel], result.AlsoMatchedBy);
    }

    [Fact]
    public void Windows_update_history_identifies_wu()
    {
        var result = Detector("23.40.0.0").Detect(Wifi("23.40.0.0"), [Candidate(DriverSource.Dell, "23.30.0.0")]);

        Assert.Equal(DriverSource.WindowsUpdate, result.Source);
        Assert.Equal(SourceConfidence.Certain, result.Confidence);
    }

    [Fact]
    public void Inbox_driver_counts_as_windows_update()
    {
        var device = Wifi("21.0.0.1", provider: "Microsoft", inf: "netwtw10.inf");

        var result = Detector().Detect(device, []);

        Assert.True(device.InstalledDriver!.IsInbox);
        Assert.Equal(DriverSource.WindowsUpdate, result.Source);
    }

    [Fact]
    public void No_match_is_unknown()
    {
        var result = Detector().Detect(Wifi("22.0.0.0"), [Candidate(DriverSource.Dell, "23.30.0.0")]);

        Assert.Equal(SourceConfidence.Unknown, result.Confidence);
        Assert.Null(result.Source);
    }

    [Fact]
    public void Candidates_of_other_devices_are_ignored()
    {
        var result = Detector().Detect(Wifi("23.30.0.0"), [Candidate(DriverSource.Dell, "23.30.0.0", deviceId: "OTHER")]);

        Assert.Equal(SourceConfidence.Unknown, result.Confidence);
    }
}
