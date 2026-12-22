using FenoUpdater.Core.Models;
using FenoUpdater.Core.Sources;

namespace FenoUpdater.Core.Planning;

/// <summary>One selectable version in a device row.</summary>
/// <param name="IsRecommended">From the highest-priority source (PC maker → WU → component maker).</param>
/// <param name="IsNewest">Highest version number among all sources.</param>
/// <param name="IsFromCurrentSource">Same source as the installed driver.</param>
public sealed record VersionOption(
    DriverCandidate Candidate,
    bool IsRecommended,
    bool IsNewest,
    bool IsFromCurrentSource);

/// <summary>Everything the GUI/CLI shows for one device.</summary>
/// <param name="Updates">Newer than installed, in display order: source priority, then version descending.</param>
/// <param name="PreviousVersions">Older than installed (downgrade), version descending.</param>
/// <param name="SameSourceLatest">Target of the generic "Update" button, or null.</param>
/// <param name="CurrentSourceIsInformational">The detected source publishes this device's versions only
/// for information (Intel, NVIDIA): "Update all" cannot stay on it, so an installable update from
/// another source is offered as a source change, exactly as for an unknown source.</param>
public sealed record DeviceAnalysis(
    Device Device,
    SourceDetection Detection,
    bool IsFirmware,
    IReadOnlyList<VersionOption> Updates,
    IReadOnlyList<VersionOption> PreviousVersions,
    DriverCandidate? Recommended,
    DriverCandidate? SameSourceLatest,
    bool CurrentSourceIsInformational = false)
{
    public bool HasUpdates => Updates.Count > 0;
}
