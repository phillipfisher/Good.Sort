using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Good.Sort.Core;
using Good.Sort.Storage;

namespace Good.Sort.Tests;

public class ContentTests
{
    internal static IContentSource Source { get; } = new CheckoutSource([]);

    [Fact]
    public void All_starter_content_loads()
    {
        var library = ContentLibrary.Load(Source);
        Assert.Empty(library.Problems);
        Assert.Equal(50, library.Puzzles.Count);
        foreach (var mode in Names.Modes)
        {
            Assert.True(library.IsPlayable(mode));
            Assert.All(Names.Difficulties, d => Assert.Equal(2, library.PuzzlesOf(mode, d).Count));
        }

        Assert.Equal(10, library.Sprites.Count);
        Assert.Equal(PlayerState.AllFrames, library.Frames.Select(f => f.Id));
        Assert.Equal(10, library.Theme.Symbols.Values.Distinct().Count());
        var pair = library.PuzzlesOf(SortMode.Liquid, Difficulty.Hard);
        Assert.Equal(pair[1], library.After(pair[0]));
        Assert.Null(library.After(pair[1]));
        Assert.Null(library.After(TestFiles.Golden(SortMode.Liquid, Difficulty.Hard)));
    }

    [Fact]
    public void Authored_puzzles_come_from_the_same_generator()
    {
        // The seeds are recorded in the puzzles, so all fifty are vectors as well.
        foreach (var puzzle in ContentLibrary.Load(Source).Puzzles)
        {
            var again = Generator.Generate(puzzle.Mode, puzzle.Difficulty, puzzle.Seed);
            Assert.Equal(puzzle.Solution, again.Solution);
            Assert.Equal(puzzle.Containers.SelectMany(c => c.Items), again.Containers.SelectMany(c => c.Items));
        }
    }

