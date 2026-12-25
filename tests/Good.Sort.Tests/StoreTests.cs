using System.Text;
using Good.Sort.Core;
using Good.Sort.Storage;

namespace Good.Sort.Tests;

public sealed class StoreTests : IDisposable
{
    private static readonly Guid Player = StateTests.Player;
    private readonly TempFolder _folder = new();

    private string Primary => _folder.File("state.json");

    private string Backup => _folder.File("state.json.bak");

    private string Temp => _folder.File("state.json.tmp");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_new_player_starts_empty_and_nothing_is_written_by_looking()
    {
        var store = new StateStore(_folder.Path);
        Assert.Null(store.Peek(Player));
        Assert.Equal(LoadKind.New, store.Load(Player).Kind);
        Assert.Empty(Directory.GetFileSystemEntries(_folder.Path));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 0.5)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [InlineData(false, 0.5)]
    [InlineData(false, 1)]
    public void Stopping_or_failing_at_any_step_keeps_the_old_or_the_new_save(bool stops, double written)
    {
        var clean = new FaultFiles();
        SaveOne(clean, 1);
        SaveOne(clean, 2);
        var steps = clean.Changes;
        SaveOne(clean, 3);
        steps = clean.Changes - steps;
        Assert.Equal(4, steps);
        for (var step = 0; step < steps; step++)
        {
            var folder = _folder.File($"{step}");
            Directory.CreateDirectory(folder);
            Save(folder, DiskStateFiles.Instance, 1);
            Save(folder, DiskStateFiles.Instance, 2);
            var faulty = new FaultFiles { Before = step, Stops = stops, Written = written };
            Assert.ThrowsAny<Exception>(() => Save(folder, faulty, 3));

            var loaded = new StateStore(folder).Load(Player);
            Assert.Equal(LoadKind.Current, loaded.Kind);
            // Only after the last rename is the new save in place.
            Assert.Equal(step < 3 ? 2 : 3, loaded.State.Revision);

            // The next save works as if nothing had happened, and the store stays consistent.
            Save(folder, DiskStateFiles.Instance, 4);
            Assert.Equal(4, new StateStore(folder).Load(Player).State.Revision);
        }

        void SaveOne(IStateFiles files, long revision) => Save(_folder.File("clean"), files, revision);
    }

    [Fact]
    public void Stopping_while_repairing_can_be_repeated()
    {
        for (var step = 0; step < 4; step++)
        {
            var folder = _folder.File($"{step}");
            Directory.CreateDirectory(folder);
            Save(folder, DiskStateFiles.Instance, 1);
            Save(folder, DiskStateFiles.Instance, 2);
            File.WriteAllText(Path.Combine(folder, "state.json"), "{");
            Assert.ThrowsAny<Exception>(() => new StateStore(folder, new FaultFiles { Before = step, Stops = true, Written = 0.5 }).Load(Player));
            Assert.Equal(1, new StateStore(folder).Load(Player).State.Revision);
        }
    }

    [Fact]
    public void A_damaged_save_is_replaced_by_its_backup_and_kept_as_evidence()
    {
        for (var i = 0; i < StateStore.MaxRecoveryFiles + 3; i++)
        {
            Save(_folder.Path, DiskStateFiles.Instance, 10);
            Save(_folder.Path, DiskStateFiles.Instance, 11);
            File.WriteAllText(Primary, $"damaged {i}");
            var loaded = new StateStore(_folder.Path).Load(Player);
            Assert.Equal(LoadKind.Recovered, loaded.Kind);
            Assert.Equal(10, loaded.State.Revision);
            Assert.Equal(LoadKind.Current, new StateStore(_folder.Path).Load(Player).Kind);
        }

        var kept = Directory.GetFiles(_folder.File("recovery"));
        Assert.Equal(StateStore.MaxRecoveryFiles, kept.Length);
        Assert.Contains(kept, f => File.ReadAllText(f) == "damaged 7");
    }

    [Fact]
    public void Damaged_saves_without_a_backup_are_reported_and_never_replaced()
    {
        File.WriteAllText(Primary, "x");
        var error = Assert.Throws<StateLoadException>(() => new StateStore(_folder.Path).Load(Player));
        Assert.Equal(LoadProblem.Damaged, error.Problem);
        File.WriteAllText(Backup, "y");
        Assert.Throws<StateLoadException>(() => new StateStore(_folder.Path).Load(Player));
        Assert.Equal(("x", "y"), (File.ReadAllText(Primary), File.ReadAllText(Backup)));
        Assert.Null(new StateStore(_folder.Path).Peek(Player));
    }

