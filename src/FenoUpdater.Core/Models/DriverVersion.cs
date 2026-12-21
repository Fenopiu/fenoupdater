using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace FenoUpdater.Core.Models;

/// <summary>
/// A Windows driver version as written in the INF <c>DriverVer</c> directive: up to four
/// numeric parts (<c>w.x.y.z</c>). Missing parts count as zero, so <c>23.40</c> equals
/// <c>23.40.0.0</c>. Always compare versions with this type, never as strings.
/// </summary>
public readonly record struct DriverVersion : IComparable<DriverVersion>
{
    public DriverVersion(int major, int minor = 0, int build = 0, int revision = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(major);
        ArgumentOutOfRangeException.ThrowIfNegative(minor);
        ArgumentOutOfRangeException.ThrowIfNegative(build);
        ArgumentOutOfRangeException.ThrowIfNegative(revision);
        Major = major;
        Minor = minor;
        Build = build;
        Revision = revision;
    }

    public int Major { get; }
    public int Minor { get; }
    public int Build { get; }
    public int Revision { get; }

    public static DriverVersion Parse(string text) =>
        TryParse(text, out var version)
            ? version
            : throw new FormatException($"'{text}' is not a valid driver version.");

    public static bool TryParse([NotNullWhen(true)] string? text, out DriverVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Trim().Split('.');
        if (parts.Length is < 1 or > 4)
        {
            return false;
        }

        Span<int> values = stackalloc int[4];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out values[i]))
            {
                return false;
            }
        }

        version = new DriverVersion(values[0], values[1], values[2], values[3]);
        return true;
    }

    public int CompareTo(DriverVersion other)
    {
        var result = Major.CompareTo(other.Major);
        if (result != 0) return result;
        result = Minor.CompareTo(other.Minor);
        if (result != 0) return result;
        result = Build.CompareTo(other.Build);
        return result != 0 ? result : Revision.CompareTo(other.Revision);
    }

    public static bool operator <(DriverVersion left, DriverVersion right) => left.CompareTo(right) < 0;
    public static bool operator >(DriverVersion left, DriverVersion right) => left.CompareTo(right) > 0;
    public static bool operator <=(DriverVersion left, DriverVersion right) => left.CompareTo(right) <= 0;
    public static bool operator >=(DriverVersion left, DriverVersion right) => left.CompareTo(right) >= 0;

    /// <summary>Always the full four-part form, culture-invariant.</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Build}.{Revision}");
}
