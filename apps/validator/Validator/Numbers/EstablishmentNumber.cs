using System.Diagnostics.CodeAnalysis;

namespace Validator;

/// <summary>The number of an establishment (a shop or an office) of a Belgian enterprise.</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly record struct EstablishmentNumber(string Value) : INumber<EstablishmentNumber>
{
    public static string Name => "Establishment number";

    public static string Example => "2.123.456.791";

    public static string Checks => "The check digits of a Belgian establishment unit. Not whether it exists.";

    public IReadOnlyList<Line> Facts => [];

    public IReadOnlyList<Line> Forms => [new("On paper", $"{Value[..1]}.{Value[1..4]}.{Value[4..7]}.{Value[7..]}"), new("Only digits", Value)];

    public static bool LooksLike(string compact) => Text.IsDigits(compact, 10) && compact[0] is >= '2' and <= '8';

    public static string? Read(string compact, out EstablishmentNumber number)
    {
        number = default;
        if (Text.WrongLength(compact, "A Belgian establishment number", 10) is { } length)
        {
            return length;
        }

        if (compact[0] is < '2' or > '8')
        {
            return "A Belgian establishment number starts with 2 to 8. An enterprise number starts with 0 or 1.";
        }

        if (Text.WrongDigits(compact[8..], CheckDigits.Complement97(compact[..8])) is { } wrong)
        {
            return wrong;
        }

        number = new(compact);
        return null;
    }

    public static EstablishmentNumber Parse(string s, IFormatProvider? provider = null) => Text.Parse<EstablishmentNumber>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out EstablishmentNumber result) => Text.TryParse(s, out result);

    public override string ToString() => Value is null ? "" : Forms[0].Value;
}
