using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Sources;

public enum SourceConfidence
{
    /// <summary>Exactly one source matches the installed driver.</summary>
    Certain,

    /// <summary>Several sources match; the highest-priority one is reported.</summary>
    Probable,

    /// <summary>No source matches: the user must confirm before any update.</summary>
    Unknown,
}

/// <param name="Source">Null when <paramref name="Confidence"/> is Unknown.</param>
/// <param name="AlsoMatchedBy">Other sources offering the same installed version (Probable only).</param>
public sealed record SourceDetection(
    DriverSource? Source,
    SourceConfidence Confidence,
    IReadOnlyList<DriverSource> AlsoMatchedBy)
{
    public static readonly SourceDetection Unknown = new(null, SourceConfidence.Unknown, []);
}

/// <summary>
/// Infers where the installed driver came from (SPEC §3.2). Windows does not record it, so we
/// look for the installed version in every source and in the Windows Update history.
/// </summary>
public sealed class SourceDetector(IWindowsUpdateHistory windowsUpdateHistory)
{
    /// <param name="candidates">All candidates of all sources for this device.</param>
    public SourceDetection Detect(Device device, IEnumerable<DriverCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(candidates);

        var installed = device.InstalledDriver;
        if (installed is null)
        {
            return SourceDetection.Unknown;
        }

        var matches = candidates
            .Where(c => c.DeviceInstanceId == device.InstanceId && c.Version == installed.Version)
            .Select(c => c.Source)
            .ToList();

        if (installed.IsInbox || windowsUpdateHistory.WasInstalledByWindowsUpdate(device, installed.Version))
        {
            matches.Add(DriverSource.WindowsUpdate);
        }

        var ordered = matches
            .DistinctBy(s => s.Id)
            .OrderBy(s => s.Priority)
            .ThenBy(s => s.Id, StringComparer.Ordinal)
            .ToList();

        return ordered.Count switch
        {
            0 => SourceDetection.Unknown,
            1 => new SourceDetection(ordered[0], SourceConfidence.Certain, []),
            _ => new SourceDetection(ordered[0], SourceConfidence.Probable, ordered.Skip(1).ToList()),
        };
    }
}
