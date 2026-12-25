using Good.Sort.Core;

namespace Good.Sort.Tests;

public class RulesTests
{
    private static readonly Kind Rose = new("rose", SortColor.Rose, SortShape.Circle, SortObject.Apple);
    private static readonly Kind Sky = new("sky", SortColor.Sky, SortShape.Square, SortObject.Book);
    private static readonly Kind Mint = new("mint", SortColor.Mint, SortShape.Triangle, SortObject.Pear);

    [Fact]
    public void Color_moves_one_bead_onto_the_same_color_or_an_empty_stack()
    {
        var rules = Stacks(SortMode.Color, 3, ["rose", "sky", "sky"], ["sky"], ["rose"], []);
        var board = rules.Start;
        Assert.Equal(new Move("c0", "c1", 2, 1), rules.CreateMove(board, 0, 1, 2));
        Assert.Equal(new Move("c0", "c3", 2, 1), rules.CreateMove(board, 0, 3, 2));
        Assert.Equal(MoveProblem.DifferentTop, rules.Check(board, 0, 2, 2, out _));
        Assert.Equal(MoveProblem.NotTop, rules.Check(board, 0, 1, 1, out _));
        Assert.Equal(MoveProblem.SameContainer, rules.Check(board, 0, 0, 2, out _));
        Assert.Equal(MoveProblem.Unknown, rules.Check(board, 3, 0, 0, out _));
        Assert.Equal(MoveProblem.Unknown, rules.Check(board, 0, 9, 2, out _));
        Assert.Equal(MoveProblem.Unknown, rules.Check(board, -1, 0, -1, out _));
    }

    [Fact]
    public void Color_accepts_a_matching_top_on_a_mixed_stack_and_keeps_full_stacks_movable()
    {
        var rules = Stacks(SortMode.Color, 3, ["rose", "rose", "rose"], ["sky", "rose"], ["sky", "sky"], []);
        Assert.Equal(MoveProblem.None, rules.Check(rules.Start, 0, 1, 2, out _));
        Assert.True(rules.IsComplete(rules.Start, 0));
        Assert.Equal(MoveProblem.Full, rules.Check(rules.Start, 1, 0, 1, out _));
        Assert.False(rules.IsSolved(rules.Start));
    }

    [Fact]
    public void Win_needs_every_stack_full_and_of_one_color()
    {
        var full = Stacks(SortMode.Color, 2, ["rose", "rose"], [], ["sky", "sky"]);
        Assert.True(full.IsSolved(full.Start));
        var split = Stacks(SortMode.Color, 2, ["rose"], ["rose"], ["sky", "sky"]);
        Assert.False(split.IsSolved(split.Start));
    }

    [Fact]
    public void Liquid_pours_the_whole_run_limited_by_room()
    {
        var rules = Stacks(SortMode.Liquid, 4, ["rose", "sky", "sky", "sky"], ["sky", "sky"], ["mint"], []);
        var move = rules.CreateMove(rules.Start, 0, 1, 3);
        Assert.Equal(new Move("c0", "c1", 3, 2), move);
        var board = rules.Apply(rules.Start, move!);
        Assert.Equal(["rose", "sky"], rules.ItemsOf(board, 0));
        Assert.Equal(["sky", "sky", "sky", "sky"], rules.ItemsOf(board, 1));
        Assert.Equal(3, rules.CreateMove(rules.Start, 0, 3, 3)!.Count);
        Assert.Equal(MoveProblem.DifferentTop, rules.Check(rules.Start, 0, 2, 3, out _));
        Assert.Null(rules.TryApply(rules.Start, move! with { Count = 1 }));
    }

    [Fact]
    public void Shelf_moves_any_item_and_closes_the_gap()
    {
        var rules = Stacks(SortMode.Shelf, 3, ["rose", "sky", "mint"], ["rose"], ["mint", "mint", "sky"]);
        var board = rules.Apply(rules.Start, rules.CreateMove(rules.Start, 0, 1, 1)!);
        Assert.Equal(["rose", "mint"], rules.ItemsOf(board, 0));
        Assert.Equal(["rose", "sky"], rules.ItemsOf(board, 1));
        Assert.Equal(MoveProblem.Full, rules.Check(rules.Start, 0, 2, 0, out _));
        Assert.Equal(MoveProblem.SameContainer, rules.Check(rules.Start, 0, 0, 0, out _));
    }

    [Fact]
    public void Shape_goes_by_silhouette_and_stays_where_it_fits()
    {
        var puzzle = TestFiles.Golden(SortMode.Shape, Difficulty.Easy);
        var rules = new Rules(puzzle);
        var board = rules.Start;
        for (var index = 0; index < board.Length(0); index++)
        {
            for (var target = 1; target < board.Count; target++)
            {
                var expected = rules.KindOf(board[0][index]).Shape == puzzle.Containers[target].Goal!.Shape ? MoveProblem.None : MoveProblem.WrongShape;
                Assert.Equal(expected, rules.Check(board, 0, target, index, out _));
            }
        }

        // Two colors of the same shape go to the same outline.
        Assert.Equal(2, puzzle.Kinds.Where(k => k.Shape == SortShape.Circle).Select(k => k.Color).Distinct().Count());
        board = rules.Apply(board, puzzle.Solution[0]);
        var filled = rules.IndexOf(puzzle.Solution[0].To);
        Assert.Equal(MoveProblem.Fixed, rules.Check(board, filled, 0, 0, out _));
        Assert.Equal(MoveProblem.Fixed, rules.Check(board, filled, filled == 1 ? 2 : 1, 0, out _));
        Assert.False(rules.CanSelect(board, filled, 0));
        while (!rules.IsComplete(board, filled))
        {
            var next = Enumerable.Range(0, board.Length(0)).First(i => rules.Fits(filled, board[0][i]));
            board = rules.Apply(board, rules.CreateMove(board, 0, filled, next)!);
        }

        Assert.Equal(puzzle.Containers[filled].Capacity, board.Length(filled));
    }

