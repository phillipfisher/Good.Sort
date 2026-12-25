using Good.Sort.Core;
using SkiaSharp;

namespace Good.Sort.Rendering;

public enum TapKind
{
    /// <summary>Nothing happened.</summary>
    None,
    Selected,
    Canceled,

    /// <summary>A legal move was chosen. The caller plays it.</summary>
    Move,

    /// <summary>The selection stays; the problem says why.</summary>
    Refused,

    /// <summary>An empty place was chosen before any item.</summary>
    NothingHere,
}

public sealed record TapResult(TapKind Kind, Move? Move = null, MoveProblem Problem = MoveProblem.None, int Target = -1);

/// <summary>What a screen reader and the keyboard can reach: an item or a container with its place on the screen.</summary>
public sealed record BoardNode(BoardSpot Spot, SKRect Bounds, bool IsVisible);

/// <summary>
/// Draws one board and holds what is only visual: selection, drag, scroll position, focus and short movements. The board
/// itself is always the model's; a movement never delays or changes it.
/// </summary>
public sealed class BoardScene(BoardArt art)
{
    private const double MoveSeconds = 0.2;
    private const double ShakeSeconds = 0.3;
    private readonly Dictionary<BoardSpot, SKPoint> _flights = [];
    private double _flightStart = -10;
    private (int Container, double Start) _shake = (-1, -10);
    private SKSize _size;
    private bool _finger;

    /// <summary>Room around the board for rings and marks that reach over its edge.</summary>
    public float Inset => Compact ? 2 : 10;

    public Rules? Rules { get; private set; }

    public Board? Board { get; private set; }

    public BoardLayout? Layout { get; private set; }

    public bool Dark { get; set; }

    public bool ReduceMotion { get; set; }

    /// <summary>Little Hands: larger pieces and clearer marks. The rules are the same.</summary>
    public bool Large { get; set; }

    /// <summary>A small picture of a board without any controls.</summary>
    public bool Compact { get; init; }

    public BoardWords Words { get; set; } = BoardWords.English;

    public BoardSpot? Selection { get; private set; }

    public Move? Hint { get; set; }

    /// <summary>The place that has the keyboard focus.</summary>
    public BoardSpot? Focus { get; set; }

    public SKPoint? Drag { get; private set; }

    public float Scroll { get; private set; }

    /// <summary>Shows a board. With the move that led to it, the items move there; otherwise they are simply there.</summary>
    public void Show(Rules rules, Board board, Move? move = null, bool backwards = false, double now = 0)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(board);
        if (!ReferenceEquals(rules, Rules))
        {
            Rules = rules;
            Layout = null;
            Scroll = 0;
            Focus = null;
            move = null;
        }

        Board = board;
        Selection = null;
        Drag = null;
        Hint = null;
        _flights.Clear();
        if (move is not null && !ReduceMotion && Layout is not null)
        {
            Prepare(move, backwards);
            _flightStart = now;
        }

