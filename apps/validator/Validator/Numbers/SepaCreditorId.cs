using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Validator;

/// <summary>The identifier of a company that collects direct debits (EPC262-08).</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly partial record struct SepaCreditorId(string Value) : INumber<SepaCreditorId>
{
    public static string Name => "SEPA creditor identifier";

    public static string Example => "DE98 ZZZ 0999 9999 999";

    public static string Checks => "Country and check digits of a company that collects direct debits. Not whether the company exists.";

    public IReadOnlyList<Line> Facts =>
    [
        new("Country", Countries.Iban[Value[..2]].Name),
        new("Business code", Value[4..7] == "ZZZ" ? "ZZZ (none)" : Value[4..7]),
        new("National identifier", Value[7..]),
    ];

    public IReadOnlyList<Line> Forms => [new("Identifier", Value)];

    public static bool LooksLike(string compact) => Form().IsMatch(compact) && !compact.StartsWith("RF") && compact[4..7] == "ZZZ";

    public static string? Read(string compact, out SepaCreditorId number)
    {
        number = default;
        if (!Form().IsMatch(compact))
        {
            return "A creditor identifier has two letters, two digits, three characters (usually ZZZ), and then 1 to 28 letters or digits.";
        }

        if (!Countries.Iban.ContainsKey(compact[..2]))
        {
            return $"{compact[..2]} isn't the code of a country with creditor identifiers.";
        }

        // The business code, the three characters after the check digits, doesn't count.
        if (Text.WrongDigits(compact[2..4], CheckDigits.Iso97(compact[..2], compact[7..])) is { } wrong)
        {
            return wrong;
        }

        number = new(compact);
        return null;
    }

    public static SepaCreditorId Parse(string s, IFormatProvider? provider = null) => Text.Parse<SepaCreditorId>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out SepaCreditorId result) => Text.TryParse(s, out result);

    public override string ToString() => Value is null ? "" : Forms[0].Value;

    [GeneratedRegex(@"^[A-Z]{2}[0-9]{2}[A-Z0-9]{3}[A-Z0-9]{1,28}\z")]
    private static partial Regex Form();
}
