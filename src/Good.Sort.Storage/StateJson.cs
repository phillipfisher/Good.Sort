using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Good.Sort.Core;

namespace Good.Sort.Storage;

/// <summary>player-state.schema.json version 1.</summary>
public static class StateJson
{
    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Reads and fully verifies a saved game. Moves are replayed; nothing in the file is trusted.</summary>
    public static PlayerState Parse(ReadOnlyMemory<byte> utf8, Guid? expectedProfile = null) => StrictJson.Read(utf8, root =>
    {
        root.Version(PlayerState.SchemaVersion);
        root.Object("schemaVersion", "profileId", "revision", "settings", "lastMode", "sessions", "progress", "frames");
        var settings = root.GetProperty("settings").Object("littleHands", "symbols", "haptics", "reducedMotion", "appearance", "dragEnabled");
        StrictJson.Check(settings.Bool("symbols"), "Symbols are always on.");
        var sessions = root.GetProperty("sessions").Object([.. Names.Modes.Select(Names.Of)]);
        var progress = root.GetProperty("progress").Object("authored", "generatedCompleted", "nextSeed");
        var completed = progress.GetProperty("generatedCompleted").Object([.. Names.Modes.Select(Names.Of)]);
        var seeds = progress.GetProperty("nextSeed").Object([.. Names.Modes.Select(Names.Of)]);
        var frames = root.GetProperty("frames").Object("earned", "equipped", "announced");
        var state = new PlayerState
        {
            ProfileId = root.Guid("profileId"),
            Revision = root.Integer("revision", 0, PlayerState.MaxRevision),
            Settings = new PlayerSettings(settings.Bool("littleHands"), settings.Bool("haptics"), settings.Name<ReducedMotion>("reducedMotion"), settings.Name<Appearance>("appearance"), settings.Bool("dragEnabled")),
            LastMode = root.GetProperty("lastMode").ValueKind == JsonValueKind.Null ? null : root.Name<SortMode>("lastMode"),
            Sessions = [.. Names.Modes.Select(m => ReadSession(sessions.GetProperty(Names.Of(m))))],
            Receipts = [.. progress.List("authored", 0, PlayerState.MaxReceipts, ReadReceipt)],
            GeneratedCompleted = [.. Names.Modes.Select(m => completed.Int(Names.Of(m)))],
            NextSeeds = [.. Names.Modes.SelectMany(m =>
            {
                var tiers = seeds.GetProperty(Names.Of(m)).Object([.. Names.Difficulties.Select(Names.Of)]);
                return Names.Difficulties.Select(d => (uint)tiers.Integer(Names.Of(d), 1, uint.MaxValue));
            })],
            EarnedFrames = ReadFrames(frames, "earned"),
            EquippedFrame = frames.GetProperty("equipped").ValueKind == JsonValueKind.Null ? null : ReadFrame(frames.GetProperty("equipped")),
            AnnouncedFrames = ReadFrames(frames, "announced"),
        };
        state.Verify(expectedProfile);
        return state;
    });

    /// <summary>The canonical bytes: sorted properties, no spaces and a line break at the end, as the reference tools write them.</summary>
    public static byte[] Write(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Verify();
        var buffer = new ArrayBufferWriter<byte>(16 * 1024);
        using (var json = new Utf8JsonWriter(buffer, WriterOptions))
        {
            json.WriteStartObject();
            json.WriteStartObject("frames");
            PuzzleJson.WriteIds(json, "announced", state.AnnouncedFrames);
            PuzzleJson.WriteIds(json, "earned", state.EarnedFrames);
            json.WriteString("equipped", state.EquippedFrame);
            json.WriteEndObject();
            json.WriteString("lastMode", state.LastMode is { } last ? Names.Of(last) : null);
            json.WriteString("profileId", state.ProfileId.ToString("D"));
            WriteProgress(json, state);
            json.WriteNumber("revision", state.Revision);
            json.WriteNumber("schemaVersion", PlayerState.SchemaVersion);
            json.WriteStartObject("sessions");
            foreach (var mode in SortedModes)
            {
                json.WritePropertyName(Names.Of(mode));
                WriteSession(json, state.SessionOf(mode));
            }

            json.WriteEndObject();
            json.WriteStartObject("settings");
            json.WriteString("appearance", Names.Of(state.Settings.Appearance));
            json.WriteBoolean("dragEnabled", state.Settings.DragEnabled);
            json.WriteBoolean("haptics", state.Settings.Haptics);
            json.WriteBoolean("littleHands", state.Settings.LittleHands);
            json.WriteString("reducedMotion", Names.Of(state.Settings.ReducedMotion));
            json.WriteBoolean("symbols", true);
            json.WriteEndObject();
            json.WriteEndObject();
        }

        buffer.Write("\n"u8);
        StrictJson.Check(buffer.WrittenCount <= StrictJson.MaxBytes, "The saved game is too large.");
        return buffer.WrittenSpan.ToArray();
    }

