using System.Text.RegularExpressions;
using Net.Code.Identifiers;
using Net.Code.Identifiers.Belgium;
using Net.Code.Identifiers.Gs1;

namespace Validator;

/// <summary>A type of number as a value, to put all of them in one list.</summary>
public readonly partial record struct NumberKind(string Name, string Example, string Checks, Func<string, bool> LooksLike, Func<string, Verdict> Check)
{
    private const string StructuredReference = "Structured reference";

    /// <summary>All kinds, in the order in which the results are shown.</summary>
    public static IReadOnlyList<NumberKind> All { get; } =
    [
        Of<Iban>("IBAN", "BE71 0961 2345 6769", "Country, length and check digits. Not whether the account exists.",
            c => IbanForm().IsMatch(c) && !c.StartsWith("RF") && !SepaCreditorId.LooksLike(c), Iban.TryParse,
            n => [new("On paper", $"{n:F}"), new("Electronic", n.Value)],
            n => n.CountryCode == "BE"
                ? [Country(n.CountryCode), new("Bank code", n.Value[4..7]), new("Old account number", $"{n.Value[4..7]}-{n.Value[7..14]}-{n.Value[14..]}")]
                : [Country(n.CountryCode)],
            WrongAccount),
        Of<Bic>("BIC", "GEBABEBB", "The form and the country. A BIC has no check digits, so a typing error can go unnoticed.",
            BicForm().IsMatch, Bic.TryParse,
            n => [new("BIC", n.Value)],
            n => [new("Bank", n.PartyPrefix), Country(n.CountryCode), new("Branch", n.BranchCode ?? "head office")]),
        Of<StructuredCommunication>(StructuredReference, "+++090/9337/55493+++", "The check digits of a Belgian structured communication (OGM/VCS).",
            c => Text.IsDigits(c, 12), StructuredCommunication.TryParse,
            n => [new("On paper", $"{n:F}"), new("Only digits", n.Value)]),
        Of<CreditorReference>("Creditor reference", "RF18 5390 0754 7034", "The check digits of the international reference (ISO 11649).",
            CreditorReferenceForm().IsMatch, CreditorReference.TryParse,
            n => [new("On paper", $"{n:F}"), new("Electronic", n.Value)],
            n => [new("Reference of the payee", n.Reference)]),
        Of<SepaCreditorId>(),
        Of<EnterpriseNumber>("Enterprise or VAT number", "BE 0202.239.951", "The check digits of a Belgian number. Not whether the company exists or has to pay VAT.",
            EnterpriseForm().IsMatch, EnterpriseNumber.TryParse,
            n => [new("Enterprise number", $"{n:F}"), new("VAT number", $"BE {n:F}"), new("Electronic", $"{n:V}"), new("Peppol ID", $"0208:{n.Value}")]),
        Of<EstablishmentNumber>("Establishment number", "2.123.456.791", "The check digits of a Belgian establishment unit. Not whether it exists.",
            c => Text.IsDigits(c, 10) && c[0] is >= '2' and <= '8', EstablishmentNumber.TryParse,
            n => [new("On paper", $"{n:F}"), new("Only digits", n.Value)]),
        Of<NationalRegisterNumber>("National register number", "85.07.30-033.28", "The date and the check digits of a Belgian number, BIS numbers too.",
            c => Text.IsDigits(c, 11), NationalRegisterNumber.TryParse,
            n => [new("On paper", $"{n:F}"), new("Only digits", n.Value)],
            n => [new("Type", n.IsBis ? "BIS number" : "national register number"), new("Born", Born(n)), new("Registered sex", Sex(n))],
            n => n.BirthDate > DateOnly.FromDateTime(DateTime.Today) ? "The check digits are right, but the date of birth is in the future." : null),
        Of<CardNumber>(),
        Of<Gtin>("EAN / barcode", "5 412345 678908", "The check digit of the EAN, UPC or GTIN of a product.",
            c => Text.IsDigits(c, 8, 12, 13, 14) && !LooksLikeIsbn(c), Gtin.TryParse,
            n => $"{n:F}" == n.Value ? [new("Only digits", n.Value)] : [new("Only digits", $"{n:F}"), new("As GTIN-14", n.Value)],
            n => [new("Type", $"{n:F}".Length switch { 8 => "EAN-8", 12 => "UPC-A", 13 => "EAN-13", _ => "GTIN-14 (a box or pallet)" })]),
        Of<Gsrn>("Energy meter (EAN)", "541448 820000 123455", "The check digit of a Belgian EAN code for electricity or gas. Not whether the connection exists.",
            LooksLikeEnergyMeter, Gsrn.TryParse,
            n => [new("Only digits", n.Value)],
            alsoWrong: n => n.Value.StartsWith("54") ? null : "The EAN code of a Belgian energy meter starts with 54."),
        Of<Isbn>("ISBN", "978-0-306-40615-7", "The check digit, of 10 or 13 digits.",
            LooksLikeIsbn, Isbn.TryParse,
            n => n.Value.StartsWith("978") ? [new("ISBN-13", n.Value), new("ISBN-10", $"{n:10}")] : [new("ISBN-13", n.Value)]),
    ];

    /// <summary>Checks a text as the kinds it can be. When it is valid as one of them, the others are left out.</summary>
    public static IReadOnlyList<(NumberKind Kind, Verdict Verdict)> Detect(string? text)
    {
        var compact = Text.Compact(text);
        // +++090/9337/... is never another number of 12 digits.
        var isReference = ReferenceNotation().IsMatch(text ?? "");
        var found = All.Where(k => isReference ? k.Name == StructuredReference : k.LooksLike(compact))
            .Select(k => (Kind: k, Verdict: k.Check(compact)))
            .ToList();
        return found.Any(f => f.Verdict.IsValid) ? [.. found.Where(f => f.Verdict.IsValid)] : found;
    }

    /// <summary>Whether a text is a Belgian EAN code for energy, right or wrong: no card number then.</summary>
    internal static bool LooksLikeEnergyMeter(string compact) => Text.IsDigits(compact, 18) && compact.StartsWith("54");

    private delegate bool TryParse<T>(string? text, out T number, out IdentifierError? error);

    /// <summary>A number of Net.Code.Identifiers.</summary>
    /// <param name="alsoWrong">What this app refuses and the library doesn't.</param>
    private static NumberKind Of<T>(string name, string example, string checks, Func<string, bool> looksLike, TryParse<T> tryParse,
        Func<T, IReadOnlyList<Line>> forms, Func<T, IReadOnlyList<Line>>? facts = null, Func<T, string?>? alsoWrong = null) =>
        new(name, example, checks, looksLike, compact =>
            !tryParse(compact, out var number, out var error) ? new(Explain(error!), [], [])
            : alsoWrong?.Invoke(number) is { } wrong ? new(wrong, [], [])
            : new(null, facts?.Invoke(number) ?? [], forms(number)));

    /// <summary>A number that only this app has.</summary>
    private static NumberKind Of<T>() where T : struct, INumber<T> => new(T.Name, T.Example, T.Checks, T.LooksLike,
        compact => T.Read(compact, out var number) is { } error ? new(error, [], []) : new(null, number.Facts, number.Forms));

    private static string Explain(IdentifierError error) =>
        error.Code == IdentifierErrorCode.WrongCheckDigits ? $"{error.Message} There is a typing error somewhere." : error.Message;

    private static Line Country(string code) => new("Country", Countries.Iban.GetValueOrDefault(code, code));

    // The account number from before the IBAN has check digits of its own.
    private static string? WrongAccount(Iban iban) =>
        iban.CountryCode == "BE" && iban.Value[14..] != CheckDigits.Belgian97(iban.Value[4..14])
            ? "The check digits of the IBAN are right, but those of the Belgian account number in it (the last two) aren't."
            : null;

    private static string Born(NationalRegisterNumber number)
    {
        if (number.BirthDate is { } date)
        {
            return $"{date:dd/MM/yyyy}";
        }

        // The check digits say the century: before 2000 they are 97 minus the remainder of the first nine digits.
        var value = number.Value;
        var year = (97 - int.Parse(value[..9]) % 97 == int.Parse(value[9..]) ? "19" : "20") + value[..2];
        var month = int.Parse(value[2..4]) % 20;
        return month == 0 ? $"{year}, date not known" : $"{month:00}/{year}, day not known";
    }

    // A BIS number has 20 added to the month when the sex wasn't known, and 40 when it was.
    private static string Sex(NationalRegisterNumber number) =>
        number.Value[2] is '2' or '3' ? "not known" : int.Parse(number.Value[6..9]) % 2 == 1 ? "male" : "female";

    // 979-0 is sheet music.
    private static bool LooksLikeIsbn(string c) =>
        OldIsbnForm().IsMatch(c) || (Text.IsDigits(c, 13) && (c.StartsWith("978") || (c.StartsWith("979") && c[3] != '0')));

    [GeneratedRegex(@"^[A-Z]{2}[0-9]{2}[A-Z0-9]+\z")]
    private static partial Regex IbanForm();

    [GeneratedRegex(@"^[A-Z]{6}[A-Z0-9]{2}(?:[A-Z0-9]{3})?\z")]
    private static partial Regex BicForm();

    [GeneratedRegex(@"^\s*(?:[+*]{3}|[0-9]{3}/[0-9]{4}/)")]
    private static partial Regex ReferenceNotation();

    [GeneratedRegex(@"^RF[0-9]{2}[A-Z0-9]{1,21}\z")]
    private static partial Regex CreditorReferenceForm();

    [GeneratedRegex(@"^(?:BE[0-9]{9,10}|[01][0-9]{9}|[2-9][0-9]{8})\z")]
    private static partial Regex EnterpriseForm();

    [GeneratedRegex(@"^[0-9]{9}[0-9X]\z")]
    private static partial Regex OldIsbnForm();
}
