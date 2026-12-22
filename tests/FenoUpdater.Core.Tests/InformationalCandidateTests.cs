using FenoUpdater.Core.Models;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Sources;
using static FenoUpdater.Core.Tests.TestData;

namespace FenoUpdater.Core.Tests;

/// <summary>SPEC §2: component-maker versions without a published SHA-256 are shown, never installed.</summary>
public class InformationalCandidateTests
{
    private static readonly UpdatePlanner Planner = new(new SourceDetector(new FakeWindowsUpdateHistory()));

    [Fact]
    public void Informational_candidate_has_no_hash_and_no_download()
    {
        var info = InfoCandidate(DriverSource.Intel, "23.60.0.0");
        Assert.False(info.IsInstallable);
        Assert.Null(info.Sha256);
        Assert.Null(info.DownloadUri);
    }

    [Fact]
    public void Informational_candidate_cannot_carry_a_download_or_a_hash()
    {
        var info = InfoCandidate(DriverSource.Intel, "23.60.0.0");
        Assert.Throws<ArgumentException>(() => info with { DownloadUri = new Uri("https://downloadmirror.intel.com/x.exe") });
        Assert.Throws<ArgumentException>(() => info with { Sha256 = new string('a', 64) });
    }

    [Fact]
    public void Informational_flag_cannot_be_removed_to_make_it_installable()
    {
        var info = InfoCandidate(DriverSource.Nvidia, "32.0.15.8278");
        Assert.Throws<ArgumentException>(() => info with { IsInformational = false });
    }

    [Fact]
    public void Installed_version_found_only_in_an_informational_catalog_gives_a_certain_source()
    {
        var analysis = Planner.Analyze(Wifi("23.60.0.0"), [InfoCandidate(DriverSource.Intel, "23.60.0.0")]);
        Assert.Equal(DriverSource.Intel, analysis.Detection.Source);
        Assert.Equal(SourceConfidence.Certain, analysis.Detection.Confidence);
    }

    [Fact]
    public void Informational_versions_are_listed_but_never_recommended_or_targeted()
    {
        var analysis = Planner.Analyze(Wifi("23.60.0.0"), [
            InfoCandidate(DriverSource.Intel, "23.60.0.0"),
            InfoCandidate(DriverSource.Intel, "23.70.0.0"),
        ]);

        var option = Assert.Single(analysis.Updates);
        Assert.False(option.Candidate.IsInstallable);
        Assert.False(option.IsRecommended);
        Assert.Null(analysis.Recommended);
        Assert.Null(analysis.SameSourceLatest);
    }

    [Fact]
    public void Update_all_skips_devices_whose_newer_versions_are_all_informational()
    {
        var analysis = Planner.Analyze(Wifi("23.30.0.0"), [InfoCandidate(DriverSource.Intel, "23.70.0.0")]);
        var plan = UpdatePlanner.PlanUpdateAll([analysis], new HashSet<string>([analysis.Device.InstanceId]));

        Assert.Empty(plan.Items);
        Assert.Empty(plan.PendingConfirmation);
        Assert.Equal(SkipReason.NotInstallable, Assert.Single(plan.Skipped).Reason);
    }

    [Fact]
    public void Installable_versions_still_win_when_both_kinds_exist()
    {
        var analysis = Planner.Analyze(Wifi("23.30.0.0"), [
            Candidate(DriverSource.Dell, "23.30.0.0"),
            Candidate(DriverSource.Dell, "23.40.0.0"),
            InfoCandidate(DriverSource.Intel, "23.70.0.0"),
        ]);
        var plan = UpdatePlanner.PlanUpdateAll([analysis]);

        Assert.Equal("23.40.0.0", Assert.Single(plan.Items).Target.Version.ToString());
        Assert.Contains(analysis.Updates, o => o.IsNewest && o.Candidate.IsInformational);
    }

    [Fact]
    public void Single_update_to_an_informational_version_is_refused()
    {
        var info = InfoCandidate(DriverSource.Intel, "23.70.0.0");
        var analysis = Planner.Analyze(Wifi("23.30.0.0"), [info]);
        Assert.Throws<ArgumentException>(() => UpdatePlanner.PlanSingle(analysis, info));
    }

    [Fact]
    public void Changing_the_source_with_a_with_expression_is_validated_too()
    {
        var wu = Candidate(DriverSource.WindowsUpdate, "23.45.0.0") with { Sha256 = null };
        Assert.Throws<ArgumentException>(() => wu with { Source = DriverSource.Dell });
    }

    [Theory]
    [InlineData("http://www.intel.com/page")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("ms-settings:windowsupdate")]
    [InlineData("https://user@www.intel.com/page")]
    public void Vendor_page_must_be_a_plain_https_link(string link)
    {
        var info = InfoCandidate(DriverSource.Intel, "23.60.0.0");
        Assert.Throws<ArgumentException>(() => info with { InfoUri = new Uri(link) });
    }

    [Fact]
    public void Source_known_only_from_vendor_info_still_offers_another_sources_update_as_a_source_change()
    {
        // Installed 23.60 matches only Intel's informational list; Dell has an installable 23.70.
        var analysis = Planner.Analyze(Wifi("23.60.0.0"), [
            InfoCandidate(DriverSource.Intel, "23.60.0.0"),
            Candidate(DriverSource.Dell, "23.70.0.0"),
        ]);
        Assert.Equal(DriverSource.Intel, analysis.Detection.Source);

        var plan = UpdatePlanner.PlanUpdateAll([analysis]);
        var pending = Assert.Single(plan.PendingConfirmation);
        Assert.True(pending.ChangesSource);
        Assert.Equal(DriverSource.Dell, pending.Target.Source);
        Assert.Empty(plan.Items);
    }
}
