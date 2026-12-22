using FenoUpdater.Core.Matching;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Providers.Dell;

/// <summary>Turns parsed Dell components into <see cref="DriverCandidate"/>s for the scanned devices.</summary>
public static class DellCandidateMapper
{
    // Dell osCode values per Windows release and architecture (observed in real catalogs;
    // see docs/providers/dell.md). Windows 10 and 11 both report 10.0, so the build decides.
    private static readonly string[] Windows11X64 = ["W21H4", "W21P4"];
    private static readonly string[] Windows11Arm64 = ["W11AH", "W11AP"];
    private static readonly string[] Windows10X64 = ["W10H4", "W10P4"];
    private const int FirstWindows11Build = 22000;

    public static IReadOnlyList<DriverCandidate> Map(
        IEnumerable<DellComponent> components,
        SystemInfo system,
        IReadOnlyList<Device> devices)
    {
        ArgumentNullException.ThrowIfNull(components);
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(devices);

        var result = new List<DriverCandidate>();
        if (!IsDell(system) || string.IsNullOrWhiteSpace(system.SystemSku))
        {
            return result; // fail closed: never offer Dell packages to a machine we cannot identify
        }

        foreach (var component in components.Where(c => c.IsDriver && SupportsSystem(c, system) && SupportsOs(c, system)))
        {
            foreach (var device in devices)
            {
                if (Match(component, device) is { } match)
                {
                    result.Add(new DriverCandidate(
                        device.InstanceId,
                        DriverSource.Dell,
                        match.Version,
                        component.Released is { } r ? DateOnly.FromDateTime(r.Date) : null,
                        component.ReleaseId,
                        component.Name,
                        component.DownloadUri,
                        component.Sha256,
                        component.Size,
                        match.HardwareId,
                        component.IsFirmware,
                        RequiresReboot: component.IsFirmware));
                }
            }
        }

        return result;
    }

    // Only drivers are mapped. BIOS/firmware carry no hardware ids: matching them needs the BIOS
    // version from Win32_BIOS (open question in docs/providers/dell.md).
    // DCH packages: the version is the INF DriverVer; INFs without a parsable version are skipped,
    // because the package vendorVersion is a different number there.
    // Legacy packages (no per-INF list): vendorVersion is the driver version (verified on the
    // XPS 15 9570: Realtek package T2GDD 6.0.8991.1 installs DriverVer 6.0.8991.1).
    private static (DriverVersion Version, string HardwareId)? Match(DellComponent component, Device device)
    {
        foreach (var inf in component.Inf)
        {
            var versionText = inf.InfType switch
            {
                "base" or "component" => inf.Version,
                DellInf.Legacy => component.VendorVersion,
                _ => null,
            };
            if (DriverVersion.TryParse(versionText, out var version)
                && HardwareIdMatcher.FindMatch(device, inf.HardwareIds) is { } matchedId)
            {
                return (version, matchedId);
            }
        }

        return null;
    }

    private static bool IsDell(SystemInfo system) =>
        system.Manufacturer.StartsWith("Dell", StringComparison.OrdinalIgnoreCase);

    private static bool SupportsSystem(DellComponent component, SystemInfo system) =>
        component.SystemIds.Contains(system.SystemSku!, StringComparer.OrdinalIgnoreCase);

    private static bool SupportsOs(DellComponent component, SystemInfo system)
    {
        if (component.OperatingSystems.Count == 0)
        {
            return true; // e.g. BIOS: OS independent
        }

        var isArm = system.Architecture.Equals("arm64", StringComparison.OrdinalIgnoreCase);
        var codes = system.OsVersion.Build >= FirstWindows11Build
            ? (isArm ? Windows11Arm64 : Windows11X64)
            : (isArm ? [] : Windows10X64);
        var arch = isArm ? "ARM64" : "x64";

        return component.OperatingSystems.Any(os =>
            codes.Contains(os.OsCode, StringComparer.OrdinalIgnoreCase)
            && os.Architecture.Equals(arch, StringComparison.OrdinalIgnoreCase));
    }
}
