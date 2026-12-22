using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using FenoUpdater.Core.Catalogs;
using FenoUpdater.Core.Models;

namespace FenoUpdater.Core.Providers.Nvidia;

/// <summary>A row of NVIDIA's lookup tables: a product series (parent = product type) or a product (parent = series).</summary>
public sealed record NvidiaLookupValue(int ParentId, string Name, int Value);

/// <param name="Version">Marketing version, e.g. "582.78".</param>
public sealed record NvidiaDriver(
    string Id,
    string Name,
    string Version,
    DateOnly? ReleaseDate,
    Uri? DetailsUri,
    bool IsBeta);

/// <summary>Parses NVIDIA's driver-search lookup XML and driver list JSON (docs/providers/nvidia.md).</summary>
public static class NvidiaCatalogParser
{
    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = 16L * 1024 * 1024,
    };

    public static IReadOnlyList<NvidiaLookupValue> ParseLookup(Stream xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        using var reader = XmlReader.Create(xml, ReaderSettings);
        var document = XDocument.Load(reader);
        return document.Descendants("LookupValue")
            .Select(v => (Parent: (string?)v.Attribute("ParentID"), Name: (string?)v.Element("Name"), Value: (string?)v.Element("Value")))
            .Where(v => int.TryParse(v.Parent, CultureInfo.InvariantCulture, out _) && int.TryParse(v.Value, CultureInfo.InvariantCulture, out _) && !string.IsNullOrWhiteSpace(v.Name))
            .Select(v => new NvidiaLookupValue(int.Parse(v.Parent!, CultureInfo.InvariantCulture), v.Name!.Trim(), int.Parse(v.Value!, CultureInfo.InvariantCulture)))
            .ToList();
    }

    public static IReadOnlyList<NvidiaDriver> ParseDrivers(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
        if (!document.RootElement.TryGetProperty("IDS", out var ids) || ids.ValueKind != JsonValueKind.Array)
        {
            return []; // "no driver for this product/OS" comes back without IDS
        }

        return ids.EnumerateArray()
            .Select(e => e.GetProperty("downloadInfo"))
            .Select(i => new NvidiaDriver(
                Id: Text(i, "ID"),
                Name: DisplayText.Clean(WebUtility.UrlDecode(Text(i, "Name"))),
                Version: Text(i, "Version"),
                ReleaseDate: DateOnly.TryParseExact(Text(i, "ReleaseDateTime"), "ddd MMM d, yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null,
                DetailsUri: OfficialPage(Text(i, "DetailsURL")),
                IsBeta: Text(i, "IsBeta") != "0"))
            .ToList();
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    private static Uri? OfficialPage(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0
        && uri.Host.Equals("www.nvidia.com", StringComparison.OrdinalIgnoreCase)
            ? uri
            : null;
}

/// <summary>Maps between NVIDIA marketing versions ("582.78") and Windows DriverVer ("32.0.15.8278").</summary>
public static partial class NvidiaVersion
{
    /// <summary>
    /// The marketing number is the last digit(s) of DriverVer's third field followed by its fourth
    /// field: 32.0.15.8278 → 5 + 8278 → 582.78. Null for non-NVIDIA-style versions.
    /// </summary>
    public static string? ToMarketing(DriverVersion driverVer) =>
        driverVer.Build is >= 10 and < 100 && driverVer.Revision is >= 0 and <= 9999
            ? FromDigits(((driverVer.Build - 10) * 10000) + driverVer.Revision)
            : null;

    /// <summary>
    /// Builds a DriverVer for <paramref name="marketing"/> that compares correctly with
    /// <paramref name="installed"/>: same first two fields, NVIDIA's third and fourth fields.
    /// </summary>
    public static DriverVersion? ToDriverVersion(string marketing, DriverVersion installed)
    {
        if (!Marketing().IsMatch(marketing))
        {
            return null;
        }

        var parts = marketing.Split('.');
        var number = (int.Parse(parts[0], CultureInfo.InvariantCulture) * 100) + int.Parse(parts[1], CultureInfo.InvariantCulture);
        return new DriverVersion(installed.Major, installed.Minor, 10 + (number / 10000), number % 10000);
    }

    private static string FromDigits(int number) =>
        string.Create(CultureInfo.InvariantCulture, $"{number / 100}.{number % 100:00}");

    [GeneratedRegex(@"^\d{3,4}\.\d{2}$")]
    private static partial Regex Marketing();
}

/// <summary>Finds NVIDIA's product id for a device by its Windows name.</summary>
public static partial class NvidiaProductMatcher
{
    /// <param name="series">Series rows (Value = series id).</param>
    /// <param name="products">Product rows (ParentId = series id).</param>
    /// <param name="isPortable">Laptop chassis, if known; otherwise inferred from the device name.</param>
    /// <returns>(series id, product id), or null when no product has exactly this name.</returns>
    public static (int SeriesId, int ProductId)? Find(
        string deviceName,
        bool? isPortable,
        IReadOnlyList<NvidiaLookupValue> series,
        IReadOnlyList<NvidiaLookupValue> products)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(products);
        var name = Normalize(deviceName);
        if (name.Length == 0)
        {
            return null;
        }

        var notebook = isPortable ?? NotebookHint().IsMatch(deviceName);
        var notebookSeries = series.Where(s => s.Name.Contains("Notebook", StringComparison.OrdinalIgnoreCase)).Select(s => s.Value).ToHashSet();
        var knownSeries = series.Select(s => s.Value).ToHashSet();

        var matches = products.Where(p => knownSeries.Contains(p.ParentId) && Normalize(p.Name) == name).ToList();
        var preferred = matches.FirstOrDefault(p => notebookSeries.Contains(p.ParentId) == notebook) ?? matches.FirstOrDefault();
        return preferred is null ? null : (preferred.ParentId, preferred.Value);
    }

    /// <summary>"NVIDIA GeForce GTX 1050 Ti with Max-Q Design" → "geforce gtx 1050 ti".</summary>
    internal static string Normalize(string name)
    {
        var text = Decorations().Replace(name, " ");
        return Spaces().Replace(text, " ").Trim().ToLowerInvariant();
    }

    [GeneratedRegex(@"\bNVIDIA\b|\(TM\)|\(R\)|™|®|\bwith Max-Q Design\b", RegexOptions.IgnoreCase)]
    private static partial Regex Decorations();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"Max-Q|Laptop|Mobile|Notebook", RegexOptions.IgnoreCase)]
    private static partial Regex NotebookHint();
}
