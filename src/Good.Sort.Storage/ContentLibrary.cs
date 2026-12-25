using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using Good.Sort.Core;

namespace Good.Sort.Storage;

/// <summary>Opens a bundled file by its path in the staged content, for example "sprites/apple.png".</summary>
public interface IContentSource
{
    Stream Open(string path);
}

/// <summary>A cosmetic frame with its picture.</summary>
public sealed record FrameArt(string Id, string Name, byte[] Png);

/// <summary>
/// The bundled puzzles, theme and art. Every byte is checked against the reviewed content revision before use. A damaged
/// pack is left out as a whole and the others stay playable.
/// </summary>
public sealed class ContentLibrary
{
    private readonly Dictionary<string, int> _order;

    private ContentLibrary(SortTheme theme, IReadOnlyList<Puzzle> puzzles, IReadOnlyDictionary<SortObject, byte[]> sprites, IReadOnlyList<FrameArt> frames, IReadOnlyList<string> problems)
    {
        Theme = theme;
        Puzzles = puzzles;
        Sprites = sprites;
        Frames = frames;
        Problems = problems;
        _order = puzzles.Select((p, i) => (p.Id, i)).ToDictionary(StringComparer.Ordinal);
    }

    public SortTheme Theme { get; }

    /// <summary>All starter puzzles in the order of the packs.</summary>
    public IReadOnlyList<Puzzle> Puzzles { get; }

    /// <summary>PNG pictures of the shelf objects. Empty when they are damaged.</summary>
    public IReadOnlyDictionary<SortObject, byte[]> Sprites { get; }

    public IReadOnlyList<FrameArt> Frames { get; }

    /// <summary>What could not be loaded, for support. Contains file names only.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>Shelf Sort needs its pictures; all other modes draw themselves.</summary>
    public bool IsPlayable(SortMode mode) => mode != SortMode.Shelf || Sprites.Count > 0;

    public IReadOnlyList<Puzzle> PuzzlesOf(SortMode mode, Difficulty difficulty) => [.. Puzzles.Where(p => p.Mode == mode && p.Difficulty == difficulty)];

    /// <summary>The next starter puzzle of the same mode and difficulty, or null after the last one.</summary>
    public Puzzle? After(Puzzle puzzle)
    {
        ArgumentNullException.ThrowIfNull(puzzle);
        return puzzle.Origin == PuzzleOrigin.Authored && _order.TryGetValue(puzzle.Id, out var index)
            ? Puzzles.Skip(index + 1).FirstOrDefault(p => p.Mode == puzzle.Mode && p.Difficulty == puzzle.Difficulty)
            : null;
    }

    /// <summary>Loads everything. Fails only when the catalog or the theme is damaged, because nothing works without them.</summary>
    public static ContentLibrary Load(IContentSource source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        var catalogBytes = ReadFile(source, "catalog.json", StrictJson.MaxBytes);
        Require(Sha256(catalogBytes) == ContentLock.Current.Catalog, "The catalog is not the reviewed one.");
        var catalog = StrictJson.Read(catalogBytes, ReadCatalog);
        var problems = new List<string>();
        var themes = new List<SortTheme>();
        var puzzles = new List<Puzzle>();
        var boards = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in catalog)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (file.Format == ThemeFormat)
            {
                themes.Add(ReadTheme(file, ReadFile(source, file.Path, file.Bytes)));
                continue;
            }

