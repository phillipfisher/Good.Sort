namespace Good.Sort.Core;

/// <summary>The lowercase names used in files. They never change with the language.</summary>
public static class Names
{
    public static IReadOnlyList<SortMode> Modes { get; } = Enum.GetValues<SortMode>();

    public static IReadOnlyList<Difficulty> Difficulties { get; } = Enum.GetValues<Difficulty>();

    public static string Of<T>(T value)
        where T : struct, Enum => Table<T>.Names[Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture)];

    /// <summary>Exact match only. Numbers and other spellings are not names.</summary>
    public static bool TryParse<T>(string name, out T value)
        where T : struct, Enum
    {
        var index = Array.IndexOf(Table<T>.Names, name);
        value = index < 0 ? default : Table<T>.Values[index];
        return index >= 0;
    }

    private static class Table<T>
        where T : struct, Enum
    {
        public static readonly T[] Values = Enum.GetValues<T>();
#pragma warning disable CA1308 // The file format uses lowercase names.
        public static readonly string[] Names = [.. Enum.GetNames<T>().Select(n => n.ToLowerInvariant())];
#pragma warning restore CA1308
    }
}
