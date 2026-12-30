using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Net.Code.Qr;

namespace Validator;

/// <summary>A Belgian structured communication (OGM/VCS).</summary>
/// <param name="Value">The number without punctuation. Use <see cref="Parse"/> to check a text: the constructor doesn't.</param>
public readonly partial record struct StructuredReference(BelgianStructuredCommunication Value) : INumber<StructuredReference>
{
    public static string Name => "Structured reference";

    public static string Example => "+++090/9337/55493+++";

    public static string Checks => "The check digits of a Belgian structured communication (OGM/VCS).";

    public IReadOnlyList<Line> Facts => [];

    public IReadOnlyList<Line> Forms => [new("On paper", Value.ToString("F")), new("Only digits", Value.ToString("N"))];

    public static bool LooksLike(string compact) => Text.IsDigits(compact, 12);

    public static string? Read(string compact, out StructuredReference number)
    {
        number = default;
        if ((Text.WrongLength(compact, "A structured reference", 12) ?? Text.WrongDigits(compact[10..], CheckDigits.Belgian97(compact[..10]))) is { } wrong)
        {
            return wrong;
        }

        number = new(new BelgianStructuredCommunication(long.Parse(compact[..10])));
        return null;
    }

    public static StructuredReference Parse(string s, IFormatProvider? provider = null) => Text.Parse<StructuredReference>(s);

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out StructuredReference result) => Text.TryParse(s, out result);

    public override string ToString() => this == default ? "" : Forms[0].Value;

    /// <summary>Whether a text as it was typed can only be a structured reference.</summary>
    public static bool IsNotation(string? text) => Notation().IsMatch(text ?? "");

    [GeneratedRegex(@"^\s*(?:[+*]{3}|[0-9]{3}/[0-9]{4}/)")]
    private static partial Regex Notation();
}
