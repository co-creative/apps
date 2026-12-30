using System.Diagnostics.CodeAnalysis;

namespace Validator;

/// <summary>The EAN code of a Belgian connection for electricity or gas.</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly record struct EnergyMeterEan(string Value) : INumber<EnergyMeterEan>
{
    public static string Name => "Energy meter (EAN)";

    public static string Example => "541448 820000 123455";

    public static string Checks => "The check digit of a Belgian EAN code for electricity or gas. Not whether the connection exists.";

    public IReadOnlyList<Line> Facts => [];

    public IReadOnlyList<Line> Forms => [new("Only digits", Value)];

    public static bool LooksLike(string compact) => Text.IsDigits(compact, 18) && compact.StartsWith("54");

    public static string? Read(string compact, out EnergyMeterEan number)
    {
        number = default;
        if (Text.WrongLength(compact, "The EAN code of an energy meter", 18) is { } length)
        {
            return length;
        }

        if (!compact.StartsWith("54"))
        {
            return "The EAN code of a Belgian energy meter starts with 54.";
        }

        if (Text.WrongDigit(compact, CheckDigits.Gs1) is { } wrong)
        {
            return wrong;
        }

        number = new(compact);
        return null;
    }

    public static EnergyMeterEan Parse(string s, IFormatProvider? provider = null) => Text.Parse<EnergyMeterEan>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out EnergyMeterEan result) => Text.TryParse(s, out result);

    public override string ToString() => Value is null ? "" : Forms[0].Value;
}
