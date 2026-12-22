using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Providers.Intel;

/// <summary>One Intel package from the Intel Driver &amp; Support Assistant data bundle.</summary>
/// <param name="OperatingSystems">Intel OS ids, e.g. "windows-11-24h2-64".</param>
public sealed record IntelPackage(
    long Id,
    string Name,
    DateOnly? ReleaseDate,
    Uri? InfoUri,
    bool IsBeta,
    IReadOnlyList<string> OperatingSystems,
    IReadOnlyList<IntelComponent> Components);

/// <param name="Version">The INF DriverVer of this component (not the package's display version).</param>
/// <param name="DetectionValues">Hardware id fragments such as "VEN_8086&amp;DEV_3E9B" or
/// "VEN_8086&amp;DEV_02F0&amp;SUBSYS_*8086" ("*" matches any characters).</param>
public sealed record IntelComponent(
    string Category,
    DriverVersion? Version,
    bool HasVersionMask,
    string DetectionType,
    IReadOnlyList<string> DetectionValues);

/// <summary>Parses <c>software-configurations.json</c> (docs/providers/intel.md). Fails closed on schema drift.</summary>
public static partial class IntelCatalogParser
{
    private const long MaxJsonBytes = 16L * 1024 * 1024;
    public const string CatalogEntryName = "software-configurations.json";

    /// <summary>Reads the catalog JSON out of the data bundle (a ZIP), with a size cap.</summary>
    public static IReadOnlyList<IntelPackage> ParseBundle(Stream zip)
    {
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
        var entry = archive.GetEntry(CatalogEntryName)
            ?? throw new InvalidDataException($"The Intel data bundle has no {CatalogEntryName}.");
        if (entry.Length > MaxJsonBytes)
        {
            throw new CatalogIntegrityException($"{CatalogEntryName} is larger than {MaxJsonBytes} bytes.");
        }

        using var json = entry.Open();
        return Parse(json);
    }

    public static IReadOnlyList<IntelPackage> Parse(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("The Intel catalog is not a JSON array.");
        }

