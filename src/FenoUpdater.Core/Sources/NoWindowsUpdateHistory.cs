using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Sources;

/// <summary>
/// Placeholder until the Windows Update provider reads the real history: inbox drivers are
/// still recognised as Windows Update, everything else falls back to catalog matching.
/// </summary>
public sealed class NoWindowsUpdateHistory : IWindowsUpdateHistory
{
    public static readonly NoWindowsUpdateHistory Instance = new();

    public bool WasInstalledByWindowsUpdate(Device device, DriverVersion version) => false;
}