    [Fact]
    public void Evidence_of_an_earlier_save_is_never_shown_as_a_new_player()
    {
        Directory.CreateDirectory(_folder.File("recovery"));
        File.WriteAllText(_folder.File("recovery/000001.json"), "x");
        Assert.Throws<StateLoadException>(() => new StateStore(_folder.Path).Load(Player));
    }

    [Theory]
    [InlineData("state.json")]
    [InlineData("state.json.bak")]
    [InlineData("state.json.tmp")]
    public void A_newer_version_is_kept_untouched(string name)
    {
        if (name != "state.json.tmp")
        {
            Save(_folder.Path, DiskStateFiles.Instance, 1);
            Save(_folder.Path, DiskStateFiles.Instance, 2);
        }

        var newer = """{"schemaVersion":2,"something":["new"]}""";
        File.WriteAllText(_folder.File(name), newer);
        var before = Directory.GetFiles(_folder.Path).ToDictionary(f => f, File.ReadAllText);
        var error = Assert.Throws<StateLoadException>(() => new StateStore(_folder.Path).Load(Player));
        Assert.Equal(LoadProblem.NewerVersion, error.Problem);
        Assert.Equal(before, Directory.GetFiles(_folder.Path).ToDictionary(f => f, File.ReadAllText));
    }

    [Fact]
    public void Another_players_save_is_not_opened()
    {
        Save(_folder.Path, DiskStateFiles.Instance, 1);
        Assert.Throws<StateLoadException>(() => new StateStore(_folder.Path).Load(Guid.NewGuid()));
        Assert.Equal(1, new StateStore(_folder.Path).Load(Player).State.Revision);
    }

    [Fact]
    public void The_higher_revision_wins_and_a_leftover_temporary_file_is_ignored()
    {
        File.WriteAllBytes(Primary, StateJson.Write(new PlayerState { ProfileId = Player, Revision = 4 }));
        File.WriteAllBytes(Backup, StateJson.Write(new PlayerState { ProfileId = Player, Revision = 5 }));
        Assert.Equal(5, new StateStore(_folder.Path).Load(Player).State.Revision);
        File.WriteAllBytes(Temp, StateJson.Write(new PlayerState { ProfileId = Player, Revision = 9 }));
        Assert.Equal(5, new StateStore(_folder.Path).Load(Player).State.Revision);
        Assert.False(File.Exists(Temp));
    }

    [Fact]
    public void Oversized_files_are_refused_without_reading_them()
    {
        using (var stream = File.Create(Primary))
        {
            stream.SetLength(StrictJson.MaxBytes + 1);
        }

        Assert.Throws<StateLoadException>(() => new StateStore(_folder.Path).Load(Player));
    }

    [Fact]
    public async Task An_unfinished_first_save_is_a_choice()
    {
        var bytes = TestFiles.Fixture("player-active-undo.json");
        foreach (var use in (bool[])[true, false])
        {
            File.WriteAllBytes(Temp, bytes);
            File.Delete(Primary);
            File.Delete(Backup);
            using var game = await PlayerGame.OpenAsync(new StateStore(_folder.Path), Player);
            Assert.True(game.NeedsChoice);
            Assert.Equal(CommitResult.Busy, await game.UndoAsync(SortMode.Color));
            Assert.Equal(bytes, File.ReadAllBytes(Temp));
            Assert.Equal(CommitResult.Done, await game.ChooseAsync(use));
            Assert.False(game.NeedsChoice);
            Assert.Equal(use, new StateStore(_folder.Path).Load(Player).State.SessionOf(SortMode.Color) is not null);
        }
    }