        var packages = new List<IntelPackage>();
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var components = item.GetProperty("Components").EnumerateArray().Select(c => new IntelComponent(
                Category: c.GetProperty("Category").GetString() ?? string.Empty,
                Version: ParseVersion(c.GetProperty("Version").GetString()),
                HasVersionMask: c.TryGetProperty("VersionComparisonMask", out var mask) && mask.ValueKind == JsonValueKind.String,
                DetectionType: c.GetProperty("DetectionType").GetString() ?? string.Empty,
                DetectionValues: c.GetProperty("DetectionValues").EnumerateArray().Select(v => v.GetString() ?? string.Empty).ToList()))
                .ToList();
            var operatingSystems = item.GetProperty("Files").EnumerateArray()
                .SelectMany(f => f.GetProperty("OperatingSystems").EnumerateArray().Select(o => o.GetString() ?? string.Empty))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            packages.Add(new IntelPackage(
                Id: item.GetProperty("Id").GetInt64(),
                Name: DisplayText.Clean(item.GetProperty("Name").GetString()),
                ReleaseDate: ParseDate(item.GetProperty("DisplayReleaseDate").GetString()),
                InfoUri: OfficialPage(item.GetProperty("Url").GetString()),
                IsBeta: item.GetProperty("IsBeta").GetBoolean(),
                OperatingSystems: operatingSystems,
                Components: components));
        }

        return packages;
    }

    /// <summary>Numeric prefix only: "32.0.101.9261 WHQL Certified" → 32.0.101.9261.</summary>
    internal static DriverVersion? ParseVersion(string? text) =>
        text is not null && VersionPrefix().Match(text) is { Success: true } match && DriverVersion.TryParse(match.Value, out var version)
            ? version
            : null;

    private static DateOnly? ParseDate(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? DateOnly.FromDateTime(date.UtcDateTime)
            : null;

    /// <summary>Only https pages on www.intel.com are linked; anything else is dropped.</summary>
    private static Uri? OfficialPage(string? text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0
        && uri.Host.Equals("www.intel.com", StringComparison.OrdinalIgnoreCase)
            ? uri
            : null;

    [GeneratedRegex(@"^\d+(\.\d+){1,3}")]
    private static partial Regex VersionPrefix();
}

/// <summary>Turns Intel packages into informational candidates for the scanned devices.</summary>
public static class IntelCandidateMapper
{
    // LAN packages hold dozens of INFs with different versions for the same device, chosen by
    // Intel's own rules DLL; without it we would guess, so LAN is out for now (docs/providers/intel.md).
    private static readonly HashSet<string> Categories = new(StringComparer.OrdinalIgnoreCase) { "Graphics", "Wireless", "Bluetooth" };

    // Windows build → Intel OS release id. Newer builds use the newest known release.
    private static readonly (int Build, string Release)[] Windows11 =
        [(22000, "21h2"), (22621, "22h2"), (22631, "23h2"), (26100, "24h2"), (26200, "25h2")];
    private static readonly (int Build, string Release)[] Windows10 =
        [(19041, "20h1"), (19042, "20h2"), (19043, "21h1"), (19044, "21h2"), (19045, "22h2")];

    public static IReadOnlyList<DriverCandidate> Map(IEnumerable<IntelPackage> packages, SystemInfo system, IReadOnlyList<Device> devices)
    {
        ArgumentNullException.ThrowIfNull(packages);
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(devices);
        if (OsId(system) is not { } osId)
        {
            return [];
        }

        var candidates = new List<DriverCandidate>();
        foreach (var package in packages.Where(p => !p.IsBeta && p.InfoUri is not null
            && p.OperatingSystems.Contains(osId, StringComparer.OrdinalIgnoreCase)))
        {
            foreach (var component in package.Components.Where(c => Categories.Contains(c.Category)
                && c.DetectionType.Equals("Default", StringComparison.OrdinalIgnoreCase)
                && !c.HasVersionMask && c.Version is not null))
            {
                foreach (var device in devices)
                {
                    if (FindMatch(component.DetectionValues, device.HardwareIds) is not { } matched)
                    {
                        continue;
                    }

                    candidates.Add(new DriverCandidate(
                        DeviceInstanceId: device.InstanceId,
                        Source: DriverSource.Intel,
                        Version: component.Version!.Value,
                        ReleaseDate: package.ReleaseDate,
                        PackageId: package.Id.ToString(CultureInfo.InvariantCulture),
                        Title: package.Name,
                        DownloadUri: null,
                        Sha256: null,
                        SizeBytes: null,
                        MatchedId: matched,
                        IsFirmware: false,
                        RequiresReboot: false,
                        InfoUri: package.InfoUri,
                        IsInformational: true));
                }
            }
        }

        return candidates;
    }

    /// <summary>"windows-11-25h2-64" for the scanned machine, or null when Intel has no id for it (ARM64, 32-bit, old builds).</summary>
    internal static string? OsId(SystemInfo system)
    {
        if (!system.Architecture.Equals("x64", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var build = system.OsVersion.Build;
        var (table, name) = build >= 22000 ? (Windows11, "windows-11") : (Windows10, "windows-10");
        var release = table.LastOrDefault(r => build >= r.Build).Release;
        return release is null ? null : $"{name}-{release}-64";
    }

    /// <summary>
    /// A fragment matches a PCI/USB hardware id when every one of its "&amp;"-separated parts equals a
    /// part of the id ("*" = any characters within that part). Returns the matched hardware id.
    /// </summary>
    internal static string? FindMatch(IReadOnlyList<string> fragments, IReadOnlyList<string> hardwareIds)
    {
        foreach (var hardwareId in hardwareIds)
        {
            var slash = hardwareId.IndexOf('\\', StringComparison.Ordinal);
            var bus = slash < 0 ? string.Empty : hardwareId[..slash];
            if (!bus.Equals("PCI", StringComparison.OrdinalIgnoreCase) && !bus.Equals("USB", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var parts = hardwareId[(slash + 1)..].Split('&');
            if (fragments.Any(f => IsSpecific(f) && f.Split('&').All(token => parts.Any(p => PartMatches(token, p)))))
            {
                return hardwareId;
            }
        }

        return null;
    }

    /// <summary>A fragment must name the vendor and the device literally (VEN_+DEV_ or VID_+PID_, no "*"),
    /// so a malformed entry such as "*" cannot attach to every device.</summary>
    internal static bool IsSpecific(string fragment)
    {
        var tokens = fragment.Split('&');
        bool Literal(string prefix) => tokens.Any(t => t.Length > prefix.Length && t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !t.Contains('*', StringComparison.Ordinal));
        return (Literal("VEN_") && Literal("DEV_")) || (Literal("VID_") && Literal("PID_"));
    }

    private static bool PartMatches(string pattern, string value)
    {
        var star = pattern.IndexOf('*', StringComparison.Ordinal);
        if (star < 0)
        {
            return pattern.Equals(value, StringComparison.OrdinalIgnoreCase);
        }

        var prefix = pattern[..star];
        var suffix = pattern[(star + 1)..];
        return !suffix.Contains('*', StringComparison.Ordinal)
            && value.Length >= prefix.Length + suffix.Length
            && value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
    }
}
