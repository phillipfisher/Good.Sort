using Good.Sort.Core;
using SkiaSharp;

namespace Good.Sort.Rendering;

/// <summary>Where one container and its items are, in board coordinates before scrolling.</summary>
public sealed record ContainerLayout(SKRect Bounds, SKRect Body, SKRect Label, IReadOnlyList<SKRect> Slots, bool Scrolls);

/// <summary>An item (index from 0) or, with index -1, the container itself.</summary>
public readonly record struct BoardSpot(int Container, int Index);

public sealed record BoardLayoutOptions(bool Large = false, bool Compact = false);

/// <summary>
/// The single source of positions for drawing, touch and screen readers. Containers keep their logical order. When a board
/// does not fit with targets of a comfortable size, it scrolls instead of shrinking.
/// </summary>
public sealed class BoardLayout
{
    public const float MinTouch = 48;
    private const float SmallWidth = 600;

    private BoardLayout(IReadOnlyList<ContainerLayout> containers, SKRect viewport, float contentHeight, float unit)
    {
        Containers = containers;
        Viewport = viewport;
        ContentHeight = contentHeight;
        Unit = unit;
    }

    public IReadOnlyList<ContainerLayout> Containers { get; }

    /// <summary>The part that scrolls. Other containers stay where they are.</summary>
    public SKRect Viewport { get; }

    public float ContentHeight { get; }

    public float MaxScroll => Math.Max(0, ContentHeight - Viewport.Height);

    /// <summary>The size of one item.</summary>
    public float Unit { get; }

    public static BoardLayout Create(Puzzle puzzle, float width, float height, BoardLayoutOptions options)
    {
        ArgumentNullException.ThrowIfNull(puzzle);
        ArgumentNullException.ThrowIfNull(options);
        return puzzle.Mode switch
        {
            SortMode.Shelf => Shelves(puzzle, width, height, options),
            SortMode.Shape => Tray(puzzle, width, height, options),
            _ => Stacks(puzzle, width, height, options),
        };
    }

