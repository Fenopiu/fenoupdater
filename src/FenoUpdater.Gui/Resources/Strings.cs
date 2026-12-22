using System.Globalization;
using System.Resources;

namespace FenoUpdater.Gui.Resources;

/// <summary>
/// Typed access to Strings.resx / Strings.it.resx. Hand-written because WPF's intermediate
/// markup-compilation project does not run the strongly typed resource generator.
/// Add a property here for every new key (see the localize skill).
/// </summary>
internal static class Strings
{
    private static readonly ResourceManager Manager = new("FenoUpdater.Gui.Resources.Strings", typeof(Strings).Assembly);

    public static string App_Title => Get(nameof(App_Title));
    public static string Main_Heading => Get(nameof(Main_Heading));
    public static string Main_Intro => Get(nameof(Main_Intro));
    public static string Main_ScanButton => Get(nameof(Main_ScanButton));
    public static string Main_CancelButton => Get(nameof(Main_CancelButton));
    public static string Main_Scanning => Get(nameof(Main_Scanning));
    public static string Main_ScanResult => Get(nameof(Main_ScanResult));
    public static string Main_ScanCancelled => Get(nameof(Main_ScanCancelled));
    public static string Main_ScanFailed => Get(nameof(Main_ScanFailed));
    public static string Main_ScanResultPartial => Get(nameof(Main_ScanResultPartial));

    private static string Get(string key) =>
        Manager.GetString(key, CultureInfo.CurrentUICulture)
        ?? throw new MissingManifestResourceException($"Missing string resource '{key}'.");
}
