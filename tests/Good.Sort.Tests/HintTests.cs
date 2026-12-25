using Good.Sort.Core;

namespace Good.Sort.Tests;

public class HintTests
{
    // Only the number of steps limits these, so that a slow machine gives the same result.
    private static readonly SolverLimits Patient = new(40_000, 64 * 1024 * 1024, TimeSpan.FromMinutes(5));

    [Theory]
    [MemberData(nameof(TestFiles.AllCombinations), MemberType = typeof(TestFiles))]
    public void On_the_proof_the_hint_is_the_next_step(SortMode mode, Difficulty difficulty)
    {
        var rules = new Rules(TestFiles.Golden(mode, difficulty));
        var board = rules.Start;
        foreach (var move in rules.Puzzle.Solution)
        {
            Assert.Equal(move, HintSolver.FindHint(rules, board));
            board = rules.Apply(board, move);
        }

        Assert.Null(HintSolver.FindHint(rules, board));
    }

    [Theory]
    [MemberData(nameof(TestFiles.AllCombinations), MemberType = typeof(TestFiles))]
    public void Off_the_proof_every_hint_belongs_to_a_complete_solution(SortMode mode, Difficulty difficulty)
    {
        var rules = new Rules(TestFiles.Golden(mode, difficulty));
        var found = 0;
        for (var game = 0; game < 6; game++)
        {
            var random = new Random(game);
            var board = rules.Start;
            for (var step = 0; step < 3 + game; step++)
            {
                var moves = rules.LegalMoves(board).ToList();
                if (moves.Count == 0)
                {
                    break;
                }

                var (from, to, index) = moves[random.Next(moves.Count)];
                var next = rules.Apply(board, rules.CreateMove(board, from, to, index)!);
                if (rules.IsSolved(next))
                {
                    break;
                }

                board = next;
            }

            if (HintSolver.FindSolution(rules, board, Patient, TestContext.Current.CancellationToken) is not { } solution)
            {
                continue;
            }

            found++;
            foreach (var move in solution)
            {
                Assert.False(rules.IsSolved(board));
                board = rules.Apply(board, move);
            }

            Assert.True(rules.IsSolved(board));
        }

        // Random moves can lead into real dead ends, mostly with a single empty stack, but not always.
        Assert.True(found >= 2, $"Only {found} of 6 positions got a hint.");
    }

    [Fact]
    public void Limits_and_cancelling_give_no_hint_instead_of_a_guess()
    {
        var rules = new Rules(TestFiles.Golden(SortMode.Mixed, Difficulty.Expert));
        var board = rules.Start;
        var proof = rules.Puzzle.Solution[0];
        var (from, to, index) = rules.LegalMoves(board).First(m => rules.CreateMove(board, m.From, m.To, m.Index) != proof);
        board = rules.Apply(board, rules.CreateMove(board, from, to, index)!);
        Assert.Null(HintSolver.FindHint(rules, board, Patient with { Expansions = 0 }));
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => HintSolver.FindHint(rules, board, Patient, source.Token));
    }
}
