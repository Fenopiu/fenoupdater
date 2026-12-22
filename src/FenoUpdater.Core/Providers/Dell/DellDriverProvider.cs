using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Providers.Dell;

/// <summary>
/// Dell Command Update catalogs (docs/providers/dell.md). Chain of trust:
/// index CAB with a valid Authenticode signature from Dell → per-model CAB whose SHA-256 is in the
/// index → package SHA-256 in the per-model catalog (verified again at install time).
/// The cache is per-user and writable by any process of that user, so candidates built here are
/// trusted only for display: the elevated installer must re-fetch and re-verify everything
/// (AGENTS.md invariant 3) and never reuse this cache.
/// </summary>
public sealed class DellDriverProvider(
    ICatalogFetcher fetcher,
    ICabExtractor cabExtractor,
    ISignatureVerifier signatureVerifier,
    string workDirectory) : IDriverProvider
{
    public static readonly Uri IndexUri = new("https://downloads.dell.com/catalog/CatalogIndexPC.cab");

    /// <summary>Hosts the fetcher must allow for this provider.</summary>
    public static readonly IReadOnlyList<string> Hosts = ["downloads.dell.com", "dl.dell.com"];

    // Dell refreshes the index on Tuesdays and Fridays: twice a day is plenty (usage rules in docs).
    private static readonly TimeSpan IndexMaxAge = TimeSpan.FromHours(12);
    private const long MaxCabBytes = 50L * 1024 * 1024;
    private const long MaxExtractedBytes = 256L * 1024 * 1024;
    // Organisation of the real index signer (checked 2026-12-22): O=Dell Technologies Inc., DigiCert chain.
    private const string DellSigner = "Dell Technologies Inc.";

    public DriverSource Source => DriverSource.Dell;

    public bool IsApplicable(SystemInfo system) =>
        system.Manufacturer.StartsWith("Dell", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(system.SystemSku);

    public async Task<IReadOnlyList<DriverCandidate>> GetCandidatesAsync(
        SystemInfo system,
        IReadOnlyList<Device> devices,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(devices);
        if (!IsApplicable(system))
        {
            return [];
        }

        var indexCab = await fetcher.FetchAsync(
            new CatalogRequest(IndexUri, null, IndexMaxAge, MaxCabBytes, VerifyIndexSignature), cancellationToken).ConfigureAwait(false);
        var index = await ExtractAndParseAsync(indexCab.Path, DellCatalogParser.ParseIndex, cancellationToken).ConfigureAwait(false);
        if (index.FindBySystemId(system.SystemSku) is not { } entry)
        {
            return []; // model not in Dell's catalog: nothing to offer
        }

        var modelCab = await fetcher.FetchAsync(new CatalogRequest(entry.CatalogUri, entry.Sha256, TimeSpan.MaxValue, MaxCabBytes), cancellationToken).ConfigureAwait(false);
        var components = await ExtractAndParseAsync(modelCab.Path, DellCatalogParser.ParseCatalog, cancellationToken).ConfigureAwait(false);
        return DellCandidateMapper.Map(components, system, devices);
    }

    private void VerifyIndexSignature(string path)
    {
        var signature = signatureVerifier.Verify(path);
        if (signature.RevocationUnavailable)
        {
            throw new CatalogVerificationUnavailableException("The Dell catalog signature could not be checked for revocation (offline?).");
        }

        if (!signature.IsSignedBy(DellSigner))
        {
            throw new CatalogIntegrityException($"The Dell catalog index is not signed by {DellSigner} (signer: {signature.SignerSubject ?? "none"}, valid: {signature.IsValid}).");
        }
    }

    private async Task<T> ExtractAndParseAsync<T>(string cabPath, Func<Stream, T> parse, CancellationToken cancellationToken)
    {
        var extracted = await cabExtractor.ExtractAsync(cabPath, workDirectory, MaxExtractedBytes, cancellationToken).ConfigureAwait(false);
        try
        {
            // Decide on the cabinet's own table, not on the names expand.exe wrote: for a single-file
            // cabinet, expand.exe (Windows 11, -F:*) names the output after the .cab itself, e.g.
            // "<key>-latest.cab" instead of "CatalogIndexPC.xml". A Dell catalog CAB holds one XML file.
            if (extracted.Entries.Count != 1 || !extracted.Entries[0].Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                || extracted.Files.Count != 1)
            {
                throw new InvalidDataException(
                    $"Expected one XML file in {Path.GetFileName(cabPath)}; the cabinet lists [{string.Join(", ", extracted.Entries.Select(e => e.Name))}] and extracted [{string.Join(", ", extracted.Files.Select(Path.GetFileName))}].");
            }

            var stream = File.OpenRead(extracted.Files[0]);
            await using (stream.ConfigureAwait(false))
            {
                return parse(stream);
            }
        }
        finally
        {
            if (Directory.Exists(extracted.Folder))
            {
                Directory.Delete(extracted.Folder, recursive: true);
            }
        }
    }
}
