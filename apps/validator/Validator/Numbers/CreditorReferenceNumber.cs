using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Net.Code.Qr;

namespace Validator;

/// <summary>An international creditor reference (ISO 11649).</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly partial record struct CreditorReferenceNumber(CreditorReference Value) : INumber<CreditorReferenceNumber>
{
    public static string Name => "Creditor reference";

    public static string Example => "RF18 5390 0754 7034";

    public static string Checks => "The check digits of the international reference (ISO 11649).";

    public IReadOnlyList<Line> Facts => [new("Reference of the payee", Value.Value[4..])];

    public IReadOnlyList<Line> Forms => [new("On paper", Value.ToString("F")), new("Electronic", Value.Value)];

    public static bool LooksLike(string compact) => Form().IsMatch(compact);

    public static string? Read(string compact, out CreditorReferenceNumber number)
    {
        number = default;
        if (!Form().IsMatch(compact))
        {
            return "A creditor reference has RF, two digits, and then 1 to 21 letters or digits.";
        }

        if (Text.WrongDigits(compact[2..4], CheckDigits.Iso97("RF", compact[4..])) is { } wrong)
        {
            return wrong;
        }

        number = new(new CreditorReference(compact));
        return null;
    }

    public static CreditorReferenceNumber Parse(string s, IFormatProvider? provider = null) => Text.Parse<CreditorReferenceNumber>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out CreditorReferenceNumber result) => Text.TryParse(s, out result);

    public override string ToString() => this == default ? "" : Forms[0].Value;

    [GeneratedRegex(@"^RF[0-9]{2}[A-Z0-9]{1,21}\z")]
    private static partial Regex Form();
}
