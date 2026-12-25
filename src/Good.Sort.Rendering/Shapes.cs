using Good.Sort.Core;
using SkiaSharp;

namespace Good.Sort.Rendering;

/// <summary>The ten silhouettes in a box from -1 to 1. They are recognizable without color.</summary>
public static class Shapes
{
    private static readonly SKPath[] All = [.. Enum.GetValues<SortShape>().Select(Build)];

    public static SKPath Of(SortShape shape) => All[(int)shape];

    /// <summary>Draws a silhouette with its center and half size.</summary>
    public static void Draw(SKCanvas canvas, SortShape shape, float x, float y, float radius, SKPaint paint)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(paint);
        var width = paint.StrokeWidth;
        canvas.Save();
        canvas.Translate(x, y);
        canvas.Scale(radius);
        paint.StrokeWidth = width / radius;
        canvas.DrawPath(Of(shape), paint);
        paint.StrokeWidth = width;
        canvas.Restore();
    }

    private static SKPath Build(SortShape shape)
    {
        using var path = new SKPathBuilder();
        switch (shape)
        {
            case SortShape.Circle:
                path.AddCircle(0, 0, 0.9f);
                break;
            case SortShape.Square:
                path.AddRoundRect(new SKRect(-0.8f, -0.8f, 0.8f, 0.8f), 0.14f, 0.14f);
                break;
            case SortShape.Triangle:
                Polygon(path, (0, -0.9f), (0.95f, 0.75f), (-0.95f, 0.75f));
                break;
            case SortShape.Diamond:
                Polygon(path, (0, -1), (0.72f, 0), (0, 1), (-0.72f, 0));
                break;
            case SortShape.Star:
                Polygon(path, [.. Enumerable.Range(0, 10).Select(i => Around(i * 36 - 90, i % 2 == 0 ? 1 : 0.45f, 0.06f))]);
                break;
            case SortShape.Heart:
                path.MoveTo(0, 0.9f);
                path.CubicTo(-0.55f, 0.45f, -1, 0.1f, -1, -0.32f);
                path.CubicTo(-1, -0.95f, -0.25f, -1.02f, 0, -0.42f);
                path.CubicTo(0.25f, -1.02f, 1, -0.95f, 1, -0.32f);
                path.CubicTo(1, 0.1f, 0.55f, 0.45f, 0, 0.9f);
                path.Close();
                break;
            case SortShape.Hexagon:
                Polygon(path, [.. Enumerable.Range(0, 6).Select(i => Around(i * 60, 0.96f, 0))]);
                break;
            case SortShape.Crescent:
                path.MoveTo(0.42f, -0.86f);
                path.CubicTo(-0.45f, -1.1f, -1.02f, -0.5f, -0.98f, 0.08f);
                path.CubicTo(-0.92f, 0.78f, -0.2f, 1.1f, 0.62f, 0.76f);
                path.CubicTo(0.1f, 0.68f, -0.2f, 0.3f, -0.18f, -0.1f);
                path.CubicTo(-0.16f, -0.46f, 0.06f, -0.74f, 0.42f, -0.86f);
                path.Close();
                break;
            case SortShape.Cross:
                const float a = 0.34f;
                const float b = 0.9f;
                Polygon(path, (-a, -b), (a, -b), (a, -a), (b, -a), (b, a), (a, a), (a, b), (-a, b), (-a, a), (-b, a), (-b, -a), (-a, -a));
                break;
            default:
                path.AddOval(new SKRect(-1, -0.58f, 1, 0.58f));
                break;
        }

        return path.Detach();
    }

    private static (float X, float Y) Around(double degrees, float radius, float down)
    {
        var angle = degrees * Math.PI / 180;
        return ((float)Math.Cos(angle) * radius, ((float)Math.Sin(angle) * radius) + down);
    }

    private static void Polygon(SKPathBuilder path, params ReadOnlySpan<(float X, float Y)> points)
    {
        path.MoveTo(points[0].X, points[0].Y);
        foreach (var (x, y) in points[1..])
        {
            path.LineTo(x, y);
        }

        path.Close();
    }
}
