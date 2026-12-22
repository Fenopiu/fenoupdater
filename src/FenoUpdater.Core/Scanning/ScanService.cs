using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Models;
using FenoUpdater.Core.Planning;

namespace FenoUpdater.Core.Scanning;

/// <param name="ProviderErrors">Sources that could not be checked. The scan still completes with
/// the others; front ends must show these so the user knows the result is partial.</param>
public sealed record ScanResult(
    SystemInfo System,
    IReadOnlyList<DeviceAnalysis> Devices,
    DateTimeOffset ScannedAt,
    IReadOnlyList<ProviderError> ProviderErrors);

/// <param name="Reason">Why the source failed, for localised messages and scripts.</param>
/// <param name="Detail">Technical detail (English exception text) for logs and <c>--json</c> only.</param>
public sealed record ProviderError(DriverSource Source, ProviderFailure Reason, string Detail);

/// <summary>Stable reasons a source could not be checked. Serialised in JSON: never rename.</summary>
public enum ProviderFailure
{
    /// <summary>A catalog failed a hash, signature or host check and was not used.</summary>
    Integrity,

    /// <summary>The vendor server could not be reached or answered with an error.</summary>
    Network,

    /// <summary>The vendor server did not answer in time.</summary>
    Timeout,

    /// <summary>Anything else (unexpected catalog content, local disk error...).</summary>
    Unexpected,
}

/// <summary>The scan used by both GUI and CLI: devices → candidates from every applicable source → analysis.</summary>
public sealed class ScanService(IDeviceScanner scanner, IEnumerable<IDriverProvider> providers, UpdatePlanner planner, TimeProvider? clock = null)
{
    public async Task<ScanResult> ScanAsync(CancellationToken cancellationToken)
    {
        var system = await scanner.GetSystemInfoAsync(cancellationToken).ConfigureAwait(false);
        var devices = await scanner.GetDevicesAsync(cancellationToken).ConfigureAwait(false);

        var candidates = new List<DriverCandidate>();
        var errors = new List<ProviderError>();
        foreach (var provider in providers.Where(p => p.IsApplicable(system)))
        {
            // Sequential on purpose: few providers, and it keeps vendor servers happy.
            try
            {
                candidates.AddRange(await provider.GetCandidatesAsync(system, devices, cancellationToken).ConfigureAwait(false));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
#pragma warning disable CA1031 // One failing source must not hide the others; the failure is reported.
            catch (Exception ex)
            {
                errors.Add(new ProviderError(provider.Source, Classify(ex), ex.Message));
            }
#pragma warning restore CA1031
        }

        var byDevice = candidates.ToLookup(c => c.DeviceInstanceId, StringComparer.OrdinalIgnoreCase);
        var analyses = devices
            .Select(d => planner.Analyze(d, byDevice[d.InstanceId]))
            .OrderBy(a => a.Device.ClassName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.Device.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ScanResult(system, analyses, (clock ?? TimeProvider.System).GetUtcNow(), errors);
    }

    internal static ProviderFailure Classify(Exception ex) => ex switch
    {
        Catalogs.CatalogIntegrityException => ProviderFailure.Integrity,
        TaskCanceledException or TimeoutException => ProviderFailure.Timeout,
        HttpRequestException or Catalogs.CatalogVerificationUnavailableException => ProviderFailure.Network,
        _ => ProviderFailure.Unexpected,
    };
}
