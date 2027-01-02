using System.Diagnostics.CodeAnalysis;

namespace Validator;

/// <summary>The number of a payment card (ISO 7812).</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly record struct CardNumber(string Value) : INumber<CardNumber>
{
    public static string Name => "Payment card";

    public static string Example => "4111 1111 1111 1111";

    public static string Checks => "The check digit. Not whether the card exists or still works.";

    public IReadOnlyList<Line> Facts => [new("Network", Network ?? "not known")];

    public IReadOnlyList<Line> Forms => [new("On the card", Spaced), new("Only digits", Value)];

    public static bool LooksLike(string compact) => Text.IsDigits(compact, 15, 16, 17, 18, 19) && !NumberKind.LooksLikeEnergyMeter(compact);

    public static string? Read(string compact, out CardNumber number)
    {
        number = default;
        if (!Text.IsDigits(compact, 13, 14, 15, 16, 17, 18, 19))
        {
            return "A card number has 13 to 19 digits.";
        }

        if (Text.WrongDigit(compact, CheckDigits.Luhn) is { } wrong)
        {
            return wrong;
        }

        number = new(compact);
        return null;
    }

    public static CardNumber Parse(string s, IFormatProvider? provider = null) => Text.Parse<CardNumber>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out CardNumber result) => Text.TryParse(s, out result);

    public override string ToString() => Value is null ? "" : Forms[0].Value;

    private const string Amex = "American Express";

    private string Spaced => Network == Amex
        ? $"{Value[..4]} {Value[4..10]} {Value[10..]}"
        : string.Join(' ', Value.Chunk(4).Select(part => new string(part)));

    private string? Network => (Value.Length, int.Parse(Value[..4])) switch
    {
        (13 or 16 or 19, >= 4000 and <= 4999) => "Visa",
        (16, (>= 5100 and <= 5599) or (>= 2221 and <= 2720)) => "Mastercard",
        (15, (>= 3400 and <= 3499) or (>= 3700 and <= 3799)) => Amex,
        (_, 6703) => "Bancontact",
        (_, 5018 or 5020 or 5038 or 5893 or 6304 or 6759 or 6761 or 6762 or 6763) => "Maestro",
        _ => null,
    };
}
