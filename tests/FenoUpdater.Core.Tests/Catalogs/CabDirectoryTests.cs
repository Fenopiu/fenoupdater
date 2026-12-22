using System.Buffers.Binary;
using System.Text;
using FenoUpdater.Core.Catalogs;

namespace FenoUpdater.Core.Tests.Catalogs;

public class CabDirectoryTests
{
    /// <summary>A minimal cabinet header + CFFILE table (no data blocks are needed to list entries).</summary>
    private static MemoryStream Cab(params (string Name, uint Size)[] files)
    {
        var table = new MemoryStream();
        foreach (var (name, size) in files)
        {
            var entry = new byte[16];
            BinaryPrimitives.WriteUInt32LittleEndian(entry, size);
            table.Write(entry);
            table.Write(Encoding.Latin1.GetBytes(name));
            table.WriteByte(0);
        }

        var header = new byte[36];
        "MSCF"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8), (uint)(36 + table.Length));
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(16), 36);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(26), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(28), (ushort)files.Length);
        var cab = new MemoryStream();
        cab.Write(header);
        table.WriteTo(cab);
        return cab;
    }

    [Fact]
    public void Lists_names_and_sizes()
    {
        using var cab = Cab(("CatalogIndexPC.xml", 1234), (@"sub\b.xml", 5));
        var entries = CabDirectory.Read(cab);
        Assert.Equal([new("CatalogIndexPC.xml", 1234), new(@"sub\b.xml", 5)], entries);
        CabDirectory.EnsureSafe(entries, 10_000);
    }

    [Theory]
    [InlineData(@"..\evil.dll")]
    [InlineData(@"a\..\..\evil.dll")]
    [InlineData(@"\Windows\evil.dll")]
    [InlineData(@"C:\evil.dll")]
    [InlineData("a/../evil.dll")]
    [InlineData("file.xml:stream")]
    [InlineData("evil.xml.")]
    [InlineData(@"a\\b.xml")]
    [InlineData("")]
    public void Rejects_names_that_could_escape_the_folder(string name)
    {
        using var cab = Cab((name, 1));
        Assert.Throws<CatalogIntegrityException>(() => CabDirectory.EnsureSafe(CabDirectory.Read(cab), 10_000));
    }

    [Fact]
    public void Rejects_cabinets_that_expand_beyond_the_cap()
    {
        using var cab = Cab(("a.xml", 600), ("b.xml", 600));
        Assert.Throws<CatalogIntegrityException>(() => CabDirectory.EnsureSafe(CabDirectory.Read(cab), 1000));
    }

    [Fact]
    public void Rejects_non_cabinets_and_truncated_tables()
    {
        using var notCab = new MemoryStream(new byte[64]);
        Assert.Throws<CatalogIntegrityException>(() => CabDirectory.Read(notCab));

        using var cab = Cab(("a.xml", 1));
        cab.SetLength(cab.Length - 2); // cut inside the name
        Assert.ThrowsAny<Exception>(() => CabDirectory.Read(cab));
    }
}