        ScrollBy(0);
    }

    public TapResult Tap(SKPoint point) => Hit(point) is { } spot ? Choose(spot) : Cancel() ? new TapResult(TapKind.Canceled) : new TapResult(TapKind.None);

    /// <summary>One tap, click or key press on an item or container.</summary>
    public TapResult Choose(BoardSpot spot)
    {
        if (Rules is not { } rules || Board is not { } board)
        {
            return new TapResult(TapKind.None);
        }

        Hint = null;
        if (Selection is not { } selected)
        {
            if (!rules.CanSelect(board, spot.Container, spot.Index))
            {
                return new TapResult(TapKind.NothingHere, Target: spot.Container);
            }

            Selection = spot;
            return new TapResult(TapKind.Selected);
        }

        if (selected.Container == spot.Container)
        {
            // Another item of the same shelf or tray becomes the selection; the same one is put down.
            if (rules.AnyItemMoves && spot.Index >= 0 && spot.Index != selected.Index)
            {
                Selection = spot;
                return new TapResult(TapKind.Selected);
            }

            Selection = null;
            return new TapResult(TapKind.Canceled);
        }

        return TryMove(selected, spot.Container);
    }

    /// <summary>Picks up the item under the finger for dragging.</summary>
    public bool BeginDrag(SKPoint point)
    {
        if (Rules is { } rules && Board is { } board && Hit(point) is { } spot && rules.CanSelect(board, spot.Container, spot.Index))
        {
            Hint = null;
            Selection = spot;
            Drag = point;
            return true;
        }

        return false;
    }

    public void MoveDrag(SKPoint point)
    {
        if (Drag is not null)
        {
            Drag = point;
        }
    }

    /// <summary>Drops the dragged item. Anywhere but on another container it simply returns.</summary>
    public TapResult EndDrag(SKPoint point)
    {
        if (Drag is null || Selection is not { } selected)
        {
            return new TapResult(TapKind.None);
        }

        Drag = null;
        if (Hit(point) is not { } spot || spot.Container == selected.Container)
        {
            Selection = null;
            return new TapResult(TapKind.Canceled);
        }

        var result = TryMove(selected, spot.Container);
        Selection = null;
        return result;
    }

    /// <summary>Puts everything down. True when something was selected.</summary>
    public bool Cancel()
    {
        var any = Selection is not null || Drag is not null;
        Selection = null;
        Drag = null;
        return any;
    }

    public void Shake(int container, double now) => _shake = (container, now);

    public bool CanScroll => Layout is { MaxScroll: > 0 };

    public void ScrollBy(float delta) => Scroll = Layout is { } layout ? Math.Clamp(Scroll + delta, 0, layout.MaxScroll) : 0;

    /// <summary>Scrolls just far enough to show a place that got the focus or belongs to a hint.</summary>
    public void Reveal(BoardSpot spot)
    {
        if (Layout is not { } layout || !layout.Containers[spot.Container].Scrolls)
        {
            return;
        }

        var bounds = BoundsOf(layout, spot);
        var top = bounds.Top - layout.Viewport.Top;
        var bottom = bounds.Bottom - layout.Viewport.Top;
        ScrollBy(top < Scroll ? top - Scroll : bottom > Scroll + layout.Viewport.Height ? bottom - Scroll - layout.Viewport.Height : 0);
    }

    public BoardSpot? Hit(SKPoint point) => Layout is { } layout && Rules is { } rules && Board is { } board ? layout.HitTest(board, new SKPoint(point.X - Inset, point.Y - Inset), Scroll, rules.AnyItemMoves, Large ? 12 : 6) : null;

    public bool IsLegalTarget(int container) => Rules is { } rules && Board is { } board && Selection is { } s && rules.Check(board, s.Container, container, s.Index, out _) == MoveProblem.None;

    /// <summary>Updates the positions for a new size. A gesture or selection in progress does not survive that.</summary>
    public bool Resize(float width, float height)
    {
        if (Rules is null || (Layout is not null && _size.Width == width && _size.Height == height && _finger == Large))
        {
            return false;
        }

        if (Layout is not null)
        {
            Cancel();
        }

        _size = new SKSize(width, height);
        _finger = Large;
        Layout = BoardLayout.Create(Rules.Puzzle, Math.Max(1, width - (2 * Inset)), Math.Max(1, height - (2 * Inset)), new BoardLayoutOptions(Large, Compact));
        _flights.Clear();
        ScrollBy(0);
        return true;
    }

    /// <summary>Everything that can be chosen, in reading order.</summary>
    public IReadOnlyList<BoardNode> Nodes()
    {
        if (Layout is not { } layout || Rules is not { } rules || Board is not { } board)
        {
            return [];
        }

        var nodes = new List<BoardNode>();
        for (var i = 0; i < board.Count; i++)
        {
            // A shelf is a place to put things down and holds things to pick up, so both can be reached.
            if (rules.Mode != SortMode.Shape || rules.Puzzle.Containers[i].Role == ContainerRole.Target)
            {
                Add(new BoardSpot(i, rules.AnyItemMoves ? -1 : board.Length(i) - 1), layout.Containers[i].Bounds);
            }

            if (rules.AnyItemMoves && rules.CanSelect(board, i, 0))
            {
                for (var s = 0; s < board.Length(i); s++)
                {
                    Add(new BoardSpot(i, s), layout.Containers[i].Slots[s]);
                }
            }
        }

        return nodes;

        void Add(BoardSpot spot, SKRect bounds)
        {
            var visible = true;
            if (layout.Containers[spot.Container].Scrolls)
            {
                bounds.Offset(0, -Scroll);
                visible = bounds.Bottom > layout.Viewport.Top + 8 && bounds.Top < layout.Viewport.Bottom - 8;
            }

            bounds.Offset(Inset, Inset);
            nodes.Add(new BoardNode(spot, bounds, visible));
        }
    }

    /// <summary>Draws the board. True while something still moves.</summary>
    public bool Render(SKCanvas canvas, float width, float height, double now)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        Resize(width, height);
        if (Layout is not { } layout || Rules is not { } rules || Board is not { } board)
        {
            return false;
        }

        if (Drag is { } finger && layout.MaxScroll > 0)
        {
            // Holding an item near an edge scrolls, so that every container can be reached while dragging.
            var edge = finger.Y < layout.Viewport.Top + 36 ? -7 : finger.Y > layout.Viewport.Bottom - 16 ? 7 : 0;
            ScrollBy(edge);
        }

        var painter = new BoardPainter(canvas, art, Dark ? art.Dark : art.Light, rules, board, layout, this);
        var progress = ReduceMotion ? 1 : Math.Clamp((now - _flightStart) / MoveSeconds, 0, 1);
        var eased = (float)(1 - Math.Pow(1 - progress, 3));
        var shaking = !ReduceMotion && now - _shake.Start is >= 0 and < ShakeSeconds;
        var offset = shaking ? (float)(Math.Sin((now - _shake.Start) * 42) * 5 * (1 - ((now - _shake.Start) / ShakeSeconds))) : 0;
        canvas.Save();
        canvas.Translate(Inset, Inset);
        painter.Draw(spot => progress < 1 && _flights.TryGetValue(spot, out var from) ? new SKPoint(from.X * (1 - eased), from.Y * (1 - eased)) : default, c => shaking && c == _shake.Container ? offset : 0);
        canvas.Restore();
        if (progress >= 1)
        {
            _flights.Clear();
        }

        return progress < 1 || shaking || (Drag is not null && CanScroll);
    }

    internal static SKRect BoundsOf(BoardLayout layout, BoardSpot spot) =>
        spot.Index >= 0 && spot.Index < layout.Containers[spot.Container].Slots.Count ? layout.Containers[spot.Container].Slots[spot.Index] : layout.Containers[spot.Container].Bounds;

    private TapResult TryMove(BoardSpot selected, int target)
    {
        var problem = Rules!.Check(Board!, selected.Container, target, selected.Index, out _);
        return problem == MoveProblem.None
            ? new TapResult(TapKind.Move, Rules.CreateMove(Board!, selected.Container, target, selected.Index), Target: target)
            : new TapResult(TapKind.Refused, null, problem, target);
    }

    /// <summary>Remembers for every item that changed its place how far away it was.</summary>
    private void Prepare(Move move, bool backwards)
    {
        var from = Rules!.IndexOf(move.From);
        var to = Rules.IndexOf(move.To);
        var first = move.Index - move.Count + 1;
        var end = Board!.Length(to);
        if (!backwards)
        {
            for (var i = 0; i < move.Count; i++)
            {
                Fly(new BoardSpot(to, end - move.Count + i), new BoardSpot(from, first + i));
            }

            for (var i = first; i < Board.Length(from); i++)
            {
                Fly(new BoardSpot(from, i), new BoardSpot(from, i + move.Count));
            }
        }
        else
        {
            for (var i = 0; i < move.Count; i++)
            {
                Fly(new BoardSpot(from, first + i), new BoardSpot(to, end + i));
            }

            for (var i = first + move.Count; i < Board.Length(from); i++)
            {
                Fly(new BoardSpot(from, i), new BoardSpot(from, i - move.Count));
            }
        }

        void Fly(BoardSpot item, BoardSpot before)
        {
            var old = Place(before);
            var now = Place(item);
            _flights[item] = new SKPoint(old.MidX - now.MidX, old.MidY - now.MidY);
        }

        SKRect Place(BoardSpot spot)
        {
            var bounds = BoundsOf(Layout!, spot);
            if (Layout!.Containers[spot.Container].Scrolls)
            {
                bounds.Offset(0, -Scroll);
            }

            return bounds;
        }
    }
}
