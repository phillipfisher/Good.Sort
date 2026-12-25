using Good.Sort.Core;
using Good.Sort.Storage;
using SkiaSharp;

namespace Good.Sort.Rendering;

/// <summary>The colors of a theme for one appearance.</summary>
public sealed class ScenePalette
{
    private readonly SKColor[] _items;
    private readonly SortShape[] _symbols;

    public ScenePalette(SortTheme theme, bool dark)
    {
        ArgumentNullException.ThrowIfNull(theme);
        var colors = dark ? theme.Dark : theme.Light;
        IsDark = dark;
        Surface = Opaque(colors.Surface);
        Panel = Opaque(colors.Panel);
        Ink = Opaque(colors.Ink);
        Muted = Opaque(colors.Muted);
        Outline = Opaque(colors.Outline);
        Accent = Opaque(colors.Accent);
        Selection = Opaque(colors.Selection);
        Success = Opaque(colors.Success);
        // The drawings on the toys stay the same in both appearances.
        ToyInk = Opaque(theme.Light.Ink);
        ToyPaper = Opaque(theme.Light.Panel);
        _items = [.. Enum.GetValues<SortColor>().Select(c => Opaque(theme.Colors[c]))];
        _symbols = [.. Enum.GetValues<SortColor>().Select(c => theme.Symbols[c])];
    }

    public bool IsDark { get; }

    public SKColor Surface { get; }

    public SKColor Panel { get; }

    public SKColor Ink { get; }

    public SKColor Muted { get; }

    public SKColor Outline { get; }

    public SKColor Accent { get; }

    public SKColor Selection { get; }

    public SKColor Success { get; }

    public SKColor ToyInk { get; }

    public SKColor ToyPaper { get; }

    public SKColor Of(SortColor color) => _items[(int)color];

    /// <summary>The mark that stands for a color, so that nothing depends on seeing it.</summary>
    public SortShape SymbolOf(SortColor color) => _symbols[(int)color];

    private static SKColor Opaque(uint rgb) => new(0xFF000000 | rgb);
}
