namespace FenoUpdater.Core.Models;

/// <summary>What kind of publisher a source is. The order is the recommendation priority.</summary>
public enum SourceKind
{
    /// <summary>The PC maker (Dell, HP, ...): validated for the specific model.</summary>
    PcMaker = 0,

    /// <summary>Windows Update, including drivers shipped in the box with Windows.</summary>
    WindowsUpdate = 1,

    /// <summary>The component maker (Intel, NVIDIA, AMD, ...): newest but generic.</summary>
    ComponentMaker = 2,
}

/// <summary>
/// A place drivers come from. <see cref="Id"/> is stable and lower-case: it is used by the
/// CLI (<c>--source</c>), settings and JSON output, so never rename an existing one.
/// </summary>
public sealed record DriverSource(string Id, SourceKind Kind, string DisplayName)
{
    public static readonly DriverSource Dell = new("dell", SourceKind.PcMaker, "Dell");
    public static readonly DriverSource Hp = new("hp", SourceKind.PcMaker, "HP");
    public static readonly DriverSource WindowsUpdate = new("wu", SourceKind.WindowsUpdate, "Windows Update");
    public static readonly DriverSource Intel = new("intel", SourceKind.ComponentMaker, "Intel");
    public static readonly DriverSource Nvidia = new("nvidia", SourceKind.ComponentMaker, "NVIDIA");

    /// <summary>Lower value = higher priority (see SPEC §3.2).</summary>
    public int Priority => (int)Kind;

    public override string ToString() => Id;
}
