using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Tests;

/// <summary>Builders for readable tests. Ids and versions are fake but realistic.</summary>
internal static class TestData
{
    public const string WifiId = @"PCI\VEN_8086&DEV_51F0&SUBSYS_00948086&REV_01\3&11583659&0&A3";

    public static Device Wifi(string version, string provider = "Intel", string inf = "oem42.inf") =>
        new(
            WifiId,
            "Intel(R) Wi-Fi 6E AX211 160MHz",
            "Net",
            [@"PCI\VEN_8086&DEV_51F0&SUBSYS_00948086&REV_01", @"PCI\VEN_8086&DEV_51F0&SUBSYS_00948086", @"PCI\VEN_8086&DEV_51F0"],
            [@"PCI\VEN_8086&CC_028000", @"PCI\VEN_8086"],
            new InstalledDriver(DriverVersion.Parse(version), new DateOnly(2025, 3, 12), provider, inf, "Microsoft Windows Hardware Compatibility Publisher"));

    public static DriverCandidate Candidate(
        DriverSource source,
        string version,
        string deviceId = WifiId,
        bool firmware = false) =>
        new(
            deviceId,
            source,
            DriverVersion.Parse(version),
            new DateOnly(2026, 1, 1),
            $"{source.Id}-{version}",
            $"{source.DisplayName} driver {version}",
            new Uri($"https://example.invalid/{source.Id}/{version}.exe"),
            new string('a', 64),
            1_000_000,
            @"PCI\VEN_8086&DEV_51F0",
            firmware,
            RequiresReboot: false);

    /// <summary>A version a component maker only publishes on its website (no hash, not installable).</summary>
    public static DriverCandidate InfoCandidate(DriverSource source, string version, string deviceId = WifiId) =>
        new(
            deviceId,
            source,
            DriverVersion.Parse(version),
            new DateOnly(2026, 1, 1),
            $"{source.Id}-{version}",
            $"{source.DisplayName} driver {version}",
            DownloadUri: null,
            Sha256: null,
            SizeBytes: null,
            @"PCI\VEN_8086&DEV_51F0",
            IsFirmware: false,
            RequiresReboot: false,
            InfoUri: new Uri($"https://example.invalid/{source.Id}/{version}.html"),
            IsInformational: true);

    public sealed class FakeWindowsUpdateHistory(params string[] installedVersions) : IWindowsUpdateHistory
    {
        public bool WasInstalledByWindowsUpdate(Device device, DriverVersion version) =>
            installedVersions.Any(v => DriverVersion.Parse(v) == version);
    }
}
