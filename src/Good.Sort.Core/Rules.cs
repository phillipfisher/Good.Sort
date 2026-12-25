namespace Good.Sort.Core;

/// <summary>Why a selected item cannot go to a container.</summary>
public enum MoveProblem
{
    None,

    /// <summary>There is no such container or item.</summary>
    Unknown,
    SameContainer,

    /// <summary>Only the top item of this container can be picked up.</summary>
    NotTop,

    /// <summary>Matched shapes stay in their outline, and nothing goes back into the tray.</summary>
    Fixed,
    Full,

    /// <summary>The top item there has another color.</summary>
    DifferentTop,

    /// <summary>The outline has another shape.</summary>
    WrongShape,
}

/// <summary>The rules of one puzzle. Pure functions of a board; nothing here changes state.</summary>
public sealed class Rules
{
    private readonly Dictionary<string, int> _containerIndex;
    private readonly Dictionary<string, byte> _kindIndex;
    private readonly int[] _groups;
    private readonly bool[,] _fits;

    public Rules(Puzzle puzzle)
    {
        ArgumentNullException.ThrowIfNull(puzzle);
        Puzzle = puzzle;
        _containerIndex = new(StringComparer.Ordinal);
        for (var i = 0; i < puzzle.Containers.Count; i++)
        {
            Require(_containerIndex.TryAdd(puzzle.Containers[i].Id, i), "Two containers have the same ID.");
        }

        _kindIndex = new(StringComparer.Ordinal);
        for (var i = 0; i < puzzle.Kinds.Count; i++)
        {
            Require(_kindIndex.TryAdd(puzzle.Kinds[i].Id, (byte)i), "Two kinds have the same ID.");
        }

        _groups = [.. puzzle.Kinds.Select((k, i) => puzzle.Mode switch
        {
            SortMode.Color or SortMode.Liquid => (int)k.Color,
            SortMode.Shelf => (int)k.Object,
            SortMode.Shape => (int)k.Shape,
            _ => i,
        })];
        _fits = new bool[puzzle.Containers.Count, puzzle.Kinds.Count];
        for (var c = 0; c < puzzle.Containers.Count; c++)
        {
            for (var k = 0; k < puzzle.Kinds.Count; k++)
            {
                _fits[c, k] = puzzle.Containers[c].Goal?.Accepts(puzzle.Kinds[k]) == true;
            }
        }

        Start = CreateBoard(puzzle.Containers.Select(c => c.Items));
    }

    public Puzzle Puzzle { get; }

    public SortMode Mode => Puzzle.Mode;

    public Board Start { get; }

    /// <summary>True when every item in a container can be picked up, not only the top one.</summary>
    public bool AnyItemMoves => Mode is SortMode.Shelf or SortMode.Shape;

    public Kind KindOf(byte item) => Puzzle.Kinds[item];

    public int IndexOf(string containerId) => _containerIndex.GetValueOrDefault(containerId, -1);

    /// <summary>Resolves kind IDs. Checks IDs only; use <see cref="PuzzleValidator.VerifyBoard"/> for the rest.</summary>
    public Board CreateBoard(IEnumerable<IReadOnlyList<string>> items)
    {
        var stacks = items.Select(list => list.Select(id => _kindIndex.TryGetValue(id, out var kind) ? kind : throw new InvalidPuzzleException("The board has an unknown item.")).ToArray()).ToArray();
        Require(stacks.Length == Puzzle.Containers.Count, "The board has a different number of containers.");
        return new Board(stacks);
    }

    /// <summary>The item IDs of one container, for saving.</summary>
    public IReadOnlyList<string> ItemsOf(Board board, int container)
    {
        ArgumentNullException.ThrowIfNull(board);
        var items = new string[board.Length(container)];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = Puzzle.Kinds[board[container][i]].Id;
        }

