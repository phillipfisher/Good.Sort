using static Good.Sort.Core.Rules;

namespace Good.Sort.Core;

/// <summary>The semantic checks behind the file format. A puzzle that passes is solvable: its proof was played to the end.</summary>
public static class PuzzleValidator
{
    public const string ThemeId = "toy-box";
    public const int ThemeRevision = 1;

    /// <summary>Checks a whole puzzle and returns its rules.</summary>
    public static Rules Verify(Puzzle puzzle)
    {
        ArgumentNullException.ThrowIfNull(puzzle);
        Require(puzzle.ThemeId == ThemeId && puzzle.ThemeRevision == ThemeRevision, "The theme is not supported.");
        Require(puzzle.Seed > 0 && puzzle.Revision > 0, "The seed or revision is not valid.");
        Require(puzzle.Kinds.Count is >= 2 and <= 20 && puzzle.Containers.Count is >= 2 and <= 16, "The board size is not supported.");
        var rules = new Rules(puzzle);
        var start = rules.Start;
        VerifyBoard(rules, start);
        var counts = Count(start, puzzle.Kinds.Count);
        Require(counts.All(n => n > 0), "A kind is not used.");
        VerifySetup(puzzle, start, counts);
        Require(!rules.IsSolved(start), "The puzzle is already solved.");
        Require(puzzle.Solution.Count is > 0 and <= Puzzle.MaxProofMoves, "The solution length is not supported.");
        var board = start;
        foreach (var move in puzzle.Solution)
        {
            Require(!rules.IsSolved(board), "The solution continues after the puzzle is solved.");
            board = rules.Apply(board, move);
        }

        Require(rules.IsSolved(board), "The solution does not solve the puzzle.");
        return rules;
    }

    /// <summary>Checks that a position belongs to the puzzle: capacities, matched shapes and exactly the same items.</summary>
    public static void VerifyBoard(Rules rules, Board board)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(board);
        var puzzle = rules.Puzzle;
        Require(board.Count == puzzle.Containers.Count, "The board has a different number of containers.");
        for (var i = 0; i < board.Count; i++)
        {
            Require(board.Length(i) <= puzzle.Containers[i].Capacity, "A container has too many items.");
            if (puzzle.Mode == SortMode.Shape && puzzle.Containers[i].Role == ContainerRole.Target)
            {
                foreach (var item in board[i])
                {
                    Require(rules.Fits(i, item), "A shape is in the wrong outline.");
                }
            }
        }

        Require(Count(board, puzzle.Kinds.Count).AsSpan().SequenceEqual(Count(rules.Start, puzzle.Kinds.Count)), "The board has other items than the puzzle.");
    }

    private static int[] Count(Board board, int kinds)
    {
        var counts = new int[kinds];
        for (var i = 0; i < board.Count; i++)
        {
            foreach (var item in board[i])
            {
                counts[item]++;
            }
        }

        return counts;
    }

    private static void VerifySetup(Puzzle puzzle, Board start, int[] counts)
    {
        var containers = puzzle.Containers;
        foreach (var container in containers)
        {
            Require(container.Capacity is >= 1 and <= 80, "A capacity is not supported.");
            Require(container.Goal is null || (container.Goal.Color is null) != (container.Goal.Shape is null), "A goal needs one color or one shape.");
        }

        switch (puzzle.Mode)
        {
            case SortMode.Shape:
                Require(containers.Count >= 3 && containers[0].Role == ContainerRole.Source && containers[0].Goal is null, "The tray is missing.");
                Require(containers.Skip(1).All(c => c.Role == ContainerRole.Target && c.Goal?.Shape is not null), "Every outline needs a shape.");
                Require(containers.Skip(1).Select(c => c.Goal!.Shape).Distinct().Count() == containers.Count - 1, "Two outlines have the same shape.");
                Require(containers.Skip(1).All(c => c.Items.Count == 0) && start.Length(0) == containers.Skip(1).Sum(c => c.Capacity), "All shapes must start in the tray.");
                Require(containers.Skip(1).All(c => puzzle.Kinds.Select((k, i) => c.Goal!.Accepts(k) ? counts[i] : 0).Sum() == c.Capacity), "The number of shapes does not match the outlines.");
                break;
            case SortMode.Mixed:
                Require(containers.All(c => c.Role is ContainerRole.Target or ContainerRole.Buffer && (c.Goal is not null) == (c.Role == ContainerRole.Target) && c.Capacity is >= 2 and <= 6), "Mixed containers are goals or buffers.");
                Require(containers.Any(c => c.Role == ContainerRole.Buffer), "A buffer is missing.");
                Require(containers.Where(c => c.Role == ContainerRole.Target).Sum(c => c.Capacity) == counts.Sum(), "The goals do not have room for exactly all items.");
                break;
            default:
                var capacity = containers[0].Capacity;
                Require(capacity is >= 2 and <= 6 && containers.All(c => c.Role == ContainerRole.Stack && c.Goal is null && c.Capacity == capacity), "All stacks need the same capacity and no goal.");
                var groups = puzzle.Kinds.Select(k => puzzle.Mode == SortMode.Shelf ? (int)k.Object : (int)k.Color).Distinct().Count();
                Require(groups == puzzle.Kinds.Count && counts.All(n => n == capacity), "Every kind needs exactly one full stack.");
                Require(containers.Count > puzzle.Kinds.Count, "An empty stack is missing.");
                break;
        }
    }
}