    /// <summary>The item or container at a point, nearest first within a forgiving margin.</summary>
    public BoardSpot? HitTest(Board board, SKPoint point, float scroll, bool anyItem, float slop = 6)
    {
        ArgumentNullException.ThrowIfNull(board);
        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 0; i < Containers.Count; i++)
            {
                var container = Containers[i];
                if (container.Scrolls && !Viewport.Contains(point))
                {
                    continue;
                }

                var p = container.Scrolls ? new SKPoint(point.X, point.Y + scroll) : point;
                var bounds = container.Bounds;
                bounds.Inflate(pass * slop, pass * slop);
                if (!bounds.Contains(p))
                {
                    continue;
                }

                var length = board.Length(i);
                if (!anyItem)
                {
                    // Only the top item can move, so the whole container stands for it.
                    return new BoardSpot(i, length - 1);
                }

                for (var s = 0; s < length; s++)
                {
                    var slot = container.Slots[s];
                    slot.Inflate(slop / 2, slop / 2);
                    if (slot.Contains(p))
                    {
                        return new BoardSpot(i, s);
                    }
                }

                return new BoardSpot(i, -1);
            }
        }

        return null;
    }

    private static BoardLayout Stacks(Puzzle puzzle, float width, float height, BoardLayoutOptions options)
    {
        var count = puzzle.Containers.Count;
        var capacity = puzzle.Containers.Max(c => c.Capacity);
        var gap = options.Compact ? 5f : 12f;
        var pad = options.Compact ? 3f : 6f;
        var head = options.Compact ? 3f : 12f;
        var label = puzzle.Mode == SortMode.Mixed ? options.Compact ? 14f : 46f : 0f;
        var aspect = puzzle.Mode == SortMode.Liquid ? 1.5f : 1.1f;
        var (min, max) = options.Compact ? (4f, 40f) : options.Large ? (50f, 112f) : (28f, 96f);
        var minWidth = options.Compact ? 10f : Math.Max(puzzle.Mode == SortMode.Mixed ? 64 : 56, (min * aspect) + (2 * pad));
        var maxColumns = width < SmallWidth && height > width && !options.Compact ? Math.Min(4, count) : count;
        maxColumns = Math.Clamp((int)((width + gap) / (minWidth + gap)), 1, maxColumns);
        var (columns, unit) = (maxColumns, 0f);
        for (var c = maxColumns; c >= 1; c--)
        {
            var rows = Rows(count, c);
            var byWidth = (((width - (gap * (c - 1))) / c) - (2 * pad)) / aspect;
            var byHeight = (((height - (gap * (rows - 1))) / rows) - label - head - (2 * pad)) / capacity;
            var fitting = Math.Min(max, Math.Min(byWidth, byHeight));
            if (fitting > unit + 0.5f)
            {
                (columns, unit) = (c, fitting);
            }
        }

        if (unit < min)
        {
            (columns, unit) = (maxColumns, min);
        }

        var bodyWidth = Math.Max(minWidth, (unit * aspect) + (2 * pad));
        var bodyHeight = head + (capacity * unit) + (2 * pad);
        var cell = new SKSize(bodyWidth, label + bodyHeight);
        return Grid(puzzle, width, height, columns, cell, Math.Min(gap * 1.6f, columns > 1 ? (width - (columns * bodyWidth)) / (columns - 1) : gap), gap, unit, (container, bounds) =>
        {
            var body = new SKRect(bounds.Left, bounds.Bottom - head - (2 * pad) - (container.Capacity * unit), bounds.Right, bounds.Bottom);
            var slots = Enumerable.Range(0, container.Capacity).Select(i => new SKRect(body.Left + pad, body.Bottom - pad - ((i + 1) * unit), body.Right - pad, body.Bottom - pad - (i * unit))).ToList();
            return (body, new SKRect(bounds.Left, body.Top - label, bounds.Right, body.Top), slots);
        });
    }

    private static BoardLayout Shelves(Puzzle puzzle, float width, float height, BoardLayoutOptions options)
    {
        var count = puzzle.Containers.Count;
        var capacity = puzzle.Containers.Max(c => c.Capacity);
        var gap = options.Compact ? 4f : 10f;
        var side = gap * 1.5f;
        var pad = options.Compact ? 2f : 5f;
        var board = options.Compact ? 2f : 7f;
        var (min, max) = options.Compact ? (4f, 34f) : options.Large ? (56f, 112f) : (MinTouch, 96f);
        var maxColumns = Math.Clamp((int)((width + side) / ((min * capacity) + (2 * pad) + side)), 1, count);
        var (columns, unit) = (maxColumns, 0f);
        for (var c = maxColumns; c >= 1; c--)
        {
            var rows = Rows(count, c);
            var fitting = Math.Min(max, Math.Min((((width - (side * (c - 1))) / c) - (2 * pad)) / capacity, ((height - (gap * (rows - 1))) / rows) - board - (2 * pad)));
            if (fitting > unit + 0.5f)
            {
                (columns, unit) = (c, fitting);
            }
        }

        // A very narrow window gets as much as it can hold; everything else keeps the full touch size and scrolls.
        if (unit < min)
        {
            (columns, unit) = (maxColumns, Math.Min(min, (width - (2 * pad)) / capacity));
        }

        var cell = new SKSize((capacity * unit) + (2 * pad), unit + board + (2 * pad));
        return Grid(puzzle, width, height, columns, cell, side, gap, unit, (container, bounds) =>
            (bounds, SKRect.Empty, [.. Enumerable.Range(0, container.Capacity).Select(i => SKRect.Create(bounds.Left + pad + (i * unit), bounds.Top + pad, unit, unit))]));
    }

    private static BoardLayout Tray(Puzzle puzzle, float width, float height, BoardLayoutOptions options)
    {
        var targets = puzzle.Containers.Count(c => c.Role == ContainerRole.Target);
        var pieces = puzzle.Containers.First(c => c.Role == ContainerRole.Source).Capacity;
        var gap = options.Compact ? 4f : 10f;
        var pad = options.Compact ? 3f : 10f;
        var beside = width > height * 1.15f;
        var area = beside ? new SKRect(0, 0, (width - gap) * 0.46f, height) : new SKRect(0, 0, width, height);
        var minWidth = options.Compact ? 16f : options.Large ? 96f : 74f;
        var maxHeight = options.Compact ? 44f : options.Large ? 170f : 140f;
        var most = Math.Clamp((int)((area.Width + gap) / (minWidth + gap)), 1, targets);
        var columns = most;
        if (beside)
        {
            // The number of columns that gives the squarest outlines.
            columns = Enumerable.Range(1, most).MaxBy(c => Math.Min((area.Width - (gap * (c - 1))) / c, (height - (gap * (Rows(targets, c) - 1))) / Rows(targets, c) * 0.85f));
        }
        else if (targets > 4 && most > 4)
        {
            columns = Math.Max(4, (targets + 1) / 2);
        }

        float HeightWith(int c) => ((height * 0.44f) - (gap * (Rows(targets, c) - 1))) / Rows(targets, c);
        while (!beside && !options.Compact && HeightWith(columns) < 60 && columns < targets && (area.Width - (gap * columns)) / (columns + 1) >= 54)
        {
            columns++;
        }

        var rows = Rows(targets, columns);
        var cell = new SKSize((area.Width - (gap * (columns - 1))) / columns, (area.Height - (gap * (rows - 1))) / rows);
        cell.Height = Math.Min(maxHeight, beside ? cell.Height : options.Compact ? HeightWith(columns) : Math.Max(54, HeightWith(columns)));
        cell.Width = Math.Min(cell.Width, cell.Height * 1.35f);
        var top = beside ? Math.Max(0, (height - (rows * (cell.Height + gap)) + gap) / 2) : 0;
        var source = beside ? new SKRect(area.Right + gap, 0, width, height) : new SKRect(0, (rows * (cell.Height + gap)) + (gap * 0.4f), width, height);

        var inner = new SKRect(source.Left + pad, source.Top + pad, source.Right - pad, source.Bottom - pad);
        var (min, max) = options.Compact ? (3f, 26f) : options.Large ? (64f, 104f) : (50f, 84f);
        var unit = Math.Clamp(Best(inner, pieces, max), Math.Min(min, inner.Width), max);
        var across = Math.Clamp((int)((inner.Width + 0.01f) / unit), 1, pieces);
        var contentHeight = Rows(pieces, across) * unit;
        var left = inner.Left + ((inner.Width - (across * unit)) / 2);
        var start = inner.Top + Math.Max(0, (inner.Height - contentHeight) / 2);
        var slots = Enumerable.Range(0, pieces).Select(i => SKRect.Create(left + (i % across * unit), start + (i / across * unit), unit, unit)).ToList();

        var containers = new List<ContainerLayout>();
        var target = 0;
        foreach (var container in puzzle.Containers)
        {
            if (container.Role == ContainerRole.Source)
            {
                containers.Add(new ContainerLayout(source, source, SKRect.Empty, slots, true));
                continue;
            }

            var bounds = Cell(target++, targets, columns, area.Width, cell, gap, gap, top);
            var mini = Math.Min(cell.Width / container.Capacity, cell.Height * 0.2f);
            var line = bounds.MidX - (mini * container.Capacity / 2);
            containers.Add(new ContainerLayout(bounds, bounds, SKRect.Empty, [.. Enumerable.Range(0, container.Capacity).Select(i => SKRect.Create(line + (i * mini), bounds.Bottom - mini - (gap * 0.4f), mini, mini))], false));
        }

        return new BoardLayout(containers, inner, contentHeight, unit);
    }

    /// <summary>The largest square size with which all pieces fit into the area.</summary>
    private static float Best(SKRect area, int pieces, float max)
    {
        var unit = 0f;
        for (var c = 1; c <= pieces; c++)
        {
            unit = Math.Max(unit, Math.Min(max, Math.Min(area.Width / c, area.Height / Rows(pieces, c))));
        }

        return unit;
    }

    private static BoardLayout Grid(Puzzle puzzle, float width, float height, int columns, SKSize cell, float gapX, float gapY, float unit, Func<Container, SKRect, (SKRect Body, SKRect Label, IReadOnlyList<SKRect> Slots)> build)
    {
        var count = puzzle.Containers.Count;
        var rows = Rows(count, columns);
        var contentHeight = (rows * cell.Height) + ((rows - 1) * gapY);
        var top = Math.Max(0, (height - contentHeight) / 2);
        var containers = puzzle.Containers.Select((container, i) =>
        {
            var bounds = Cell(i, count, columns, width, cell, gapX, gapY, top);
            var (body, label, slots) = build(container, bounds);
            return new ContainerLayout(bounds, body, label, slots, true);
        }).ToList();
        return new BoardLayout(containers, new SKRect(0, 0, width, height), contentHeight, unit);
    }

    /// <summary>A cell of a grid whose rows are centered, with rows as equal as possible.</summary>
    private static SKRect Cell(int index, int count, int columns, float width, SKSize cell, float gapX, float gapY, float top)
    {
        var rows = Rows(count, columns);
        var full = count / rows;
        var longer = count % rows;
        var row = index < longer * (full + 1) ? index / (full + 1) : longer + ((index - (longer * (full + 1))) / full);
        var column = row < longer ? index - (row * (full + 1)) : index - (longer * (full + 1)) - ((row - longer) * full);
        var length = row < longer ? full + 1 : full;
        var left = (width - (length * cell.Width) - ((length - 1) * gapX)) / 2;
        return SKRect.Create(left + (column * (cell.Width + gapX)), top + (row * (cell.Height + gapY)), cell.Width, cell.Height);
    }

    private static int Rows(int count, int columns) => (count + columns - 1) / columns;
}
