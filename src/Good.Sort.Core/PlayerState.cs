using System.Collections.Immutable;

namespace Good.Sort.Core;

public enum ReducedMotion
{
    System,
    On,
}

public enum Appearance
{
    System,
    Light,
    Dark,
}

public sealed record PlayerSettings(bool LittleHands, bool Haptics, ReducedMotion ReducedMotion, Appearance Appearance, bool DragEnabled)
{
    public static PlayerSettings Default { get; } = new(false, true, ReducedMotion.System, Appearance.System, true);

    /// <summary>Turning Little Hands on turns dragging off; it can be turned on again. Turning it off changes nothing else.</summary>
    public PlayerSettings WithLittleHands(bool on) => this with { LittleHands = on, DragEnabled = (!on || LittleHands) && DragEnabled };
}

/// <summary>The first completion of a starter puzzle. One per puzzle, kept forever.</summary>
public sealed record Receipt(string Id, int Revision, SortMode Mode, Difficulty Difficulty, int BestMoves, DateTimeOffset CompletedUtc);

/// <summary>Everything Good Sort stores for one player. Immutable; the methods are the only ways in which it changes.</summary>
public sealed record PlayerState
{
    public const int SchemaVersion = 1;
    public const long MaxRevision = 9007199254740991;
    public const int MaxReceipts = 10_000;
    public const string FirstSort = "first-sort";
    public const string CuriousSorter = "curious-sorter";
    public const string TidyTrails = "tidy-trails";

    private static readonly int ModeCount = Names.Modes.Count;
    private static readonly int TierCount = Names.Difficulties.Count;

    public required Guid ProfileId { get; init; }

    public long Revision { get; init; }

    public PlayerSettings Settings { get; init; } = PlayerSettings.Default;

    public SortMode? LastMode { get; init; }

    /// <summary>One session per mode, in the order of <see cref="SortMode"/>.</summary>
    public ImmutableArray<GameSession?> Sessions { get; init; } = [.. new GameSession?[ModeCount]];

    public ImmutableArray<Receipt> Receipts { get; init; } = [];

    public ImmutableArray<int> GeneratedCompleted { get; init; } = [.. new int[ModeCount]];

    /// <summary>By mode and then difficulty.</summary>
    public ImmutableArray<uint> NextSeeds { get; init; } = [.. Enumerable.Repeat(1u, ModeCount * TierCount)];

    public ImmutableArray<string> EarnedFrames { get; init; } = [];

    public string? EquippedFrame { get; init; }

    public ImmutableArray<string> AnnouncedFrames { get; init; } = [];

    /// <summary>All frames in the order in which they are announced.</summary>
    public static IReadOnlyList<string> AllFrames { get; } = [FirstSort, CuriousSorter, TidyTrails];

    public GameSession? SessionOf(SortMode mode) => Sessions[(int)mode];

    /// <summary>The puzzle that Continue opens: the last played one while it is unfinished.</summary>
    public GameSession? ToContinue => LastMode is { } mode && SessionOf(mode) is { IsSolved: false } session ? session : null;

    /// <summary>A frame that was earned but not announced yet.</summary>
    public string? NextAnnouncement => EarnedFrames.Except(AnnouncedFrames).OrderBy(f => AllFrames.ToList().IndexOf(f)).FirstOrDefault();

    public Receipt? ReceiptOf(string puzzleId) => Receipts.FirstOrDefault(r => r.Id == puzzleId);

    public uint NextSeed(SortMode mode, Difficulty difficulty) => NextSeeds[SeedIndex(mode, difficulty)];

    /// <summary>The frames that belong to these completions. Generated puzzles never count.</summary>
    public static ImmutableArray<string> FramesFor(IReadOnlyCollection<Receipt> receipts)
    {
        ArgumentNullException.ThrowIfNull(receipts);
        var frames = ImmutableArray.CreateBuilder<string>();
        if (receipts.Count >= 1)
        {
            frames.Add(FirstSort);
        }

        if (receipts.Select(r => r.Mode).Distinct().Count() >= 3)
        {
            frames.Add(CuriousSorter);
        }

        if (receipts.Count >= 10)
        {
            frames.Add(TidyTrails);
        }

        return frames.ToImmutable();
    }

    /// <summary>Opens a puzzle as a new attempt. It replaces this mode's session, so ask first when that one is unfinished.</summary>
    public PlayerState Start(Puzzle puzzle, Guid attemptId)
    {
        ArgumentNullException.ThrowIfNull(puzzle);
        return With(GameSession.Start(puzzle, attemptId));
    }

    /// <summary>Opens a new generated puzzle and moves on to the next seed in the same step.</summary>
    public PlayerState StartGenerated(Puzzle puzzle, uint nextSeed, Guid attemptId)
    {
        ArgumentOutOfRangeException.ThrowIfZero(nextSeed);
        ArgumentNullException.ThrowIfNull(puzzle);
        return Start(puzzle, attemptId) with { NextSeeds = NextSeeds.SetItem(SeedIndex(puzzle.Mode, puzzle.Difficulty), nextSeed) };
    }

