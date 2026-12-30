using System.Diagnostics.CodeAnalysis;

namespace Validator;

/// <summary>A Belgian national register number, or a BIS number for someone who isn't in the register.</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly record struct NationalRegisterNumber(string Value) : INumber<NationalRegisterNumber>
{
    public static string Name => "National register number";

    public static string Example => "85.07.30-033.28";

    public static string Checks => "The date and the check digits of a Belgian number, BIS numbers too.";

    public IReadOnlyList<Line> Facts =>
    [
        new("Type", Bis == 0 ? "national register number" : "BIS number"),
        new("Born", Month == 0 ? $"{Year}, date not known" : Day == 0 ? $"{Month:00}/{Year}, day not known" : $"{Day:00}/{Month:00}/{Year}"),
        new("Registered sex", Bis == 20 ? "not known" : Sequence % 2 == 1 ? "male" : "female"),
    ];

    public IReadOnlyList<Line> Forms =>
        [new("On paper", $"{Value[..2]}.{Value[2..4]}.{Value[4..6]}-{Value[6..9]}.{Value[9..]}"), new("Only digits", Value)];

    public static bool LooksLike(string compact) => Text.IsDigits(compact, 11);

    public static string? Read(string compact, out NationalRegisterNumber number)
    {
        number = default;
        if (Text.WrongLength(compact, "A national register number", 11) is { } length)
        {
            return length;
        }

        var parsed = new NationalRegisterNumber(compact);
        if (parsed.Century is null)
        {
            return $"The check digits are {compact[9..]}, but the other digits need {CheckDigits.Complement97(compact[..9])} (born before 2000) or {CheckDigits.Complement97("2" + compact[..9])} (from 2000).";
        }

        if (!parsed.HasPossibleDate)
        {
            return "The check digits are right, but the first six digits aren't a possible date of birth.";
        }

        if (parsed.Sequence is 0 or 999)
        {
            return "The check digits are right, but the number after the date is from 001 to 998.";
        }

        number = parsed;
        return null;
    }

    public static NationalRegisterNumber Parse(string s, IFormatProvider? provider = null) => Text.Parse<NationalRegisterNumber>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out NationalRegisterNumber result) => Text.TryParse(s, out result);

    public override string ToString() => Value is null ? "" : Forms[0].Value;

    // The check digits say the century: from 2000 they are calculated with a 2 in front.
    private int? Century =>
        Value[9..] == CheckDigits.Complement97(Value[..9]) ? 1900
        : Value[9..] == CheckDigits.Complement97("2" + Value[..9]) ? 2000
        : null;

    private int Year => Century!.Value + int.Parse(Value[..2]);

    // A BIS number has 20 or 40 added to the month. With 20 the sex wasn't known.
    private int Bis => int.Parse(Value[2..4]) / 20 * 20;

    // The month and the day are 0 when they aren't known.
    private int Month => int.Parse(Value[2..4]) % 20;

    private int Day => int.Parse(Value[4..6]);

    private int Sequence => int.Parse(Value[6..9]);

    private bool HasPossibleDate =>
        Bis <= 40 && Month <= 12 && (Month == 0 || Day <= DateTime.DaysInMonth(Year, Month))
        && new DateTime(Year, Math.Max(Month, 1), Month == 0 ? 1 : Math.Max(Day, 1)) <= DateTime.Today;
}
