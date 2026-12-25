using Good.Sort.Core;
using Good.Sort.Storage;
using SkiaSharp;

namespace Good.Sort.Rendering;

/// <summary>The decoded pictures. They are decoded once and live as long as the app.</summary>
public sealed class BoardArt
{
    private readonly Dictionary<SortObject, SKImage> _sprites = [];

    public BoardArt(ContentLibrary content)
    {
        ArgumentNullException.ThrowIfNull(content);
        foreach (var (item, png) in content.Sprites)
        {
            if (SKImage.FromEncodedData(png) is { } image)
            {
                // The raster copy avoids decoding again for every frame.
                _sprites.Add(item, image.ToRasterImage(ensurePixelData: true));
            }
        }

        Light = new ScenePalette(content.Theme, dark: false);
        Dark = new ScenePalette(content.Theme, dark: true);
    }

    public ScenePalette Light { get; }

    public ScenePalette Dark { get; }

    public SKImage? SpriteOf(SortObject item) => _sprites.GetValueOrDefault(item);
}

/// <summary>Short words that are drawn on the board.</summary>
public sealed record BoardWords(string Color, string Shape, string Spare)
{
    public static BoardWords English { get; } = new("COLOR", "SHAPE", "SPARE");
}
