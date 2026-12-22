namespace FenoUpdater.Core.Catalogs;

/// <summary>What to download and how to trust it.</summary>
/// <param name="ExpectedSha256">When set, the file is accepted only if its SHA-256 matches, and the
/// cached copy is reused forever (content-addressed). When null, the file must be verified by the
/// caller (e.g. Authenticode) and the cached copy is reused for <paramref name="MaxAge"/>.</param>
/// <param name="MaxBytes">Downloads larger than this are aborted.</param>
/// <param name="Validate">Optional extra check (e.g. Authenticode) run on the file before it enters the
/// cache and again on every cache hit; it throws <see cref="CatalogIntegrityException"/> to reject.
/// A rejected file is never kept.</param>
public sealed record CatalogRequest(Uri Uri, string? ExpectedSha256, TimeSpan MaxAge, long MaxBytes, Action<string>? Validate = null);

/// <param name="Path">Local file, inside the fetcher's cache directory.</param>
/// <param name="Sha256">Lower-case hex SHA-256 of the file as downloaded.</param>
public sealed record FetchedFile(string Path, string Sha256, bool FromCache);

/// <summary>Downloads vendor catalogs over HTTPS into a local cache.</summary>
public interface ICatalogFetcher
{
    Task<FetchedFile> FetchAsync(CatalogRequest request, CancellationToken cancellationToken);
}

/// <param name="Folder">New folder that holds only this extraction; the caller deletes it.</param>
/// <param name="Entries">The cabinet's own file table (names already checked as safe).</param>
/// <param name="Files">What was actually written to <paramref name="Folder"/>.</param>
public sealed record ExtractedCab(string Folder, IReadOnlyList<CabDirectory.Entry> Entries, IReadOnlyList<string> Files);

/// <summary>Extracts a cabinet (.cab) file. Implemented with the Windows expand.exe.</summary>
public interface ICabExtractor
{
    /// <summary>Checks the entry names and total size (<see cref="CabDirectory"/>), then extracts
    /// <paramref name="cabPath"/> into a new folder under <paramref name="workDirectory"/>.</summary>
    Task<ExtractedCab> ExtractAsync(string cabPath, string workDirectory, long maxTotalBytes, CancellationToken cancellationToken);
}

/// <param name="RevocationUnavailable">Not valid because revocation status could not be fetched
/// (typically offline). Still refused, but reported as a connection problem, not as tampering.</param>
/// <param name="IsValid">The embedded Authenticode signature verifies and chains to a trusted root.</param>
/// <param name="SignerOrganization">The signing certificate's organisation (the single O= RDN, parsed
/// from the certificate, never from a formatted string), e.g. "Dell Technologies Inc.".</param>
/// <param name="SignerSubject">Full subject, for logs and messages only. Never used for decisions.</param>
public sealed record SignatureCheck(bool IsValid, string? SignerOrganization, string? SignerSubject, bool RevocationUnavailable = false)
{
    public static readonly SignatureCheck Invalid = new(false, null, null);

    public static readonly SignatureCheck Offline = new(false, null, null, RevocationUnavailable: true);

    /// <summary>True when valid and the signer's organisation is exactly <paramref name="organization"/>.</summary>
    public bool IsSignedBy(string organization) =>
        IsValid && string.Equals(SignerOrganization, organization, StringComparison.Ordinal);
}

/// <summary>Checks Authenticode signatures (WinVerifyTrust on Windows).</summary>
public interface ISignatureVerifier
{
    SignatureCheck Verify(string filePath);
}

/// <summary>A catalog could not be trusted (bad hash, bad signature, wrong host). Never ignored.</summary>
public sealed class CatalogIntegrityException(string message) : Exception(message);

/// <summary>A catalog could not be verified right now (e.g. certificate revocation servers unreachable).
/// The catalog is refused; reported as a connection problem.</summary>
public sealed class CatalogVerificationUnavailableException(string message) : Exception(message);
