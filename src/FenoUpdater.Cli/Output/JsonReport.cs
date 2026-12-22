using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Scanning;

namespace FenoUpdater.Cli.Output;

/// <summary>
/// Machine-readable scan output (<c>--json</c>). Keys are English and stable: they are a public
/// contract for scripts, never localised.
/// </summary>
internal static class JsonReport
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        // Console output, not HTML: keep '&' and '\\' readable in PnP ids.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static void Write(TextWriter output, ScanResult result, bool showAll)
    {
        var plan = UpdatePlanner.PlanUpdateAll(result.Devices);
        var planned = plan.Items.Concat(plan.PendingConfirmation).ToDictionary(i => i.Analysis.Device.InstanceId, StringComparer.OrdinalIgnoreCase);

        var dto = new
        {
            schemaVersion = 1,
            scannedAt = result.ScannedAt,
            system = result.System,
            updatesAvailable = plan.Items.Count + plan.PendingConfirmation.Count,
            needsSourceChangeConfirmation = plan.PendingConfirmation.Count,
            partial = result.ProviderErrors.Count > 0,
            sourceErrors = result.ProviderErrors.Select(e => new { source = e.Source.Id, code = e.Reason, detail = e.Detail }),
            devices = result.Devices.Where(a => showAll || a.HasUpdates).Select(a => new
            {
                instanceId = a.Device.InstanceId,
                name = a.Device.Name,
                @class = a.Device.ClassName,
                hardwareIds = a.Device.HardwareIds,
                isFirmware = a.IsFirmware,
                installed = a.Device.InstalledDriver is { } d
                    ? new { version = d.Version.ToString(), date = d.Date, provider = d.ProviderName, inf = d.InfName, signer = d.Signer }
                    : null,
                source = a.Detection.Source?.Id,
                sourceConfidence = a.Detection.Confidence,
                sourceAlsoMatchedBy = a.Detection.AlsoMatchedBy.Select(s => s.Id),
                updateAllTarget = planned.TryGetValue(a.Device.InstanceId, out var p)
                    ? new { version = p.Target.Version.ToString(), source = p.Target.Source.Id, changesSource = p.ChangesSource }
                    : null,
                updates = a.Updates.Select(Option),
                previousVersions = a.PreviousVersions.Select(Option),
            }),
        };

        output.WriteLine(JsonSerializer.Serialize(dto, Options));
    }

    private static object Option(VersionOption o) => new
    {
        version = o.Candidate.Version.ToString(),
        source = o.Candidate.Source.Id,
        releaseDate = o.Candidate.ReleaseDate,
        packageId = o.Candidate.PackageId,
        recommended = o.IsRecommended,
        newest = o.IsNewest,
        sameSource = o.IsFromCurrentSource,
        installable = o.Candidate.IsInstallable,
        infoUrl = o.Candidate.InfoUri,
    };
}
