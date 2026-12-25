namespace Good.Sort.Core;

// The order of every enum is part of the generator: it matches the reference lists of Good.Sort.Content.

public enum SortMode
{
    Color,
    Shelf,
    Shape,
    Liquid,
    Mixed,
}

public enum Difficulty
{
    Beginner,
    Easy,
    Medium,
    Hard,
    Expert,
}

public enum SortColor
{
    Rose,
    Amber,
    Mint,
    Sky,
    Violet,
    Orange,
    Teal,
    Navy,
    Lime,
    Plum,
}

public enum SortShape
{
    Circle,
    Square,
    Triangle,
    Diamond,
    Star,
    Heart,
    Hexagon,
    Crescent,
    Cross,
    Oval,
}

public enum SortObject
{
    Apple,
    Pear,
    Leaf,
    Ball,
    Book,
    Cup,
    Boat,
    Kite,
    Flower,
    Shell,
}

public enum ContainerRole
{
    Stack,
    Source,
    Target,
    Buffer,
}

public enum PuzzleOrigin
{
    Authored,
    Generated,
}

public sealed record Kind(string Id, SortColor Color, SortShape Shape, SortObject Object);

/// <summary>What a labeled container wants: exactly one of a color or a shape.</summary>
public sealed record Goal(SortColor? Color, SortShape? Shape)
{
    public static Goal For(SortColor color) => new(color, null);

    public static Goal For(SortShape shape) => new(null, shape);

    public bool Accepts(Kind kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return Color is { } color ? kind.Color == color : kind.Shape == Shape;
    }
}

/// <summary>A container of the starting board. Items are kind IDs from bottom to top, or from left to right.</summary>
public sealed record Container(string Id, ContainerRole Role, int Capacity, Goal? Goal, IReadOnlyList<string> Items);

/// <summary>One atomic transfer. Index is the selected item in the source before the move.</summary>
public sealed record Move(string From, string To, int Index, int Count);

/// <summary>An immutable puzzle with the proof that it can be solved. The proof is not the shortest solution.</summary>
public sealed record Puzzle(
    string Id,
    int Revision,
    SortMode Mode,
    Difficulty Difficulty,
    string Label,
    PuzzleOrigin Origin,
    uint Seed,
    string ThemeId,
    int ThemeRevision,
    IReadOnlyList<Kind> Kinds,
    IReadOnlyList<Container> Containers,
    IReadOnlyList<Move> Solution)
{
    public const int SchemaVersion = 1;
    public const int GeneratorVersion = 1;
    public const int MaxProofMoves = 4096;
}

/// <summary>A puzzle, move or state that breaks the rules of the format.</summary>
public sealed class InvalidPuzzleException(string message) : Exception(message);
