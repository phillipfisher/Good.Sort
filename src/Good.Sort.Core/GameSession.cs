namespace Good.Sort.Core;

/// <summary>
/// One attempt at a puzzle. Immutable; every action returns a new session. Only the base position, the moves after it and
/// the cursor are facts. The current board always comes from replaying them.
/// </summary>
public sealed class GameSession
{
    public const int MaxHistory = 100;

    private GameSession(Rules rules, Guid attemptId, Board start, int baseMoves, IReadOnlyList<Move> history, int cursor, int hintsUsed, Board board)
    {
        Rules = rules;
        AttemptId = attemptId;
        Base = start;
        BaseMoves = baseMoves;
        History = history;
        Cursor = cursor;
        HintsUsed = hintsUsed;
        Board = board;
        IsSolved = rules.IsSolved(board);
    }

    public Rules Rules { get; }

    public Puzzle Puzzle => Rules.Puzzle;

    public Guid AttemptId { get; }

    /// <summary>The position before the oldest remembered move.</summary>
    public Board Base { get; }

    /// <summary>Moves made before <see cref="Base"/> that can no longer be undone.</summary>
    public int BaseMoves { get; }

    public IReadOnlyList<Move> History { get; }

    public int Cursor { get; }

    public int HintsUsed { get; }

    public Board Board { get; }

    /// <summary>A solved session is frozen. Playing again is a new attempt.</summary>
    public bool IsSolved { get; }

    public int MoveCount => BaseMoves + Cursor;

    public bool CanUndo => !IsSolved && Cursor > 0;

    public bool CanRedo => !IsSolved && Cursor < History.Count;

    public static GameSession Start(Puzzle puzzle, Guid attemptId)
    {
        var rules = new Rules(puzzle);
        return new GameSession(rules, attemptId, rules.Start, 0, [], 0, 0, rules.Start);
    }

    /// <summary>Rebuilds a stored session and checks every fact in it.</summary>
    public static GameSession Restore(Puzzle puzzle, Guid attemptId, IReadOnlyList<IReadOnlyList<string>> baseItems, int baseMoves, IReadOnlyList<Move> history, int cursor, int hintsUsed, bool solved)
    {
        ArgumentNullException.ThrowIfNull(history);
        var rules = PuzzleValidator.Verify(puzzle);
        var start = rules.CreateBoard(baseItems);
        PuzzleValidator.VerifyBoard(rules, start);
        Rules.Require(baseMoves >= 0 && hintsUsed >= 0, "A counter is negative.");
        Rules.Require(baseMoves > 0 || start.Equals(rules.Start), "The first position is not the start of the puzzle.");
        Rules.Require(history.Count <= MaxHistory && cursor >= 0 && cursor <= history.Count, "The move history is not valid.");
        Rules.Require(baseMoves <= int.MaxValue - history.Count, "Too many moves.");
        var board = start;
        var current = start;
        for (var i = 0; i < history.Count; i++)
        {
            Rules.Require(!rules.IsSolved(board), "The history continues after the puzzle is solved.");
            board = rules.Apply(board, history[i]);
            if (i + 1 == cursor)
            {
                current = board;
            }
        }

        Rules.Require(rules.IsSolved(current) == solved, "The status does not match the board.");
        Rules.Require(!rules.IsSolved(board) || cursor == history.Count, "A solved puzzle cannot be redone.");
        return new GameSession(rules, attemptId, start, baseMoves, history, cursor, hintsUsed, current);
    }

    /// <summary>Makes a move, or returns null when it is not allowed. Nothing changes then, not even the redo steps.</summary>
    public GameSession? Play(Move move)
    {
        ArgumentNullException.ThrowIfNull(move);
        if (IsSolved || MoveCount == int.MaxValue || Rules.TryApply(Board, move) is not { } board)
        {
            return null;
        }

        List<Move> history = [.. History.Take(Cursor), move];
        if (history.Count <= MaxHistory)
        {
            return new GameSession(Rules, AttemptId, Base, BaseMoves, history, history.Count, HintsUsed, board);
        }

        var start = Rules.Apply(Base, history[0]);
        history.RemoveAt(0);
        return new GameSession(Rules, AttemptId, start, BaseMoves + 1, history, history.Count, HintsUsed, board);
    }

    public GameSession? Undo() => CanUndo ? At(Cursor - 1) : null;

    public GameSession? Redo() => CanRedo ? At(Cursor + 1) : null;

    public GameSession Restart(Guid attemptId) => Start(Puzzle, attemptId);

    public GameSession? CountHint() => IsSolved ? null : new(Rules, AttemptId, Base, BaseMoves, History, Cursor, HintsUsed == int.MaxValue ? HintsUsed : HintsUsed + 1, Board);

    private GameSession At(int cursor)
    {
        // Replaying is the exact inverse even where an ordinary move back would not be allowed.
        var board = Base;
        for (var i = 0; i < cursor; i++)
        {
            board = Rules.Apply(board, History[i]);
        }

        return new GameSession(Rules, AttemptId, Base, BaseMoves, History, cursor, HintsUsed, board);
    }
}
