namespace Good.Sort.Core;

/// <summary>
/// An immutable board position: for every container of the puzzle, in puzzle order, the index of each item's kind.
/// It is only meaningful together with the <see cref="Rules"/> of its puzzle.
/// </summary>
public sealed class Board : IEquatable<Board>
{
    private readonly byte[][] _stacks;

    internal Board(byte[][] stacks) => _stacks = stacks;

    public int Count => _stacks.Length;

    public int Total => _stacks.Sum(s => s.Length);

    public ReadOnlySpan<byte> this[int container] => _stacks[container];

    public int Length(int container) => _stacks[container].Length;

    public bool Equals(Board? other)
    {
        if (other is null || other._stacks.Length != _stacks.Length)
        {
            return false;
        }

        for (var i = 0; i < _stacks.Length; i++)
        {
            if (!_stacks[i].AsSpan().SequenceEqual(other._stacks[i]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as Board);

    public override int GetHashCode()
    {
        var hash = default(HashCode);
        foreach (var stack in _stacks)
        {
            hash.AddBytes(stack);
            hash.Add(stack.Length);
        }

        return hash.ToHashCode();
    }

    /// <summary>Moves the items [index - count + 1, index] to the end of another container, keeping their order.</summary>
    internal Board Transfer(int from, int to, int index, int count)
    {
        var start = index - count + 1;
        var source = _stacks[from];
        var target = _stacks[to];
        var rest = new byte[source.Length - count];
        source.AsSpan(0, start).CopyTo(rest);
        source.AsSpan(index + 1).CopyTo(rest.AsSpan(start));
        var grown = new byte[target.Length + count];
        target.CopyTo(grown, 0);
        source.AsSpan(start, count).CopyTo(grown.AsSpan(target.Length));
        var stacks = (byte[][])_stacks.Clone();
        stacks[from] = rest;
        stacks[to] = grown;
        return new Board(stacks);
    }
}
