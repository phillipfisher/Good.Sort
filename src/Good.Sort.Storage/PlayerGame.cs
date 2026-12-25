using Good.Sort.Core;

namespace Good.Sort.Storage;

public enum CommitResult
{
    Done,

    /// <summary>The rules do not allow this now. Nothing changed.</summary>
    NotAllowed,

    /// <summary>An earlier action is still being saved, or play has stopped. Nothing changed.</summary>
    Busy,

    /// <summary>The action is shown but not saved. Nothing else is accepted until <see cref="PlayerGame.RetryAsync"/> succeeds.</summary>
    SaveFailed,
}

/// <summary>A hint, or why there is none.</summary>
public sealed record HintResult(Move? Move, CommitResult Result);

/// <summary>
/// The running game of one player. Every action is one transaction: it is shown at once, written completely and only then
/// final. Outcomes such as a solved puzzle or a new frame count only after that. Use it from one thread, normally the UI
/// thread; writing, generating and searching happen elsewhere.
/// </summary>
public sealed class PlayerGame : IDisposable
{
    private readonly StateStore _store;
    private readonly TimeProvider _time;
    private readonly CancellationTokenSource _closing = new();
    private PlayerState? _pending;
    private Task? _writing;

    private PlayerGame(StateStore store, LoadedState loaded, TimeProvider time)
    {
        _store = store;
        _time = time;
        State = loaded.State;
        Kind = loaded.Kind;
    }

    /// <summary>Raised after every visible change.</summary>
    public event EventHandler? Changed;

    /// <summary>The last state that is safely on the disk.</summary>
    public PlayerState State { get; private set; }

    /// <summary>What the player sees: the action being saved, or the saved state.</summary>
    public PlayerState Shown => _pending ?? State;

    public LoadKind Kind { get; private set; }

    public bool IsSaving => _pending is not null && !SaveFailed;

    public bool SaveFailed { get; private set; }

    /// <summary>True after the session ended. Late results of any kind are dropped.</summary>
    public bool IsClosed { get; private set; }

    /// <summary>The player has to choose first whether to use the unfinished first save.</summary>
    public bool NeedsChoice => Kind == LoadKind.Unfinished;

    /// <summary>Opens a player's game. A new player gets a first save at once.</summary>
    public static async Task<PlayerGame> OpenAsync(StateStore store, Guid profileId, TimeProvider? time = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        var loaded = await Task.Run(
            () =>
            {
                var result = store.Load(profileId);
                if (result.Kind == LoadKind.New)
                {
                    store.Save(result.State);
                }

                return result;
            },
            cancellationToken);
        return new PlayerGame(store, loaded, time ?? TimeProvider.System);
    }

    /// <summary>Answers <see cref="NeedsChoice"/> by continuing the unfinished save or by starting fresh.</summary>
    public async Task<CommitResult> ChooseAsync(bool useUnfinished)
    {
        if (!NeedsChoice)
        {
            return CommitResult.NotAllowed;
        }

        var chosen = useUnfinished ? State : new PlayerState { ProfileId = State.ProfileId };
        var result = await CommitAsync(_ => chosen with { }, choosing: true);
        if (result == CommitResult.Done)
        {
            Kind = LoadKind.Current;
        }

        return result;
    }

    public Task<CommitResult> PlayAsync(SortMode mode, Move move) => CommitAsync(s => s.Play(mode, move, _time.GetUtcNow()));

    public Task<CommitResult> UndoAsync(SortMode mode) => CommitAsync(s => s.Undo(mode));

    public Task<CommitResult> RedoAsync(SortMode mode) => CommitAsync(s => s.Redo(mode));

    public Task<CommitResult> RestartAsync(SortMode mode) => CommitAsync(s => s.Restart(mode, Guid.NewGuid()));

    public Task<CommitResult> StartAsync(Puzzle puzzle) => CommitAsync(s => s.Start(puzzle, Guid.NewGuid()));

