namespace FenoUpdater.Core.Models;

/// <summary>A driver or firmware version offered by a source for a specific device.</summary>
/// <param name="DeviceInstanceId">The device this candidate was matched to.</param>
/// <param name="PackageId">Source-specific package id (Dell release id, HP SoftPaq number, WU update id).</param>
/// <param name="Sha256">Expected SHA-256 of the download, lower-case hex. Null only for
/// sources that verify integrity themselves (Windows Update); such files are never installed by us.</param>
/// <param name="MatchedId">The hardware or compatible id that produced the match.</param>
public sealed record DriverCandidate(
    string DeviceInstanceId,
    DriverSource Source,
    DriverVersion Version,
    DateOnly? ReleaseDate,
    string PackageId,
    string Title,
    Uri? DownloadUri,
    string? Sha256,
    long? SizeBytes,
    string MatchedId,
    bool IsFirmware,
    bool RequiresReboot)
{
    /// <summary>
    /// Fail closed: every source except Windows Update must provide a valid SHA-256, otherwise
    /// the candidate cannot even be created (AGENTS.md, safety invariant 2).
    /// The check also runs on <c>with</c> expressions, which bypass constructor initializers.
    /// </summary>
    public string? Sha256
    {
        get => _sha256;
        init => _sha256 = Validate(this.Source, value, this.PackageId);
    }

    private readonly string? _sha256 = Validate(Source, Sha256, PackageId);

    private static string? Validate(DriverSource source, string? sha256, string packageId) =>
        source.Kind == SourceKind.WindowsUpdate || IsValidSha256(sha256)
            ? sha256
            : throw new ArgumentException($"Candidate {packageId} from {source.Id} has no valid SHA-256.", nameof(sha256));

    /// <summary>64 lower-case hex characters.</summary>
    public static bool IsValidSha256(string? value) =>
        value is { Length: 64 } && value.All(char.IsAsciiHexDigitLower);
}