    [Fact]
    public async Task Every_action_is_on_the_disk_when_it_is_done()
    {
        using var game = await PlayerGame.OpenAsync(new StateStore(_folder.Path), Player);
        Assert.Equal(CommitResult.Done, await game.StartGeneratedAsync(SortMode.Mixed, Difficulty.Easy, TestContext.Current.CancellationToken));
        var puzzle = game.State.SessionOf(SortMode.Mixed)!.Puzzle;
        CheckDisk();
        Assert.Equal(CommitResult.Done, await game.PlayAsync(SortMode.Mixed, puzzle.Solution[0]));
        CheckDisk();
        Assert.Equal(CommitResult.NotAllowed, await game.PlayAsync(SortMode.Mixed, puzzle.Solution[0] with { Index = 9 }));
        Assert.Equal(CommitResult.Done, await game.UndoAsync(SortMode.Mixed));
        CheckDisk();
        Assert.Equal(CommitResult.NotAllowed, await game.UndoAsync(SortMode.Mixed));
        Assert.Equal(CommitResult.Done, await game.RedoAsync(SortMode.Mixed));
        CheckDisk();
        Assert.Equal(puzzle.Solution[1], (await game.HintAsync(SortMode.Mixed)).Move);
        Assert.Equal(1, game.State.SessionOf(SortMode.Mixed)!.HintsUsed);
        CheckDisk();
        var attempt = game.State.SessionOf(SortMode.Mixed)!.AttemptId;
        Assert.Equal(CommitResult.Done, await game.RestartAsync(SortMode.Mixed));
        Assert.NotEqual(attempt, game.State.SessionOf(SortMode.Mixed)!.AttemptId);
        Assert.Equal(0, game.State.SessionOf(SortMode.Mixed)!.HintsUsed);
        CheckDisk();
        foreach (var move in puzzle.Solution)
        {
            Assert.Equal(CommitResult.Done, await game.PlayAsync(SortMode.Mixed, move));
        }

        Assert.Equal(1, game.State.GeneratedCompleted[(int)SortMode.Mixed]);
        CheckDisk();
        Assert.Equal(CommitResult.Done, await game.SetAsync(s => s.WithLittleHands(true)));
        CheckDisk();
        var revision = game.State.Revision;
        Assert.Equal(CommitResult.Done, await game.SetAsync(s => s));
        Assert.Equal(revision, game.State.Revision);

        void CheckDisk() => Assert.Equal(StateJson.Write(game.State), File.ReadAllBytes(Primary));
    }

    [Fact]
    public async Task A_second_action_waits_for_the_first_save_and_never_overtakes_it()
    {
        using var gate = new ManualResetEventSlim(true);
        var files = new FaultFiles { Writing = () => gate.Wait(TimeSpan.FromSeconds(30)) };
        using var game = await PlayerGame.OpenAsync(new StateStore(_folder.Path, files), Player);
        var puzzle = TestFiles.Golden(SortMode.Shape, Difficulty.Easy);
        await game.StartAsync(puzzle);
        gate.Reset();
        var first = game.PlayAsync(SortMode.Shape, puzzle.Solution[0]);
        Assert.True(game.IsSaving);
        Assert.Equal(1, game.Shown.SessionOf(SortMode.Shape)!.MoveCount);
        Assert.Equal(0, game.State.SessionOf(SortMode.Shape)!.MoveCount);
        Assert.Equal(CommitResult.Busy, await game.PlayAsync(SortMode.Shape, puzzle.Solution[0]));
        Assert.Equal(CommitResult.Busy, (await game.HintAsync(SortMode.Shape)).Result);
        gate.Set();
        Assert.Equal(CommitResult.Done, await first);
        Assert.Equal(1, game.State.SessionOf(SortMode.Shape)!.MoveCount);
    }

    [Fact]
    public async Task A_full_disk_never_completes_a_puzzle_until_the_retry_works()
    {
        var files = new FaultFiles();
        using var game = await PlayerGame.OpenAsync(new StateStore(_folder.Path, files), Player);
        var puzzle = ContentLibrary.Load(ContentTests.Source).PuzzlesOf(SortMode.Color, Difficulty.Beginner)[0];
        await game.StartAsync(puzzle);
        foreach (var move in puzzle.Solution.SkipLast(1))
        {
            await game.PlayAsync(SortMode.Color, move);
        }

        files.Before = files.Changes;
        Assert.Equal(CommitResult.SaveFailed, await game.PlayAsync(SortMode.Color, puzzle.Solution[^1]));
        Assert.True(game.SaveFailed);
        Assert.Empty(game.State.Receipts);
        Assert.True(game.Shown.SessionOf(SortMode.Color)!.IsSolved);
        Assert.Equal(CommitResult.Busy, await game.UndoAsync(SortMode.Color));
        Assert.Equal(CommitResult.SaveFailed, await game.RetryAsync());
        await Assert.ThrowsAsync<IOException>(game.FlushAsync);
        Assert.Empty(new StateStore(_folder.Path).Load(Player).State.Receipts);

        files.Before = null;
        Assert.Equal(CommitResult.Done, await game.RetryAsync());
        Assert.False(game.SaveFailed);
        var saved = new StateStore(_folder.Path).Load(Player).State;
        Assert.Single(saved.Receipts);
        Assert.Equal([PlayerState.FirstSort], saved.EarnedFrames);
    }

