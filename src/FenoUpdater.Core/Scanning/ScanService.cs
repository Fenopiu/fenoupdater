using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Models;
using FenoUpdater.Core.Planning;

namespace FenoUpdater.Core.Scanning;

public sealed record ScanResult(SystemInfo System, IReadOnlyList<DeviceAnalysis> Devices, DateTimeOffset ScannedAt);

/// <summary>The scan used by both GUI and CLI: devices → candidates from every applicable source → analysis.</summary>
public sealed class ScanService(IDeviceScanner scanner, IEnumerable<IDriverProvider> providers, UpdatePlanner planner, TimeProvider? clock = null)
{
    public async Task<ScanResult> ScanAsync(CancellationToken cancellationToken)
    {
        var system = await scanner.GetSystemInfoAsync(cancellationToken).ConfigureAwait(false);
        var devices = await scanner.GetDevicesAsync(cancellationToken).ConfigureAwait(false);

        var candidates = new List<DriverCandidate>();
        foreach (var provider in providers.Where(p => p.IsApplicable(system)))
        {
            // Sequential on purpose: few providers, and it keeps vendor servers happy.
            candidates.AddRange(await provider.GetCandidatesAsync(system, devices, cancellationToken).ConfigureAwait(false));
        }

        var byDevice = candidates.ToLookup(c => c.DeviceInstanceId, StringComparer.OrdinalIgnoreCase);
        var analyses = devices
            .Select(d => planner.Analyze(d, byDevice[d.InstanceId]))
            .OrderBy(a => a.Device.ClassName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.Device.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ScanResult(system, analyses, (clock ?? TimeProvider.System).GetUtcNow());
    }
}