    private static IEnumerable<SortMode> SortedModes => Names.Modes.OrderBy(Names.Of, StringComparer.Ordinal);

    private static ImmutableArray<string> ReadFrames(JsonElement frames, string name) => [.. frames.List(name, 0, PlayerState.AllFrames.Count, ReadFrame)];

    private static string ReadFrame(JsonElement element)
    {
        var id = element.Id();
        StrictJson.Check(PlayerState.AllFrames.Contains(id), "A frame is not known.");
        return id;
    }

    private static Receipt ReadReceipt(JsonElement element)
    {
        element.Object("id", "revision", "mode", "difficulty", "bestMoves", "completedUtc");
        var text = element.Text("completedUtc", 40);
        string[] formats = ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];
        StrictJson.Check(DateTimeOffset.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var completed), "A date is not valid.");
        return new Receipt(element.Id("id"), element.Int("revision", 1), element.Name<SortMode>("mode"), element.Name<Difficulty>("difficulty"), element.Int("bestMoves", 1), completed);
    }

    private static GameSession? ReadSession(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        element.Object("puzzle", "attemptId", "base", "baseMoves", "history", "cursor", "hintsUsed", "status");
        var puzzle = PuzzleJson.Read(element.GetProperty("puzzle"));
        var ids = new List<string>();
        var items = element.List("base", 2, 16, container =>
        {
            container.Object("id", "items");
            ids.Add(container.Id("id"));
            return (IReadOnlyList<string>)container.List("items", 0, 80, i => i.Id());
        });
        StrictJson.Check(ids.SequenceEqual(puzzle.Containers.Select(c => c.Id)), "The containers do not match the puzzle.");
        var status = element.Text("status", 10);
        StrictJson.Check(status is "active" or "solved", "The status is not known.");
        return GameSession.Restore(
            puzzle,
            element.Guid("attemptId"),
            items,
            element.Int("baseMoves"),
            element.List("history", 0, GameSession.MaxHistory, PuzzleJson.ReadMove),
            element.Int("cursor", 0, GameSession.MaxHistory),
            element.Int("hintsUsed"),
            status == "solved");
    }

    private static void WriteProgress(Utf8JsonWriter json, PlayerState state)
    {
        json.WriteStartObject("progress");
        json.WriteStartArray("authored");
        foreach (var receipt in state.Receipts)
        {
            json.WriteStartObject();
            json.WriteNumber("bestMoves", receipt.BestMoves);
            json.WriteString("completedUtc", receipt.CompletedUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture));
            json.WriteString("difficulty", Names.Of(receipt.Difficulty));
            json.WriteString("id", receipt.Id);
            json.WriteString("mode", Names.Of(receipt.Mode));
            json.WriteNumber("revision", receipt.Revision);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteStartObject("generatedCompleted");
        foreach (var mode in SortedModes)
        {
            json.WriteNumber(Names.Of(mode), state.GeneratedCompleted[(int)mode]);
        }

        json.WriteEndObject();
        json.WriteStartObject("nextSeed");
        foreach (var mode in SortedModes)
        {
            json.WriteStartObject(Names.Of(mode));
            foreach (var difficulty in Names.Difficulties.OrderBy(Names.Of, StringComparer.Ordinal))
            {
                json.WriteNumber(Names.Of(difficulty), state.NextSeed(mode, difficulty));
            }

            json.WriteEndObject();
        }

        json.WriteEndObject();
        json.WriteEndObject();
    }

    private static void WriteSession(Utf8JsonWriter json, GameSession? session)
    {
        if (session is null)
        {
            json.WriteNullValue();
            return;
        }

        json.WriteStartObject();
        json.WriteString("attemptId", session.AttemptId.ToString("D"));
        json.WriteStartArray("base");
        for (var i = 0; i < session.Base.Count; i++)
        {
            json.WriteStartObject();
            json.WriteString("id", session.Puzzle.Containers[i].Id);
            PuzzleJson.WriteIds(json, "items", session.Rules.ItemsOf(session.Base, i));
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteNumber("baseMoves", session.BaseMoves);
        json.WriteNumber("cursor", session.Cursor);
        json.WriteNumber("hintsUsed", session.HintsUsed);
        PuzzleJson.WriteMoves(json, "history", session.History);
        json.WritePropertyName("puzzle");
        PuzzleJson.Write(json, session.Puzzle);
        json.WriteString("status", session.IsSolved ? "solved" : "active");
        json.WriteEndObject();
    }
}
