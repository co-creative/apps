using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Net.Code.Qr;

namespace Validator;

/// <summary>A business identifier code (ISO 9362), which identifies a bank.</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly partial record struct BicCode(Bic Value) : INumber<BicCode>
{
    public static string Name => "BIC";

    public static string Example => "GEBABEBB";

    public static string Checks => "The form and the country. A BIC has no check digits, so a typing error can go unnoticed.";

    public IReadOnlyList<Line> Facts =>
    [
        new("Bank", Value.Value[..4]),
        new("Country", Countries.Iban.TryGetValue(Value.Value[4..6], out var country) ? country.Name : Value.Value[4..6]),
        new("Branch", Value.Value.Length == 8 || Value.Value.EndsWith("XXX") ? "head office" : Value.Value[8..]),
    ];

    public IReadOnlyList<Line> Forms => [new("BIC", Value.Value)];

    public static bool LooksLike(string compact) => Form().IsMatch(compact);

    public static string? Read(string compact, out BicCode number)
    {
        number = default;
        if (!Form().IsMatch(compact))
        {
            return "A BIC has 8 or 11 characters: 4 letters for the bank, 2 for the country, 2 letters or digits for the place, and sometimes 3 for the branch.";
        }

        if (!Bic.TryParse(compact, out var bic))
        {
            return $"The country ({compact[4..6]}) or the place ({compact[6..8]}) in this BIC doesn't exist.";
        }

        number = new(bic);
        return null;
    }

    public static BicCode Parse(string s, IFormatProvider? provider = null) => Text.Parse<BicCode>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out BicCode result) => Text.TryParse(s, out result);

    public override string ToString() => this == default ? "" : Forms[0].Value;

    [GeneratedRegex(@"^[A-Z]{6}[A-Z0-9]{2}(?:[A-Z0-9]{3})?\z")]
    private static partial Regex Form();
}
