using System.Management;
using System.Runtime.InteropServices;
using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Windows.Scanning;

/// <summary>
/// Reads the machine, its PnP devices and their installed drivers through WMI.
/// Read-only and does not need administrator rights.
/// </summary>
public sealed class WmiDeviceScanner : IDeviceScanner
{
    public Task<SystemInfo> GetSystemInfoAsync(CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Manufacturer, Model, SystemSKUNumber FROM Win32_ComputerSystem");
            using var results = searcher.Get();
            var computer = results.Cast<ManagementBaseObject>().First();

            return new SystemInfo(
                Manufacturer: (computer["Manufacturer"] as string ?? string.Empty).Trim(),
                Model: (computer["Model"] as string ?? string.Empty).Trim(),
                SystemSku: (computer["SystemSKUNumber"] as string)?.Trim(),
                OsVersion: Environment.OSVersion.Version,
                Architecture: RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(),
                IsPortable: ReadIsPortable());
        }, cancellationToken);

    /// <summary>SMBIOS chassis types that are laptops or tablets (DMTF DSP0134 §7.4.1).</summary>
    private static readonly HashSet<ushort> PortableChassis = [8, 9, 10, 11, 14, 30, 31, 32];

    private static bool? ReadIsPortable()
    {
        using var searcher = new ManagementObjectSearcher("SELECT ChassisTypes FROM Win32_SystemEnclosure");
        using var results = searcher.Get();
        var types = results.Cast<ManagementBaseObject>()
            .SelectMany(e => e["ChassisTypes"] as ushort[] ?? [])
            .ToList();
        return types.Count == 0 ? null : types.Any(PortableChassis.Contains);
    }

    public Task<IReadOnlyList<Device>> GetDevicesAsync(CancellationToken cancellationToken) =>
        Task.Run<IReadOnlyList<Device>>(() =>
        {
            var drivers = ReadSignedDrivers(cancellationToken);

            using var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, Name, PNPClass, HardwareID, CompatibleID FROM Win32_PnPEntity");
            using var results = searcher.Get();

            var devices = new List<Device>();
            foreach (var entity in results.Cast<ManagementBaseObject>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (entity["DeviceID"] is not string instanceId)
                {
                    continue;
                }

                drivers.TryGetValue(instanceId, out var driver);
                devices.Add(new Device(
                    instanceId,
                    entity["Name"] as string ?? instanceId,
                    entity["PNPClass"] as string ?? string.Empty,
                    entity["HardwareID"] as string[] ?? [],
                    entity["CompatibleID"] as string[] ?? [],
                    driver));
            }

            return devices;
        }, cancellationToken);

    private static Dictionary<string, InstalledDriver> ReadSignedDrivers(CancellationToken cancellationToken)
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT DeviceID, DriverVersion, DriverDate, DriverProviderName, InfName, Signer FROM Win32_PnPSignedDriver");
        using var results = searcher.Get();

        var drivers = new Dictionary<string, InstalledDriver>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in results.Cast<ManagementBaseObject>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item["DeviceID"] is not string deviceId
                || !DriverVersion.TryParse(item["DriverVersion"] as string, out var version))
            {
                continue;
            }

            drivers[deviceId] = new InstalledDriver(
                version,
                WmiConvert.ToDate(item["DriverDate"] as string),
                item["DriverProviderName"] as string ?? string.Empty,
                item["InfName"] as string ?? string.Empty,
                item["Signer"] as string);
        }

        return drivers;
    }
}
