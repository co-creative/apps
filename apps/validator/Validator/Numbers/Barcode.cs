using System.Diagnostics.CodeAnalysis;

namespace Validator;

/// <summary>The number under the barcode of a product (GS1): EAN, UPC or GTIN.</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly record struct Barcode(string Value) : INumber<Barcode>
{
    public static string Name => "EAN / barcode";

    public static string Example => "5 412345 678908";

    public static string Checks => "The check digit of the EAN, UPC or GTIN of a product.";

    public IReadOnlyList<Line> Facts =>
        [new("Type", Value.Length switch { 8 => "EAN-8", 12 => "UPC-A", 13 => "EAN-13", _ => "GTIN-14 (a box or pallet)" })];

    public IReadOnlyList<Line> Forms => Value.Length == 14
        ? [new("Only digits", Value)]
        : [new("Only digits", Value), new("As GTIN-14", Value.PadLeft(14, '0'))];

    public static bool LooksLike(string compact) => Text.IsDigits(compact, 8, 12, 13, 14) && !Isbn.LooksLike(compact);

    public static string? Read(string compact, out Barcode number)
    {
        number = default;
        if (!Text.IsDigits(compact, 8, 12, 13, 14))
        {
            return "A barcode number has 8, 12, 13 or 14 digits.";
        }

        if (Text.WrongDigit(compact, CheckDigits.Gs1) is { } wrong)
        {
            return wrong;
        }

        number = new(compact);
        return null;
    }

    public static Barcode Parse(string s, IFormatProvider? provider = null) => Text.Parse<Barcode>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out Barcode result) => Text.TryParse(s, out result);

    public override string ToString() => Value is null ? "" : Forms[0].Value;
}