    [Fact]
    public async Task Closing_drops_late_results_and_keeps_a_failed_save_for_the_retry()
    {
        var files = new FaultFiles();
        using var game = await PlayerGame.OpenAsync(new StateStore(_folder.Path, files), Player);
        await game.StartAsync(TestFiles.Golden(SortMode.Liquid, Difficulty.Expert));
        files.Before = files.Changes;
        await game.PlayAsync(SortMode.Liquid, game.State.SessionOf(SortMode.Liquid)!.Puzzle.Solution[0]);
        await Assert.ThrowsAsync<IOException>(game.CloseAsync);
        Assert.True(game.IsClosed);
        files.Before = null;
        await game.CloseAsync();
        Assert.Equal(1, new StateStore(_folder.Path).Load(Player).State.SessionOf(SortMode.Liquid)!.MoveCount);
        Assert.Equal(CommitResult.Busy, await game.UndoAsync(SortMode.Liquid));
        Assert.Equal(CommitResult.Busy, await game.StartGeneratedAsync(SortMode.Color, Difficulty.Easy, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Closing_during_generation_and_hints_changes_nothing()
    {
        using var game = await PlayerGame.OpenAsync(new StateStore(_folder.Path), Player);
        await game.StartAsync(TestFiles.Golden(SortMode.Mixed, Difficulty.Expert));
        var before = File.ReadAllBytes(Primary);
        var generate = game.StartGeneratedAsync(SortMode.Liquid, Difficulty.Expert, TestContext.Current.CancellationToken);
        var hint = game.HintAsync(SortMode.Mixed);
        await game.CloseAsync();
        Assert.Equal(CommitResult.Busy, await generate);
        Assert.Equal(CommitResult.Busy, (await hint).Result);
        Assert.Equal(before, File.ReadAllBytes(Primary));
    }

    [Fact]
    public async Task States_for_the_reference_validator_are_written_when_asked()
    {
        // eng/check.sh lets the Python reference verify saves made by this code.
        if (Environment.GetEnvironmentVariable("GOOD_SORT_STATE_OUTPUT") is not { Length: > 0 } output)
        {
            Assert.Skip("Only for the cross-language check.");
            return;
        }

        Directory.CreateDirectory(output);
        var state = new PlayerState { ProfileId = Player };
        var number = 0;
        foreach (var puzzle in ContentLibrary.Load(ContentTests.Source).Puzzles)
        {
            state = StateTests.Solve(state.Start(puzzle, Guid.NewGuid()), puzzle);
            if (number++ % 7 == 0)
            {
                await WriteAsync();
            }
        }

        foreach (var mode in Names.Modes)
        {
            var (puzzle, next) = Generator.Next(mode, Difficulty.Expert, 77);
            state = state.StartGenerated(puzzle, next, Guid.NewGuid());
            var random = new Random(3);
            for (var i = 0; i < 130; i++)
            {
                var session = state.SessionOf(mode)!;
                var moves = session.Rules.LegalMoves(session.Board).ToList();
                if (moves.Count == 0 || session.IsSolved)
                {
                    break;
                }

                var (from, to, index) = moves[random.Next(moves.Count)];
                state = state.Play(mode, session.Rules.CreateMove(session.Board, from, to, index)!, DateTimeOffset.UtcNow)!;
            }

            state = state.Undo(mode) ?? state;
            state = state.CountHint(mode) ?? state;
            await WriteAsync();
        }

        Task WriteAsync() => File.WriteAllBytesAsync(Path.Combine(output, $"state-{number++:D3}.json"), StateJson.Write(state));
    }

    private static void Save(string folder, IStateFiles files, long revision) =>
        new StateStore(folder, files).Save(new PlayerState { ProfileId = Player, Revision = revision });
}
