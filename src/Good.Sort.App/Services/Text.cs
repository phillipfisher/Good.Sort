using System.Globalization;
using Good.Sort.Core;
using Good.Sort.Rendering;

namespace Good.Sort.App.Services;

/// <summary>Names and sentences about boards, for labels and screen readers.</summary>
public static class Text
{
    public static string Format(string format, params object[] values) => string.Format(CultureInfo.CurrentCulture, format, values);

    /// <summary>The name of a color, shape, object, mode or difficulty.</summary>
    public static string Of<T>(T value)
        where T : struct, Enum => S.ResourceManager.GetString(typeof(T).Name + value, S.Culture) ?? value.ToString();

    public static string RuleOf(SortMode mode) => S.ResourceManager.GetString("Rule" + mode, S.Culture)!;

    public static string HelpOf(SortMode mode) => S.ResourceManager.GetString("Help" + mode, S.Culture)!;

    /// <summary>"Easy 2" for starters; generated puzzles have a number of their own.</summary>
    public static string NameOf(Puzzle puzzle)
    {
        ArgumentNullException.ThrowIfNull(puzzle);
        return puzzle.Origin == PuzzleOrigin.Generated
            ? Format(S.PuzzleGenerated, Of(puzzle.Difficulty), puzzle.Seed)
            : Format(S.PuzzleStarter, Of(puzzle.Difficulty), int.Parse(puzzle.Id.AsSpan(puzzle.Id.LastIndexOf('-') + 1), CultureInfo.InvariantCulture));
    }

    public static string ItemName(Rules rules, byte item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var kind = rules.KindOf(item);
        return rules.Mode switch
        {
            SortMode.Color or SortMode.Liquid => Of(kind.Color),
            SortMode.Shelf => Of(kind.Object),
            _ => Format(S.ColoredShape, Of(kind.Color), Of(kind.Shape)),
        };
    }

    public static string ContainerName(Rules rules, int container)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var definition = rules.Puzzle.Containers[container];
        var number = container + 1;
        return rules.Mode switch
        {
            SortMode.Color => Format(S.Tube, number),
            SortMode.Liquid => Format(S.Jar, number),
            SortMode.Shelf => Format(S.Shelf, number),
            SortMode.Shape => definition.Goal?.Shape is { } shape ? Format(S.ShapeOutline, Of(shape)) : S.Tray,
            _ => definition.Goal is not { } goal ? Format(S.SpareBin, number) : goal.Color is { } color ? Format(S.ColorBin, number, Of(color)) : Format(S.ShapeBin, number, Of(goal.Shape!.Value)),
        };
    }

    /// <summary>Everything about one place of the board that can be seen there.</summary>
    public static string Describe(BoardScene scene, BoardSpot spot)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var rules = scene.Rules!;
        var board = scene.Board!;
        var parts = new List<string>();
        var length = board.Length(spot.Container);
        if (rules.AnyItemMoves && spot.Index >= 0)
        {
            parts.Add(ItemName(rules, board[spot.Container][spot.Index]));
            parts.Add(Format(S.PositionIn, ContainerName(rules, spot.Container), spot.Index + 1));
            if (scene.Selection == spot)
            {
                parts.Add(S.StateSelected);
            }

            return string.Join(", ", parts);
        }

        parts.Add(ContainerName(rules, spot.Container));
        parts.Add(Format(S.CountOf, length, rules.Puzzle.Containers[spot.Container].Capacity));
        if (length == 0)
        {
            parts.Add(S.StateEmpty);
        }
        else if (!rules.AnyItemMoves)
        {
            var names = new List<string>();
            for (var i = length - 1; i >= 0; i--)
            {
                names.Add(ItemName(rules, board[spot.Container][i]));
            }

            parts.Add(Format(S.FromTop, string.Join(", ", names)));
        }

        if (rules.IsComplete(board, spot.Container))
        {
            parts.Add(S.StateSorted);
        }

        if (scene.Selection?.Container == spot.Container && !rules.AnyItemMoves)
        {
            parts.Add(S.StateSelected);
        }
        else if (scene.IsLegalTarget(spot.Container))
        {
            parts.Add(S.StateCanGoHere);
        }

        return string.Join(", ", parts);
    }

    public static string Why(MoveProblem problem, SortMode mode) => problem switch
    {
        MoveProblem.Full => S.WhyFull,
        MoveProblem.DifferentTop => mode == SortMode.Liquid ? S.WhyLiquid : S.WhyColor,
        MoveProblem.WrongShape => S.WhyShape,
        _ => S.WhyOther,
    };
}