    /// <summary>Creates a new puzzle and opens it. Canceling or failing keeps the previous attempt and the seed.</summary>
    public async Task<CommitResult> StartGeneratedAsync(SortMode mode, Difficulty difficulty, CancellationToken cancellationToken = default)
    {
        if (IsClosed || _pending is not null || NeedsChoice)
        {
            return CommitResult.Busy;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closing.Token);
        var token = linked.Token;
        var seed = State.NextSeed(mode, difficulty);
        try
        {
            var (puzzle, next) = await Task.Run(() => Generator.Next(mode, difficulty, seed, token), token);
            token.ThrowIfCancellationRequested();
            return await CommitAsync(s => s.NextSeed(mode, difficulty) == seed ? s.StartGenerated(puzzle, next, Guid.NewGuid()) : null);
        }
        catch (OperationCanceledException)
        {
            return CommitResult.Busy;
        }
        catch (InvalidPuzzleException)
        {
            return CommitResult.NotAllowed;
        }
    }

    /// <summary>
    /// Looks for a hint for the current board and counts it when there is one. The result is dropped when the player moved,
    /// left or stopped playing in the meantime.
    /// </summary>
    public async Task<HintResult> HintAsync(SortMode mode, SolverLimits? limits = null, CancellationToken cancellationToken = default)
    {
        if (IsClosed || _pending is not null || State.SessionOf(mode) is not { IsSolved: false } session)
        {
            return new HintResult(null, CommitResult.Busy);
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closing.Token);
        var token = linked.Token;
        try
        {
            var move = await Task.Run(() => HintSolver.FindHint(session.Rules, session.Board, limits, token), token);
            if (token.IsCancellationRequested || _pending is not null || !ReferenceEquals(State.SessionOf(mode), session))
            {
                return new HintResult(null, CommitResult.Busy);
            }

            if (move is null)
            {
                return new HintResult(null, CommitResult.NotAllowed);
            }

            var result = await CommitAsync(s => s.CountHint(mode));
            return new HintResult(result == CommitResult.Done ? move : null, result);
        }
        catch (OperationCanceledException)
        {
            return new HintResult(null, CommitResult.Busy);
        }
    }

    public Task<CommitResult> SetAsync(Func<PlayerSettings, PlayerSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return CommitAsync(s => change(s.Settings) is var settings && settings == s.Settings ? s : s with { Settings = settings });
    }

    public Task<CommitResult> AnnounceAsync(string frame) => CommitAsync(s => s.Announce(frame));

    public Task<CommitResult> EquipAsync(string? frame) => CommitAsync(s => s.EquippedFrame == frame ? s : s.Equip(frame));

    /// <summary>Tries again to write the action that could not be saved.</summary>
    public async Task<CommitResult> RetryAsync()
    {
        if (_writing is { } running)
        {
            await running;
        }

        return _pending is null ? CommitResult.Done : await WriteAsync();
    }

    /// <summary>Returns when everything is on the disk, and throws when that is not possible. Nothing is lost by a failure.</summary>
    public async Task FlushAsync()
    {
        if (await RetryAsync() != CommitResult.Done)
        {
            throw new IOException("The game could not be saved.");
        }
    }

    /// <summary>Stops play for good and saves. Can be called again after it failed.</summary>
    public async Task CloseAsync()
    {
        if (!IsClosed)
        {
            IsClosed = true;
            await _closing.CancelAsync();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        await FlushAsync();
    }

    public void Dispose() => _closing.Dispose();

    private Task<CommitResult> CommitAsync(Func<PlayerState, PlayerState?> change, bool choosing = false)
    {
        if (IsClosed || _pending is not null || (NeedsChoice && !choosing))
        {
            return Task.FromResult(CommitResult.Busy);
        }

        if (change(State) is not { } next)
        {
            return Task.FromResult(CommitResult.NotAllowed);
        }

        if (ReferenceEquals(next, State))
        {
            return Task.FromResult(CommitResult.Done);
        }

        _pending = next with { Revision = State.Revision + 1 };
        return WriteAsync();
    }

    private async Task<CommitResult> WriteAsync()
    {
        var next = _pending!;
        SaveFailed = false;
        var write = Task.Run(() =>
        {
            try
            {
                _store.Save(next);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataFormatException or InvalidPuzzleException or OutOfMemoryException)
            {
                return false;
            }
        });
        _writing = write;
        Changed?.Invoke(this, EventArgs.Empty);
        var saved = await write;
        _writing = null;
        if (saved)
        {
            State = next;
            _pending = null;
        }

        SaveFailed = !saved;
        Changed?.Invoke(this, EventArgs.Empty);
        return saved ? CommitResult.Done : CommitResult.SaveFailed;
    }
}
