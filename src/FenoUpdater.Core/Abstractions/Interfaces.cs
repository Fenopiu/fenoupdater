using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Abstractions;

/// <summary>Reads the machine and its devices. Implemented with WMI in FenoUpdater.Windows.</summary>
public interface IDeviceScanner
{
    Task<SystemInfo> GetSystemInfoAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Device>> GetDevicesAsync(CancellationToken cancellationToken);
}

/// <summary>A driver source backed by an official machine-readable catalog or API.</summary>
public interface IDriverProvider
{
    DriverSource Source { get; }

    /// <summary>False when the source does not serve this machine (e.g. Dell catalog on an HP).</summary>
    bool IsApplicable(SystemInfo system);

    /// <summary>
    /// Every version the source offers for the given devices, newer <em>and</em> older than
    /// the installed one, including firmware. Filtering is the planner's job.
    /// </summary>
    Task<IReadOnlyList<DriverCandidate>> GetCandidatesAsync(
        SystemInfo system,
        IReadOnlyList<Device> devices,
        CancellationToken cancellationToken);
}

/// <summary>What Windows Update has installed on this machine (its update history).</summary>
public interface IWindowsUpdateHistory
{
    bool WasInstalledByWindowsUpdate(Device device, DriverVersion version);
}
