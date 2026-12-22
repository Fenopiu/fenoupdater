using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace FenoUpdater.Core.Catalogs;

/// <summary>
/// HTTPS downloader with a local cache. Fails closed:
/// only HTTPS on the default port to allow-listed hosts; redirects are followed manually and only
/// to allow-listed hosts; size is capped; SHA-256 is computed while downloading and a mismatch
/// deletes the file. Files are written to a temporary name and moved into place when complete.
/// </summary>
public sealed class HttpCatalogFetcher : ICatalogFetcher
{
    private const int MaxRedirects = 5;
    private static readonly TimeSpan DownloadDeadline = TimeSpan.FromMinutes(5);
    private readonly HttpClient _http;
    private readonly string _cacheDirectory;
    private readonly IReadOnlySet<string> _allowedHosts;
    private readonly TimeProvider _clock;

    /// <param name="http">Must be created with a handler that does NOT follow redirects
    /// (<see cref="CreateHttpClient"/>), so every hop is checked against the allow-list.</param>
    public HttpCatalogFetcher(HttpClient http, string cacheDirectory, IEnumerable<string> allowedHosts, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheDirectory);
        _http = http;
        _cacheDirectory = Path.GetFullPath(cacheDirectory);
        _allowedHosts = new HashSet<string>(allowedHosts, StringComparer.OrdinalIgnoreCase);
        _clock = clock ?? TimeProvider.System;
    }

    public static HttpClient CreateHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false, // vendor servers get nothing that links one scan to the next
            AutomaticDecompression = DecompressionMethods.None,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = TimeSpan.FromSeconds(30),
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("FenoUpdater/0.1 (+https://github.com/Fenopiu/fenoupdater)");
        return client;
    }

    public async Task<FetchedFile> FetchAsync(CatalogRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureAllowed(request.Uri);
        var expected = request.ExpectedSha256?.ToLowerInvariant();
        if (expected is not null && !Models.DriverCandidate.IsValidSha256(expected))
        {
            throw new ArgumentException("Expected SHA-256 must be 64 hex characters.", nameof(request));
        }

        Directory.CreateDirectory(_cacheDirectory);
        var urlKey = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(request.Uri.AbsoluteUri)))[..32];
        var extension = SafeExtension(request.Uri);
        // Content-addressed when the hash is known, so a new catalog version never reuses an old file.
        var target = Path.Combine(_cacheDirectory, urlKey + "-" + (expected ?? "latest") + extension);

        if (File.Exists(target))
        {
            var age = _clock.GetUtcNow() - File.GetLastWriteTimeUtc(target);
            if (expected is not null || (age >= TimeSpan.Zero && age < request.MaxAge))
            {
                var cachedHash = await HashFileAsync(target, cancellationToken).ConfigureAwait(false);
                if ((expected is null || cachedHash == expected) && PassesValidation(request, target))
                {
                    return new FetchedFile(target, cachedHash, FromCache: true);
                }
            }

            File.Delete(target);
        }

        var temp = target + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(DownloadDeadline);
            string hash;
            try
            {
                hash = await DownloadAsync(request, temp, deadline.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException($"Downloading {request.Uri} took longer than {DownloadDeadline}.");
            }

            if (expected is not null && hash != expected)
            {
                throw new CatalogIntegrityException($"SHA-256 mismatch for {request.Uri}: expected {expected}, got {hash}.");
            }

            // Runs on the private temporary file: an unverified catalog never enters the cache.
            request.Validate?.Invoke(temp);
            File.Move(temp, target, overwrite: true);
            File.SetLastWriteTimeUtc(target, _clock.GetUtcNow().UtcDateTime);
            PruneOlderVersions(urlKey, target);
            return new FetchedFile(target, hash, FromCache: false);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    private static bool PassesValidation(CatalogRequest request, string path)
    {
        try
        {
            request.Validate?.Invoke(path);
            return true;
        }
        catch (CatalogIntegrityException)
        {
            return false; // cached copy is deleted and downloaded again, then validated again
        }
    }

    /// <summary>Keeps only the newest copy per URL, so the cache does not grow with every catalog release.</summary>
    private void PruneOlderVersions(string urlKey, string keep)
    {
        foreach (var file in Directory.EnumerateFiles(_cacheDirectory, urlKey + "-*"))
        {
            if (!string.Equals(file, keep, StringComparison.OrdinalIgnoreCase) && !file.EndsWith(".partial", StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(file);
            }
        }
    }

    private async Task<string> DownloadAsync(CatalogRequest request, string destination, CancellationToken cancellationToken)
    {
        var uri = request.Uri;
        for (var hop = 0; ; hop++)
        {
            using var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (IsRedirect(response.StatusCode))
            {
                if (hop >= MaxRedirects || response.Headers.Location is not { } location)
                {
                    throw new CatalogIntegrityException($"Too many or invalid redirects for {request.Uri}.");
                }

                uri = location.IsAbsoluteUri ? location : new Uri(uri, location);
                EnsureAllowed(uri);
                continue;
            }

            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is { } length && length > request.MaxBytes)
            {
                throw new CatalogIntegrityException($"{request.Uri} is larger than allowed ({length} > {request.MaxBytes} bytes).");
            }

            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (source.ConfigureAwait(false))
            {
                var file = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                await using (file.ConfigureAwait(false))
                {
                    var buffer = new byte[81920];
                    long total = 0;
                    int read;
                    while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                    {
                        total += read;
                        if (total > request.MaxBytes)
                        {
                            throw new CatalogIntegrityException($"{request.Uri} is larger than allowed ({request.MaxBytes} bytes).");
                        }

                        sha.AppendData(buffer, 0, read);
                        await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            return Convert.ToHexStringLower(sha.GetHashAndReset());
        }
    }

    private void EnsureAllowed(Uri uri)
    {
        if (!uri.IsAbsoluteUri
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0
            || !_allowedHosts.Contains(uri.Host))
        {
            throw new CatalogIntegrityException($"Refusing to download from {uri}: only HTTPS to allowed vendor hosts.");
        }
    }

    private static bool IsRedirect(HttpStatusCode status) =>
        status is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    /// <summary>Extension from the URL only if it is short and alphanumeric. Never a server-supplied name.</summary>
    private static string SafeExtension(Uri uri) =>
        Path.GetExtension(uri.AbsolutePath) is { Length: > 1 and <= 5 } ext && ext.Skip(1).All(char.IsAsciiLetterOrDigit)
            ? ext.ToLowerInvariant()
            : ".bin";

    private static async Task<string> HashFileAsync(string path, CancellationToken cancellationToken)
    {
        var stream = File.OpenRead(path);
        await using (stream.ConfigureAwait(false))
        {
            return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        }
    }
}
