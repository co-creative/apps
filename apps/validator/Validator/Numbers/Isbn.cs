using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Validator;

/// <summary>The number of a book, of 10 or 13 digits.</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly partial record struct Isbn(string Value) : INumber<Isbn>
{
    public static string Name => "ISBN";

    public static string Example => "978-0-306-40615-7";

    public static string Checks => "The check digit, of 10 or 13 digits.";

    public IReadOnlyList<Line> Facts => [];

    // Only the numbers with 978 have an old form.
    public IReadOnlyList<Line> Forms => Value.StartsWith("978")
        ? [new("ISBN-13", Value), new("ISBN-10", With(CheckDigits.Isbn10, Value[3..12]))]
        : [new("ISBN-13", Value)];

    public static bool LooksLike(string compact) => OldForm().IsMatch(compact) || IsIsbn13(compact);

    public static string? Read(string compact, out Isbn number)
    {
        number = default;
        var isOld = OldForm().IsMatch(compact);
        if (!isOld && !IsIsbn13(compact))
        {
            return "An ISBN has 13 digits and starts with 978 or 979, or has 10 characters: digits, and sometimes an X at the end.";
        }

        if (Text.WrongDigit(compact, isOld ? CheckDigits.Isbn10 : CheckDigits.Gs1) is { } wrong)
        {
            return wrong;
        }

        // Kept as 13 digits, so the two ways to write one book are equal.
        number = new(isOld ? With(CheckDigits.Gs1, "978" + compact[..9]) : compact);
        return null;
    }

    public static Isbn Parse(string s, IFormatProvider? provider = null) => Text.Parse<Isbn>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out Isbn result) => Text.TryParse(s, out result);

    public override string ToString() => Value is null ? "" : Forms[0].Value;

    private static string With(Func<string, char> calculate, string digits) => digits + calculate(digits);

    // 979-0 is sheet music.
    private static bool IsIsbn13(string c) => Text.IsDigits(c, 13) && (c.StartsWith("978") || (c.StartsWith("979") && c[3] != '0'));

    [GeneratedRegex(@"^[0-9]{9}[0-9X]\z")]
    private static partial Regex OldForm();
}
