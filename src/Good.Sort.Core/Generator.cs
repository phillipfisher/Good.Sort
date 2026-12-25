using System.Globalization;

namespace Good.Sort.Core;

/// <summary>
/// Version 1 of the puzzle generator, exactly as defined by Good.Sort.Content. The same mode, difficulty and seed give the
/// same puzzle on every device forever, so nothing here may change; a different algorithm needs a new version.
/// </summary>
public static class Generator
{
    /// <summary>Seeds tried for one new puzzle before giving up.</summary>
    public const int MaxAttempts = 32;

    private static readonly int[] GroupCounts = [2, 3, 4, 6, 8];
    private static readonly int[] Capacities = [2, 3, 4, 4, 5];
    private static readonly int[] ShapeCounts = [2, 3, 4, 5, 8];
    private static readonly int[] ShapeCapacities = [2, 3, 3, 4, 4];
    private static readonly int[] MixedCounts = [2, 3, 4, 5, 6];
    private static readonly int[] MixedCapacities = [2, 3, 3, 4, 4];
    private static readonly int[] ScrambleSteps = [4, 7, 12, 17, 24];

    /// <summary>The first valid puzzle from this seed on, and the seed to continue with next time.</summary>
    public static (Puzzle Puzzle, uint NextSeed) Next(SortMode mode, Difficulty difficulty, uint seed, CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var next = After(seed);
            try
            {
                return (Generate(mode, difficulty, seed, cancellationToken), next);
            }
            catch (InvalidPuzzleException)
            {
                seed = next;
            }
        }

