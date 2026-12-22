using System.Globalization;
using System.Text;

namespace FenoUpdater.Core.Catalogs;

/// <summary>Makes vendor-supplied text safe to show in a terminal or UI.</summary>
public static class DisplayText
{
    private const int MaxLength = 200;

    /// <summary>Drops control and formatting characters (terminal escapes, bidi overrides) and caps the length.</summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(Math.Min(text.Length, MaxLength));
        foreach (var c in text)
        {
            var category = char.GetUnicodeCategory(c);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format)
            {
                continue;
            }

            builder.Append(c);
            if (builder.Length == MaxLength)
            {
                break;
            }
        }

        return builder.ToString().Trim();
    }
}
