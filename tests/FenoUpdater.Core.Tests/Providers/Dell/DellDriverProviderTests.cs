using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Models;
using FenoUpdater.Core.Providers.Dell;

namespace FenoUpdater.Core.Tests.Providers.Dell;

public sealed class DellDriverProviderTests : IDisposable
{
    private const string Xps9570CabSha = "8e80473c4d2d5f6a33053951ed9a1557d9b9c6042ef6b2c52efbceb4f63ebba2";
    private static readonly Uri Xps9570Cab = new("https://downloads.dell.com/FOLDER15361626M/1/XPS_Notebook_087C.cab");
    private static readonly SystemInfo Xps9570 = new("Dell Inc.", "XPS 15 9570", "087C", new Version(10, 0, 26100), "x64");
    private static readonly Device Killer = new(@"PCI\VEN_168C&DEV_003E&SUBSYS_15351A56&REV_32\0", "Killer Wi-Fi", "Net",
        [@"PCI\VEN_168C&DEV_003E&SUBSYS_15351A56&REV_32", @"PCI\VEN_168C&DEV_003E&SUBSYS_15351A56"], [],
        new InstalledDriver(DriverVersion.Parse("12.0.0.1118"), null, "Qualcomm", "oem98.inf", null));

    private readonly string _work = Path.Combine(Path.GetTempPath(), "feno-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeFetcher _fetcher = new();
    private readonly FakeVerifier _verifier = new() { Result = new SignatureCheck(true, "Dell Technologies Inc.", "CN=Dell Technologies Inc., OU=DUP Client Creation Service, O=Dell Technologies Inc., L=Round Rock, S=Texas, C=US") };

    public void Dispose()
    {
        if (Directory.Exists(_work))
        {
            Directory.Delete(_work, recursive: true);
        }
    }

    private DellDriverProvider Provider() => new(_fetcher, new CopyExtractor(), _verifier, _work);

    [Fact]
    public async Task Index_then_model_catalog_gives_candidates()
    {
        var candidates = await Provider().GetCandidatesAsync(Xps9570, [Killer], TestContext.Current.CancellationToken);

        Assert.NotEmpty(candidates);
        Assert.All(candidates, c => Assert.Equal(DriverSource.Dell, c.Source));
        Assert.Collection(_fetcher.Requests,
            index =>
            {
                Assert.Equal(DellDriverProvider.IndexUri, index.Uri);
                Assert.Null(index.ExpectedSha256); // trusted through its Authenticode signature instead
            },
            model =>
            {
                Assert.Equal(Xps9570Cab, model.Uri);
                Assert.Equal(Xps9570CabSha, model.ExpectedSha256);
            });
        Assert.Single(_verifier.Verified);
        Assert.Empty(Directory.GetDirectories(_work)); // extracted XML is cleaned up
    }

    [Fact]
    public async Task Invalid_index_signature_is_an_integrity_failure()
    {
        _verifier.Result = SignatureCheck.Invalid;
        await Assert.ThrowsAsync<CatalogIntegrityException>(() =>
            Provider().GetCandidatesAsync(Xps9570, [Killer], TestContext.Current.CancellationToken));
        Assert.Single(_fetcher.Requests); // never goes on to the model catalog
    }

    [Fact]
    public async Task Unreachable_revocation_server_is_a_connection_problem_not_tampering()
    {
        _verifier.Result = SignatureCheck.Offline;
        await Assert.ThrowsAsync<CatalogVerificationUnavailableException>(() =>
            Provider().GetCandidatesAsync(Xps9570, [Killer], TestContext.Current.CancellationToken));
        Assert.Single(_fetcher.Requests);
    }

    [Theory]
    [InlineData("Evil Corp")]
    [InlineData("Dell Technologies Inc. Fake")]
    [InlineData("Dell Inc")]
    public async Task Valid_signature_from_another_signer_is_refused(string organization)
    {
        _verifier.Result = new SignatureCheck(true, organization, "CN=" + organization);
        await Assert.ThrowsAsync<CatalogIntegrityException>(() =>
            Provider().GetCandidatesAsync(Xps9570, [Killer], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Model_missing_from_index_gives_nothing()
    {
        var unknown = Xps9570 with { SystemSku = "FFFF" };
        Assert.Empty(await Provider().GetCandidatesAsync(unknown, [Killer], TestContext.Current.CancellationToken));
        Assert.Single(_fetcher.Requests);
    }

    [Theory]
    [InlineData("HP", "087C")]
    [InlineData("Dell Inc.", "")]
    public async Task Not_applicable_does_not_touch_the_network(string manufacturer, string sku)
    {
        var system = Xps9570 with { Manufacturer = manufacturer, SystemSku = sku };
        Assert.False(Provider().IsApplicable(system));
        Assert.Empty(await Provider().GetCandidatesAsync(system, [Killer], TestContext.Current.CancellationToken));
        Assert.Empty(_fetcher.Requests);
    }

    [Fact]
    public async Task Cab_with_several_xml_files_is_refused()
    {
        var provider = new DellDriverProvider(_fetcher, new CopyExtractor(extraXml: true), _verifier, _work);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            provider.GetCandidatesAsync(Xps9570, [Killer], TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetDirectories(_work)); // extraction folder removed on failure too
    }

    /// <summary>Serves the trimmed real fixtures as if they were the downloaded CABs.</summary>
    private sealed class FakeFetcher : ICatalogFetcher
    {
        public List<CatalogRequest> Requests { get; } = [];

        public Task<FetchedFile> FetchAsync(CatalogRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var fixture = request.Uri == DellDriverProvider.IndexUri ? "CatalogIndexPC.trimmed.xml"
                : request.Uri == Xps9570Cab ? "XPS_Notebook_087C.trimmed.xml"
                : throw new InvalidOperationException($"Unexpected request {request.Uri}");
            var path = DellCatalogParserTests.Fixture(fixture);
            request.Validate?.Invoke(path); // the real fetcher runs it before caching
            return Task.FromResult(new FetchedFile(path, request.ExpectedSha256 ?? new string('a', 64), false));
        }
    }

    /// <summary>"Extracts" by copying the fixture XML into a fresh folder, like expand.exe would.</summary>
    private sealed class CopyExtractor(bool extraXml = false) : ICabExtractor
    {
        public Task<ExtractedCab> ExtractAsync(string cabPath, string workDirectory, long maxTotalBytes, CancellationToken cancellationToken)
        {
            var folder = Directory.CreateDirectory(Path.Combine(workDirectory, Guid.NewGuid().ToString("N"))).FullName;
            // Written under a name without .xml, as expand.exe did on the XPS: only the CAB table counts.
            var target = Path.Combine(folder, Path.GetFileNameWithoutExtension(cabPath) + ".out");
            File.Copy(cabPath, target);
            List<CabDirectory.Entry> entries = [new(Path.GetFileName(cabPath), new FileInfo(cabPath).Length)];
            List<string> files = [target];
            if (extraXml)
            {
                var extra = Path.Combine(folder, "other.xml");
                File.Copy(cabPath, extra);
                entries.Add(new("other.xml", 1));
                files.Add(extra);
            }

            return Task.FromResult(new ExtractedCab(folder, entries, files));
        }
    }

    private sealed class FakeVerifier : ISignatureVerifier
    {
        public required SignatureCheck Result { get; set; }

        public List<string> Verified { get; } = [];

        public SignatureCheck Verify(string filePath)
        {
            Verified.Add(filePath);
            return Result;
        }
    }
}
