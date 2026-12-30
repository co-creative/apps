using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Net.Code.Qr;

namespace Validator;

/// <summary>An international bank account number (ISO 13616), with the length of its country.</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly partial record struct IbanNumber(Iban Value) : INumber<IbanNumber>
{
    public static string Name => "IBAN";

    public static string Example => "BE71 0961 2345 6769";

    public static string Checks => "Country, length and check digits. Not whether the account exists.";

    public IReadOnlyList<Line> Facts
    {
        get
        {
            var iban = Value.ToString("N");
            var country = new Line("Country", Countries.Iban[iban[..2]].Name);
            return iban.StartsWith("BE")
                ? [country, new("Bank code", iban[4..7]), new("Old account number", $"{iban[4..7]}-{iban[7..14]}-{iban[14..]}")]
                : [country];
        }
    }

    public IReadOnlyList<Line> Forms => [new("On paper", Value.ToString("F")), new("Electronic", Value.ToString("N"))];

    public static bool LooksLike(string compact) => Form().IsMatch(compact) && !compact.StartsWith("RF") && !SepaCreditorId.LooksLike(compact);

    public static string? Read(string compact, out IbanNumber number)
    {
        number = default;
        if (!Form().IsMatch(compact))
        {
            return "An IBAN starts with two letters and two digits, and has only letters and digits.";
        }

        if (!Countries.Iban.TryGetValue(compact[..2], out var country))
        {
            return $"{compact[..2]} isn't the code of a country that uses IBANs.";
        }

        if (compact.Length != country.Length)
        {
            return $"An IBAN of {country.Name} has {country.Length} characters, and this has {compact.Length}.";
        }

        if (Text.WrongDigits(compact[2..4], CheckDigits.Iso97(compact[..2], compact[4..])) is { } wrong)
        {
            return wrong;
        }

        // The account number from before the IBAN has check digits of its own.
        if (compact.StartsWith("BE") && (!compact[4..].All(char.IsAsciiDigit) || compact[14..] != CheckDigits.Belgian97(compact[4..14])))
        {
            return "The check digits of the IBAN are right, but those of the Belgian account number in it (the last two) aren't.";
        }

        number = new(new Iban(compact));
        return null;
    }

    public static IbanNumber Parse(string s, IFormatProvider? provider = null) => Text.Parse<IbanNumber>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out IbanNumber result) => Text.TryParse(s, out result);

    public override string ToString() => this == default ? "" : Forms[0].Value;

    [GeneratedRegex(@"^[A-Z]{2}[0-9]{2}[A-Z0-9]+\z")]
    private static partial Regex Form();
}
