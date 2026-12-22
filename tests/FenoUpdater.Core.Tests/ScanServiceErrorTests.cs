using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Models;
using FenoUpdater.Core.Planning;
using FenoUpdater.Core.Scanning;
using FenoUpdater.Core.Sources;

namespace FenoUpdater.Core.Tests;

public class ScanServiceErrorTests
{
    private static readonly SystemInfo System = new("Dell Inc.", "XPS", "087C", new Version(10, 0, 26100), "x64");

    [Theory]
    [InlineData(typeof(CatalogIntegrityException), ProviderFailure.Integrity)]
    [InlineData(typeof(HttpRequestException), ProviderFailure.Network)]
    [InlineData(typeof(TaskCanceledException), ProviderFailure.Timeout)]
    [InlineData(typeof(IOException), ProviderFailure.Unexpected)]
    public async Task Failing_source_is_reported_and_the_scan_goes_on(Type exceptionType, ProviderFailure expected)
    {
        var failing = new Provider(DriverSource.Dell, (Exception)Activator.CreateInstance(exceptionType, "boom")!);
        var working = new Provider(DriverSource.Hp, null);
        var service = new ScanService(new Scanner(), [failing, working], new UpdatePlanner(new SourceDetector(NoWindowsUpdateHistory.Instance)));

        var result = await service.ScanAsync(TestContext.Current.CancellationToken);

        var error = Assert.Single(result.ProviderErrors);
        Assert.Equal(DriverSource.Dell, error.Source);
        Assert.Equal(expected, error.Reason);
        Assert.Equal("boom", error.Detail);
        Assert.True(working.Called);
    }

    [Fact]
    public async Task User_cancellation_is_not_swallowed()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var service = new ScanService(new Scanner(), [new Provider(DriverSource.Dell, new OperationCanceledException(cts.Token))],
            new UpdatePlanner(new SourceDetector(NoWindowsUpdateHistory.Instance)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ScanAsync(cts.Token));
    }

    private sealed class Scanner : IDeviceScanner
    {
        public Task<SystemInfo> GetSystemInfoAsync(CancellationToken cancellationToken) => Task.FromResult(System);

        public Task<IReadOnlyList<Device>> GetDevicesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Device>>([]);
    }

    private sealed class Provider(DriverSource source, Exception? failure) : IDriverProvider
    {
        public bool Called { get; private set; }

        public DriverSource Source => source;

        public bool IsApplicable(SystemInfo system) => true;

        public Task<IReadOnlyList<DriverCandidate>> GetCandidatesAsync(SystemInfo system, IReadOnlyList<Device> devices, CancellationToken cancellationToken)
        {
            Called = true;
            return failure is null ? Task.FromResult<IReadOnlyList<DriverCandidate>>([]) : Task.FromException<IReadOnlyList<DriverCandidate>>(failure);
        }
    }
}
