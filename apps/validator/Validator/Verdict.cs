namespace Validator;

/// <summary>Something to show about a number: what it says, or a way to write it.</summary>
public readonly record struct Line(string Label, string Value);

/// <summary>What is wrong with a text, or what the number in it says.</summary>
public readonly record struct Verdict(string? Error, IReadOnlyList<Line> Facts, IReadOnlyList<Line> Forms)
{
    public bool IsValid => Error is null;
}
