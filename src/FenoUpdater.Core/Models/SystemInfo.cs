namespace FenoUpdater.Core.Models;

/// <summary>The machine being scanned. Used by providers to decide whether they apply.</summary>
/// <param name="Manufacturer">e.g. "Dell Inc." or "HP".</param>
/// <param name="Model">e.g. "XPS 15 9530".</param>
/// <param name="SystemSku">Vendor product code, e.g. Dell "0BEB" or HP "8A2C".</param>
/// <param name="OsVersion">Windows version, e.g. 10.0.26100.</param>
/// <param name="Architecture">"x64" or "arm64".</param>
public sealed record SystemInfo(
    string Manufacturer,
    string Model,
    string? SystemSku,
    Version OsVersion,
    string Architecture);