        return items;
    }

    public bool Fits(int container, byte item) => _fits[container, item];

    public bool CanSelect(Board board, int container, int index)
    {
        ArgumentNullException.ThrowIfNull(board);
        return (uint)container < (uint)board.Count && (uint)index < (uint)board.Length(container) && Mode switch
        {
            SortMode.Shelf => true,
            SortMode.Shape => Puzzle.Containers[container].Role == ContainerRole.Source,
            _ => index == board.Length(container) - 1,
        };
    }

    /// <summary>Why this transfer is not allowed, and how many items move when it is.</summary>
    public MoveProblem Check(Board board, int from, int to, int index, out int count)
    {
        ArgumentNullException.ThrowIfNull(board);
        count = 0;
        if ((uint)from >= (uint)board.Count || (uint)to >= (uint)board.Count || (uint)index >= (uint)board.Length(from))
        {
            return MoveProblem.Unknown;
        }

        if (from == to)
        {
            return MoveProblem.SameContainer;
        }

        var source = board[from];
        var target = board[to];
        var item = source[index];
        if (!CanSelect(board, from, index) || (Mode == SortMode.Shape && Puzzle.Containers[to].Role != ContainerRole.Target))
        {
            return Mode == SortMode.Shape ? MoveProblem.Fixed : MoveProblem.NotTop;
        }

        if (Mode == SortMode.Shape && !_fits[to, item])
        {
            return MoveProblem.WrongShape;
        }

        var space = Puzzle.Containers[to].Capacity - target.Length;
        if (space <= 0)
        {
            return MoveProblem.Full;
        }

        if (Mode is SortMode.Color or SortMode.Liquid && target.Length > 0 && _groups[target[^1]] != _groups[item])
        {
            return MoveProblem.DifferentTop;
        }

        count = 1;
        if (Mode == SortMode.Liquid)
        {
            while (count < space && count < source.Length && _groups[source[source.Length - 1 - count]] == _groups[item])
            {
                count++;
            }
        }

        return MoveProblem.None;
    }

    /// <summary>The move for a selection, or null when it is not allowed.</summary>
    public Move? CreateMove(Board board, int from, int to, int index) =>
        Check(board, from, to, index, out var count) == MoveProblem.None
            ? new Move(Puzzle.Containers[from].Id, Puzzle.Containers[to].Id, index, count)
            : null;

    /// <summary>Applies a recorded move after checking it again. Null when it is not exactly a legal move here.</summary>
    public Board? TryApply(Board board, Move move)
    {
        ArgumentNullException.ThrowIfNull(move);
        var from = IndexOf(move.From);
        var to = IndexOf(move.To);
        return Check(board, from, to, move.Index, out var count) == MoveProblem.None && count == move.Count
            ? board.Transfer(from, to, move.Index, count)
            : null;
    }

    public Board Apply(Board board, Move move) => TryApply(board, move) ?? throw new InvalidPuzzleException("The move is not allowed.");

    public bool IsSolved(Board board)
    {
        ArgumentNullException.ThrowIfNull(board);
        for (var i = 0; i < board.Count; i++)
        {
            if (!IsDone(board, i))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when this container is as it must be in the solved board, which includes empty stacks and buffers.</summary>
    public bool IsDone(Board board, int container)
    {
        ArgumentNullException.ThrowIfNull(board);
        var items = board[container];
        var definition = Puzzle.Containers[container];
        if (definition.Role == ContainerRole.Target)
        {
            return items.Length == definition.Capacity && AllFit(container, items);
        }

        if (definition.Role != ContainerRole.Stack)
        {
            return items.Length == 0;
        }

        return items.Length == 0 || (items.Length == definition.Capacity && SameGroup(items));
    }

    /// <summary>A finished group worth a check mark: full and right.</summary>
    public bool IsComplete(Board board, int container) => IsDone(board, container) && board.Length(container) > 0;

    /// <summary>Every legal move in a stable order: source, item, destination.</summary>
    public IEnumerable<(int From, int To, int Index)> LegalMoves(Board board)
    {
        ArgumentNullException.ThrowIfNull(board);
        return Enumerate();

        IEnumerable<(int From, int To, int Index)> Enumerate()
        {
            for (var from = 0; from < board.Count; from++)
            {
                for (var index = AnyItemMoves ? 0 : Math.Max(0, board.Length(from) - 1); index < board.Length(from); index++)
                {
                    for (var to = 0; to < board.Count; to++)
                    {
                        if (Check(board, from, to, index, out _) == MoveProblem.None)
                        {
                            yield return (from, to, index);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// The same for positions that are equal for the rules: stacks without labels can be swapped, and the order inside a
    /// shelf does not matter. Labeled containers never swap.
    /// </summary>
    public string Key(Board board)
    {
        ArgumentNullException.ThrowIfNull(board);
        var parts = new string[board.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] = PartKey(board, i);
        }

        if (Mode is SortMode.Color or SortMode.Liquid or SortMode.Shelf)
        {
            Array.Sort(parts, StringComparer.Ordinal);
        }

        return string.Join('|', parts);
    }

    internal string PartKey(Board board, int container)
    {
        var items = board[container];
        Span<char> letters = stackalloc char[items.Length];
        for (var i = 0; i < items.Length; i++)
        {
            letters[i] = (char)('A' + items[i]);
        }

        if (Mode == SortMode.Shelf)
        {
            letters.Sort();
        }

        return new string(letters);
    }

    internal int Group(byte item) => _groups[item];

    internal static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidPuzzleException(message);
        }
    }

    private bool AllFit(int container, ReadOnlySpan<byte> items)
    {
        foreach (var item in items)
        {
            if (!_fits[container, item])
            {
                return false;
            }
        }

        return true;
    }

    private bool SameGroup(ReadOnlySpan<byte> items)
    {
        foreach (var item in items)
        {
            if (_groups[item] != _groups[items[0]])
            {
                return false;
            }
        }

        return true;
    }
}
