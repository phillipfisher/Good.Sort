using Good.Sort.Core;
using Good.Sort.Rendering;
using Good.Sort.Storage;
using SkiaSharp;

namespace Good.Sort.Tests;

public class SceneTests
{
    private static readonly ContentLibrary Library = ContentLibrary.Load(ContentTests.Source);
    private static readonly BoardArt Art = new(Library);

    // Board areas of a small phone, a phone in both orientations, a tablet, the smallest and a large desktop window.
    public static TheoryData<float, float> Sizes => new() { { 288, 330 }, { 340, 540 }, { 380, 600 }, { 780, 230 }, { 700, 850 }, { 1100, 640 }, { 328, 380 } };

    [Theory]
    [MemberData(nameof(Sizes))]
    public void Every_board_fits_or_scrolls_with_comfortable_targets(float width, float height)
    {
        foreach (var puzzle in AllBoards())
        {
            foreach (var large in (bool[])[false, true])
            {
                var layout = BoardLayout.Create(puzzle, width, height, new BoardLayoutOptions(large));
                var name = $"{puzzle.Id} {width}x{height} {large}";
                var shape = puzzle.Mode == SortMode.Shape;
                for (var i = 0; i < layout.Containers.Count; i++)
                {
                    var container = layout.Containers[i];
                    Assert.Equal(puzzle.Containers[i].Capacity, container.Slots.Count);
                    Assert.True(container.Bounds is { Left: >= -0.1f, Top: >= -0.1f } && container.Bounds.Right <= width + 0.1f, name);
                    Assert.True(container.Bounds.Bottom <= (container.Scrolls ? Math.Max(height, layout.ContentHeight) : height) + 0.1f, name);
                    Assert.True(container.Bounds is { Width: >= BoardLayout.MinTouch, Height: >= BoardLayout.MinTouch }, name);
                    Assert.All(layout.Containers.Take(i), other => Assert.False(other.Bounds.IntersectsWith(container.Bounds) && SKRect.Intersect(other.Bounds, container.Bounds) is { Width: > 0.5f, Height: > 0.5f }, name));
                    if ((puzzle.Mode == SortMode.Shelf && width >= 300) || (shape && container.Scrolls))
                    {
                        Assert.True(container.Slots[0].Width >= BoardLayout.MinTouch - 0.1f, name);
                    }

                    // Everything a container shows lies inside of it, or in the part that scrolls.
                    Assert.All(container.Slots, s => Assert.True(s.Left >= container.Bounds.Left - 0.1f && s.Right <= container.Bounds.Right + 0.1f && (shape || (s.Top >= container.Bounds.Top - 0.1f && s.Bottom <= container.Bounds.Bottom + 0.1f)), name));
                }

                // Scrolled to the end, the last row is completely visible.
                var last = layout.Containers.Where(c => c.Scrolls).SelectMany(c => c.Slots).Max(s => s.Bottom);
                Assert.True(last - layout.MaxScroll <= layout.Viewport.Bottom + 0.1f, name);
                if (width < 600 && height > width && puzzle.Mode is SortMode.Color or SortMode.Liquid or SortMode.Mixed)
                {
                    Assert.True(layout.Containers.GroupBy(c => (int)c.Bounds.Top).All(row => row.Count() <= 4), name);
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void Every_puzzle_can_be_solved_by_tapping_what_is_drawn(float width, float height)
    {
        foreach (var puzzle in AllBoards())
        {
            var scene = Scene(puzzle, width, height);
            var rules = scene.Rules!;
            foreach (var move in puzzle.Solution)
            {
                Assert.Equal(TapKind.Selected, TapSpot(scene, new BoardSpot(rules.IndexOf(move.From), move.Index)).Kind);
                var result = TapSpot(scene, new BoardSpot(rules.IndexOf(move.To), -1));
                Assert.Equal(TapKind.Move, result.Kind);
                Assert.Equal(move, result.Move);
                scene.Show(rules, rules.Apply(scene.Board!, result.Move!));
            }

            Assert.True(rules.IsSolved(scene.Board!));
        }
    }

    [Fact]
    public void Every_puzzle_can_be_solved_by_dragging()
    {
        foreach (var puzzle in AllBoards())
        {
            var scene = Scene(puzzle, 1100, 1100);
            var rules = scene.Rules!;
            foreach (var move in puzzle.Solution)
            {
                Assert.True(scene.BeginDrag(CenterOf(scene, new BoardSpot(rules.IndexOf(move.From), move.Index))));
                var target = CenterOf(scene, new BoardSpot(rules.IndexOf(move.To), -1));
                scene.MoveDrag(target);
                Assert.Equal(move, scene.EndDrag(target).Move);
                scene.Show(rules, rules.Apply(scene.Board!, move));
            }

            Assert.True(rules.IsSolved(scene.Board!));
        }
    }

    [Fact]
    public void Selecting_can_be_changed_and_canceled_without_a_move()
    {
        var scene = Scene(TestFiles.Golden(SortMode.Shelf, Difficulty.Medium), 380, 600);
        Assert.Equal(TapKind.Selected, scene.Choose(new BoardSpot(0, 0)).Kind);
        Assert.Equal(TapKind.Selected, scene.Choose(new BoardSpot(0, 1)).Kind);
        Assert.Equal(new BoardSpot(0, 1), scene.Selection);
        Assert.Equal(TapKind.Canceled, scene.Choose(new BoardSpot(0, 1)).Kind);
        Assert.Null(scene.Selection);
        scene.Choose(new BoardSpot(0, 0));
        Assert.True(scene.Cancel());
        Assert.False(scene.Cancel());

        // A drag that ends where it began, or beside the board, changes nothing.
        var start = CenterOf(scene, new BoardSpot(0, 0));
        Assert.True(scene.BeginDrag(start));
        Assert.Equal(TapKind.Canceled, scene.EndDrag(start).Kind);
        Assert.True(scene.BeginDrag(start));
        Assert.Equal(TapKind.Canceled, scene.EndDrag(new SKPoint(-50, -50)).Kind);
        Assert.Null(scene.Selection);
    }

    [Fact]
    public void A_refused_move_says_why_and_keeps_the_selection()
    {
        var puzzle = TestFiles.Golden(SortMode.Shape, Difficulty.Easy);
        var scene = Scene(puzzle, 380, 600);
        var rules = scene.Rules!;
        var source = rules.IndexOf(puzzle.Solution[0].From);
        var kind = scene.Board![source][0];
        var wrong = Enumerable.Range(0, puzzle.Containers.Count).First(i => i != source && !rules.Fits(i, kind));
        Assert.Equal(TapKind.NothingHere, scene.Choose(new BoardSpot(wrong, -1)).Kind);
        scene.Choose(new BoardSpot(source, 0));
        var result = scene.Choose(new BoardSpot(wrong, -1));
        Assert.Equal((TapKind.Refused, MoveProblem.WrongShape), (result.Kind, result.Problem));
        Assert.NotNull(scene.Selection);
        Assert.False(scene.IsLegalTarget(wrong));
    }

    [Fact]
    public void Resizing_during_a_gesture_puts_the_item_back()
    {
        var scene = Scene(TestFiles.Golden(SortMode.Color, Difficulty.Expert), 380, 600);
        var top = Enumerable.Range(0, scene.Board!.Count).First(i => scene.Board.Length(i) > 0);
        Assert.True(scene.BeginDrag(CenterOf(scene, new BoardSpot(top, -1))));
        Assert.True(scene.Resize(600, 380));
        Assert.Null(scene.Drag);
        Assert.Null(scene.Selection);
        Assert.Equal(TapKind.None, scene.EndDrag(new SKPoint(10, 10)).Kind);
    }

    [Fact]
    public void Nodes_cover_everything_that_can_be_played()
    {
        foreach (var puzzle in AllBoards())
        {
            var scene = Scene(puzzle, 380, 600);
            var nodes = scene.Nodes();
            Assert.Equal(nodes.Count, nodes.Select(n => n.Spot).Distinct().Count());
            foreach (var (from, to, index) in scene.Rules!.LegalMoves(scene.Board!))
            {
                Assert.Contains(nodes, n => n.Spot == new BoardSpot(from, index));
                Assert.Contains(nodes, n => n.Spot.Container == to && (n.Spot.Index == -1 || !scene.Rules.AnyItemMoves));
            }

            // What is announced at a place is what a finger finds there.
            foreach (var node in nodes.Where(n => n.IsVisible && n.Spot.Index >= 0))
            {
                Assert.Equal(node.Spot, scene.Hit(new SKPoint(node.Bounds.MidX, Math.Clamp(node.Bounds.MidY, scene.Layout!.Viewport.Top + 11, scene.Layout.Viewport.Bottom + 9))));
            }
        }
    }

    [Fact]
    public void Focus_scrolls_to_places_outside_the_window()
    {
        var scene = Scene(TestFiles.Golden(SortMode.Shelf, Difficulty.Expert), 328, 300);
        Assert.True(scene.CanScroll);
        scene.Reveal(new BoardSpot(scene.Board!.Count - 1, -1));
        Assert.Equal(scene.Layout!.MaxScroll, scene.Scroll, 1f);
        Assert.True(scene.Nodes()[^1].IsVisible);
        scene.Reveal(new BoardSpot(0, 0));
        Assert.True(scene.Scroll < 10);
        scene.ScrollBy(100_000);
        Assert.Equal(scene.Layout.MaxScroll, scene.Scroll);
    }

    [Fact]
    public void Movements_end_and_reduced_motion_has_none()
    {
        foreach (var mode in Names.Modes)
        {
            var puzzle = TestFiles.Golden(mode, Difficulty.Medium);
            foreach (var reduce in (bool[])[false, true])
            {
                var scene = Scene(puzzle, 380, 600);
                scene.ReduceMotion = reduce;
                var rules = scene.Rules!;
                var next = rules.Apply(scene.Board!, puzzle.Solution[0]);
                using var surface = SKSurface.Create(new SKImageInfo(380, 600));
                scene.Show(rules, next, puzzle.Solution[0], now: 10);
                Assert.Equal(!reduce, scene.Render(surface.Canvas, 380, 600, 10.05));
                Assert.False(scene.Render(surface.Canvas, 380, 600, 11));
                scene.Show(rules, rules.Start, puzzle.Solution[0], backwards: true, now: 20);
                Assert.Equal(!reduce, scene.Render(surface.Canvas, 380, 600, 20.05));
                scene.Shake(0, 30);
                Assert.Equal(!reduce, scene.Render(surface.Canvas, 380, 600, 30.1));
                Assert.False(scene.Render(surface.Canvas, 380, 600, 31));
            }
        }
    }

    [Fact]
    public void Colors_are_readable_without_seeing_color()
    {
        foreach (var palette in (ScenePalette[])[Art.Light, Art.Dark])
        {
            foreach (var background in (SKColor[])[palette.Surface, palette.Panel])
            {
                Assert.True(Contrast(palette.Ink, background) >= 4.5);
                Assert.True(Contrast(palette.Muted, background) >= 4.5);
                Assert.All((SKColor[])[palette.Outline, palette.Accent, palette.Selection, palette.Success], c => Assert.True(Contrast(c, background) >= 3));
            }

            Assert.True(Contrast(palette.ToyInk, palette.ToyPaper) >= 7);
            Assert.Equal(10, Names.Difficulties.Count * 2);
            Assert.Equal(10, Enum.GetValues<SortColor>().Select(palette.SymbolOf).Distinct().Count());
        }
    }

    [Fact]
    public void Boards_can_be_looked_at_when_asked()
    {
        if (Environment.GetEnvironmentVariable("GOOD_SORT_PICTURES") is not { Length: > 0 } output)
        {
            Assert.Skip("Only for looking at the boards.");
            return;
        }

        Directory.CreateDirectory(output);
        foreach (var mode in Names.Modes)
        {
            Sheet(Path.Combine(output, $"{Names.Of(mode)}-phone.png"), 360, 560, 5, Names.Difficulties.Select(d => (Library.PuzzlesOf(mode, d)[0], false, false)));
            Sheet(Path.Combine(output, $"{Names.Of(mode)}-dark-large.png"), 360, 560, 5, Names.Difficulties.Select(d => (Library.PuzzlesOf(mode, d)[1], true, true)));
            Sheet(Path.Combine(output, $"{Names.Of(mode)}-wide.png"), 800, 300, 2, ((Difficulty[])[Difficulty.Easy, Difficulty.Expert]).Select(d => (Library.PuzzlesOf(mode, d)[0], false, false)));
        }

        Sheet(Path.Combine(output, "previews.png"), 150, 110, 5, Library.Puzzles.Where(p => p.Id.EndsWith("01", StringComparison.Ordinal)).Select(p => (p, false, false)), compact: true);
    }

    private static void Sheet(string path, int width, int height, int columns, IEnumerable<(Puzzle Puzzle, bool Dark, bool Large)> boards, bool compact = false)
    {
        var list = boards.ToList();
        const int space = 24;
        const float scale = 1.5f;
        var rows = (list.Count + columns - 1) / columns;
        using var surface = SKSurface.Create(new SKImageInfo((int)(((width + space) * columns + space) * scale), (int)(((height + space) * rows + space) * scale)));
        surface.Canvas.Scale(scale);
        surface.Canvas.Clear(list[0].Dark ? Art.Dark.Surface : Art.Light.Surface);
        for (var i = 0; i < list.Count; i++)
        {
            var (puzzle, dark, large) = list[i];
            var scene = Scene(puzzle, width, height, large, compact);
            scene.Dark = dark;
            if (!compact)
            {
                var half = puzzle.Solution.Take(puzzle.Solution.Count / 2).Aggregate(scene.Board!, scene.Rules!.Apply);
                scene.Show(scene.Rules, half);
                var next = puzzle.Solution[puzzle.Solution.Count / 2];
                scene.Choose(new BoardSpot(scene.Rules.IndexOf(next.From), next.Index));
            }

            surface.Canvas.Save();
            surface.Canvas.Translate(space + (i % columns * (width + space)), space + (i / columns * (height + space)));
            scene.Render(surface.Canvas, width, height, 100);
            surface.Canvas.Restore();
        }

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 90);
        using var file = File.Create(path);
        data.SaveTo(file);
    }

    private static IEnumerable<Puzzle> AllBoards() => Library.Puzzles.Concat(Names.Modes.SelectMany(m => Names.Difficulties.Select(d => TestFiles.Golden(m, d))));

    private static BoardScene Scene(Puzzle puzzle, float width, float height, bool large = false, bool compact = false)
    {
        var scene = new BoardScene(Art) { Large = large, Compact = compact };
        var rules = new Rules(puzzle);
        scene.Show(rules, rules.Start);
        scene.Resize(width, height);
        return scene;
    }

    private static SKPoint CenterOf(BoardScene scene, BoardSpot spot)
    {
        scene.Reveal(spot);
        var container = scene.Layout!.Containers[spot.Container];
        // The empty end of a shelf, so that the tap means the shelf itself.
        var rect = spot.Index >= 0 ? container.Slots[spot.Index] : scene.Rules!.Mode == SortMode.Shelf ? container.Slots[^1] : container.Bounds;
        return new SKPoint(rect.MidX + scene.Inset, rect.MidY + scene.Inset - (container.Scrolls ? scene.Scroll : 0));
    }

    private static TapResult TapSpot(BoardScene scene, BoardSpot spot) => scene.Tap(CenterOf(scene, spot));

    private static double Contrast(SKColor a, SKColor b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);

        static double Luminance(SKColor c) => (0.2126 * Channel(c.Red)) + (0.7152 * Channel(c.Green)) + (0.0722 * Channel(c.Blue));

        static double Channel(byte value) => value / 255.0 is var v && v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }
}
