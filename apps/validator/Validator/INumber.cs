namespace Validator;

/// <summary>A number that Net.Code.Identifiers doesn't have. Every kind is a record struct that only holds a valid number when it was parsed.</summary>
public interface INumber<TSelf> : IParsable<TSelf> where TSelf : struct, INumber<TSelf>
{
    static abstract string Name { get; }

    static abstract string Example { get; }

    /// <summary>What a valid number means, for the user.</summary>
    static abstract string Checks { get; }

    /// <summary>Whether a text (see <see cref="Text.Compact"/>) has the form of this kind, right or wrong.</summary>
    static abstract bool LooksLike(string compact);

    /// <summary>Reads a compact text. Returns what is wrong with it, or null when <paramref name="number"/> is the number.</summary>
    static abstract string? Read(string compact, out TSelf number);

    /// <summary>What can be read from the number, such as a country.</summary>
    IReadOnlyList<Line> Facts { get; }

    /// <summary>The ways to write the number. The first is the usual one.</summary>
    IReadOnlyList<Line> Forms { get; }
}
