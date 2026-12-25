using System.Text.Json;
using Good.Sort.Core;

namespace Good.Sort.Storage;

/// <summary>puzzle.schema.json and move.schema.json of Good.Sort.Content.</summary>
public static class PuzzleJson
{
    /// <summary>Reads and fully verifies a puzzle, including its solution.</summary>
    public static Puzzle Parse(ReadOnlyMemory<byte> utf8, int maxBytes = StrictJson.MaxBytes) => StrictJson.Read(utf8, element =>
    {
        var puzzle = Read(element);
        PuzzleValidator.Verify(puzzle);
        return puzzle;
    }, maxBytes);

    /// <summary>Reads the structure. The caller checks the meaning.</summary>
    public static Puzzle Read(JsonElement element)
    {
        element.Version(Puzzle.SchemaVersion);
        element.Object("schemaVersion", "id", "revision", "mode", "difficulty", "label", "origin", "generatorVersion", "seed", "themeId", "themeRevision", "kinds", "containers", "solution");
        if (element.Int("generatorVersion", 1) != Puzzle.GeneratorVersion)
        {
            throw new UnsupportedVersionException("This puzzle needs a newer version of Good Sort.");
        }

        return new Puzzle(
            element.Id("id"),
            element.Int("revision", 1),
            element.Name<SortMode>("mode"),
            element.Name<Difficulty>("difficulty"),
            element.Text("label", 80),
            element.Name<PuzzleOrigin>("origin"),
            (uint)element.Integer("seed", 1, uint.MaxValue),
            element.Id("themeId"),
            element.Int("themeRevision", 1),
            element.List("kinds", 2, 20, ReadKind),
            element.List("containers", 2, 16, ReadContainer),
            element.List("solution", 1, Puzzle.MaxProofMoves, ReadMove));
    }

    public static Move ReadMove(JsonElement element)
    {
        element.Object("from", "to", "index", "count");
        return new Move(element.Id("from"), element.Id("to"), element.Int("index", 0, 79), element.Int("count", 1, 6));
    }

    // Properties are written in alphabetical order, which is the canonical form of the reference tools.
    public static void Write(Utf8JsonWriter json, Puzzle puzzle)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(puzzle);
        json.WriteStartObject();
        json.WriteStartArray("containers");
        foreach (var container in puzzle.Containers)
        {
            json.WriteStartObject();
            json.WriteNumber("capacity", container.Capacity);
            json.WriteString("id", container.Id);
            WriteIds(json, "items", container.Items);
            json.WriteString("role", Names.Of(container.Role));
            if (container.Goal is { } goal)
            {
                json.WriteStartObject("target");
                json.WriteString("attribute", goal.Color is null ? "shape" : "color");
                json.WriteString("value", goal.Color is { } color ? Names.Of(color) : Names.Of(goal.Shape!.Value));
                json.WriteEndObject();
            }
            else
            {
                json.WriteNull("target");
            }

            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteString("difficulty", Names.Of(puzzle.Difficulty));
        json.WriteNumber("generatorVersion", Puzzle.GeneratorVersion);
        json.WriteString("id", puzzle.Id);
        json.WriteStartArray("kinds");
        foreach (var kind in puzzle.Kinds)
        {
            json.WriteStartObject();
            json.WriteString("color", Names.Of(kind.Color));
            json.WriteString("id", kind.Id);
            json.WriteString("object", Names.Of(kind.Object));
            json.WriteString("shape", Names.Of(kind.Shape));
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteString("label", puzzle.Label);
        json.WriteString("mode", Names.Of(puzzle.Mode));
        json.WriteString("origin", Names.Of(puzzle.Origin));
        json.WriteNumber("revision", puzzle.Revision);
        json.WriteNumber("schemaVersion", Puzzle.SchemaVersion);
        json.WriteNumber("seed", puzzle.Seed);
        WriteMoves(json, "solution", puzzle.Solution);
        json.WriteString("themeId", puzzle.ThemeId);
        json.WriteNumber("themeRevision", puzzle.ThemeRevision);
        json.WriteEndObject();
    }

    internal static void WriteMoves(Utf8JsonWriter json, string name, IReadOnlyList<Move> moves)
    {
        json.WriteStartArray(name);
        foreach (var move in moves)
        {
            json.WriteStartObject();
            json.WriteNumber("count", move.Count);
            json.WriteString("from", move.From);
            json.WriteNumber("index", move.Index);
            json.WriteString("to", move.To);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    internal static void WriteIds(Utf8JsonWriter json, string name, IEnumerable<string> ids)
    {
        json.WriteStartArray(name);
        foreach (var id in ids)
        {
            json.WriteStringValue(id);
        }

        json.WriteEndArray();
    }

    private static Kind ReadKind(JsonElement element)
    {
        element.Object("id", "color", "shape", "object");
        return new Kind(element.Id("id"), element.Name<SortColor>("color"), element.Name<SortShape>("shape"), element.Name<SortObject>("object"));
    }

    private static Container ReadContainer(JsonElement element)
    {
        element.Object("id", "role", "capacity", "target", "items");
        var target = element.GetProperty("target");
        Goal? goal = null;
        if (target.ValueKind != JsonValueKind.Null)
        {
            target.Object("attribute", "value");
            var attribute = target.Text("attribute", 10);
            StrictJson.Check(attribute is "color" or "shape", "A goal is not valid.");
            goal = attribute == "color" ? Goal.For(target.Name<SortColor>("value")) : Goal.For(target.Name<SortShape>("value"));
        }

        return new Container(element.Id("id"), element.Name<ContainerRole>("role"), element.Int("capacity", 1, 80), goal, element.List("items", 0, 80, i => i.Id()));
    }
}