    [Fact]
    public void Mixed_allows_wrong_places_but_wins_only_when_all_goals_fit_and_buffers_are_empty()
    {
        var roseSquare = new Kind("rs", SortColor.Rose, SortShape.Square, SortObject.Apple);
        var skySquare = new Kind("ss", SortColor.Sky, SortShape.Square, SortObject.Pear);
        var puzzle = Make(SortMode.Mixed, [Rose, roseSquare, skySquare],
            new Container("color", ContainerRole.Target, 2, Goal.For(SortColor.Rose), ["ss"]),
            new Container("shape", ContainerRole.Target, 2, Goal.For(SortShape.Square), ["rs"]),
            new Container("buffer", ContainerRole.Buffer, 2, null, ["rose", "rose"]));
        // Four items: two rose circles, a rose square that fits both goals and a sky square.
        var rules = new Rules(puzzle);
        var board = rules.Start;
        Assert.True(rules.Fits(0, 1));
        Assert.True(rules.Fits(1, 1));
        Assert.Equal(MoveProblem.None, rules.Check(board, 2, 1, 1, out _));
        Assert.Equal(MoveProblem.Full, rules.Check(board, 0, 2, 0, out _));
        board = rules.Apply(board, new Move("color", "shape", 0, 1));
        Assert.True(rules.IsComplete(board, 1));
        board = rules.Apply(board, new Move("buffer", "color", 1, 1));
        Assert.False(rules.IsSolved(board));
        board = rules.Apply(board, new Move("buffer", "color", 0, 1));
        Assert.True(rules.IsSolved(board));
    }

    [Theory]
    [MemberData(nameof(TestFiles.AllCombinations), MemberType = typeof(TestFiles))]
    public void Random_legal_play_never_loses_an_item_or_breaks_a_limit(SortMode mode, Difficulty difficulty)
    {
        var rules = new Rules(Generator.Generate(mode, difficulty, 4711));
        var random = new Random(1);
        for (var game = 0; game < 10; game++)
        {
            var board = rules.Start;
            for (var step = 0; step < 100; step++)
            {
                var moves = rules.LegalMoves(board).ToList();
                if (moves.Count == 0 || rules.IsSolved(board))
                {
                    break;
                }

                var (from, to, index) = moves[random.Next(moves.Count)];
                var before = rules.Key(board);
                var next = rules.Apply(board, rules.CreateMove(board, from, to, index)!);
                Assert.Equal(before, rules.Key(board));
                PuzzleValidator.VerifyBoard(rules, next);
                board = next;
            }
        }
    }

    [Fact]
    public void Broken_puzzles_are_refused()
    {
        var good = TestFiles.Golden(SortMode.Mixed, Difficulty.Medium);
        PuzzleValidator.Verify(good);
        Refuse(good with { Solution = [.. good.Solution.SkipLast(1)] });
        Refuse(good with { Solution = [.. good.Solution, good.Solution[0]] });
        Refuse(good with { ThemeId = "other" });
        Refuse(good with { ThemeRevision = 2 });
        Refuse(good with { Kinds = [.. good.Kinds, new Kind("extra", SortColor.Plum, SortShape.Oval, SortObject.Shell)] });
        Refuse(good with { Kinds = [.. good.Kinds.SkipLast(1), good.Kinds[0]] });
        Refuse(good with { Containers = [.. good.Containers.SkipLast(1), good.Containers[0]] });
        Refuse(good with { Containers = [.. good.Containers.Select(c => c with { Goal = null })] });
        Refuse(good with { Containers = [.. good.Containers.Select(c => c with { Capacity = c.Items.Count })] });
        Refuse(good with { Containers = [good.Containers[0] with { Items = ["nothing"] }, .. good.Containers.Skip(1)] });

        static void Refuse(Puzzle puzzle) => Assert.Throws<InvalidPuzzleException>(() => PuzzleValidator.Verify(puzzle));
    }

    private static Rules Stacks(SortMode mode, int capacity, params string[][] items)
    {
        var used = items.SelectMany(i => i).ToHashSet();
        return new Rules(Make(mode, [.. new[] { Rose, Sky, Mint }.Where(k => used.Contains(k.Id))], [.. items.Select((list, i) => new Container($"c{i}", ContainerRole.Stack, capacity, null, list))]));
    }

    private static Puzzle Make(SortMode mode, IReadOnlyList<Kind> kinds, params Container[] containers) =>
        new("test", 1, mode, Difficulty.Easy, "Test", PuzzleOrigin.Authored, 1, "toy-box", 1, kinds, containers, []);
}
