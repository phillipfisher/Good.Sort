using System.Text.Json;
using Good.Sort.Core;
using Good.Sort.Storage;

namespace Good.Sort.Tests;

public class GeneratorTests
{
    private const uint GoldenSeed = 123456789;

    [Theory]
    [MemberData(nameof(TestFiles.AllCombinations), MemberType = typeof(TestFiles))]
    public void Golden_vectors_are_reproduced_exactly(SortMode mode, Difficulty difficulty)
    {
        using var golden = JsonDocument.Parse(TestFiles.ContentFixture($"generator-{Names.Of(mode)}-{Names.Of(difficulty)}.json"));
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            PuzzleJson.Write(json, Generator.Generate(mode, difficulty, GoldenSeed));
        }

        using var generated = JsonDocument.Parse(stream.ToArray());
        Assert.True(JsonElement.DeepEquals(golden.RootElement, generated.RootElement));
    }

    [Theory]
    [MemberData(nameof(TestFiles.AllCombinations), MemberType = typeof(TestFiles))]
    public void Every_seed_gives_a_solvable_puzzle(SortMode mode, Difficulty difficulty)
    {
        // Generate verifies each puzzle: unsolved start, legal proof, no early win.
        uint[] seeds = [.. Enumerable.Range(1, 100).Select(i => (uint)i), 0x7fffffff, 0x80000000, 0x80000001, uint.MaxValue - 1, uint.MaxValue];
        Parallel.ForEach(seeds, seed => Assert.Equal(Generator.IdOf(mode, difficulty, seed), Generator.Generate(mode, difficulty, seed).Id));
    }

    [Fact]
    public void Seeds_continue_and_wrap_without_zero()
    {
        Assert.Equal(2u, Generator.Next(SortMode.Color, Difficulty.Easy, 1).NextSeed);
        Assert.Equal(1u, Generator.Next(SortMode.Color, Difficulty.Easy, uint.MaxValue).NextSeed);
        Assert.Throws<ArgumentOutOfRangeException>(() => Generator.Generate(SortMode.Color, Difficulty.Easy, 0));
    }

    [Fact]
    public void Cancelling_stops_generation()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => Generator.Next(SortMode.Liquid, Difficulty.Expert, 1, source.Token));
    }
}
