using FenoUpdater.Windows.Scanning;

namespace FenoUpdater.Windows.Tests;

/// <summary>Smoke tests against the real machine. Read-only; skipped outside Windows.</summary>
public class WmiDeviceScannerTests
{
    [Fact]
    public async Task Reads_system_info_and_devices_with_drivers()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs WMI (Windows only).");
        var scanner = new WmiDeviceScanner();
        var ct = TestContext.Current.CancellationToken;

        var system = await scanner.GetSystemInfoAsync(ct);
        var devices = await scanner.GetDevicesAsync(ct);

        Assert.False(string.IsNullOrEmpty(system.Manufacturer));
        Assert.NotEmpty(devices);
        Assert.Contains(devices, d => d.InstalledDriver is not null && d.HardwareIds.Count > 0);
    }
}
