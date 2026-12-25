using System.Diagnostics;

namespace Good.Sort.Core;

public sealed record SolverLimits(int Expansions, long Memory, TimeSpan Time)
{
    public static SolverLimits Default { get; } = new(40_000, 16 * 1024 * 1024, TimeSpan.FromMilliseconds(350));
}

/// <summary>
/// Finds the next move of a real solution. A hint is only given when a complete, legal way to the solved board is known, so
/// null means "not found within the limits" and never "impossible".
/// </summary>
public static class HintSolver
{
    public static Move? FindHint(Rules rules, Board board, SolverLimits? limits = null, CancellationToken cancellationToken = default) =>
        FindSolution(rules, board, limits, cancellationToken)?[0];

    /// <summary>A complete solution from this position, or null.</summary>
    public static IReadOnlyList<Move>? FindSolution(Rules rules, Board board, SolverLimits? limits = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(board);
        if (rules.IsSolved(board))
        {
            return null;
        }

        var proof = ProofBoards(rules);
        var known = proof.FindLastIndex(b => b.Equals(board));
        if (known >= 0)
        {
            return [.. rules.Puzzle.Solution.Skip(known)];
        }

        return rules.Mode == SortMode.Shape
            ? SolveShapes(rules, board)
            : new Search(rules, proof, limits ?? SolverLimits.Default, cancellationToken).Run(board);
    }

    /// <summary>The position before each proof move.</summary>
    private static List<Board> ProofBoards(Rules rules)
    {
        var boards = new List<Board>(rules.Puzzle.Solution.Count);
        var board = rules.Start;
        foreach (var move in rules.Puzzle.Solution)
        {
            boards.Add(board);
            board = rules.Apply(board, move);
        }

        return boards;
    }

    private static List<Move>? SolveShapes(Rules rules, Board board)
    {
        var moves = new List<Move>();
        while (board.Length(0) > 0)
        {
            var move = Enumerable.Range(1, board.Count - 1).Select(to => rules.CreateMove(board, 0, to, 0)).FirstOrDefault(m => m is not null);
            if (move is null)
            {
                return null;
            }

            moves.Add(move);
            board = rules.Apply(board, move);
        }

        return moves;
    }

    private sealed class Search(Rules rules, List<Board> proof, SolverLimits limits, CancellationToken cancellationToken)
    {
        // Small boards are searched breadth first, which finds a short way. Larger ones follow the estimate.
        private readonly bool _small = rules.Puzzle.Containers.Count <= 5 && rules.Start.Total <= 9;
        private readonly List<(Board Board, int Parent, Move? Move, int Depth)> _nodes = [];
        private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
        private readonly PriorityQueue<int, (int Score, int Order)> _open = new();
        private readonly Dictionary<string, int> _proofKeys = [];

        public List<Move>? Run(Board start)
        {
            for (var i = 0; i < proof.Count; i++)
            {
                _proofKeys[rules.Key(proof[i])] = i;
            }

            var clock = Stopwatch.StartNew();
            // Keys, arrays and nodes of one position, estimated generously.
            var nodeSize = 220L + (start.Count * 40) + (start.Total * 3);
            if (Add(start, -1, null, 0) is { } direct)
            {
                return direct;
            }

            for (var expanded = 0; expanded < limits.Expansions && _open.TryDequeue(out var current, out _); expanded++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_nodes.Count * nodeSize > limits.Memory || clock.Elapsed > limits.Time)
                {
                    return null;
                }

                var (board, _, _, depth) = _nodes[current];
                foreach (var (from, to, index) in rules.LegalMoves(board))
                {
                    var move = rules.CreateMove(board, from, to, index)!;
                    if (Add(rules.Apply(board, move), current, move, depth + 1) is { } solution)
                    {
                        return solution;
                    }
                }
            }

            return null;
        }

        /// <summary>Adds a position. The result is a complete solution when this position leads to the solved board.</summary>
        private List<Move>? Add(Board board, int parent, Move? move, int depth)
        {
            var key = rules.Key(board);
            if (!_seen.Add(key))
            {
                return null;
            }

            _nodes.Add((board, parent, move, depth));
            var node = _nodes.Count - 1;
            if (rules.IsSolved(board))
            {
                return PathTo(node);
            }

            if (_proofKeys.TryGetValue(key, out var step) && FollowProof(board, step) is { } rest)
            {
                return [.. PathTo(node), .. rest];
            }

            _open.Enqueue(node, (_small ? depth : depth + (3 * Estimate(board)), node));
            return null;
        }

        /// <summary>
        /// This position equals a proof position except for swapped stacks or the order inside shelves. Translates the rest of
        /// the proof to these containers and plays it, so the result is legal here and not only somewhere similar.
        /// </summary>
        private List<Move>? FollowProof(Board board, int step)
        {
            var twin = proof[step];
            var map = new int[board.Count];
            var used = new bool[board.Count];
            for (var i = 0; i < map.Length; i++)
            {
                var part = rules.PartKey(twin, i);
                var match = rules.Mode == SortMode.Mixed ? i : Array.FindIndex(used, 0, u => !u);
                while (match < used.Length && (used[match] || rules.PartKey(board, match) != part))
                {
                    match++;
                }

                if (match >= used.Length)
                {
                    return null;
                }

                map[i] = match;
                used[match] = true;
            }

            var moves = new List<Move>();
            for (var i = step; i < rules.Puzzle.Solution.Count; i++)
            {
                var original = rules.Puzzle.Solution[i];
                var source = rules.IndexOf(original.From);
                var from = map[source];
                var index = rules.Mode == SortMode.Shelf ? board[from].IndexOf(proof[i][source][original.Index]) : board.Length(from) - 1;
                if (rules.CreateMove(board, from, map[rules.IndexOf(original.To)], index) is not { } move)
                {
                    return null;
                }

                moves.Add(move);
                board = rules.Apply(board, move);
            }

            return rules.IsSolved(board) ? moves : null;
        }

        private List<Move> PathTo(int node)
        {
            var path = new List<Move>();
            for (var i = node; _nodes[i].Move is { } move; i = _nodes[i].Parent)
            {
                path.Add(move);
            }

            path.Reverse();
            return path;
        }

        /// <summary>Only an order in which to look at positions, never a reason for a hint.</summary>
        private int Estimate(Board board)
        {
            var score = 0;
            for (var i = 0; i < board.Count; i++)
            {
                var items = board[i];
                if (rules.Mode == SortMode.Mixed)
                {
                    var goal = rules.Puzzle.Containers[i].Goal is not null;
                    var blocked = false;
                    foreach (var item in items)
                    {
                        var wrong = !goal || !rules.Fits(i, item);
                        blocked |= wrong && goal;
                        score += wrong ? 2 : blocked ? 1 : 0;
                    }
                }
                else if (rules.Mode == SortMode.Shelf)
                {
                    var most = 0;
                    foreach (var item in items)
                    {
                        most = Math.Max(most, items.Count(item));
                    }

                    score += items.Length - most + (items.Length > 0 && !rules.IsDone(board, i) ? 1 : 0);
                }
                else
                {
                    // One pour per run is needed, plus work for runs above other colors.
                    for (var k = 0; k < items.Length; k++)
                    {
                        var newRun = k == 0 || rules.Group(items[k]) != rules.Group(items[k - 1]);
                        score += newRun ? (k == 0 ? 1 : 2) : 0;
                    }
                }
            }

            return score;
        }
    }
}