        throw new InvalidPuzzleException("No puzzle was found.");
    }

    /// <summary>Seeds run from 1 to the maximum and then start again. Zero would stop the random numbers.</summary>
    public static uint After(uint seed) => seed == uint.MaxValue ? 1 : seed + 1;

    public static string IdOf(SortMode mode, Difficulty difficulty, uint seed) =>
        string.Create(CultureInfo.InvariantCulture, $"gen-{Names.Of(mode)}-{Names.Of(difficulty)}-{seed:x8}");

    public static Puzzle Generate(SortMode mode, Difficulty difficulty, uint seed, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfZero(seed);
        var random = new Xorshift(seed);
        var d = (int)difficulty;
        var (kinds, containers) = mode switch
        {
            SortMode.Shape => ShapeSetup(d, random),
            SortMode.Mixed => MixedSetup(d),
            _ => StackSetup(d),
        };
        var name = $"{difficulty} {mode}";
        var puzzle = new Puzzle(IdOf(mode, difficulty, seed), 1, mode, difficulty, name, PuzzleOrigin.Generated, seed, PuzzleValidator.ThemeId, PuzzleValidator.ThemeRevision, kinds, containers, []);
        var rules = new Rules(puzzle);
        puzzle = mode == SortMode.Shape
            ? puzzle with { Solution = SortShapes(rules) }
            : Scramble(rules, random, ScrambleSteps[d], cancellationToken);
        PuzzleValidator.Verify(puzzle);
        return puzzle;
    }

    private static Kind MakeKind(int i, SortColor? color = null, SortShape? shape = null) =>
        new($"kind-{i + 1}", color ?? (SortColor)(i % 10), shape ?? (SortShape)(i % 10), (SortObject)(i % 10));

    private static Container MakeContainer(int i, ContainerRole role, int capacity, IReadOnlyList<string> items, Goal? goal = null) =>
        new($"bin-{i + 1}", role, capacity, goal, items);

    private static (Kind[] Kinds, Container[] Containers) StackSetup(int d)
    {
        var count = GroupCounts[d];
        var capacity = Capacities[d];
        var kinds = Enumerable.Range(0, count).Select(i => MakeKind(i)).ToArray();
        var full = kinds.Select((k, i) => MakeContainer(i, ContainerRole.Stack, capacity, [.. Enumerable.Repeat(k.Id, capacity)]));
        var empty = Enumerable.Range(count, d < 3 ? 2 : 1).Select(i => MakeContainer(i, ContainerRole.Stack, capacity, []));
        return (kinds, [.. full, .. empty]);
    }

    private static (Kind[] Kinds, Container[] Containers) ShapeSetup(int d, Xorshift random)
    {
        var count = ShapeCounts[d];
        var capacity = ShapeCapacities[d];
        var kinds = new List<Kind>();
        var pool = new List<string>();
        for (var i = 0; i < count; i++)
        {
            var common = MakeKind(2 * i, (SortColor)i, (SortShape)i);
            var other = MakeKind((2 * i) + 1, (SortColor)((i + 1) % count), (SortShape)i);
            kinds.Add(common);
            kinds.Add(other);
            pool.AddRange(Enumerable.Repeat(common.Id, capacity - 1));
            pool.Add(other.Id);
        }

        random.Shuffle(pool);
        var tray = MakeContainer(0, ContainerRole.Source, pool.Count, pool);
        var targets = Enumerable.Range(0, count).Select(i => MakeContainer(i + 1, ContainerRole.Target, capacity, [], Goal.For((SortShape)i)));
        return ([.. kinds], [tray, .. targets]);
    }

    /// <summary>Goals alternate between color and shape. Some items fit two goals, so finding the right place is the puzzle.</summary>
    private static (Kind[] Kinds, Container[] Containers) MixedSetup(int d)
    {
        var count = MixedCounts[d];
        var capacity = MixedCapacities[d];
        var kinds = new List<Kind>();
        var containers = new List<Container>();
        for (var i = 0; i < count; i++)
        {
            var byColor = i % 2 == 0;
            var color = (SortColor)(i / 2);
            var shape = (SortShape)(i / 2);
            var common = MakeKind(2 * i, color, shape);
            var other = MakeKind((2 * i) + 1, byColor ? color : (SortColor)(((i / 2) + 1) % 10), byColor ? (SortShape)(((i / 2) + 1) % 10) : shape);
            kinds.Add(common);
            kinds.Add(other);
            containers.Add(MakeContainer(i, ContainerRole.Target, capacity, [.. Enumerable.Repeat(common.Id, capacity - 1), other.Id], byColor ? Goal.For(color) : Goal.For(shape)));
        }

        containers.Add(MakeContainer(count, ContainerRole.Buffer, capacity, []));
        if (d < 2)
        {
            containers.Add(MakeContainer(count + 1, ContainerRole.Buffer, capacity, []));
        }

        return ([.. kinds], [.. containers]);
    }

    private static List<Move> SortShapes(Rules rules)
    {
        var solution = new List<Move>();
        var board = rules.Start;
        while (!rules.IsSolved(board))
        {
            var target = Enumerable.Range(1, board.Count - 1).First(j => rules.Fits(j, board[0][0]));
            var move = rules.CreateMove(board, 0, target, 0) ?? throw new InvalidPuzzleException("A shape has no place.");
            solution.Add(move);
            board = rules.Apply(board, move);
        }

        return solution;
    }

    /// <summary>Walks backwards from the solved board. Every step is kept only if the ordinary forward move restores it exactly.</summary>
    private static Puzzle Scramble(Rules rules, Xorshift random, int steps, CancellationToken cancellationToken)
    {
        var puzzle = rules.Puzzle;
        var board = rules.Start;
        var seen = new HashSet<string>(StringComparer.Ordinal) { rules.Key(board) };
        var backwards = new List<Move>();
        for (var step = 0; step < steps; step++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var candidates = new List<(Board Board, Move Move)>();
            for (var i = 0; i < board.Count; i++)
            {
                for (var j = 0; j < board.Count; j++)
                {
                    var length = board.Length(i);
                    var space = puzzle.Containers[j].Capacity - board.Length(j);
                    if (i == j || length == 0 || space <= 0)
                    {
                        continue;
                    }

                    for (var index = puzzle.Mode == SortMode.Shelf ? 0 : length - 1; index < length; index++)
                    {
                        var most = puzzle.Mode == SortMode.Liquid ? Math.Min(length, space) : 1;
                        for (var n = 1; n <= most; n++)
                        {
                            var before = board.Transfer(i, j, index, n);
                            if (seen.Contains(rules.Key(before)) || rules.IsSolved(before))
                            {
                                continue;
                            }

                            if (rules.CreateMove(before, j, i, before.Length(j) - 1) is { } move && move.Count == n && rules.Apply(before, move).Equals(board))
                            {
                                candidates.Add((before, move));
                            }
                        }
                    }
                }
            }

            if (candidates.Count == 0)
            {
                break;
            }

            (board, var forward) = candidates[random.Below(candidates.Count)];
            seen.Add(rules.Key(board));
            backwards.Add(forward);
        }

        Rules.Require(backwards.Count > 0, "The puzzle could not be mixed.");
        backwards.Reverse();
        return puzzle with { Containers = [.. puzzle.Containers.Select((c, i) => c with { Items = rules.ItemsOf(board, i) })], Solution = backwards };
    }

    private sealed class Xorshift(uint seed)
    {
        private uint _x = seed;

        public int Below(int count)
        {
            _x ^= _x << 13;
            _x ^= _x >> 17;
            _x ^= _x << 5;
            return (int)(_x % (uint)count);
        }

        public void Shuffle(List<string> items)
        {
            for (var i = items.Count - 1; i > 0; i--)
            {
                var j = Below(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }
    }
}
