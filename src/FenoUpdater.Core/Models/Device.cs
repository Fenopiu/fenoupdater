namespace FenoUpdater.Core.Models;

/// <summary>A device found by the scan together with the driver currently installed.</summary>
/// <param name="InstanceId">PnP device instance id, unique on this machine.</param>
/// <param name="Name">Friendly name shown to the user.</param>
/// <param name="ClassName">Windows device setup class, e.g. "Display", "Net", "Firmware".</param>
/// <param name="HardwareIds">Most specific first, as reported by Windows.</param>
/// <param name="CompatibleIds">Less specific ids, used after <paramref name="HardwareIds"/>.</param>
/// <param name="InstalledDriver">Null when the device has no driver.</param>
public sealed record Device(
    string InstanceId,
    string Name,
    string ClassName,
    IReadOnlyList<string> HardwareIds,
    IReadOnlyList<string> CompatibleIds,
    InstalledDriver? InstalledDriver);

/// <summary>The driver package Windows currently uses for a device.</summary>
/// <param name="InfName">Published INF name: <c>oemNN.inf</c> for third-party packages,
/// the original name (e.g. <c>netwtw10.inf</c>) for drivers shipped with Windows.</param>
public sealed record InstalledDriver(
    DriverVersion Version,
    DateOnly? Date,
    string ProviderName,
    string InfName,
    string? Signer)
{
    /// <summary>True for drivers that ship inside Windows (not an <c>oemNN.inf</c> package).</summary>
    public bool IsInbox =>
        !InfName.StartsWith("oem", StringComparison.OrdinalIgnoreCase)
        && ProviderName.Equals("Microsoft", StringComparison.OrdinalIgnoreCase);
}
