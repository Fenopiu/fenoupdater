namespace FenoUpdater.Core.Providers.Dell;

/// <summary>One per-model catalog listed in CatalogIndexPC.xml.</summary>
public sealed record DellIndexEntry(string SystemId, string ModelName, Uri CatalogUri, string Sha256, long? Size);

public sealed record DellIndex(string Version, IReadOnlyList<DellIndexEntry> Entries)
{
    /// <summary>Finds the catalog for a machine by its BIOS system id (Win32_ComputerSystem.SystemSKUNumber).</summary>
    public DellIndexEntry? FindBySystemId(string? systemId) =>
        string.IsNullOrWhiteSpace(systemId)
            ? null
            : Entries.FirstOrDefault(e => e.SystemId.Equals(systemId.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>A <c>SoftwareComponent</c> (one downloadable Dell Update Package).</summary>
/// <param name="VendorVersion">Package version. Not necessarily the INF DriverVer: see <see cref="Inf"/>.</param>
/// <param name="Inf">The INFs inside the package with their own versions and hardware ids.</param>
public sealed record DellComponent(
    string ReleaseId,
    string Name,
    string ComponentType,
    string Category,
    string VendorVersion,
    string DellVersion,
    Uri DownloadUri,
    long? Size,
    DateTimeOffset? Released,
    string Sha256,
    int? Criticality,
    IReadOnlyList<string> SystemIds,
    IReadOnlyList<DellOperatingSystem> OperatingSystems,
    IReadOnlyList<DellInf> Inf)
{
    /// <summary>BIOS and device firmware (docks, EC, ...): never part of "Update all" (SPEC §5).</summary>
    public bool IsFirmware =>
        ComponentType.Equals("BIOS", StringComparison.OrdinalIgnoreCase)
        || ComponentType.Equals("FRMW", StringComparison.OrdinalIgnoreCase);

    /// <summary>Only plain drivers are mapped to devices; anything else (apps, firmware, unknown types) is not.</summary>
    public bool IsDriver => ComponentType.Equals("DRVR", StringComparison.OrdinalIgnoreCase);
}

public sealed record DellOperatingSystem(string OsCode, string Architecture);

/// <param name="InfType">base, extension, component or app for DCH packages; <see cref="Legacy"/>
/// for entries read from the older <c>SupportedDevices</c> list.</param>
/// <param name="Version">INF DriverVer, comparable with the installed driver version. Always null
/// for legacy entries: there the package <c>vendorVersion</c> is the driver version.</param>
/// <param name="HardwareIds">From <c>Generic</c> elements and from <c>PCIInfo</c>
/// (rebuilt as PCI, HDAUDIO and INTELAUDIO ids).</param>
public sealed record DellInf(string InfType, string? Version, IReadOnlyList<string> HardwareIds)
{
    public const string Legacy = "legacy";
}
