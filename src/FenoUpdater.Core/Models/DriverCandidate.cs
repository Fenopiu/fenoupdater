namespace FenoUpdater.Core.Models;

/// <summary>A driver or firmware version offered by a source for a specific device.</summary>
/// <param name="DeviceInstanceId">The device this candidate was matched to.</param>
/// <param name="PackageId">Source-specific package id (Dell release id, HP SoftPaq number, WU update id).</param>
/// <param name="DownloadUri">What the installer downloads. Always null for informational candidates.</param>
/// <param name="Sha256">Expected SHA-256 of the download, lower-case hex. Null only for
/// sources that verify integrity themselves (Windows Update) and for informational candidates.</param>
/// <param name="MatchedId">The hardware or compatible id that produced the match.</param>
/// <param name="InfoUri">Official page about this version (release notes, vendor download page).</param>
/// <param name="IsInformational">The vendor publishes this version but no SHA-256 for it, so we only
/// show it (with <paramref name="InfoUri"/>) and use it to recognise the installed driver's source.
/// It can never be installed: no hash, no download URL (SPEC §2, AGENTS.md invariant 2).</param>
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
    bool RequiresReboot,
    Uri? InfoUri = null,
    bool IsInformational = false)
{
    // Every member that takes part in the rule re-validates in its init accessor, so the rule also
    // holds after `with` expressions, which bypass the field initializers below. (A candidate turned
    // into a Windows Update one passes, as WU candidates legitimately carry no hash: the installer
    // re-checks everything anyway, AGENTS.md invariant 3.)
    public DriverSource Source
    {
        get => _source;
        init
        {
            Validate(value, Sha256, DownloadUri, IsInformational, PackageId);
            _source = value;
        }
    }

    /// <summary>Only an absolute https link (default port, no user info) can be shown or opened.</summary>
    public Uri? InfoUri
    {
        get => _infoUri;
        init => _infoUri = ValidateInfoUri(value);
    }

    public string? Sha256
    {
        get => _sha256;
        init => _sha256 = Validate(Source, value, DownloadUri, IsInformational, PackageId).Sha256;
    }

    public Uri? DownloadUri
    {
        get => _downloadUri;
        init => _downloadUri = Validate(Source, Sha256, value, IsInformational, PackageId).DownloadUri;
    }

    public bool IsInformational
    {
        get => _isInformational;
        init => _isInformational = Validate(Source, Sha256, DownloadUri, value, PackageId).IsInformational;
    }

    private readonly DriverSource _source = Source;
    private readonly Uri? _infoUri = ValidateInfoUri(InfoUri);
    private readonly string? _sha256 = Validate(Source, Sha256, DownloadUri, IsInformational, PackageId).Sha256;
    private readonly Uri? _downloadUri = DownloadUri;
    private readonly bool _isInformational = IsInformational;

    /// <summary>True when the installer may act on it. Informational candidates never are.</summary>
    public bool IsInstallable => !IsInformational;

    /// <summary>
    /// Fail closed (AGENTS.md, safety invariant 2): an installable candidate from any source except
    /// Windows Update must carry a valid SHA-256; an informational one must carry neither a hash
    /// nor a download URL, so nothing downstream can try to fetch or install it.
    /// </summary>
    private static (string? Sha256, Uri? DownloadUri, bool IsInformational) Validate(
        DriverSource source, string? sha256, Uri? downloadUri, bool isInformational, string packageId)
    {
        if (isInformational)
        {
            return sha256 is null && downloadUri is null
                ? (sha256, downloadUri, isInformational)
                : throw new ArgumentException($"Informational candidate {packageId} from {source.Id} must not have a hash or a download URL.");
        }

        return source.Kind == SourceKind.WindowsUpdate || IsValidSha256(sha256)
            ? (sha256, downloadUri, isInformational)
            : throw new ArgumentException($"Candidate {packageId} from {source.Id} has no valid SHA-256.", nameof(sha256));
    }

    private static Uri? ValidateInfoUri(Uri? uri) =>
        uri is null || (uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0)
            ? uri
            : throw new ArgumentException("The vendor page must be an https link.", nameof(uri));

    /// <summary>64 lower-case hex characters.</summary>
    public static bool IsValidSha256(string? value) =>
        value is { Length: 64 } && value.All(char.IsAsciiHexDigitLower);
}
