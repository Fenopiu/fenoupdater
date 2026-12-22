using FenoUpdater.Core.Models;
using FenoUpdater.Core.Sources;

namespace FenoUpdater.Core.Planning;

public enum SkipReason
{
    /// <summary>BIOS/firmware is never part of "Update all" (SPEC §5).</summary>
    Firmware,

    /// <summary>The device has no driver; v1 only updates existing drivers.</summary>
    NoInstalledDriver,

    /// <summary>Newer versions exist only as informational candidates (vendor website, no hash).</summary>
    NotInstallable,
}

/// <param name="ChangesSource">True when the target source differs from the detected one,
/// or the current source is unknown. Such items need explicit confirmation.</param>
public sealed record PlannedUpdate(
    DeviceAnalysis Analysis,
    DriverCandidate Target,
    bool ChangesSource)
{
    public DriverVersion? From => Analysis.Device.InstalledDriver?.Version;

    public bool IsDowngrade => From is { } from && Target.Version < from;

    /// <summary>Firmware must go through the SPEC §5 gates (power, BitLocker, disclaimer).</summary>
    public bool IsFirmware => Target.IsFirmware || Analysis.IsFirmware;
}

public sealed record SkippedUpdate(DeviceAnalysis Analysis, SkipReason Reason);

/// <param name="Items">Safe to install as they are: same source, or a source change the user confirmed.</param>
/// <param name="PendingConfirmation">Would switch source (or the source is unknown) and are not
/// confirmed: show them to the user, never install them from this list (SPEC §3.3).</param>
public sealed record UpdatePlan(
    IReadOnlyList<PlannedUpdate> Items,
    IReadOnlyList<PlannedUpdate> PendingConfirmation,
    IReadOnlyList<SkippedUpdate> Skipped);

/// <summary>Turns scan results into per-device options and update plans (SPEC §3).</summary>
public sealed class UpdatePlanner(SourceDetector sourceDetector)
{
    public DeviceAnalysis Analyze(Device device, IEnumerable<DriverCandidate> allCandidates)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(allCandidates);

        var candidates = allCandidates
            .Where(c => c.DeviceInstanceId == device.InstanceId)
            .DistinctBy(c => (c.Source.Id, c.Version))
            .ToList();
        var detection = sourceDetector.Detect(device, candidates);
        var installed = device.InstalledDriver?.Version;
        var isFirmware = device.ClassName.Equals("Firmware", StringComparison.OrdinalIgnoreCase)
            || candidates.Any(c => c.IsFirmware);

        var newer = candidates.Where(c => installed is null || c.Version > installed.Value).ToList();
        var older = candidates.Where(c => installed is { } v && c.Version < v).ToList();

        // Informational candidates are shown but never chosen as a target (SPEC §2).
        var recommended = newer
            .Where(c => c.IsInstallable)
            .OrderBy(c => c.Source.Priority)
            .ThenByDescending(c => c.Version)
            .FirstOrDefault();
        var newest = newer.OrderByDescending(c => c.Version).FirstOrDefault();
        var sameSourceLatest = detection.Source is { } current
            ? newer.Where(c => c.IsInstallable && c.Source.Id == current.Id).OrderByDescending(c => c.Version).FirstOrDefault()
            : null;

        VersionOption ToOption(DriverCandidate c) => new(
            c,
            IsRecommended: ReferenceEquals(c, recommended),
            IsNewest: newest is not null && c.Version == newest.Version,
            IsFromCurrentSource: detection.Source?.Id == c.Source.Id);

        var updates = newer
            .OrderBy(c => c.Source.Priority)
            .ThenBy(c => c.Source.Id, StringComparer.Ordinal)
            .ThenByDescending(c => c.Version)
            .Select(ToOption)
            .ToList();
        var previous = older
            .OrderByDescending(c => c.Version)
            .ThenBy(c => c.Source.Priority)
            .Select(ToOption)
            .ToList();

        var currentSourceIsInformational = detection.Source is { } detected
            && candidates.Where(c => c.Source.Id == detected.Id).All(c => c.IsInformational);

        return new DeviceAnalysis(device, detection, isFirmware, updates, previous, recommended, sameSourceLatest, currentSourceIsInformational);
    }

    /// <summary>
    /// The generic "Update all": same source as installed; unknown source → recommended version,
    /// which is a source change and lands in <see cref="UpdatePlan.PendingConfirmation"/> unless
    /// its device is in <paramref name="confirmedSourceChanges"/>. Firmware and driverless devices
    /// are skipped. The CLI passes every pending id with <c>--allow-source-change</c>.
    /// </summary>
    public static UpdatePlan PlanUpdateAll(IEnumerable<DeviceAnalysis> analyses, IReadOnlySet<string>? confirmedSourceChanges = null)
    {
        ArgumentNullException.ThrowIfNull(analyses);
        var items = new List<PlannedUpdate>();
        var pending = new List<PlannedUpdate>();
        var skipped = new List<SkippedUpdate>();

        foreach (var analysis in analyses.Where(a => a.HasUpdates))
        {
            if (analysis.IsFirmware)
            {
                skipped.Add(new SkippedUpdate(analysis, SkipReason.Firmware));
            }
            else if (analysis.Device.InstalledDriver is null)
            {
                skipped.Add(new SkippedUpdate(analysis, SkipReason.NoInstalledDriver));
            }
            else if (analysis.Recommended is null && analysis.SameSourceLatest is null)
            {
                skipped.Add(new SkippedUpdate(analysis, SkipReason.NotInstallable));
            }
            else if (analysis.Detection.Confidence == SourceConfidence.Unknown || analysis.CurrentSourceIsInformational)
            {
                var item = new PlannedUpdate(analysis, analysis.Recommended!, ChangesSource: true);
                (confirmedSourceChanges?.Contains(analysis.Device.InstanceId) == true ? items : pending).Add(item);
            }
            else if (analysis.SameSourceLatest is { } target)
            {
                items.Add(new PlannedUpdate(analysis, target, ChangesSource: false));
            }

            // Known source without a newer version from that source: nothing to do automatically.
            // Updates from other sources stay visible and can be chosen per driver.
        }

        return new UpdatePlan(items, pending, skipped);
    }

    /// <summary>"Update to this version" / "Roll back to this version" on a single row.</summary>
    public static PlannedUpdate PlanSingle(DeviceAnalysis analysis, DriverCandidate target)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(target);
        if (target.DeviceInstanceId != analysis.Device.InstanceId)
        {
            throw new ArgumentException("The candidate belongs to a different device.", nameof(target));
        }

        if (!target.IsInstallable)
        {
            throw new ArgumentException("Informational candidates cannot be installed.", nameof(target));
        }

        var changesSource = analysis.Detection.Source?.Id != target.Source.Id;
        return new PlannedUpdate(analysis, target, changesSource);
    }
}
