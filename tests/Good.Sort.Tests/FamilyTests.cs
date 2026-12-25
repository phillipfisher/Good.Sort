using System.Globalization;
using Good.Family.Client;
using Good.Family.Core;
using Good.Family.Storage;
using Good.Sort.Core;
using Good.Sort.Host;
using Good.Sort.Storage;
using Microsoft.Extensions.Time.Testing;

namespace Good.Sort.Tests;

/// <summary>Good Sort's host with the real Good Family client and a real family database in a throwaway folder.</summary>
public sealed class FamilyTests : IAsyncDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-12-21T12:00:00Z", CultureInfo.InvariantCulture));
    private readonly SqliteFamilyStore _family;
    private readonly List<FamilyClient> _clients = [];
    private readonly FaultFiles _files = new();
    private bool _installed = true;

    public FamilyTests() => _family = new SqliteFamilyStore(_folder.File("family.db"), _time);

    private string Root => _folder.File("game");

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            await client.DisposeAsync();
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        _folder.Dispose();
    }

    [Fact]
    public async Task The_default_player_plays_and_continues_after_a_restart()
    {
        var (client, host) = await LaunchAsync();
        Assert.Equal(FamilyClientState.Playing, client.State);
        await PlayOneAsync(host);
        await client.OnBackgroundAsync();
        (client, host) = await LaunchAsync();
        Assert.Equal(FamilyClientState.Playing, client.State);
        Assert.Equal(1, host.Game!.State.ToContinue!.MoveCount);
        Assert.True(Directory.Exists(Path.Combine(Root, "players", client.CurrentProfile!.Id.ToString("D"))));
    }

    [Fact]
    public async Task Players_have_separate_saves_and_looking_creates_nothing()
    {
        var ada = await AddAsync("Ada");
        var ben = await AddAsync("Ben");
        var (client, host) = await LaunchAsync();
        await client.SelectAsync(ada);
        await PlayOneAsync(host);
        var picker = await client.GetPickerAsync();
        Assert.Equal(2, picker!.Cards.Count);
        Assert.False(Directory.Exists(Path.Combine(Root, "players", ben.ToString("D"))));
        await client.SwitchPlayerAsync();
        Assert.Null(host.Game);
        await client.SelectAsync(ben);
        Assert.Null(host.Game!.State.ToContinue);
        await client.SwitchPlayerAsync();
        await client.SelectAsync(ada);
        Assert.NotNull(host.Game!.State.ToContinue);
    }

    [Fact]
    public async Task Blocked_exhausted_and_protected_players_never_open_a_save()
    {
        var blocked = await AddAsync("Blocked", blocked: true);
        var empty = await AddAsync("Empty", minutes: 0);
        var locked = await AddAsync("Locked", pin: "1234");
        var (client, host) = await LaunchAsync();
        Assert.Equal(SelectOutcome.Blocked, (await client.SelectAsync(blocked)).Outcome);
        Assert.Equal(SelectOutcome.TimeExhausted, (await client.SelectAsync(empty)).Outcome);
        Assert.Equal(SelectOutcome.NeedsPin, (await client.SelectAsync(locked)).Outcome);
        Assert.Null(host.Game);
        Assert.False(Directory.Exists(Path.Combine(Root, "players")));
        Assert.Equal(SelectOutcome.Started, (await client.SelectWithPinAsync(locked, "1234")).Outcome);
        Assert.NotNull(host.Game);
    }

    [Fact]
    public async Task Running_out_of_time_saves_and_stops_even_during_a_move()
    {
        var id = await AddAsync("Ada", minutes: 10);
        var (client, host) = await LaunchAsync();
        await client.SelectAsync(id);
        await client.OnForegroundAsync();
        var game = host.Game!;
        await game.StartAsync(TestFiles.Golden(SortMode.Liquid, Difficulty.Expert));
        var move = game.PlayAsync(SortMode.Liquid, game.State.SessionOf(SortMode.Liquid)!.Puzzle.Solution[0]);
        var hint = game.HintAsync(SortMode.Liquid);
        await PassTimeAsync(client, TimeSpan.FromMinutes(11));
        Assert.Equal(CommitResult.Done, await move);
        await hint;
        Assert.Equal(FamilyClientState.SelectingProfile, client.State);
        Assert.Equal(SessionEndReason.TimeExpired, client.LastEndReason);
        Assert.Null(host.Game);
        Assert.True(game.IsClosed);
        Assert.Equal(CommitResult.Busy, await game.UndoAsync(SortMode.Liquid));
        Assert.Equal(SelectOutcome.TimeExhausted, (await client.SelectAsync(id)).Outcome);
        Assert.Equal(1, Store(id).Load(id).State.SessionOf(SortMode.Liquid)!.MoveCount);
    }

    [Fact]
    public async Task A_failed_save_blocks_play_until_the_retry_works()
    {
        var id = await AddAsync("Ada");
        await AddAsync("Ben");
        var (client, host) = await LaunchAsync();
        await client.SelectAsync(id);
        await host.Game!.StartAsync(TestFiles.Golden(SortMode.Color, Difficulty.Easy));
        _files.Before = _files.Changes;
        Assert.Equal(CommitResult.SaveFailed, await host.Game.PlayAsync(SortMode.Color, host.Game.State.SessionOf(SortMode.Color)!.Puzzle.Solution[0]));
        await client.SwitchPlayerAsync();
        Assert.Equal(FamilyClientState.SaveFailed, client.State);
        await client.RetryAsync();
        Assert.Equal(FamilyClientState.SaveFailed, client.State);
        _files.Before = null;
        await client.RetryAsync();
        Assert.Equal(FamilyClientState.SelectingProfile, client.State);
        Assert.Equal(1, Store(id).Load(id).State.SessionOf(SortMode.Color)!.MoveCount);
    }

    [Fact]
    public async Task A_damaged_save_keeps_the_player_on_the_picker()
    {
        var id = await AddAsync("Ada");
        await AddAsync("Ben");
        var folder = Path.Combine(Root, "players", id.ToString("D"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "state.json"), "damaged");
        var (client, host) = await LaunchAsync();
        Assert.Equal(SelectOutcome.LoadFailed, (await client.SelectAsync(id)).Outcome);
        Assert.Null(host.Game);
        Assert.Equal(LoadProblem.Damaged, host.Reported);
        Assert.Equal("damaged", await File.ReadAllTextAsync(Path.Combine(folder, "state.json")));
    }

    [Fact]
    public async Task Removing_and_restoring_a_player_reconnects_the_save()
    {
        var id = await AddAsync("Ada");
        await AddAsync("Ben");
        var (client, host) = await LaunchAsync();
        await client.SelectAsync(id);
        await PlayOneAsync(host);
        await _family.SetArchivedAsync(id, true);
        await PassTimeAsync(client, TimeSpan.FromSeconds(3));
        Assert.Null(host.Game);
        Assert.Equal(SessionEndReason.ProfileRemoved, client.LastEndReason);
        await _family.SetArchivedAsync(id, false);
        await client.SelectAsync(id);
        Assert.Equal(1, host.Game!.State.ToContinue!.MoveCount);
    }

    [Fact]
    public async Task Installing_Good_Family_moves_the_local_save_to_the_default_player()
    {
        var (before, saved) = await PlayStandaloneAsync();
        _installed = true;
        var (client, host) = await LaunchAsync();
        Assert.Equal(FamilyClientState.Playing, client.State);
        Assert.NotEqual(before, client.CurrentProfile!.Id);
        Assert.Equal(client.CurrentProfile.Id, host.Game!.State.ProfileId);
        Assert.Equal(StateJson.Write(saved with { ProfileId = client.CurrentProfile.Id }), StateJson.Write(host.Game.State));
        var original = Assert.Single(Directory.GetDirectories(Path.Combine(Root, "kept")));
        Assert.Equal(StateJson.Write(saved), await File.ReadAllBytesAsync(Path.Combine(original, "state.json")));

        // Without Good Family again, the same save opens.
        _installed = false;
        (client, host) = await LaunchAsync();
        Assert.Equal(1, host.Game!.State.ToContinue!.MoveCount);
    }

    [Theory]
    [InlineData(MigrationResolution.KeepTarget)]
    [InlineData(MigrationResolution.UseSource)]
    public async Task Two_saves_are_a_choice_and_both_are_kept(MigrationResolution choice)
    {
        var (_, local) = await PlayStandaloneAsync();
        _installed = true;
        var target = (await _family.EnsureDefaultProfileAsync("good-sort")).DefaultProfileId!.Value;
        var shared = new PlayerState { ProfileId = target, Revision = 1 }.Start(TestFiles.Golden(SortMode.Shelf, Difficulty.Hard), Guid.NewGuid());
        Store(target).Save(shared);
        var (client, host) = await LaunchAsync();
        Assert.Equal(FamilyClientState.MigrationConflict, client.State);
        Assert.Null(host.Game);
        await client.ResolveMigrationAsync(choice);
        Assert.Equal(FamilyClientState.Playing, client.State);
        var expected = choice == MigrationResolution.UseSource ? local : shared;
        Assert.Equal(StateJson.Write(expected with { ProfileId = target }), StateJson.Write(host.Game!.State));
        Assert.Equal(choice == MigrationResolution.UseSource ? 2 : 1, Directory.GetDirectories(Path.Combine(Root, "kept")).Length);
    }

    [Fact]
    public async Task An_interrupted_move_is_finished_without_a_question()
    {
        var (from, local) = await PlayStandaloneAsync();
        var to = Guid.NewGuid();
        // As if the app stopped between putting the copy in place and setting the original aside.
        Store(to).Save(local with { ProfileId = to });
        // And as if an earlier attempt had left half a copy behind.
        Directory.CreateDirectory(Path.Combine(Root, "staging"));
        await File.WriteAllTextAsync(Path.Combine(Root, "staging", "state.json.tmp"), "half");
        var migration = new SaveMigration(Root, _time);
        Assert.Equal(MigrationResult.Completed, migration.Migrate(new MigrationRequest(from, to)));
        Assert.Equal(MigrationResult.Completed, migration.Migrate(new MigrationRequest(from, to)));
        Assert.Equal(local.Revision, Store(to).Load(to).State.Revision);
        Assert.False(Directory.Exists(Path.Combine(Root, "players", from.ToString("D"))));
        Assert.Single(Directory.GetDirectories(Path.Combine(Root, "kept")));

        var third = Guid.NewGuid();
        Assert.Equal(MigrationResult.Completed, migration.Migrate(new MigrationRequest(to, third)));
        Assert.Equal(local.Revision, Store(third).Load(third).State.Revision);
        Assert.False(Directory.Exists(Path.Combine(Root, "staging")));
    }

    [Fact]
    public async Task A_damaged_local_save_is_reported_after_the_move_instead_of_looking_empty()
    {
        var (from, _) = await PlayStandaloneAsync();
        var folder = Path.Combine(Root, "players", from.ToString("D"));
        await File.WriteAllTextAsync(Path.Combine(folder, "state.json"), "damaged");
        File.Delete(Path.Combine(folder, "state.json.bak"));
        _installed = true;
        var (client, host) = await LaunchAsync();
        Assert.Equal(FamilyClientState.SelectingProfile, client.State);
        Assert.Equal(LoadProblem.Damaged, host.Reported);
        Assert.Null(host.Game);
    }

    private async Task<(Guid Id, PlayerState State)> PlayStandaloneAsync()
    {
        _installed = false;
        var (client, host) = await LaunchAsync();
        Assert.Equal(StoreMode.Standalone, client.Mode);
        await PlayOneAsync(host);
        var state = host.Game!.State;
        await client.OnBackgroundAsync();
        return (client.CurrentProfile!.Id, state);
    }

    private static async Task PlayOneAsync(TestHost host)
    {
        var puzzle = TestFiles.Golden(SortMode.Color, Difficulty.Medium);
        Assert.Equal(CommitResult.Done, await host.Game!.StartAsync(puzzle));
        Assert.Equal(CommitResult.Done, await host.Game.PlayAsync(SortMode.Color, puzzle.Solution[0]));
    }

    private StateStore Store(Guid id) => new(Path.Combine(Root, "players", id.ToString("D")));

    private async Task<(FamilyClient Client, TestHost Host)> LaunchAsync()
    {
        var host = new TestHost(Root, _time, _files);
        var client = new FamilyClient(new FamilyClientOptions("good-sort", _folder.File("client.json")) { AutomaticCheckpoints = false }, new Locator(this), host, new DirectDispatcher(), _time);
        _clients.Add(client);
        await client.InitializeAsync();
        return (client, host);
    }

    private async Task PassTimeAsync(FamilyClient client, TimeSpan time)
    {
        for (var passed = TimeSpan.Zero; passed < time; passed += TimeSpan.FromSeconds(30))
        {
            _time.Advance(TimeSpan.FromSeconds(30));
            await client.CheckpointAsync();
        }
    }

    private Task<Guid> AddAsync(string name, string? pin = null, int? minutes = null, bool blocked = false) => _family.CreateProfileAsync(ProfileEdit.CreateNew(name) with
    {
        Pin = pin,
        Combined = new WeeklyAllowance(minutes is { } m ? TimeSpan.FromMinutes(m) : null, null),
        Games = blocked ? new Dictionary<string, GamePolicy> { ["good-sort"] = new(true, WeeklyAllowance.Unlimited) } : new Dictionary<string, GamePolicy>(),
    });

    private sealed class TestHost(string root, TimeProvider time, IStateFiles files) : PlayerHost(root, time, folder => new StateStore(folder, files))
    {
        public LoadProblem? Reported { get; private set; }

        protected override void OnLoadFailed(LoadProblem problem) => Reported = problem;
    }

    private sealed class Locator(FamilyTests test) : IFamilyStoreLocator
    {
        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        public Task<IFamilyClientStore?> LocateAsync(CancellationToken cancellationToken) => Task.FromResult<IFamilyClientStore?>(test._installed ? test._family : null);
    }
}
