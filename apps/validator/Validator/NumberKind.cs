namespace Validator;

/// <summary>A type of number as a value, to put all of them in one list.</summary>
public readonly record struct NumberKind(string Name, string Example, string Checks, Func<string, bool> LooksLike, Func<string, Verdict> Check)
{
    /// <summary>All kinds, in the order in which the results are shown.</summary>
    public static IReadOnlyList<NumberKind> All { get; } =
    [
        Of<IbanNumber>(),
        Of<BicCode>(),
        Of<StructuredReference>(),
        Of<CreditorReferenceNumber>(),
        Of<SepaCreditorId>(),
        Of<EnterpriseNumber>(),
        Of<EstablishmentNumber>(),
        Of<NationalRegisterNumber>(),
        Of<CardNumber>(),
        Of<Barcode>(),
        Of<EnergyMeterEan>(),
        Of<Isbn>(),
    ];

    /// <summary>Checks a text as the kinds it can be. When it is valid as one of them, the others are left out.</summary>
    public static IReadOnlyList<(NumberKind Kind, Verdict Verdict)> Detect(string? text)
    {
        var compact = Text.Compact(text);
        // +++090/9337/... is never another number of 12 digits.
        var found = All.Where(k => StructuredReference.IsNotation(text) ? k.Name == StructuredReference.Name : k.LooksLike(compact))
            .Select(k => (Kind: k, Verdict: k.Check(compact)))
            .ToList();
        return found.Any(f => f.Verdict.IsValid) ? [.. found.Where(f => f.Verdict.IsValid)] : found;
    }

    private static NumberKind Of<T>() where T : struct, INumber<T> => new(T.Name, T.Example, T.Checks, T.LooksLike, Verify<T>);

    private static Verdict Verify<T>(string compact) where T : struct, INumber<T> =>
        T.Read(compact, out var number) is { } error ? new(error, [], []) : new(null, number.Facts, number.Forms);
}
