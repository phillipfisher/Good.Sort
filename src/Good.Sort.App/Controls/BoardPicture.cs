using Good.Sort.App.Infrastructure;
using Good.Sort.App.Services;
using Good.Sort.Core;
using Good.Sort.Rendering;
using SkiaSharp;

namespace Good.Sort.App.Controls;

/// <summary>A small picture of a board, or a demonstration that plays a few moves again and again.</summary>
public sealed class BoardPicture : SceneCanvas
{
    private readonly BoardScene _scene;
    private Puzzle? _puzzle;
    private IReadOnlyList<Move> _moves = [];
    private int _step;

    public BoardPicture()
        : this(compact: true)
    {
    }

    private BoardPicture(bool compact)
    {
        _scene = new BoardScene(SortGame.Current.Art) { Compact = compact };
        InputTransparent = true;
    }

    /// <summary>Shows how a mode is played with the first two moves of a tiny board. Nothing of it is saved or counted.</summary>
    public static BoardPicture CreateDemo(SortMode mode)
    {
        var picture = new BoardPicture(compact: false) { _puzzle = Generator.Generate(mode, Difficulty.Beginner, 1) };
        var rules = new Rules(picture._puzzle);
        // The stored solution is valid but may take detours.
        picture._moves = HintSolver.FindSolution(rules, rules.Start) ?? picture._puzzle.Solution;
        picture._scene.Show(rules, rules.Start);
        var timer = picture.Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1.1);
        timer.Tick += (_, _) => picture.Advance();
        picture.Loaded += (_, _) => timer.Start();
        picture.Unloaded += (_, _) => timer.Stop();
        return picture;
    }

    public void Show(Puzzle puzzle, Board? board = null)
    {
        var rules = new Rules(puzzle);
        _scene.Show(rules, board ?? rules.Start);
        InvalidateSurface();
    }

    protected override bool Draw(SKCanvas canvas, float width, float height)
    {
        _scene.Dark = Theme.IsDark;
        _scene.ReduceMotion = SortGame.Current.ReduceMotion;
        _scene.Words = BoardView.Words;
        return _scene.Render(canvas, width, height, Now);
    }

    /// <summary>Pick up, put down, twice, then a pause and from the beginning.</summary>
    private void Advance()
    {
        var rules = _scene.Rules!;
        var moves = _moves;
        var step = _step++ % 6;
        if (step / 2 >= moves.Count && step < 4)
        {
            return;
        }

        if (step is 0 or 2)
        {
            _scene.Choose(new BoardSpot(rules.IndexOf(moves[step / 2].From), moves[step / 2].Index));
        }
        else if (step is 1 or 3)
        {
            _scene.Show(rules, rules.Apply(_scene.Board!, moves[step / 2]), moves[step / 2], now: Now);
        }
        else if (step == 5)
        {
            _scene.Show(rules, rules.Start);
        }

        InvalidateSurface();
    }
}
