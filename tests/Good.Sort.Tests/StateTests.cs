using Good.Sort.Core;
using Good.Sort.Storage;

namespace Good.Sort.Tests;

public class StateTests
{
    internal static readonly Guid Player = Guid.Parse("00000000-0000-4000-8000-000000000001");
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 1, 2, 3, 456, TimeSpan.Zero);

    [Theory]
    [InlineData("player-empty.json")]
    [InlineData("player-active-undo.json")]
    [InlineData("player-solved.json")]
    public void Fixtures_load_and_are_written_byte_for_byte(string name)
    {
        var bytes = TestFiles.Fixture(name);
        Assert.Equal(bytes, StateJson.Write(StateJson.Parse(bytes, Player)));
    }

    [Theory]
    [InlineData("invalid-history.json")]
    [InlineData("invalid-missing-receipt.json")]
    [InlineData("invalid-unearned-frame.json")]
    public void Invalid_fixtures_are_refused(string name) => Assert.Throws<InvalidDataFormatException>(() => StateJson.Parse(TestFiles.Fixture(name)));

    [Fact]
    public void A_new_player_equals_the_empty_fixture() => Assert.Equal(TestFiles.Fixture("player-empty.json"), StateJson.Write(new PlayerState { ProfileId = Player }));

    [Fact]
    public void Another_player_is_refused() => Assert.Throws<InvalidDataFormatException>(() => StateJson.Parse(TestFiles.Fixture("player-empty.json"), Guid.NewGuid()));

    [Theory]
    [MemberData(nameof(TestFiles.AllCombinations), MemberType = typeof(TestFiles))]
    public void Undo_and_redo_restore_every_position(SortMode mode, Difficulty difficulty)
    {
        var session = GameSession.Start(TestFiles.Golden(mode, difficulty), Guid.NewGuid());
        var boards = new List<Board> { session.Board };
        foreach (var move in session.Puzzle.Solution.SkipLast(1))
        {
            session = session.Play(move)!;
            boards.Add(session.Board);
        }

        for (var i = boards.Count - 2; i >= 0; i--)
        {
            session = session.Undo()!;
            Assert.Equal(boards[i], session.Board);
            Assert.Equal(i, session.MoveCount);
        }

        Assert.Null(session.Undo());
        for (var i = 1; i < boards.Count; i++)
        {
            session = session.Redo()!;
            Assert.Equal(boards[i], session.Board);
        }

        Assert.Null(session.Redo());
        session = session.Play(session.Puzzle.Solution[^1])!;
        Assert.True(session.IsSolved);
        Assert.Null(session.Undo());
        Assert.Null(session.Play(session.Puzzle.Solution[0]));
        Assert.Null(session.CountHint());
    }

    [Fact]
    public void An_invalid_move_keeps_redo_and_a_new_move_drops_it()
    {
        var session = GameSession.Start(TestFiles.Golden(SortMode.Shelf, Difficulty.Easy), Guid.NewGuid());
        session = session.Play(session.Puzzle.Solution[0])!.Undo()!;
        Assert.Null(session.Play(new Move("bin-1", "bin-1", 0, 1)));
        Assert.True(session.CanRedo);
        var other = session.Rules.LegalMoves(session.Board).Select(m => session.Rules.CreateMove(session.Board, m.From, m.To, m.Index)!).First(m => m != session.Puzzle.Solution[0]);
        session = session.Play(other)!;
        Assert.False(session.CanRedo);
        Assert.Single(session.History);
    }

    [Fact]
    public void Long_games_keep_exactly_the_last_hundred_moves()
    {
        var state = new PlayerState { ProfileId = Player }.Start(TestFiles.Golden(SortMode.Shelf, Difficulty.Expert), Guid.NewGuid());
        var random = new Random(5);
        var boards = new List<Board> { state.SessionOf(SortMode.Shelf)!.Board };
        while (boards.Count <= 137)
        {
            var session = state.SessionOf(SortMode.Shelf)!;
            var moves = session.Rules.LegalMoves(session.Board).ToList();
            var (from, to, index) = moves[random.Next(moves.Count)];
            state = state.Play(SortMode.Shelf, session.Rules.CreateMove(session.Board, from, to, index)!, Now)!;
            boards.Add(state.SessionOf(SortMode.Shelf)!.Board);
        }

        state = StateJson.Parse(StateJson.Write(state), Player);
        var end = state.SessionOf(SortMode.Shelf)!;
        Assert.Equal((37, 100, 100, 137), (end.BaseMoves, end.Cursor, end.History.Count, end.MoveCount));
        for (var i = 136; i >= 37; i--)
        {
            end = end.Undo()!;
            Assert.Equal(boards[i], end.Board);
        }

        Assert.False(end.CanUndo);
        Assert.Equal(37, end.MoveCount);
    }

    [Fact]
    public void Starter_puzzles_earn_one_receipt_and_generated_ones_count_attempts()
    {
        var library = TestContentLibrary();
        var state = new PlayerState { ProfileId = Player };
        var first = library.First(p => p.Mode == SortMode.Shelf);
        state = Solve(state.Start(first, Guid.NewGuid()), first, detour: true);
        Assert.Equal(first.Solution.Count + 2, state.ReceiptOf(first.Id)!.BestMoves);
        Assert.Equal(new DateTimeOffset(2026, 12, 24, 1, 2, 3, TimeSpan.Zero), state.ReceiptOf(first.Id)!.CompletedUtc);
        Assert.Equal([PlayerState.FirstSort], state.EarnedFrames);
        Assert.Equal(PlayerState.FirstSort, state.NextAnnouncement);
        Assert.Null(state.EquippedFrame);

        state = Solve(state.Start(first, Guid.NewGuid()), first);
        Assert.Single(state.Receipts);
        Assert.Equal(first.Solution.Count, state.ReceiptOf(first.Id)!.BestMoves);

        var generated = Generator.Next(SortMode.Liquid, Difficulty.Easy, state.NextSeed(SortMode.Liquid, Difficulty.Easy));
        state = Solve(state.StartGenerated(generated.Puzzle, generated.NextSeed, Guid.NewGuid()), generated.Puzzle);
        state = Solve(state.Restart(SortMode.Liquid, Guid.NewGuid())!, generated.Puzzle);
        Assert.Equal(2, state.GeneratedCompleted[(int)SortMode.Liquid]);
        Assert.Equal(2u, state.NextSeed(SortMode.Liquid, Difficulty.Easy));
        Assert.Equal(1u, state.NextSeed(SortMode.Liquid, Difficulty.Hard));
        Assert.Single(state.Receipts);
        Assert.Single(state.EarnedFrames);
        StateJson.Parse(StateJson.Write(state), Player);
    }

    [Fact]
    public void Frames_come_after_one_puzzle_three_modes_and_ten_puzzles()
    {
        var state = new PlayerState { ProfileId = Player };
        var earned = new List<int>();
        foreach (var puzzle in TestContentLibrary().OrderBy(p => p.Difficulty).ThenBy(p => p.Label[^1]))
        {
            state = Solve(state.Start(puzzle, Guid.NewGuid()), puzzle);
            earned.Add(state.EarnedFrames.Length);
            state.Verify(Player);
        }

        Assert.Equal([1, 1, 2, 2, 2, 2, 2, 2, 2, 3], earned.Take(10));
        Assert.Equal(50, state.Receipts.Length);
        state = state.Announce(PlayerState.FirstSort).Announce(PlayerState.FirstSort);
        Assert.Equal([PlayerState.FirstSort], state.AnnouncedFrames);
        Assert.Equal(PlayerState.CuriousSorter, state.NextAnnouncement);
        state = state.Equip(PlayerState.TidyTrails).Equip(null);
        Assert.Null(state.EquippedFrame);
        Assert.Throws<InvalidOperationException>(() => new PlayerState { ProfileId = Player }.Equip(PlayerState.FirstSort));
    }

    [Fact]
    public void Sessions_of_other_modes_stay()
    {
        var color = TestFiles.Golden(SortMode.Color, Difficulty.Easy);
        var shelf = TestFiles.Golden(SortMode.Shelf, Difficulty.Easy);
        var state = new PlayerState { ProfileId = Player }.Start(color, Guid.NewGuid()).Play(SortMode.Color, color.Solution[0], Now)!.Start(shelf, Guid.NewGuid());
        Assert.Equal(1, state.SessionOf(SortMode.Color)!.MoveCount);
        Assert.Equal(SortMode.Shelf, state.ToContinue!.Puzzle.Mode);
        state = Solve(state, shelf);
        Assert.Null(state.ToContinue);
    }

    [Fact]
    public void Little_hands_turns_dragging_off_once()
    {
        var on = PlayerSettings.Default.WithLittleHands(true);
        Assert.False(on.DragEnabled);
        var again = (on with { DragEnabled = true }).WithLittleHands(true);
        Assert.True(again.DragEnabled);
        Assert.False(on.WithLittleHands(false).DragEnabled);
    }

    internal static List<Puzzle> TestContentLibrary() => [.. ContentLibrary.Load(ContentTests.Source).Puzzles];

    internal static PlayerState Solve(PlayerState state, Puzzle puzzle, bool detour = false)
    {
        if (detour)
        {
            // One move there and one back costs two moves.
            var session = state.SessionOf(puzzle.Mode)!;
            foreach (var (from, to, index) in session.Rules.LegalMoves(session.Board))
            {
                var there = session.Play(session.Rules.CreateMove(session.Board, from, to, index)!)!;
                if (there.Rules.CreateMove(there.Board, to, from, there.Board.Length(to) - 1) is { } back && there.Play(back)!.Board.Equals(session.Board))
                {
                    state = state.Play(puzzle.Mode, there.History[^1], Now)!.Play(puzzle.Mode, back, Now)!;
                    break;
                }
            }
        }

        foreach (var move in puzzle.Solution)
        {
            state = state.Play(puzzle.Mode, move, Now)!;
        }

        Assert.True(state.SessionOf(puzzle.Mode)!.IsSolved);
        return state;
    }
}
