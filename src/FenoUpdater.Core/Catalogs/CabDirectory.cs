using System.Buffers.Binary;
using System.Text;

namespace FenoUpdater.Core.Catalogs;

/// <summary>
/// Reads the file table of a Microsoft cabinet (MS-CAB: CFHEADER + CFFILE entries) without
/// extracting anything, so entry names and sizes can be checked before expand.exe writes files.
/// </summary>
public static class CabDirectory
{
    private const int MaxEntries = 10_000;
    private const ushort ReservePresent = 0x0004;
    private const ushort NameIsUtf = 0x80;

    public sealed record Entry(string Name, long Size);

    /// <summary>Reads every CFFILE entry. Throws <see cref="CatalogIntegrityException"/> on a malformed header.</summary>
    public static IReadOnlyList<Entry> Read(Stream cab)
    {
        ArgumentNullException.ThrowIfNull(cab);
        Span<byte> header = stackalloc byte[36];
        cab.Position = 0;
        cab.ReadExactly(header);
        if (!header[..4].SequenceEqual("MSCF"u8))
        {
            throw new CatalogIntegrityException("Not a cabinet file.");
        }

        var filesOffset = BinaryPrimitives.ReadUInt32LittleEndian(header[16..]);
        var fileCount = BinaryPrimitives.ReadUInt16LittleEndian(header[28..]);
        if (fileCount > MaxEntries || filesOffset >= cab.Length)
        {
            throw new CatalogIntegrityException("Malformed cabinet header.");
        }

        cab.Position = filesOffset;
        var entries = new List<Entry>(fileCount);
        Span<byte> fixedPart = stackalloc byte[16];
        for (var i = 0; i < fileCount; i++)
        {
            cab.ReadExactly(fixedPart);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(fixedPart);
            var attributes = BinaryPrimitives.ReadUInt16LittleEndian(fixedPart[14..]);
            entries.Add(new Entry(ReadName(cab, (attributes & NameIsUtf) != 0), size));
        }

        return entries;
    }

    /// <summary>
    /// Fails unless every entry is a plain relative name that stays inside the extraction folder
    /// and the total size is within <paramref name="maxTotalBytes"/>.
    /// </summary>
    public static void EnsureSafe(IReadOnlyList<Entry> entries, long maxTotalBytes)
    {
        ArgumentNullException.ThrowIfNull(entries);
        long total = 0;
        foreach (var entry in entries)
        {
            total += entry.Size;
            if (!IsSafeName(entry.Name))
            {
                throw new CatalogIntegrityException("The cabinet contains an unsafe file name.");
            }
        }

        if (total > maxTotalBytes)
        {
            throw new CatalogIntegrityException($"The cabinet expands to more than {maxTotalBytes} bytes.");
        }
    }

    internal static bool IsSafeName(string name) =>
        name.Length is > 0 and <= 200
        && !name.Any(c => char.IsControl(c) || c is ':' or '/' or '*' or '?' or '"' or '<' or '>' or '|')
        && name[0] != '\\'
        && name.Split('\\').All(part => part.Length > 0 && part != "." && part != ".." && !part.EndsWith('.') && !part.EndsWith(' '));

    private static string ReadName(Stream cab, bool utf8)
    {
        var bytes = new List<byte>();
        int b;
        while ((b = cab.ReadByte()) > 0)
        {
            if (bytes.Count >= 256)
            {
                throw new CatalogIntegrityException("Malformed cabinet file name.");
            }

            bytes.Add((byte)b);
        }

        if (b < 0)
        {
            throw new CatalogIntegrityException("Truncated cabinet file table.");
        }

        return (utf8 ? Encoding.UTF8 : Encoding.Latin1).GetString(bytes.ToArray());
    }
}
