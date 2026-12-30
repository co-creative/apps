using System.Text.RegularExpressions;

namespace Validator;

/// <summary>What the kinds of numbers share to read a text.</summary>
internal static partial class Text
{
    /// <summary>The text without the spaces and punctuation that people write in numbers, in capitals.</summary>
    public static string Compact(string? text) => Punctuation().Replace(text ?? "", "").ToUpperInvariant();

    public static T Parse<T>(string text) where T : struct, INumber<T>
    {
        ArgumentNullException.ThrowIfNull(text);
        return T.Read(Compact(text), out var number) is { } error ? throw new FormatException(error) : number;
    }

    public static bool TryParse<T>(string? text, out T number) where T : struct, INumber<T> => T.Read(Compact(text), out number) is null;

    public static bool IsDigits(string text, params ReadOnlySpan<int> lengths) => lengths.Contains(text.Length) && text.All(char.IsAsciiDigit);

    public static string? WrongLength(string text, string what, int length) =>
        !text.All(char.IsAsciiDigit) ? $"{what} has only digits."
        : text.Length != length ? $"{what} has {length} digits, and this has {text.Length}."
        : null;

    public static string? WrongDigits(string found, string expected) =>
        found == expected ? null : $"The check digits are {found}, but the rest of the number needs {expected}. There is a typing error somewhere.";

    /// <summary>For a number with one check digit, at the end.</summary>
    public static string? WrongDigit(string number, Func<string, char> calculate) =>
        calculate(number[..^1]) is var expected && number[^1] == expected
            ? null
            : $"The check digit is {number[^1]}, but the rest of the number needs {expected}. There is a typing error somewhere.";

    [GeneratedRegex(@"[\s.,/+*_\-\u2010-\u2015\u200B\u200E\u200F\u202A-\u202E\u2060\uFEFF]")]
    private static partial Regex Punctuation();
}
