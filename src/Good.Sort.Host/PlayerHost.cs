using Good.Family.Client;
using Good.Family.Core;
using Good.Frame.Players;
using Good.Sort.Core;
using Good.Sort.Storage;

namespace Good.Sort.Host;

/// <summary>
/// Connects Good Sort to the shared players. Good Family owns who may play and for how long; this class only opens, saves and
/// closes the save that belongs to a player's permanent ID.
/// </summary>
public class PlayerHost : IGameProfileHost
{
    private readonly PlayerFolders _folders;
    private readonly SaveMigration _migration;
    private readonly TimeProvider? _time;
    private readonly Func<string, StateStore> _openStore;
    private Guid? _playerId;

    /// <param name="root">A folder owned by this app.</param>
    /// <param name="time">Clock for receipts and kept saves.</param>
    /// <param name="openStore">Only for tests that make the disk fail.</param>
    public PlayerHost(string root, TimeProvider? time = null, Func<string, StateStore>? openStore = null)
    {
        _time = time;
        _folders = new PlayerFolders(root, null, time);
        _migration = new SaveMigration(root, time);
        _openStore = openStore ?? (folder => new StateStore(folder));
    }

    /// <summary>The running game, or null while nobody is playing.</summary>
    public PlayerGame? Game { get; private set; }

    /// <summary>Text for a player's card, for example "12 puzzles solved".</summary>
    protected virtual string? Describe(int solved) => solved == 0 ? null : $"{solved}";

    protected virtual AvatarFrame? FrameOf(string? id) => null;

    /// <summary>Called when a save could not be opened, to explain more than the shared screen can.</summary>
    protected virtual void OnLoadFailed(LoadProblem problem)
    {
    }

    /// <summary>Called when the game of a player was opened or closed.</summary>
    protected virtual void OnGameChanged()
    {
    }

    public Task<GameProfileInfo> GetInfoAsync(Guid profileId, CancellationToken cancellationToken) => Task.Run(
        () =>
        {
            // Never creates anything, and a damaged save is simply not described here.
            var state = _folders.Find(profileId) is { } folder ? _openStore(folder).Peek(profileId) : null;
            return state is null ? new GameProfileInfo() : new GameProfileInfo(Describe(state.Receipts.Length), FrameOf(state.EquippedFrame));
        },
        cancellationToken);

    public virtual async Task LoadAsync(ProfileSummary profile, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (Game is { } open)
        {
            await open.CloseAsync();
            Release();
        }

        try
        {
            Game = await PlayerGame.OpenAsync(_openStore(_folders.Open(profile.Id)), profile.Id, _time, cancellationToken);
            _playerId = profile.Id;
            OnGameChanged();
        }
        catch (StateLoadException ex)
        {
            OnLoadFailed(ex.Problem);
            throw;
        }
    }

    public Task SaveAsync(Guid profileId, CancellationToken cancellationToken) =>
        Game is { } game && _playerId == profileId ? game.FlushAsync() : Task.CompletedTask;

    public async Task SaveAndCloseAsync(Guid profileId, SessionEndReason reason, CancellationToken cancellationToken)
    {
        // A repeated call after success has nothing left to do, and another player's game is never touched.
        if (Game is not { } game || _playerId != profileId)
        {
            return;
        }

        await game.CloseAsync();
        Release();
    }

    public Task<bool> HasPreProfileDataAsync(CancellationToken cancellationToken) => Task.FromResult(false);

    public Task<MigrationResult> MigrateAsync(MigrationRequest request, CancellationToken cancellationToken) => Task.Run(() => _migration.Migrate(request), cancellationToken);

    private void Release()
    {
        Game?.Dispose();
        Game = null;
        _playerId = null;
        OnGameChanged();
    }
}
