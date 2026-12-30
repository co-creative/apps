using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Validator;

/// <summary>A Belgian enterprise number, also used as VAT number.</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly partial record struct EnterpriseNumber(string Value) : INumber<EnterpriseNumber>
{
    public static string Name => "Enterprise or VAT number";

    public static string Example => "BE 0202.239.951";

    public static string Checks => "The check digits of a Belgian number. Not whether the company exists or has to pay VAT.";

    public IReadOnlyList<Line> Facts => [];

    public IReadOnlyList<Line> Forms =>
    [
        new("Enterprise number", Dotted),
        new("VAT number", $"BE {Dotted}"),
        new("Electronic", $"BE{Value}"),
        new("Peppol ID", $"0208:{Value}"),
    ];

    private string Dotted => $"{Value[..4]}.{Value[4..7]}.{Value[7..]}";

    public static bool LooksLike(string compact) => Form().IsMatch(compact);

    public static string? Read(string compact, out EnterpriseNumber number)
    {
        number = default;
        var digits = compact.StartsWith("BE") ? compact[2..] : compact;
        // Older numbers were written without the 0 in front.
        if (Text.IsDigits(digits, 9))
        {
            digits = "0" + digits;
        }

        if (Text.WrongLength(digits, "A Belgian enterprise number", 10) is { } length)
        {
            return length;
        }

        if (digits[0] is not ('0' or '1'))
        {
            return "A Belgian enterprise number starts with 0 or 1. This can be an establishment number.";
        }

        if (Text.WrongDigits(digits[8..], CheckDigits.Complement97(digits[..8])) is { } wrong)
        {
            return wrong;
        }

        number = new(digits);
        return null;
    }

    public static EnterpriseNumber Parse(string s, IFormatProvider? provider = null) => Text.Parse<EnterpriseNumber>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out EnterpriseNumber result) => Text.TryParse(s, out result);

    public override string ToString() => Value is null ? "" : Forms[0].Value;

    [GeneratedRegex(@"^(?:BE[0-9]{9,10}|[01][0-9]{9}|[2-9][0-9]{8})\z")]
    private static partial Regex Form();
}