            try
            {
                var pack = ReadPack(file, ReadFile(source, file.Path, file.Bytes), cancellationToken);
                var keys = pack.Select(p => $"{p.Mode}/{p.Difficulty}/{StartKey(p)}").ToList();
                Require(pack.All(p => themes.Any(t => t.Id == p.ThemeId && t.Revision == p.ThemeRevision)), "The theme of a puzzle is missing.");
                Require(pack.All(p => puzzles.All(other => other.Id != p.Id)) && keys.Distinct().Count() == keys.Count && !boards.Overlaps(keys), "A puzzle exists twice.");
                puzzles.AddRange(pack);
                boards.UnionWith(keys);
            }
            catch (Exception ex) when (ex is InvalidDataFormatException or IOException)
            {
                problems.Add($"{file.Path}: {ex.Message}");
            }
        }

        Require(themes.Count == 1 && themes[0].Id == PuzzleValidator.ThemeId && themes[0].Revision == PuzzleValidator.ThemeRevision, "The theme is not supported.");
        return new ContentLibrary(themes[0], puzzles, ReadSprites(source, problems), ReadFrameArt(source, problems), problems);
    }

    /// <summary>Reads and verifies one puzzle package.</summary>
    public static IReadOnlyList<Puzzle> ReadPack(CatalogFile file, byte[] archive, CancellationToken cancellationToken = default)
    {
        var entries = Open(file, archive, cancellationToken);
        var manifest = StrictJson.Read(Entry(entries, "manifest.json"), root =>
        {
            root.Version(1);
            root.Object("schemaVersion", "format", "id", "revision", "title", "puzzles");
            root.Constant("format", PackFormat);
            root.Text("title", 80);
            Require(root.Id("id") == file.Id && root.Int("revision", 1) == file.Revision, "The package has another identity.");
            return root.List("puzzles", 1, 500, e =>
            {
                e.Object("path", "id", "revision", "sha256", "bytes");
                return new CatalogFile("json", e.Id("id"), e.Int("revision", 1), e.Text("path", 200), e.Int("bytes", 1, PackageArchive.MaxEntryBytes), e.Hash("sha256"));
            });
        });
        Require(manifest.Select(e => e.Id).Distinct(StringComparer.Ordinal).Count() == manifest.Count, "The package lists a puzzle twice.");
        Require(entries.Count == manifest.Count + 1, "The package has unexpected files.");
        var puzzles = new List<Puzzle>(manifest.Count);
        foreach (var item in manifest)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Require(item.Path == $"puzzles/{item.Id}.json", "A puzzle has an unexpected path.");
            var bytes = Entry(entries, item.Path);
            Verify(item, bytes);
            var puzzle = PuzzleJson.Parse(bytes);
            Require(puzzle.Id == item.Id && puzzle.Revision == item.Revision && puzzle.Origin == PuzzleOrigin.Authored, "A puzzle has another identity.");
            puzzles.Add(puzzle);
        }

        return puzzles;
    }

    public static SortTheme ReadTheme(CatalogFile file, byte[] archive)
    {
        var entries = Open(file, archive, default);
        var item = StrictJson.Read(Entry(entries, "manifest.json"), root =>
        {
            root.Version(1);
            root.Object("schemaVersion", "format", "id", "revision", "theme");
            root.Constant("format", ThemeFormat);
            var theme = root.GetProperty("theme").Object("path", "bytes", "sha256");
            theme.Constant("path", "theme.json");
            return new CatalogFile("json", root.Id("id"), root.Int("revision", 1), "theme.json", theme.Int("bytes", 1, 65536), theme.Hash("sha256"));
        });
        Require(entries.Count == 2 && item.Id == file.Id && item.Revision == file.Revision, "The theme package has another identity.");
        var bytes = Entry(entries, "theme.json");
        Verify(item, bytes);
        var theme = SortTheme.Parse(bytes);
        Require(theme.Id == file.Id && theme.Revision == file.Revision, "The theme has another identity.");
        return theme;
    }

    public static IReadOnlyList<CatalogFile> ReadCatalog(JsonElement root)
    {
        root.Version(1);
        root.Object("schemaVersion", "files");
        var files = root.List("files", 1, 50, e =>
        {
            e.Object("format", "id", "revision", "path", "bytes", "sha256");
            var file = new CatalogFile(e.Text("format", 20), e.Id("id"), e.Int("revision", 1), e.Text("path", 200), e.Int("bytes", 1, PackageArchive.MaxArchiveBytes), e.Hash("sha256"));
            Require(file.Format is PackFormat or ThemeFormat && file.Path == $"{file.Id}.{file.Format}", "The catalog has an unknown file.");
            return file;
        });
        Require(files.Select(f => f.Id).Distinct(StringComparer.Ordinal).Count() == files.Count, "The catalog lists a package twice.");
        return files;
    }

    private const string PackFormat = "goodsort";
    private const string ThemeFormat = "goodsorttheme";

    private static IReadOnlyDictionary<string, byte[]> Open(CatalogFile file, byte[] archive, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(archive);
        Verify(file, archive);
        return PackageArchive.Read(archive, cancellationToken);
    }

    private static byte[] Entry(IReadOnlyDictionary<string, byte[]> entries, string path) =>
        entries.TryGetValue(path, out var bytes) ? bytes : throw new InvalidDataFormatException("A file is missing in the package.");

    private static Dictionary<SortObject, byte[]> ReadSprites(IContentSource source, List<string> problems)
    {
        try
        {
            var manifest = ReadArtManifest(source, "sprites", ContentLock.Current.Sprites, 10, e =>
            {
                e.Object("id", "file", "sha256", "bytes");
                return e.Name<SortObject>("id");
            });
            Require(manifest.Select(m => m.Key).Distinct().Count() == 10, "A picture is missing.");
            return manifest.ToDictionary(m => m.Key, m => ReadPng(source, "sprites", m.File, 128));
        }
        catch (Exception ex) when (ex is InvalidDataFormatException or IOException)
        {
            problems.Add($"sprites: {ex.Message}");
            return [];
        }
    }

    private static List<FrameArt> ReadFrameArt(IContentSource source, List<string> problems)
    {
        try
        {
            var manifest = ReadArtManifest(source, "frames", ContentLock.Current.Frames, 3, e =>
            {
                e.Object("id", "name", "file", "criterion", "sha256", "bytes");
                var criterion = e.Id("id") switch
                {
                    PlayerState.FirstSort => "first-authored",
                    PlayerState.CuriousSorter => "three-modes",
                    PlayerState.TidyTrails => "ten-authored",
                    _ => throw new InvalidDataFormatException("A frame is not known."),
                };
                e.Constant("criterion", criterion);
                return e.Text("name", 60);
            });
            Require(manifest.Select(m => m.File.Id).ToHashSet().SetEquals(PlayerState.AllFrames), "A frame is missing.");
            return [.. PlayerState.AllFrames.Select(id => manifest.First(m => m.File.Id == id)).Select(m => new FrameArt(m.File.Id, m.Key, ReadPng(source, "frames", m.File, 512)))];
        }
        catch (Exception ex) when (ex is InvalidDataFormatException or IOException)
        {
            problems.Add($"frames: {ex.Message}");
            return [];
        }
    }

    private static List<(T Key, CatalogFile File)> ReadArtManifest<T>(IContentSource source, string folder, string hash, int count, Func<JsonElement, T> read)
    {
        var bytes = ReadFile(source, $"{folder}/{folder}.json", 65536);
        Require(Sha256(bytes) == hash, "The list of pictures is not the reviewed one.");
        return StrictJson.Read(bytes, root =>
        {
            root.Version(1);
            root.Object("schemaVersion", folder);
            return root.List(folder, count, count, e =>
            {
                var key = read(e);
                var file = new CatalogFile("png", e.Id("id"), 1, e.Text("file", 100), e.Int("bytes", 1, PackageArchive.MaxEntryBytes), e.Hash("sha256"));
                Require(file.Path == file.Id + ".png", "A picture has an unexpected path.");
                return (key, file);
            });
        });
    }

    private static byte[] ReadPng(IContentSource source, string folder, CatalogFile file, int size)
    {
        var bytes = ReadFile(source, $"{folder}/{file.Path}", file.Bytes);
        Verify(file, bytes);
        // Signature, then the header chunk with width, height, eight bits per channel and RGBA.
        ReadOnlySpan<byte> start = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];
        Require(
            bytes.Length > 26 && bytes.AsSpan().StartsWith(start) && BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)) == size
            && BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)) == size && bytes[24] == 8 && bytes[25] == 6,
            "A picture has an unexpected format.");
        return bytes;
    }

    /// <summary>Reads at most one byte more than allowed, whatever the file claims about its size.</summary>
    private static byte[] ReadFile(IContentSource source, string path, int maxBytes)
    {
        using var stream = source.Open(path);
        using var memory = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = stream.Read(buffer)) > 0)
        {
            memory.Write(buffer, 0, read);
            Require(memory.Length <= maxBytes, "A file is larger than expected.");
        }

        return memory.ToArray();
    }

    private static void Verify(CatalogFile file, byte[] bytes) =>
        Require(bytes.Length == file.Bytes && Sha256(bytes) == file.Sha256, "A file differs from its checksum.");

    private static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static string StartKey(Puzzle puzzle)
    {
        var rules = new Rules(puzzle);
        // Kinds are compared by their attributes, because their IDs are only local to a puzzle.
        return string.Join(",", puzzle.Kinds.Select(k => $"{k.Color}-{k.Shape}-{k.Object}")) + "/" + rules.Key(rules.Start);
    }

    private static void Require(bool condition, string message) => StrictJson.Check(condition, message);
}

/// <summary>One listed file with its exact size and checksum.</summary>
public sealed record CatalogFile(string Format, string Id, int Revision, string Path, int Bytes, string Sha256);

/// <summary>eng/content.lock.json as it was when this app was built.</summary>
public sealed record ContentLock(string Commit, string Catalog, string Sprites, string Frames)
{
    public static ContentLock Current { get; } = Load();

    private static ContentLock Load()
    {
        using var stream = typeof(ContentLock).Assembly.GetManifestResourceStream("content.lock.json")!;
        using var document = JsonDocument.Parse(stream);
        var hashes = document.RootElement.GetProperty("sha256");
        return new ContentLock(
            document.RootElement.GetProperty("commit").GetString()!,
            hashes.GetProperty("content/catalog.json").GetString()!,
            hashes.GetProperty("design/sprites/sprites.json").GetString()!,
            hashes.GetProperty("design/frames/frames.json").GetString()!);
    }
}