    [Theory]
    [InlineData("invalid-traversal.goodsort")]
    [InlineData("invalid-digest.goodsort")]
    public void Malformed_fixtures_are_refused(string name)
    {
        var bytes = TestFiles.ContentFixture(name);
        Assert.Throws<InvalidDataFormatException>(() => ContentLibrary.ReadPack(Describe("starter-color", bytes), bytes, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void A_damaged_pack_is_left_out_and_the_rest_stays_playable()
    {
        var damaged = File.ReadAllBytes(Path.Combine(TestFiles.Content, "content", "starter-color.goodsort"));
        damaged[200] ^= 1;
        var library = ContentLibrary.Load(new CheckoutSource(new() { ["starter-color.goodsort"] = damaged, ["sprites/apple.png"] = [1, 2, 3] }));
        Assert.Equal(40, library.Puzzles.Count);
        Assert.Equal(2, library.Problems.Count);
        Assert.False(library.IsPlayable(SortMode.Shelf));
        Assert.True(library.IsPlayable(SortMode.Color));
    }

    [Fact]
    public void A_changed_catalog_is_refused() =>
        Assert.Throws<InvalidDataFormatException>(() => ContentLibrary.Load(new CheckoutSource(new() { ["catalog.json"] = "{}"u8.ToArray() })));

    [Fact]
    public void Archives_outside_the_allowed_subset_are_refused()
    {
        var good = Zip(z => Add(z, "manifest.json", "{}"));
        Assert.Single(PackageArchive.Read(good, TestContext.Current.CancellationToken));
        Refuse(Zip(z => Add(z, "../manifest.json", "{}")));
        Refuse(Zip(z => Add(z, "/manifest.json", "{}")));
        Refuse(Zip(z => Add(z, "puzzles\\a.json", "{}")));
        Refuse(Zip(z => Add(z, "C:manifest.json", "{}")));
        Refuse(Zip(z => Add(z, "Manifest.json", "{}")));
        Refuse(Zip(z => Add(z, "puzzles/", string.Empty)));
        Refuse(Zip(z => Add(z, "puzzles/a.zip", "{}")));
        Refuse(Zip(z => Add(z, "manifest.json\n", "{}")));
        Refuse(Zip(z => Add(z, "manifest.json", string.Empty)));
        Refuse(Zip(z =>
        {
            Add(z, "manifest.json", "{}");
            Add(z, "manifest.json", "{}");
        }));
        Refuse(Zip(z => Add(z, "manifest.json", new string(' ', PackageArchive.MaxEntryBytes + 1))));
        Refuse(Zip(z => Add(z, "manifest.json", "{}").ExternalAttributes = unchecked((int)0xA1FF0000)));
        Refuse(Zip(z => Add(z, "manifest.json", "{}").Comment = "x"));
        Refuse(Zip(z => z.Comment = "x", "manifest.json"));
        Refuse(Zip(z =>
        {
            for (var i = 0; i < PackageArchive.MaxEntries + 1; i++)
            {
                Add(z, $"puzzles/{i}.json", "{}");
            }
        }));
        Refuse([]);
        Refuse([.. good, 0]);
        Refuse([0, .. good]);
        Refuse(good[..^1]);
        Refuse(new byte[22]);
    }

    [Fact]
    public void No_changed_byte_of_an_archive_is_read_as_something_else()
    {
        var good = File.ReadAllBytes(Path.Combine(TestFiles.Content, "content", "toy-box.goodsorttheme"));
        var expected = PackageArchive.Read(good, TestContext.Current.CancellationToken);
        for (var i = 0; i < good.Length; i++)
        {
            foreach (var flip in (byte[])[1, 0x80, 0xFF])
            {
                var bytes = (byte[])good.Clone();
                bytes[i] ^= flip;
                try
                {
                    // Times and versions carry no meaning, but the contents must never differ.
                    var entries = PackageArchive.Read(bytes, TestContext.Current.CancellationToken);
                    Assert.All(expected, e => Assert.Equal(e.Value, entries[e.Key]));
                }
                catch (InvalidDataFormatException)
                {
                }
            }
        }
    }

    [Theory]
    [InlineData("""{"a":1,"a":2}""")]
    [InlineData("""{"a":NaN}""")]
    [InlineData("""{"a":1.0}""")]
    [InlineData("""{"a":1e0}""")]
    [InlineData("""{"a":-1}""")]
    [InlineData("""{"a":2147483648}""")]
    [InlineData("""{"a":"1"}""")]
    [InlineData("""{"a":1,"b":1}""")]
    [InlineData("""{"b":1}""")]
    [InlineData("""{"a":1,}""")]
    [InlineData("""{"a":1}//""")]
    [InlineData("""{"a":1}{}""")]
    [InlineData("[1]")]
    [InlineData("")]
    public void Loose_json_is_refused(string json) => Assert.Throws<InvalidDataFormatException>(() => StrictJson.Read(Encoding.UTF8.GetBytes(json), e => e.Object("a").Int("a")));

    [Fact]
    public void Text_encoding_and_nesting_are_checked()
    {
        static int Read(byte[] bytes) => StrictJson.Read(bytes, e => e.Object("a").Int("a"));
        Assert.Equal(1, Read("""{"a":1}"""u8.ToArray()));
        Assert.Throws<InvalidDataFormatException>(() => Read([0xEF, 0xBB, 0xBF, .. """{"a":1}"""u8]));
        Assert.Throws<InvalidDataFormatException>(() => Read([(byte)'"', 0xFF, (byte)'"']));
        var deep = new string('[', 33) + new string(']', 33);
        Assert.Throws<InvalidDataFormatException>(() => StrictJson.Read(Encoding.UTF8.GetBytes(deep), _ => 0));
        Assert.Throws<InvalidDataFormatException>(() => StrictJson.Read("""{"a":"\u0000"}"""u8.ToArray(), e => e.Text("a", 9)));
        Assert.Throws<InvalidDataFormatException>(() => StrictJson.Read("""{"a":"id\n"}"""u8.ToArray(), e => e.Id("a")));
    }

    [Theory]
    [InlineData("\"schemaVersion\":1", "\"schemaVersion\":2", true)]
    [InlineData("\"generatorVersion\":1", "\"generatorVersion\":2", true)]
    [InlineData("\"capacity\":2", "\"capacity\":81", false)]
    [InlineData("\"mode\":\"color\"", "\"mode\":\"Color\"", false)]
    [InlineData("\"mode\":\"color\"", "\"mode\":\"0\"", false)]
    [InlineData("\"revision\":1", "\"revision\":0", false)]
    [InlineData("\"seed\":123456789", "\"seed\":4294967296", false)]
    [InlineData("\"count\":1", "\"count\":2", false)]
    [InlineData("\"color\":\"rose\"", "\"color\":\"amber\"", false)]
    public void Changed_puzzles_are_refused(string text, string replacement, bool newer)
    {
        var json = Encoding.UTF8.GetString(TestFiles.ContentFixture("generator-color-beginner.json")).ReplaceLineEndings("\n");
        json = json.Replace("\": ", "\":", StringComparison.Ordinal);
        Assert.Contains(text, json, StringComparison.Ordinal);
        var changed = Encoding.UTF8.GetBytes(json.Replace(text, replacement, StringComparison.Ordinal));
        var error = Assert.ThrowsAny<InvalidDataFormatException>(() => PuzzleJson.Parse(changed));
        Assert.Equal(newer, error is UnsupportedVersionException);
    }

    private static void Refuse(byte[] archive) => Assert.Throws<InvalidDataFormatException>(() => PackageArchive.Read(archive));

    private static CatalogFile Describe(string id, byte[] bytes) => new("goodsort", id, 1, id + ".goodsort", bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));

    private static byte[] Zip(Action<ZipArchive> fill, string? entry = null)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            if (entry is not null)
            {
                Add(zip, entry, "{}");
            }

            fill(zip);
        }

        return stream.ToArray();
    }

    private static ZipArchiveEntry Add(ZipArchive zip, string name, string text)
    {
        var entry = zip.CreateEntry(name);
        using var stream = entry.Open();
        stream.Write(Encoding.UTF8.GetBytes(text));
        return entry;
    }

    /// <summary>The checkout seen as the staged folder of the app, with optional replacements.</summary>
    private sealed class CheckoutSource(Dictionary<string, byte[]> replaced) : IContentSource
    {
        public Stream Open(string path) => replaced.TryGetValue(path, out var bytes)
            ? new MemoryStream(bytes)
            : File.OpenRead(Path.Combine(TestFiles.Content, path.Contains('/', StringComparison.Ordinal) ? "design" : "content", path));
    }
}
