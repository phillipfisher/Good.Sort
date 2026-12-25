using Good.Sort.Core;
using SkiaSharp;

namespace Good.Sort.Rendering;

/// <summary>Draws one frame of a board.</summary>
internal sealed class BoardPainter(SKCanvas canvas, BoardArt art, ScenePalette palette, Rules rules, Board board, BoardLayout layout, BoardScene scene)
{
    private static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear, SKMipmapMode.Linear);
    private static readonly SKTypeface Bold = SKTypeface.FromFamilyName(null, SKFontStyle.Bold) ?? SKTypeface.Default;
    private readonly float _line = scene.Compact ? 1 : 2;
    private Func<BoardSpot, SKPoint> _offset = _ => default;

    /// <summary>The visible part of what scrolls, with room for the rings around it.</summary>
    private SKRect Window => SKRect.Inflate(layout.Viewport, scene.Inset - 1, scene.Inset - 1);

    public void Draw(Func<BoardSpot, SKPoint> offset, Func<int, float> shake)
    {
        _offset = offset;
        var dragged = scene.Drag is not null ? scene.Selection : null;
        for (var pass = 0; pass < 2; pass++)
        {
            // Containers first and moving items last, so that nothing slides behind a neighbor.
            for (var i = 0; i < board.Count; i++)
            {
                var container = layout.Containers[i];
                canvas.Save();
                if (container.Scrolls)
                {
                    if (layout.MaxScroll > 0)
                    {
                        canvas.ClipRect(Window);
                    }

                    if (rules.Mode == SortMode.Shape && pass == 0)
                    {
                        canvas.Restore();
                        canvas.Save();
                        DrawTray(container);
                        canvas.Restore();
                        continue;
                    }

                    canvas.Translate(shake(i), -scene.Scroll);
                }
                else
                {
                    canvas.Translate(shake(i), 0);
                }

                if (pass == 0)
                {
                    DrawContainer(i, container);
                }

                DrawItems(i, container, moving: pass == 1, dragged);
                if (pass == 1)
                {
                    DrawMarks(i, container);
                }

                canvas.Restore();
            }
        }

        DrawScrollbar();
        if (dragged is { } spot && scene.Drag is { } finger)
        {
            DrawDragged(spot, new SKPoint(finger.X - scene.Inset, finger.Y - scene.Inset));
        }
    }

    private void DrawTray(ContainerLayout container)
    {
        Panel(container.Body, 18, palette.Panel, palette.Outline, null);
        DrawItemsClipped(container);
    }

    private void DrawItemsClipped(ContainerLayout container)
    {
        // The pieces of the tray scroll inside it; resting ones are drawn with it.
        canvas.Save();
        if (layout.MaxScroll > 0)
        {
            canvas.ClipRect(Window);
        }

        canvas.Translate(0, -scene.Scroll);
        DrawItems(layout.Containers.ToList().IndexOf(container), container, moving: false, scene.Drag is not null ? scene.Selection : null);
        canvas.Restore();
    }

    private void DrawContainer(int index, ContainerLayout container)
    {
        var body = container.Body;
        var definition = rules.Puzzle.Containers[index];
        var done = rules.IsComplete(board, index);
        var edge = done ? palette.Success : palette.Outline;
        switch (rules.Mode)
        {
            case SortMode.Color:
            case SortMode.Mixed:
                if (rules.Mode == SortMode.Color && !scene.Compact)
                {
                    // The little handle at the top of every tube.
                    using var handle = Stroke(edge, 3);
                    canvas.DrawArc(new SKRect(body.MidX - 9, body.Top - 7, body.MidX + 9, body.Top + 9), 180, 180, false, handle);
                }

                var spare = definition.Role == ContainerRole.Buffer;
                Panel(body, Math.Min(body.Width / 2.4f, 26), palette.Panel, edge, spare ? [7, 5] : null);
                if (rules.Mode == SortMode.Mixed)
                {
                    DrawGoalPlate(definition, container.Label, edge);
                }

                break;
            case SortMode.Liquid:
                Jar(body, edge);
                break;
            case SortMode.Shelf:
                Panel(body, scene.Compact ? 4 : 12, palette.Panel, edge, null);
                using (var plank = Fill(done ? palette.Success : palette.IsDark ? new SKColor(0xFF8A6F55) : new SKColor(0xFFC39A6B)))
                {
                    var thick = scene.Compact ? 2 : 7;
                    canvas.DrawRoundRect(new SKRect(body.Left + (_line * 1.5f), body.Bottom - thick - _line, body.Right - (_line * 1.5f), body.Bottom - _line), thick / 2f, thick / 2f, plank);
                }

                DrawFreeSlots(index, container);
                break;
            default:
                DrawOutlineTarget(index, container, definition, edge, done);
                break;
        }

        if (done && !scene.Compact)
        {
            Check(new SKPoint(body.Right - 8, body.Top + 8), 10);
        }
    }

    private void DrawFreeSlots(int index, ContainerLayout container)
    {
        using var dot = Fill(palette.Outline.WithAlpha(110));
        for (var i = board.Length(index); i < container.Slots.Count; i++)
        {
            canvas.DrawCircle(container.Slots[i].MidX, container.Slots[i].MidY, scene.Compact ? 1 : 3, dot);
        }
    }

    private void DrawOutlineTarget(int index, ContainerLayout container, Container definition, SKColor edge, bool done)
    {
        var body = container.Body;
        Panel(body, scene.Compact ? 5 : 16, palette.Panel, edge, null);
        var slots = container.Slots;
        var free = slots[0].Top - body.Top;
        var radius = Math.Max(3, (Math.Min(body.Width, free) / 2) - (scene.Compact ? 2 : 8));
        var center = new SKPoint(body.MidX, body.Top + (free / 2) + (scene.Compact ? 0 : 2));
        var shape = definition.Goal!.Shape!.Value;
        using (var hole = Fill(palette.Outline.WithAlpha((byte)(done ? 90 : 38))))
        {
            Shapes.Draw(canvas, shape, center.X, center.Y, radius, hole);
        }

        using var outline = Stroke(palette.Ink, _line * 1.2f);
        Shapes.Draw(canvas, shape, center.X, center.Y, radius, outline);
        using var empty = Stroke(palette.Outline, scene.Compact ? 0.6f : 1.4f);
        for (var i = board.Length(index); i < slots.Count; i++)
        {
            canvas.DrawCircle(slots[i].MidX, slots[i].MidY, slots[i].Width * 0.22f, empty);
        }
    }

    private void DrawGoalPlate(Container definition, SKRect label, SKColor edge)
    {
        if (scene.Compact)
        {
            label.Inflate(0, -1);
        }
        else
        {
            label = new SKRect(label.Left, label.Top + 2, label.Right, label.Bottom - 8);
            var word = definition.Role == ContainerRole.Buffer ? scene.Words.Spare : definition.Goal!.Color is null ? scene.Words.Shape : scene.Words.Color;
            Text(word, new SKPoint(label.MidX, label.Top + 10), label.Width, 11, palette.Muted);
            label.Top += 12;
        }

        var radius = label.Height / 2;
        var center = new SKPoint(label.MidX, label.MidY);
        if (definition.Goal is not { } goal)
        {
            using var dash = Stroke(palette.Muted, _line);
            canvas.DrawLine(center.X - radius, center.Y, center.X + radius, center.Y, dash);
        }
        else if (goal.Color is { } color)
        {
            // A color goal is a wide swatch with its mark; a shape goal is an empty outline. They never look alike.
            using var swatch = Fill(palette.Of(color));
            using var line = Stroke(palette.Ink, _line * 0.8f);
            var pill = new SKRect(center.X - (radius * 2.1f), label.Top, center.X + (radius * 2.1f), label.Bottom);
            canvas.DrawRoundRect(pill, radius * 0.6f, radius * 0.6f, swatch);
            canvas.DrawRoundRect(pill, radius * 0.6f, radius * 0.6f, line);
            Badge(color, center, radius * 0.86f);
        }
        else
        {
            using var outline = Stroke(palette.Ink, _line);
            Shapes.Draw(canvas, goal.Shape!.Value, center.X, center.Y, radius, outline);
        }
    }

    private void DrawItems(int index, ContainerLayout container, bool moving, BoardSpot? dragged)
    {
        var lifted = scene.Selection is { } s && s.Container == index && scene.Drag is null ? s : (BoardSpot?)null;
        var run = lifted is { } top ? RunLength(top) : 0;
        for (var i = 0; i < board.Length(index); i++)
        {
            var spot = new BoardSpot(index, i);
            var offset = _offset(spot);
            var isMoving = offset != default;
            if (isMoving != moving || (dragged is { } d && d.Container == index && i <= d.Index && i > d.Index - RunLength(d)))
            {
                continue;
            }

            var rect = container.Slots[i];
            rect.Offset(offset);
            if (lifted is { } l && i <= l.Index && i > l.Index - run && rules.Mode != SortMode.Liquid && !scene.ReduceMotion)
            {
                rect.Offset(0, -Math.Min(7, rect.Height * 0.12f));
            }

            DrawItem(rules.KindOf(board[index][i]), rect, rules.Mode == SortMode.Shape && !container.Scrolls, bottom: i == 0);
        }
    }

    /// <summary>How many items move together: a run of the same liquid, otherwise one.</summary>
    private int RunLength(BoardSpot spot)
    {
        var count = 1;
        while (rules.Mode == SortMode.Liquid && count <= spot.Index && rules.KindOf(board[spot.Container][spot.Index - count]).Color == rules.KindOf(board[spot.Container][spot.Index]).Color)
        {
            count++;
        }

        return count;
    }

    private void DrawItem(Kind kind, SKRect rect, bool mini, bool bottom)
    {
        var center = new SKPoint(rect.MidX, rect.MidY);
        var radius = Math.Min(rect.Width, rect.Height) / 2;
        switch (rules.Mode)
        {
            case SortMode.Color:
                Toy(SortShape.Circle, kind.Color, center, radius * 1.02f);
                Badge(kind.Color, center, radius * 0.56f);
                break;
            case SortMode.Liquid:
                Band(kind.Color, rect, bottom);
                Badge(kind.Color, center, radius * 0.7f);
                break;
            case SortMode.Shelf:
                if (art.SpriteOf(kind.Object) is { } sprite)
                {
                    rect.Inflate(-rect.Width * 0.05f, -rect.Height * 0.05f);
                    if (palette.IsDark)
                    {
                        // The sprites have dark outlines, so they stand on a light tile.
                        using var tile = Fill(palette.ToyPaper.WithAlpha(235));
                        canvas.DrawRoundRect(rect, rect.Width * 0.18f, rect.Width * 0.18f, tile);
                    }

                    canvas.DrawImage(sprite, rect, Smooth);
                }

                break;
            case SortMode.Shape:
                Toy(kind.Shape, kind.Color, center, radius * (mini ? 0.8f : 0.78f));
                break;
            default:
                Toy(kind.Shape, kind.Color, new SKPoint(center.X - (radius * 0.12f), center.Y), radius * 0.86f);
                Badge(kind.Color, new SKPoint(center.X + (radius * 0.72f), center.Y + (radius * 0.5f)), radius * 0.4f);
                break;
        }
    }

    /// <summary>A painted wooden piece with a dark outline and a light reflection.</summary>
    private void Toy(SortShape shape, SortColor color, SKPoint center, float radius)
    {
        using var fill = Fill(palette.Of(color));
        Shapes.Draw(canvas, shape, center.X, center.Y, radius, fill);
        using var line = Stroke(palette.IsDark ? palette.ToyPaper : palette.ToyInk, Math.Clamp(radius * 0.09f, 0.7f, 2.4f));
        Shapes.Draw(canvas, shape, center.X, center.Y, radius, line);
    }

    /// <summary>The mark of a color on a white disc. It reads the same on every color.</summary>
    private void Badge(SortColor color, SKPoint center, float radius)
    {
        using var disc = Fill(palette.ToyPaper);
        canvas.DrawCircle(center, radius, disc);
        if (!scene.Compact)
        {
            using var ring = Stroke(palette.ToyInk, 1.1f);
            canvas.DrawCircle(center, radius, ring);
        }

        using var mark = Fill(palette.ToyInk);
        Shapes.Draw(canvas, palette.SymbolOf(color), center.X, center.Y, radius * 0.68f, mark);
    }

    private void Jar(SKRect body, SKColor edge)
    {
        var round = Math.Min(body.Width * 0.3f, 20);
        using var glass = Fill(palette.Panel);
        using var line = Stroke(edge, _line);
        using var jar = new SKRoundRect();
        jar.SetRectRadii(body, [new(4, 4), new(4, 4), new(round, round), new(round, round)]);
        canvas.DrawRoundRect(jar, glass);
        canvas.DrawRoundRect(jar, line);
        if (!scene.Compact)
        {
            using var rim = Fill(edge);
            canvas.DrawRoundRect(new SKRect(body.Left - 3, body.Top - 2, body.Right + 3, body.Top + 4), 3, 3, rim);
        }
    }

    private void Band(SortColor color, SKRect rect, bool bottom)
    {
        using var fill = Fill(palette.Of(color));
        using var line = Stroke(palette.IsDark ? palette.ToyInk : palette.ToyInk.WithAlpha(150), scene.Compact ? 0.5f : 1.2f);
        var round = bottom ? Math.Min(rect.Width * 0.24f, 15) : 2;
        using var band = new SKRoundRect();
        band.SetRectRadii(rect, [new(2, 2), new(2, 2), new(round, round), new(round, round)]);
        canvas.DrawRoundRect(band, fill);
        canvas.DrawRoundRect(band, line);
    }

    private void DrawMarks(int index, ContainerLayout container)
    {
        if (scene.Selection is { } selected)
        {
            if (selected.Container == index)
            {
                var item = container.Slots[selected.Index];
                var run = RunLength(selected);
                item.Bottom = container.Slots[selected.Index - run + 1].Bottom;
                item.Inflate(3, 3);
                using var ring = Stroke(palette.Selection, 4);
                canvas.DrawRoundRect(item, 12, 12, ring);
            }
            else if (scene.IsLegalTarget(index))
            {
                DrawTargetMark(index, container);
            }
        }

        if (scene.Hint is { } hint)
        {
            if (rules.IndexOf(hint.From) == index)
            {
                var item = container.Slots[hint.Index];
                item.Bottom = container.Slots[hint.Index - hint.Count + 1].Bottom;
                item.Inflate(4, 4);
                using var ring = Stroke(palette.Accent, 5);
                canvas.DrawRoundRect(item, 12, 12, ring);
            }
            else if (rules.IndexOf(hint.To) == index)
            {
                DrawTargetMark(index, container);
            }
        }

        if (scene.Focus is { } focus && focus.Container == index)
        {
            var rect = BoardScene.BoundsOf(layout, new BoardSpot(index, rules.AnyItemMoves ? focus.Index : -1));
            rect.Inflate(5, 5);
            using var outer = Stroke(palette.Ink, 3);
            using var inner = Stroke(palette.Panel, 1.5f);
            canvas.DrawRoundRect(rect, 14, 14, outer);
            rect.Inflate(-2.2f, -2.2f);
            canvas.DrawRoundRect(rect, 12, 12, inner);
        }
    }

    /// <summary>A dashed border and an arrow into the place where the item would go.</summary>
    private void DrawTargetMark(int index, ContainerLayout container)
    {
        var rect = container.Body;
        rect.Inflate(3, 3);
        using var dash = Stroke(palette.Selection, scene.Large ? 5 : 3.5f);
        dash.PathEffect = SKPathEffect.CreateDash([9, 6], 0);
        canvas.DrawRoundRect(rect, 16, 16, dash);
        var next = board.Length(index);
        var size = scene.Large ? 15f : 11f;
        var place = rules.Mode == SortMode.Shape || next >= container.Slots.Count
            ? new SKPoint(rect.Left + size + 4, rect.Top + size + 4)
            : new SKPoint(container.Slots[next].MidX, container.Slots[next].MidY);
        using var disc = Fill(palette.Selection);
        canvas.DrawCircle(place, size, disc);
        using var arrow = Stroke(palette.IsDark ? palette.Surface : palette.ToyPaper, size * 0.24f);
        arrow.StrokeCap = SKStrokeCap.Round;
        canvas.DrawLine(place.X, place.Y - (size * 0.5f), place.X, place.Y + (size * 0.5f), arrow);
        canvas.DrawLine(place.X - (size * 0.42f), place.Y + (size * 0.1f), place.X, place.Y + (size * 0.5f), arrow);
        canvas.DrawLine(place.X + (size * 0.42f), place.Y + (size * 0.1f), place.X, place.Y + (size * 0.5f), arrow);
    }

    private void DrawDragged(BoardSpot spot, SKPoint finger)
    {
        var slot = layout.Containers[spot.Container].Slots[spot.Index];
        var run = RunLength(spot);
        for (var i = 0; i < run; i++)
        {
            // Above the finger, so that it stays visible.
            var rect = SKRect.Create(finger.X - (slot.Width / 2), finger.Y - (slot.Height * 0.95f) - (i * slot.Height), slot.Width, slot.Height);
            DrawItem(rules.KindOf(board[spot.Container][spot.Index - run + 1 + i]), rect, mini: false, bottom: i == 0);
        }
    }

    private void DrawScrollbar()
    {
        if (layout.MaxScroll <= 0 || scene.Compact)
        {
            return;
        }

        var view = layout.Viewport;
        var length = Math.Max(36, view.Height * view.Height / layout.ContentHeight);
        var top = view.Top + ((view.Height - length) * scene.Scroll / layout.MaxScroll);
        var x = rules.Mode == SortMode.Shape ? view.Right + 2 : view.Right + 3;
        using var track = Fill(palette.Outline.WithAlpha(60));
        using var thumb = Fill(palette.Outline);
        canvas.DrawRoundRect(new SKRect(x, view.Top, x + 5, view.Bottom), 2.5f, 2.5f, track);
        canvas.DrawRoundRect(new SKRect(x, top, x + 5, top + length), 2.5f, 2.5f, thumb);
    }

    private void Check(SKPoint center, float radius)
    {
        using var disc = Fill(palette.Success);
        canvas.DrawCircle(center, radius, disc);
        using var line = Stroke(palette.IsDark ? palette.Surface : palette.ToyPaper, radius * 0.26f);
        line.StrokeCap = SKStrokeCap.Round;
        canvas.DrawLine(center.X - (radius * 0.45f), center.Y, center.X - (radius * 0.1f), center.Y + (radius * 0.38f), line);
        canvas.DrawLine(center.X - (radius * 0.1f), center.Y + (radius * 0.38f), center.X + (radius * 0.48f), center.Y - (radius * 0.36f), line);
    }

    private void Panel(SKRect rect, float round, SKColor fill, SKColor edge, float[]? dash)
    {
        if (!scene.Compact)
        {
            using var shadow = Fill(SKColors.Black.WithAlpha((byte)(palette.IsDark ? 60 : 22)));
            canvas.DrawRoundRect(new SKRect(rect.Left, rect.Top + 3, rect.Right, rect.Bottom + 3), round, round, shadow);
        }

        using var paint = Fill(fill);
        canvas.DrawRoundRect(rect, round, round, paint);
        using var line = Stroke(edge, _line);
        line.PathEffect = dash is null ? null : SKPathEffect.CreateDash(dash, 0);
        canvas.DrawRoundRect(rect, round, round, line);
    }

    private void Text(string text, SKPoint baseline, float width, float size, SKColor color)
    {
        using var font = new SKFont(Bold, size) { Subpixel = true };
        var measured = font.MeasureText(text);
        if (measured > width)
        {
            font.Size = size * width / measured;
        }

        using var paint = Fill(color);
        canvas.DrawText(text, baseline.X, baseline.Y, SKTextAlign.Center, font, paint);
    }

    private static SKPaint Fill(SKColor color) => new() { Color = color, IsAntialias = true };

    private static SKPaint Stroke(SKColor color, float width) => new() { Color = color, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = width, StrokeJoin = SKStrokeJoin.Round };
}
