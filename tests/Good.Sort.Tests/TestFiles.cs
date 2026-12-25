using Good.Sort.Core;
using Good.Sort.Storage;

namespace Good.Sort.Tests;

/// <summary>The real inputs: this repository's fixtures and the pinned Good.Sort.Content checkout.</summary>
internal static class TestFiles
{
    public static string Root { get; } = FindRoot();

    public static string Content { get; } = Environment.GetEnvironmentVariable("GOOD_SORT_CONTENT_ROOT") is { Length: > 0 } root ? root : Path.Combine(Root, ".content-source");

    public static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(Root, "tests", "fixtures", name));

    public static byte[] ContentFixture(string name) => File.ReadAllBytes(Path.Combine(Content, "tests", "fixtures", name));

    public static Puzzle Golden(SortMode mode, Difficulty difficulty) => PuzzleJson.Parse(ContentFixture($"generator-{Names.Of(mode)}-{Names.Of(difficulty)}.json"));

    public static TheoryData<SortMode, Difficulty> AllCombinations()
    {
        var data = new TheoryData<SortMode, Difficulty>();
        foreach (var mode in Names.Modes)
        {
            foreach (var difficulty in Names.Difficulties)
            {
                data.Add(mode, difficulty);
            }
        }

        return data;
    }

    private static string FindRoot()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Good.Sort.slnx")))
        {
            folder = Path.GetDirectoryName(folder) ?? throw new InvalidOperationException("The repository was not found.");
        }

        return folder;
    }
}
