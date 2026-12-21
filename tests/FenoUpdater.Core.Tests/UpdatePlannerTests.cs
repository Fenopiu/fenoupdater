using FenoUpdater.Core.Models;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Sources;
using static FenoUpdater.Core.Tests.TestData;

namespace FenoUpdater.Core.Tests;

public class UpdatePlannerTests
{
    private static readonly UpdatePlanner Planner = new(new SourceDetector(new FakeWindowsUpdateHistory()));

    // The SPEC §3 example: Dell 23.30 installed; Dell 23.40, WU 23.45, Intel 23.60 available.
    private static readonly DriverCandidate[] WifiCatalog =
    [
        Candidate(DriverSource.Dell, "23.20.0.0"),
        Candidate(DriverSource.Dell, "23.30.0.0"),
        Candidate(DriverSource.Dell, "23.40.0.0"),
        Candidate(DriverSource.WindowsUpdate, "23.45.0.0"),
        Candidate(DriverSource.Intel, "23.60.0.0"),
    ];

    [Fact]
    public void Updates_are_ordered_by_source_priority_then_version()
    {
        var analysis = Planner.Analyze(Wifi("23.30.0.0"), WifiCatalog);

        Assert.Equal(["dell", "wu", "intel"], analysis.Updates.Select(o => o.Candidate.Source.Id));
    }

    [Fact]
    public void Recommended_is_pc_maker_and_newest_is_flagged_separately()
    {
        var analysis = Planner.Analyze(Wifi("23.30.0.0"), WifiCatalog);

        var recommended = Assert.Single(analysis.Updates, o => o.IsRecommended);
        var newest = Assert.Single(analysis.Updates, o => o.IsNewest);
        Assert.Equal("23.40.0.0", recommended.Candidate.Version.ToString());
        Assert.Equal("23.60.0.0", newest.Candidate.Version.ToString());
    }

    [Fact]
    public void Older_versions_are_offered_as_previous_versions()
    {
        var analysis = Planner.Analyze(Wifi("23.30.0.0"), WifiCatalog);

        var previous = Assert.Single(analysis.PreviousVersions);
        Assert.Equal("23.20.0.0", previous.Candidate.Version.ToString());
    }

    [Theory]
    [InlineData("23.30.0.0", null, "dell", "23.40.0.0")]      // installed from Dell → latest Dell
    [InlineData("23.42.0.0", "23.42.0.0", "wu", "23.45.0.0")] // installed by WU → latest WU
    public void Update_all_stays_on_the_current_source(string installed, string? wuHistory, string expectedSource, string expectedVersion)
    {
        var planner = new UpdatePlanner(new SourceDetector(wuHistory is null ? new FakeWindowsUpdateHistory() : new FakeWindowsUpdateHistory(wuHistory)));
        var analysis = planner.Analyze(Wifi(installed), WifiCatalog);

        var item = Assert.Single(UpdatePlanner.PlanUpdateAll([analysis]).Items);

        Assert.Equal(expectedSource, item.Target.Source.Id);
        Assert.Equal(expectedVersion, item.Target.Version.ToString());
        Assert.False(item.ChangesSource);
    }

    [Fact]
    public void Update_all_from_component_maker_stays_on_component_maker()
    {
        var catalog = WifiCatalog.Append(Candidate(DriverSource.Intel, "23.50.0.0")).ToArray();
        var analysis = Planner.Analyze(Wifi("23.50.0.0"), catalog);

        var item = Assert.Single(UpdatePlanner.PlanUpdateAll([analysis]).Items);

        Assert.Equal("intel", item.Target.Source.Id);
        Assert.Equal("23.60.0.0", item.Target.Version.ToString());
    }

    [Fact]
    public void Known_source_without_newer_version_is_not_switched_automatically()
    {
        var analysis = Planner.Analyze(Wifi("23.40.0.0"), WifiCatalog); // latest Dell installed

        var plan = UpdatePlanner.PlanUpdateAll([analysis]);

        Assert.True(analysis.HasUpdates); // WU and Intel still shown
        Assert.Empty(plan.Items);
    }

    [Fact]
    public void Unknown_source_targets_recommended_and_waits_for_confirmation()
    {
        var analysis = Planner.Analyze(Wifi("23.35.0.0"), WifiCatalog);

        var plan = UpdatePlanner.PlanUpdateAll([analysis]);

        Assert.Equal(SourceConfidence.Unknown, analysis.Detection.Confidence);
        Assert.Empty(plan.Items); // never installable without confirmation
        var pending = Assert.Single(plan.PendingConfirmation);
        Assert.True(pending.ChangesSource);
        Assert.Equal("dell", pending.Target.Source.Id);
    }

    [Fact]
    public void Confirmed_source_change_becomes_installable()
    {
        var analysis = Planner.Analyze(Wifi("23.35.0.0"), WifiCatalog);

        var plan = UpdatePlanner.PlanUpdateAll([analysis], new HashSet<string> { WifiId });

        Assert.Single(plan.Items);
        Assert.Empty(plan.PendingConfirmation);
    }

    [Fact]
    public void Firmware_is_never_in_update_all()
    {
        var bios = new Device("ACPI\\BIOS", "System Firmware", "Firmware", ["UEFI\\RES_{00000000}"], [],
            new InstalledDriver(DriverVersion.Parse("1.10.0"), null, "Dell Inc.", "oem7.inf", null));
        var analysis = Planner.Analyze(bios, [Candidate(DriverSource.Dell, "1.12.0", deviceId: "ACPI\\BIOS", firmware: true)]);

        var plan = UpdatePlanner.PlanUpdateAll([analysis]);

        Assert.Empty(plan.Items);
        Assert.Empty(plan.PendingConfirmation);
        Assert.Equal(SkipReason.Firmware, Assert.Single(plan.Skipped).Reason);
        Assert.True(UpdatePlanner.PlanSingle(analysis, analysis.Updates[0].Candidate).IsFirmware);
    }

    [Fact]
    public void Single_choice_from_other_source_is_a_source_change_and_rollback_is_a_downgrade()
    {
        var analysis = Planner.Analyze(Wifi("23.30.0.0"), WifiCatalog);

        var intel = UpdatePlanner.PlanSingle(analysis, analysis.Updates.Last().Candidate);
        var rollback = UpdatePlanner.PlanSingle(analysis, analysis.PreviousVersions[0].Candidate);

        Assert.True(intel.ChangesSource);
        Assert.False(intel.IsDowngrade);
        Assert.False(rollback.ChangesSource);
        Assert.True(rollback.IsDowngrade);
    }
}
