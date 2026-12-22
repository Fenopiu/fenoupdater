using System.Net;
using System.Security.Cryptography;
using System.Text;
using FenoUpdater.Core.Catalogs;

namespace FenoUpdater.Core.Tests.Catalogs;

public sealed class HttpCatalogFetcherTests : IDisposable
{
    private static readonly byte[] Body = Encoding.UTF8.GetBytes("catalog body");
    private static readonly string BodySha = Convert.ToHexStringLower(SHA256.HashData(Body));
    private static readonly Uri Index = new("https://downloads.dell.com/catalog/CatalogIndexPC.cab");

    private readonly string _cache = Path.Combine(Path.GetTempPath(), "feno-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeHandler _handler = new();
    private readonly ManualClock _clock = new();

    public void Dispose()
    {
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    private HttpCatalogFetcher Fetcher() =>
        new(new HttpClient(_handler), _cache, ["downloads.dell.com", "dl.dell.com"], _clock);

    private static CatalogRequest Request(Uri? uri = null, string? sha = null, TimeSpan? maxAge = null, long maxBytes = 1024, Action<string>? validate = null) =>
        new(uri ?? Index, sha, maxAge ?? TimeSpan.FromHours(12), maxBytes, validate);

    [Fact]
    public async Task Downloads_and_reports_the_sha256()
    {
        _handler.Respond = _ => Ok(Body);
        var file = await Fetcher().FetchAsync(Request(), TestContext.Current.CancellationToken);
        Assert.Equal(BodySha, file.Sha256);
        Assert.False(file.FromCache);
        Assert.Equal(Body, await File.ReadAllBytesAsync(file.Path, TestContext.Current.CancellationToken));
        Assert.StartsWith(Path.GetFullPath(_cache), file.Path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Expected_hash_match_is_cached_forever()
    {
        _handler.Respond = _ => Ok(Body);
        var fetcher = Fetcher();
        await fetcher.FetchAsync(Request(sha: BodySha), TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromDays(400));
        var second = await fetcher.FetchAsync(Request(sha: BodySha.ToUpperInvariant()), TestContext.Current.CancellationToken);
        Assert.True(second.FromCache);
        Assert.Equal(1, _handler.Calls);
    }

    [Fact]
    public async Task Hash_mismatch_throws_and_leaves_nothing_behind()
    {
        _handler.Respond = _ => Ok(Body);
        await Assert.ThrowsAsync<CatalogIntegrityException>(() =>
            Fetcher().FetchAsync(Request(sha: new string('0', 64)), TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Fact]
    public async Task Tampered_cache_file_is_downloaded_again()
    {
        _handler.Respond = _ => Ok(Body);
        var fetcher = Fetcher();
        var first = await fetcher.FetchAsync(Request(sha: BodySha), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(first.Path, "tampered", TestContext.Current.CancellationToken);
        var second = await fetcher.FetchAsync(Request(sha: BodySha), TestContext.Current.CancellationToken);
        Assert.False(second.FromCache);
        Assert.Equal(BodySha, second.Sha256);
    }

    [Fact]
    public async Task Unhashed_file_is_reused_only_within_max_age()
    {
        _handler.Respond = _ => Ok(Body);
        var fetcher = Fetcher();
        await fetcher.FetchAsync(Request(), TestContext.Current.CancellationToken);

        _clock.Advance(TimeSpan.FromHours(1));
        Assert.True((await fetcher.FetchAsync(Request(), TestContext.Current.CancellationToken)).FromCache);

        _clock.Advance(TimeSpan.FromHours(12));
        Assert.False((await fetcher.FetchAsync(Request(), TestContext.Current.CancellationToken)).FromCache);
        Assert.Equal(2, _handler.Calls);
    }

    [Fact]
    public async Task File_rejected_by_validation_never_enters_the_cache()
    {
        _handler.Respond = _ => Ok(Body);
        await Assert.ThrowsAsync<CatalogIntegrityException>(() => Fetcher().FetchAsync(
            Request(validate: _ => throw new CatalogIntegrityException("bad signature")), TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Fact]
    public async Task Cached_file_that_no_longer_validates_is_downloaded_again()
    {
        _handler.Respond = _ => Ok(Body);
        var fetcher = Fetcher();
        await fetcher.FetchAsync(Request(), TestContext.Current.CancellationToken);
        var validations = 0;
        var second = await fetcher.FetchAsync(Request(validate: _ =>
        {
            if (validations++ == 0)
            {
                throw new CatalogIntegrityException("cached copy rejected");
            }
        }), TestContext.Current.CancellationToken);
        Assert.False(second.FromCache);
        Assert.Equal(2, validations);
    }

    [Fact]
    public async Task File_dated_in_the_future_is_not_fresh_forever()
    {
        _handler.Respond = _ => Ok(Body);
        var fetcher = Fetcher();
        var first = await fetcher.FetchAsync(Request(), TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(first.Path, _clock.GetUtcNow().UtcDateTime.AddYears(5));
        Assert.False((await fetcher.FetchAsync(Request(), TestContext.Current.CancellationToken)).FromCache);
    }

    [Fact]
    public async Task Only_the_newest_version_per_url_is_kept()
    {
        var other = Encoding.UTF8.GetBytes("next release");
        var otherSha = Convert.ToHexStringLower(SHA256.HashData(other));
        var fetcher = Fetcher();
        _handler.Respond = _ => Ok(Body);
        await fetcher.FetchAsync(Request(sha: BodySha), TestContext.Current.CancellationToken);
        _handler.Respond = _ => Ok(other);
        var second = await fetcher.FetchAsync(Request(sha: otherSha), TestContext.Current.CancellationToken);
        Assert.Equal([second.Path], Directory.GetFiles(_cache));
    }

    [Theory]
    [InlineData("http://downloads.dell.com/catalog/CatalogIndexPC.cab")]
    [InlineData("https://downloads.dell.com:8443/catalog/CatalogIndexPC.cab")]
    [InlineData("https://evil.example.com/catalog/CatalogIndexPC.cab")]
    [InlineData("https://user@downloads.dell.com/catalog/CatalogIndexPC.cab")]
    public async Task Refuses_urls_outside_the_allow_list(string url)
    {
        _handler.Respond = _ => Ok(Body);
        await Assert.ThrowsAsync<CatalogIntegrityException>(() =>
            Fetcher().FetchAsync(Request(new Uri(url)), TestContext.Current.CancellationToken));
        Assert.Equal(0, _handler.Calls);
    }

    [Fact]
    public async Task Follows_redirects_to_allowed_hosts()
    {
        _handler.Respond = r => r.RequestUri!.Host == "downloads.dell.com"
            ? Redirect("https://dl.dell.com/catalog/CatalogIndexPC.cab")
            : Ok(Body);
        var file = await Fetcher().FetchAsync(Request(), TestContext.Current.CancellationToken);
        Assert.Equal(BodySha, file.Sha256);
        Assert.Equal(2, _handler.Calls);
    }

    [Theory]
    [InlineData("https://evil.example.com/CatalogIndexPC.cab")]
    [InlineData("http://dl.dell.com/CatalogIndexPC.cab")]
    public async Task Refuses_redirects_outside_the_allow_list(string location)
    {
        _handler.Respond = _ => Redirect(location);
        await Assert.ThrowsAsync<CatalogIntegrityException>(() =>
            Fetcher().FetchAsync(Request(), TestContext.Current.CancellationToken));
        Assert.Equal(1, _handler.Calls);
    }

    [Fact]
    public async Task Stops_redirect_loops()
    {
        _handler.Respond = _ => Redirect(Index.AbsoluteUri);
        await Assert.ThrowsAsync<CatalogIntegrityException>(() =>
            Fetcher().FetchAsync(Request(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Enforces_the_size_cap_even_without_content_length()
    {
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new MemoryStream(new byte[4096])) };
        await Assert.ThrowsAsync<CatalogIntegrityException>(() =>
            Fetcher().FetchAsync(Request(maxBytes: 1024), TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(_cache));
    }

    [Fact]
    public async Task Http_errors_are_not_swallowed()
    {
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Fetcher().FetchAsync(Request(), TestContext.Current.CancellationToken));
    }

    private static HttpResponseMessage Ok(byte[] body) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };

    private static HttpResponseMessage Redirect(string location)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Found);
        response.Headers.Location = new Uri(location);
        return response;
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Respond(request));
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