    /// <summary>Makes a move, including the receipt and frames when it solves the puzzle. Null when it is not allowed.</summary>
    public PlayerState? Play(SortMode mode, Move move, DateTimeOffset now) =>
        SessionOf(mode)?.Play(move) is not { } session ? null : session.IsSolved ? With(session).Complete(session, now) : With(session);

    public PlayerState? Undo(SortMode mode) => SessionOf(mode)?.Undo() is { } session ? With(session) : null;

    public PlayerState? Redo(SortMode mode) => SessionOf(mode)?.Redo() is { } session ? With(session) : null;

    public PlayerState? Restart(SortMode mode, Guid attemptId) => SessionOf(mode) is { } session ? With(session.Restart(attemptId)) : null;

    public PlayerState? CountHint(SortMode mode) => SessionOf(mode)?.CountHint() is { } session ? With(session) : null;

    public PlayerState Announce(string frame) => AnnouncedFrames.Contains(frame) || !EarnedFrames.Contains(frame) ? this : this with { AnnouncedFrames = AnnouncedFrames.Add(frame) };

    public PlayerState Equip(string? frame) => frame is null || EarnedFrames.Contains(frame)
        ? this with { EquippedFrame = frame }
        : throw new InvalidOperationException("Only an earned frame can be equipped.");

    /// <summary>Checks everything the shape of the file cannot express. Sessions were already checked when they were restored.</summary>
    public void Verify(Guid? expectedProfile = null)
    {
        Rules.Require(expectedProfile is null || ProfileId == expectedProfile, "The saved game belongs to another player.");
        Rules.Require(Revision is >= 0 and <= MaxRevision, "The revision is not valid.");
        Rules.Require(Sessions.Length == ModeCount && GeneratedCompleted.Length == ModeCount && NextSeeds.Length == ModeCount * TierCount, "A mode is missing.");
        Rules.Require(Receipts.Length <= MaxReceipts && Receipts.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count() == Receipts.Length, "A completion is stored twice.");
        Rules.Require(Receipts.All(r => !r.Id.StartsWith("gen-", StringComparison.Ordinal) && r.BestMoves > 0 && r.Revision > 0), "A completion is not valid.");
        Rules.Require(GeneratedCompleted.All(n => n >= 0) && NextSeeds.All(s => s > 0), "A counter is not valid.");
        Rules.Require(EarnedFrames.ToHashSet().SetEquals(FramesFor(Receipts)) && EarnedFrames.Distinct().Count() == EarnedFrames.Length, "The frames do not match the completions.");
        Rules.Require(AnnouncedFrames.All(EarnedFrames.Contains) && AnnouncedFrames.Distinct().Count() == AnnouncedFrames.Length, "An announced frame was not earned.");
        Rules.Require(EquippedFrame is null || EarnedFrames.Contains(EquippedFrame), "The equipped frame was not earned.");
        var attempts = new HashSet<Guid>();
        for (var i = 0; i < Sessions.Length; i++)
        {
            if (Sessions[i] is not { } session)
            {
                continue;
            }

            var puzzle = session.Puzzle;
            Rules.Require(attempts.Add(session.AttemptId), "Two sessions are the same attempt.");
            Rules.Require((int)puzzle.Mode == i, "A session is stored under another mode.");
            Rules.Require(puzzle.Origin == PuzzleOrigin.Authored || puzzle.Id == Generator.IdOf(puzzle.Mode, puzzle.Difficulty, puzzle.Seed), "The generated puzzle has another ID.");
            if (session.IsSolved && puzzle.Origin == PuzzleOrigin.Authored)
            {
                Rules.Require(ReceiptOf(puzzle.Id) is { } receipt && receipt.Mode == puzzle.Mode && receipt.Difficulty == puzzle.Difficulty, "A completion is missing.");
            }
            else if (session.IsSolved)
            {
                Rules.Require(GeneratedCompleted[i] > 0, "A completion is missing.");
            }
        }
    }

    private static int SeedIndex(SortMode mode, Difficulty difficulty) => ((int)mode * TierCount) + (int)difficulty;

    private PlayerState With(GameSession session) => this with { Sessions = Sessions.SetItem((int)session.Puzzle.Mode, session), LastMode = session.Puzzle.Mode };

    private PlayerState Complete(GameSession session, DateTimeOffset now)
    {
        var puzzle = session.Puzzle;
        if (puzzle.Origin == PuzzleOrigin.Generated)
        {
            var done = GeneratedCompleted[(int)puzzle.Mode];
            return this with { GeneratedCompleted = GeneratedCompleted.SetItem((int)puzzle.Mode, done == int.MaxValue ? done : done + 1) };
        }

        if (ReceiptOf(puzzle.Id) is { } old)
        {
            // Moves of another revision of the puzzle cannot be compared.
            return old.Revision != puzzle.Revision || old.BestMoves <= session.MoveCount ? this : this with { Receipts = Receipts.Replace(old, old with { BestMoves = session.MoveCount }) };
        }

        var utc = now.ToUniversalTime();
        var receipts = Receipts.Add(new Receipt(puzzle.Id, puzzle.Revision, puzzle.Mode, puzzle.Difficulty, session.MoveCount, new DateTimeOffset(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero)));
        return this with { Receipts = receipts, EarnedFrames = FramesFor(receipts) };
    }
}
