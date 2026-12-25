using System.Text.Json;
using System.Text.RegularExpressions;
using Good.Sort.Core;

namespace Good.Sort.Storage;

/// <summary>Colors as 0xRRGGBB.</summary>
public sealed record ThemeColors(uint Surface, uint Panel, uint Ink, uint Muted, uint Outline, uint Accent, uint Selection, uint Success);

/// <summary>theme.schema.json: the palette, and the symbol that stands for each color.</summary>
public sealed partial record SortTheme(
    string Id,
    int Revision,
    string Title,
    ThemeColors Light,
    ThemeColors Dark,
    IReadOnlyDictionary<SortColor, uint> Colors,
    IReadOnlyDictionary<SortColor, SortShape> Symbols,
    IReadOnlyDictionary<SortObject, string> Labels)
{
    public static SortTheme Parse(ReadOnlyMemory<byte> utf8) => StrictJson.Read(utf8, root =>
    {
        root.Version(1);
        root.Object("schemaVersion", "id", "revision", "title", "light", "dark", "colors", "colorSymbols", "objectLabels");
        var symbols = Map<SortColor, SortShape>(root.GetProperty("colorSymbols"), (e, name) => e.Name<SortShape>(name));
        StrictJson.Check(symbols.Values.Distinct().Count() == symbols.Count, "Two colors have the same symbol.");
        return new SortTheme(
            root.Id("id"),
            root.Int("revision", 1),
            root.Text("title", 80),
            ReadColors(root.GetProperty("light")),
            ReadColors(root.GetProperty("dark")),
            Map<SortColor, uint>(root.GetProperty("colors"), Color),
            symbols,
            Map<SortObject, string>(root.GetProperty("objectLabels"), (e, name) => e.Text(name, 32)));
    });

    private static ThemeColors ReadColors(JsonElement e)
    {
        e.Object("surface", "panel", "ink", "muted", "outline", "accent", "selection", "success");
        return new ThemeColors(Color(e, "surface"), Color(e, "panel"), Color(e, "ink"), Color(e, "muted"), Color(e, "outline"), Color(e, "accent"), Color(e, "selection"), Color(e, "success"));
    }

    private static Dictionary<TKey, TValue> Map<TKey, TValue>(JsonElement element, Func<JsonElement, string, TValue> read)
        where TKey : struct, Enum
    {
        element.Object([.. Enum.GetValues<TKey>().Select(Names.Of)]);
        return Enum.GetValues<TKey>().ToDictionary(key => key, key => read(element, Names.Of(key)));
    }

    private static uint Color(JsonElement element, string name)
    {
        var text = element.Text(name, 7);
        StrictJson.Check(ColorPattern().IsMatch(text), "A color is not valid.");
        return Convert.ToUInt32(text[1..], 16);
    }

    [GeneratedRegex(@"^#[0-9A-F]{6}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ColorPattern();
}
