using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace FenoUpdater.Core.Providers.Dell;

/// <summary>
/// Pure parser for the Dell Command Update catalogs (CatalogIndexPC.xml and per-model
/// catalogs). Streams the XML (catalogs are ~5 MB) and accepts UTF-8 or UTF-16 with BOM.
/// Format notes: docs/providers/dell.md.
/// </summary>
public static class DellCatalogParser
{
    private static readonly XNamespace Ns = "openmanage/cm/dm";

    /// <summary>Only these hosts are accepted, both as baseLocation and in the final URL.</summary>
    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "downloads.dell.com",
        "dl.dell.com",
    };

    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreWhitespace = true,
        MaxCharactersInDocument = 64 * 1024 * 1024, // real catalogs are ~5 MB
    };

    public static DellIndex ParseIndex(Stream xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        using var reader = XmlReader.Create(xml, ReaderSettings);
        reader.MoveToContent();
        var baseLocation = reader.GetAttribute("baseLocation") ?? "downloads.dell.com";
        var version = reader.GetAttribute("version") ?? string.Empty;

        var entries = new List<DellIndexEntry>();
        foreach (var group in ReadElements(reader, "GroupManifest"))
        {
            var info = group.Element(Ns + "ManifestInformation");
            var uri = info is null ? null : BuildUri(baseLocation, (string?)info.Attribute("path"));
            var sha256 = info is null ? null : Sha256Of(info);
            if (uri is null || sha256 is null)
            {
                continue; // fail closed: an unverifiable catalog is never used
            }

            foreach (var model in group.Descendants(Ns + "Model"))
            {
                entries.Add(new DellIndexEntry(
                    SystemId: (string?)model.Attribute("systemID") ?? string.Empty,
                    ModelName: DisplayText(model),
                    CatalogUri: uri,
                    Sha256: sha256,
                    Size: (long?)info!.Attribute("size")));
            }
        }

        return new DellIndex(version, entries);
    }

    public static IReadOnlyList<DellComponent> ParseCatalog(Stream xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        using var reader = XmlReader.Create(xml, ReaderSettings);
        reader.MoveToContent();
        var baseLocation = reader.GetAttribute("baseLocation") ?? "downloads.dell.com";

        var components = new List<DellComponent>();
        foreach (var element in ReadElements(reader, "SoftwareComponent"))
        {
            if (ToComponent(element, baseLocation) is { } component)
            {
                components.Add(component);
            }
        }

        return components;
    }

    private static DellComponent? ToComponent(XElement c, string baseLocation)
    {
        var uri = BuildUri(baseLocation, (string?)c.Attribute("path"));
        var sha256 = Sha256Of(c);
        if (uri is null || sha256 is null)
        {
            return null; // fail closed: no pinned URL or no valid SHA-256, no candidate
        }

        var inf = c.Element(Ns + "SupportedDCHDevices")?.Elements(Ns + "Device")
            .Select(d => new DellInf(
                InfType: (string?)d.Attribute("infType") ?? string.Empty,
                Version: (string?)d.Attribute("version"),
                HardwareIds: d.Elements(Ns + "Generic").Select(g => g.Value.Trim())
                    .Concat(d.Elements(Ns + "PCIInfo").Select(PciHardwareId).OfType<string>())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList()))
            .ToList() ?? [];

        return new DellComponent(
            ReleaseId: (string?)c.Attribute("releaseID") ?? string.Empty,
            Name: DisplayText(c.Element(Ns + "Name")),
            ComponentType: (string?)c.Element(Ns + "ComponentType")?.Attribute("value") ?? string.Empty,
            Category: (string?)c.Element(Ns + "Category")?.Attribute("value") ?? string.Empty,
            VendorVersion: (string?)c.Attribute("vendorVersion") ?? string.Empty,
            DellVersion: (string?)c.Attribute("dellVersion") ?? string.Empty,
            DownloadUri: uri,
            Size: (long?)c.Attribute("size"),
            Released: DateTimeOffset.TryParse((string?)c.Attribute("dateTime"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var released) ? released : null,
            Sha256: sha256,
            Criticality: (int?)c.Element(Ns + "Criticality")?.Attribute("value"),
            SystemIds: c.Descendants(Ns + "Model").Select(m => (string?)m.Attribute("systemID")).OfType<string>().ToList(),
            OperatingSystems: c.Element(Ns + "SupportedOperatingSystems")?.Elements(Ns + "OperatingSystem")
                .Select(o => new DellOperatingSystem((string?)o.Attribute("osCode") ?? string.Empty, (string?)o.Attribute("osArch") ?? string.Empty))
                .ToList() ?? [],
            Inf: inf);
    }

    /// <summary>PCIInfo → <c>PCI\VEN_8086&amp;DEV_51F0&amp;SUBSYS_16511A56</c> (SUBSYS = subsystem id + subsystem vendor).</summary>
    private static string? PciHardwareId(XElement pci)
    {
        var vendor = (string?)pci.Attribute("vendorID");
        var device = (string?)pci.Attribute("deviceID");
        if (string.IsNullOrEmpty(vendor) || string.IsNullOrEmpty(device))
        {
            return null;
        }

        var subDevice = (string?)pci.Attribute("subDeviceID");
        var subVendor = (string?)pci.Attribute("subVendorID");
        var id = $@"PCI\VEN_{vendor}&DEV_{device}";
        return string.IsNullOrEmpty(subDevice) || string.IsNullOrEmpty(subVendor)
            ? id.ToUpperInvariant()
            : $"{id}&SUBSYS_{subDevice}{subVendor}".ToUpperInvariant();
    }

    /// <summary>
    /// Builds <c>https://{baseLocation}/{path}</c> and pins it: allowed host only, HTTPS on the
    /// default port, no user info, query or fragment, and no suspicious characters in the path.
    /// </summary>
    internal static Uri? BuildUri(string baseLocation, string? path)
    {
        if (!AllowedHosts.Contains(baseLocation)
            || string.IsNullOrWhiteSpace(path)
            || path.Any(ch => char.IsControl(ch) || ch is '\\' or '%' or '?' or '#' or '@' or ':')
            || path.Split('/').Any(segment => segment is ".." or "."))
        {
            return null;
        }

        if (!Uri.TryCreate($"https://{baseLocation}/{path.TrimStart('/')}", UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0
            || uri.Query.Length > 0
            || uri.Fragment.Length > 0
            || !AllowedHosts.Contains(uri.Host))
        {
            return null;
        }

        return uri;
    }

    /// <summary>The SHA-256 hash, lower-cased, or null when missing or not 64 hex characters.</summary>
    private static string? Sha256Of(XElement element)
    {
        var value = element.Element(Ns + "Cryptography")?.Elements(Ns + "Hash")
            .FirstOrDefault(h => string.Equals((string?)h.Attribute("algorithm"), "SHA256", StringComparison.OrdinalIgnoreCase))
            ?.Value.Trim().ToLowerInvariant();
        return Models.DriverCandidate.IsValidSha256(value) ? value : null;
    }

    private static string DisplayText(XElement? element) =>
        (element?.Elements(Ns + "Display").FirstOrDefault(d => (string?)d.Attribute("lang") == "en")
            ?? element?.Element(Ns + "Display"))?.Value.Trim() ?? string.Empty;

    /// <summary>Yields the direct children of the root with the given name, one at a time.</summary>
    private static IEnumerable<XElement> ReadElements(XmlReader reader, string localName)
    {
        reader.Read();
        while (!reader.EOF)
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == localName && reader.NamespaceURI == Ns.NamespaceName)
            {
                yield return (XElement)XNode.ReadFrom(reader);
            }
            else
            {
                reader.Read();
            }
        }
    }
}
