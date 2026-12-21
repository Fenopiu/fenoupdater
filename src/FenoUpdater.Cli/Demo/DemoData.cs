using FenoUpdater.Core.Abstractions;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Cli.Demo;

/// <summary>
/// Fake machine for <c>--demo</c>: lets the CLI run on macOS/Linux and shows every SPEC case
/// (same-source update, probable source, unknown source, inbox driver, firmware, rollback).
/// All ids, versions and URLs are invented.
/// </summary>
internal sealed class DemoScanner : IDeviceScanner
{
    public Task<SystemInfo> GetSystemInfoAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new SystemInfo("Dell Inc.", "XPS 15 9530 (demo)", "0BEB", new Version(10, 0, 26100), "x64"));

    public Task<IReadOnlyList<Device>> GetDevicesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Device>>(
        [
            Device(DemoIds.Wifi, "Intel(R) Wi-Fi 6E AX211 160MHz", "Net", @"PCI\VEN_8086&DEV_51F0", "23.30.0.6", "Intel", "oem42.inf"),
            Device(DemoIds.Gpu, "NVIDIA GeForce RTX 4060 Laptop GPU", "Display", @"PCI\VEN_10DE&DEV_28A0", "31.0.15.3742", "NVIDIA", "oem17.inf"),
            Device(DemoIds.Audio, "Realtek Audio", "MEDIA", @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0289", "6.0.9500.1", "Microsoft", "hdaudio.inf"),
            Device(DemoIds.Touchpad, "Precision Touchpad", "HIDClass", @"HID\VEN_06CB&DEV_CEF7", "19.5.35.29", "Synaptics", "oem9.inf"),
            Device(DemoIds.Bios, "System Firmware", "Firmware", @"UEFI\RES_{DEMO0000-0000-0000-0000-000000000001}", "1.10.0", "Dell Inc.", "oem3.inf"),
        ]);

    private static Device Device(string id, string name, string cls, string hwId, string version, string provider, string inf) =>
        new(id, name, cls, [hwId], [], new InstalledDriver(DriverVersion.Parse(version), new DateOnly(2025, 3, 12), provider, inf, null));
}

internal sealed class DemoProvider(DriverSource source, params (string DeviceId, string Version, bool Firmware)[] offers) : IDriverProvider
{
    public DriverSource Source => source;

    public bool IsApplicable(SystemInfo system) => true;

    public Task<IReadOnlyList<DriverCandidate>> GetCandidatesAsync(SystemInfo system, IReadOnlyList<Device> devices, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<DriverCandidate>>(offers
            .Select(o => new DriverCandidate(
                o.DeviceId, source, DriverVersion.Parse(o.Version), new DateOnly(2026, 11, 1),
                $"{source.Id}-demo-{o.Version}", $"{source.DisplayName} {o.Version}",
                new Uri($"https://example.invalid/{source.Id}/{o.Version}"), new string('0', 64), null,
                "demo", o.Firmware, RequiresReboot: o.Firmware))
            .ToList());

    public static IReadOnlyList<IDriverProvider> All() =>
    [
        new DemoProvider(DriverSource.Dell,
            (DemoIds.Wifi, "23.20.0.4", false), (DemoIds.Wifi, "23.30.0.6", false), (DemoIds.Wifi, "23.40.0.4", false),
            (DemoIds.Gpu, "31.0.15.5123", false),
            (DemoIds.Touchpad, "19.5.35.29", false),
            (DemoIds.Bios, "1.12.0", true)),
        new DemoProvider(DriverSource.WindowsUpdate,
            (DemoIds.Audio, "6.0.9600.1", false)),
        new DemoProvider(DriverSource.Intel,
            (DemoIds.Wifi, "23.30.0.6", false), (DemoIds.Wifi, "23.60.1.2", false)),
    ];
}

internal static class DemoIds
{
    public const string Wifi = @"PCI\VEN_8086&DEV_51F0\DEMO&WIFI";
    public const string Gpu = @"PCI\VEN_10DE&DEV_28A0\DEMO&GPU";
    public const string Audio = @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0289\DEMO&AUDIO";
    public const string Touchpad = @"HID\VEN_06CB&DEV_CEF7\DEMO&TOUCHPAD";
    public const string Bios = @"ACPI\DEMO&BIOS";
}
