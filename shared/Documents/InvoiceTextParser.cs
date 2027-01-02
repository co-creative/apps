using System.Globalization;
using System.Text.RegularExpressions;
using Net.Code.Identifiers;
using Net.Code.Identifiers.Belgium;

namespace CoCreative.Apps.Documents;

/// <summary>
/// Finds payment details in the text of an invoice, in Dutch, French or English, and a little Spanish. Account numbers and
/// structured references have check digits, so those are certain or absent. The rest are good guesses: the value next to a
/// label, or below it in a table.
/// </summary>
public static partial class InvoiceTextParser
{
    // The length of an IBAN by country (SEPA), to know where it ends when more text follows.
    private static readonly Dictionary<string, int> IbanLengths = new()
    {
        ["AD"] = 24, ["AT"] = 20, ["BE"] = 16, ["BG"] = 22, ["CH"] = 21, ["CY"] = 28, ["CZ"] = 24, ["DE"] = 22, ["DK"] = 18,
        ["EE"] = 20, ["ES"] = 24, ["FI"] = 18, ["FR"] = 27, ["GB"] = 22, ["GI"] = 23, ["GR"] = 27, ["HR"] = 21, ["HU"] = 28,
        ["IE"] = 22, ["IS"] = 26, ["IT"] = 27, ["LI"] = 21, ["LT"] = 20, ["LU"] = 20, ["LV"] = 21, ["MC"] = 27, ["MT"] = 31,
        ["NL"] = 18, ["NO"] = 15, ["PL"] = 28, ["PT"] = 25, ["RO"] = 24, ["SE"] = 24, ["SI"] = 19, ["SK"] = 24, ["SM"] = 27, ["VA"] = 22,
    };

    // Longer text is a sentence, such as in the general terms: "... is a compensation due of 10% of the total ...".
    private const int MaxLabelLength = 60;

    /// <summary>A value and the text it was found in.</summary>
    private sealed record Found<T>(T Value, string Evidence);

    /// <param name="ownNames">Names of the user, who is the customer and so never the payee.</param>
    public static Invoice Parse(DocumentText document, InvoiceSource source, IReadOnlyCollection<string>? ownNames = null)
    {
        var warnings = new List<string>();
        var names = SupplierFinder.Find(document, ownNames ?? []);
        var ibans = FindIbans(document, warnings);
        var amount = FindAmount(document);
        var number = FindLabelled(document, StrongNumberLabel(), t => ReadNumber(t, mayHaveSpaces: true), lookBelow: true)
            ?? FindLabelled(document, WeakNumberLabel(), t => ReadNumber(t, mayHaveSpaces: false), lookBelow: false)
            ?? FindLabelled(document, DocumentLabel(), t => ReadNumber(t, mayHaveSpaces: true), lookBelow: true);
        var structured = FindReference(document, warnings) ?? FindLabelled(document, ReferenceLabel(), ReadReference, lookBelow: false);
        var issued = FindLabelled(document, IssueLabel(), Boxed(DateFinder.Find), lookBelow: true)
            ?? FindLabelled(document, WeakDateLabel(), Boxed(DateFinder.Find), lookBelow: true)
            // "Invoice 123 of 01/12/2026"
            ?? (number is not null && DateFinder.Find(number.Evidence) is { } beside ? new(new(beside), number.Evidence) : null);
        // A payment is due after the invoice and within a year: other dates are about the contract, for example.
        var due = FindLabelled(document, DueLabel(), Boxed(PossibleDueDate), lookBelow: true) ?? FindTerm(document, issued)
            // "This amount is collected on 01/08/2026 by direct debit"
            ?? FindIn(document, t => DirectDebit().IsMatch(t) ? Boxed(PossibleDueDate)(t) : null);
        if (DirectDebit().IsMatch(document.Text))
        {
            warnings.Add("This invoice mentions a direct debit, so it may be paid automatically. Check that before you pay.");
        }

        if (amount is null && OtherCurrency().IsMatch(document.Text))
        {
            warnings.Add("The amount isn't in euro. Fill in the amount in euro yourself.");
        }

        if (IsPaid().IsMatch(document.Text))
        {
            warnings.Add("The invoice says that it is paid already.");
        }

        var evidence = new Dictionary<string, string>();
        Add(nameof(Invoice.SupplierName), names.Count > 0 ? document.Lines.SelectMany(l => l.Segments).FirstOrDefault(s => s.Text.Contains(names[0], StringComparison.OrdinalIgnoreCase))?.Text : null);
        Add(nameof(Invoice.Ibans), ibans.FirstOrDefault()?.Evidence);
        Add(nameof(Invoice.Amount), amount?.Evidence);
        Add(nameof(Invoice.Reference), (structured ?? number)?.Evidence);
        Add(nameof(Invoice.Number), number?.Evidence);
        Add(nameof(Invoice.IssueDate), issued?.Evidence);
        Add(nameof(Invoice.DueDate), due?.Evidence);

        return new Invoice(source)
        {
            Text = document.Text,
            Evidence = evidence,
            Names = names,
            Ibans = [.. ibans.Select(i => i.Value)],
            Bic = FindLabelled(document, BicLabel(), ReadBic, lookBelow: true)?.Value.Value,
            Amount = amount?.Value,
            Reference = (structured ?? number)?.Value,
            Number = number?.Value,
            IssueDate = issued?.Value.Value,
            DueDate = due?.Value.Value,
            Warnings = warnings,
        };

        DateOnly? PossibleDueDate(string text) =>
            DateFinder.Find(text) is { } date && (issued is null || (date >= issued.Value.Value && date <= issued.Value.Value.AddYears(1))) ? date : null;

        void Add(string field, string? text)
        {
            if (text is not null)
            {
                evidence[field] = text.Length <= 160 ? text : text[..160] + "…";
            }
        }
    }

    internal static bool HasIban(string text) => IbansIn(text).Any();

    // The value after the label, else in the next column, else below it. The first label that has a value decides.
    private static Found<T>? FindLabelled<T>(DocumentText document, Regex label, Func<string, T?> read, bool lookBelow)
        where T : class
    {
        foreach (var line in document.Lines)
        {
            for (var i = 0; i < line.Segments.Count; i++)
            {
                var segment = line.Segments[i];
                if (label.Match(segment.Text) is not { Success: true } match)
                {
                    continue;
                }

                var next = line.Segments.Skip(i + 1).FirstOrDefault(s => s.Text.Any(char.IsLetterOrDigit));
                if (read(segment.Text[(match.Index + match.Length)..]) is { } after)
                {
                    return new(after, segment.Text);
                }

                if (next is not null && read(next.Text) is { } beside)
                {
                    return new(beside, $"{segment.Text} {next.Text}");
                }

                if (lookBelow && document.Below(line, segment) is { } cell && read(cell.Text) is { } below)
                {
                    return new(below, $"{segment.Text} / {cell.Text}");
                }
            }
        }

        return null;
    }

    private static Found<T>? FindIn<T>(DocumentText document, Func<string, T?> read)
        where T : class => document.Lines.Select(l => read(l.Text) is { } value ? new Found<T>(value, l.Text) : null).FirstOrDefault(f => f is not null);

    // Not a structured one: that is only used with the right check digits.
    private static string? ReadReference(string text) =>
        text.Trim(' ', ':', '.') is var reference && Code().IsMatch(reference) && reference.Any(char.IsAsciiDigit) && !Communication().IsMatch(reference) ? reference : null;

    private static List<Found<Iban>> FindIbans(DocumentText document, List<string> warnings)
    {
        var found = new List<Found<Iban>>();
        var isYours = false;
        for (var i = 0; i < document.Lines.Count; i++)
        {
            var line = document.Lines[i];
            // A transfer form has a box for each character, so spaces mean nothing there.
            var form = PayeeAccount().Match(line.Text) is { Success: true } label ? line.Text[(label.Index + label.Length)..].Replace(" ", "", StringComparison.Ordinal) : "";
            foreach (var iban in IbansIn(line.Text).Concat(IbansIn(form)).Where(iban => found.All(f => f.Value != iban)))
            {
                // "Direct debit: BE12…" is the account that pays.
                if (DirectDebit().IsMatch(line.Text) || YourAccount().IsMatch((i > 0 ? document.Lines[i - 1].Text + " " : "") + line.Text[..IbanStart().Match(line.Text).Index]) || (i > 0 && line.Segments.Count == 1 && DirectDebitAccount().IsMatch(document.Lines[i - 1].Text)))
                {
                    isYours = true;
                    continue;
                }

                found.Add(new(iban, line.Segments.FirstOrDefault(s => HasIban(s.Text))?.Text ?? line.Text));
            }
        }

        if (isYours && found.Count == 0)
        {
            warnings.Add("The only account number seems to be your own, for a direct debit, so it isn't used.");
        }

        return found;
    }

    private static IEnumerable<Iban> IbansIn(string text)
    {
        foreach (Match start in IbanStart().Matches(text))
        {
            if (!IbanLengths.TryGetValue(start.Groups[1].Value, out var length))
            {
                continue;
            }

            // Up to three spaces: the groups can be apart, as in a form.
            var end = start.Index;
            var characters = new List<char>();
            while (end < text.Length && characters.Count < length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] is ' ' or '.' or '-' or '\u00a0'))
            {
                if (char.IsAsciiLetterOrDigit(text[end]))
                {
                    characters.Add(text[end]);
                }

                end++;
            }

            // More characters directly after it: a number that is made unreadable (BE12…XXXX), or something else.
            var goesOn = end < text.Length && char.IsAsciiLetterOrDigit(text[end]);
            if (characters.Count == length && !goesOn && Iban.TryParse(new string([.. characters]), out var iban))
            {
                yield return iban;
            }
        }
    }

    private static Found<string>? FindReference(DocumentText document, List<string> warnings)
    {
        string? wrong = null;
        foreach (var segment in document.Lines.SelectMany(l => l.Segments))
        {
            foreach (Match match in Communication().Matches(segment.Text))
            {
                var written = $"+++{match.Groups[1].Value}/{match.Groups[2].Value}/{match.Groups[3].Value}+++";
                if (StructuredCommunication.TryParse(written, out var communication))
                {
                    return new(communication.ToString("F"), segment.Text);
                }

                wrong ??= written;
            }

            foreach (Match match in Creditor().Matches(segment.Text))
            {
                if (CreditorReference.TryParse(match.Value, out var reference))
                {
                    return new(reference.ToString(), segment.Text);
                }
            }
        }

        if (wrong is not null)
        {
            warnings.Add($"The structured reference was read as {wrong}, but its check digits are wrong. Copy it from the invoice.");
        }

        return null;
    }

    // The highest amount at the label that most clearly is the amount to pay: "Total to pay" goes before "Invoice total", and
    // that before "Total". An amount next to the label goes before one below it: that is often the header of a column.
    private static Found<decimal>? FindAmount(DocumentText document)
    {
        foreach (var label in new[] { ToPay(), InvoiceTotal(), Total() })
        {
            // A column of totals can have a row for each VAT rate, before the total of those.
            var isTotal = label != ToPay();
            Found<decimal>? best = null, bestBelow = null;
            foreach (var line in document.Lines)
            {
                foreach (var segment in line.Segments.Where(s => s.Text.Length <= MaxLabelLength && label.IsMatch(s.Text) && !WithoutVat().IsMatch(s.Text)))
                {
                    var beside = line.Segments.Where((s, i) => s.Left >= segment.Left && !(i + 1 < line.Segments.Count && WithoutVat().IsMatch(line.Segments[i + 1].Text))).SelectMany(s => Amounts(s.Text)).DefaultIfEmpty().Max();
                    if (beside > (best?.Value ?? 0))
                    {
                        best = new(beside, line.Text);
                    }

                    foreach (var cell in beside > 0 ? [] : isTotal ? document.Column(line, segment) : document.AllBelow(line, segment))
                    {
                        var below = Amounts(cell.Text).DefaultIfEmpty().Max();
                        if (below > (bestBelow?.Value ?? 0))
                        {
                            bestBelow = new(below, $"{segment.Text} / {cell.Text}");
                        }
                    }
                }
            }

            if ((best ?? bestBelow) is { } found)
            {
                return found;
            }
        }

        return document.Lines.Where(l => l.Text.Contains('€') || l.Text.Contains("EUR", StringComparison.Ordinal))
            .SelectMany(l => Amounts(l.Text).Select(a => new Found<decimal>(a, l.Text))).Where(f => f.Value > 0).MaxBy(f => f.Value);
    }

    private static IEnumerable<decimal> Amounts(string text) => Amount().Matches(text)
        .Select(m => decimal.Parse(NotADigit().Replace(m.Groups[1].Value, "") + "." + m.Groups[2].Value, CultureInfo.InvariantCulture));

    // The code at the start of the text. A date, an amount, a VAT number and an account number are never an invoice number.
    private static string? ReadNumber(string text, bool mayHaveSpaces)
    {
        text = SpacedSlash().Replace(text, "/");
        var tokens = text.TrimStart(' ', ':', '.', '#', '-').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0 || !Code().IsMatch(tokens[0]))
        {
            return null;
        }

        var number = tokens[0].TrimEnd('.', ',', ';', ':', '/');

        // "2026 0412" or "INV 2026-7": the first part alone is a year or a prefix.
        if (mayHaveSpaces && tokens.Length > 1 && number.Length <= 4 && char.IsAsciiDigit(tokens[1][0]) && IsNumber(tokens[1]))
        {
            return $"{number} {tokens[1]}";
        }

        return IsNumber(number) ? number : null;

        static bool IsNumber(string token) => Code().IsMatch(token) && token.Any(char.IsAsciiDigit) && DateFinder.Find(token) is null && !Amounts(token).Any() && !HasIban(token) && !VatNumber().IsMatch(token);
    }

    // "Payable within 30 days", counted from the invoice date.
    private static Found<Box<DateOnly>>? FindTerm(DocumentText document, Found<Box<DateOnly>>? issued)
    {
        if (issued is null)
        {
            return null;
        }

        var line = document.Lines.Select(l => l.Text).FirstOrDefault(t => Term().IsMatch(t) && PaymentWord().IsMatch(t) && !ComplaintWord().IsMatch(t));
        return line is null ? null
            : new(new(issued.Value.Value.AddDays(int.Parse(Term().Match(line).Groups[1].Value, CultureInfo.InvariantCulture))), $"{line} (from the invoice date)");
    }

    private static Box<Bic>? ReadBic(string text) =>
        BicValue().Match(text) is { Success: true } match && Bic.TryParse(match.Value, out var bic) ? new(bic) : null;

    // FindLabelled needs null for "not found", for structs too.
    private sealed record Box<T>(T Value) where T : struct;

    private static Func<string, Box<T>?> Boxed<T>(Func<string, T?> read) where T : struct => text => read(text) is { } value ? new Box<T>(value) : null;

    [GeneratedRegex(@"(?<![A-Z0-9])([A-Z]{2})\d{2}(?=[ .\-\u00a0]{0,3}[A-Z0-9])")]
    private static partial Regex IbanStart();

    [GeneratedRegex(@"\b(?:BIC|SWIFT)\b(?:[ /\-]*(?:BIC|SWIFT|CODE))*", RegexOptions.IgnoreCase)]
    private static partial Regex BicLabel();

    [GeneratedRegex(@"(?<=^[\s:.]*)[A-Z]{4} ?[A-Z]{2} ?[A-Z0-9]{2}(?:[A-Z0-9]{3}| XXX| \d{3})?\b")]
    private static partial Regex BicValue();

    // With +++ or ***, or bare: the check digits decide.
    [GeneratedRegex(@"(?<!\d)(\d{3}) ?/ ?(\d{4}) ?/ ?(\d{5})(?!\d)")]
    private static partial Regex Communication();

    [GeneratedRegex(@"\bRF\d{2}(?: ?[A-Z0-9]{1,4}){1,6}\b")]
    private static partial Regex Creditor();

    [GeneratedRegex(@"te betalen|te voldoen|openstaand|verschuldigd(?: bedrag)?\s*(?::|$|€|EUR)|à payer|a payer|solde dû|net à|amount due|balance due|to pay|total due|a pagar", RegexOptions.IgnoreCase)]
    private static partial Regex ToPay();

    [GeneratedRegex(@"factuurbedrag|factuurtotaal|totaal factuur|invoice (?:total|amount)|total (?:facture|factura|invoice)|montant (?:de la )?facture|(?:totaal|total)(?:bedrag)? ?(?:incl|ttc|tvac)", RegexOptions.IgnoreCase)]
    private static partial Regex InvoiceTotal();

    [GeneratedRegex(@"\btotaal|\btotal|incl\.? ?(?:btw|vat)|\bttc\b|tvac", RegexOptions.IgnoreCase)]
    private static partial Regex Total();

    [GeneratedRegex(@"excl|zonder btw|minimum|vergoeding|int(?:e)?rest|netto ?factuur|\bhtva\b|\bhors\b|h\.t\.|subtot|sous-total", RegexOptions.IgnoreCase)]
    private static partial Regex WithoutVat();

    // 1.234,56 or 1,234.56 or 1 234,56 or 1234.56: always with cents, so quantities and years don't count.
    [GeneratedRegex(@"(?<![\d.,/]|(?:\$|£|USD|GBP|CHF)\s?)(\d{1,3}(?:[., \u00a0\u202f]\d{3})+|\d+)[.,](\d{2})(?![\d/%]|[.,]\d| ?%)")]
    private static partial Regex Amount();

    [GeneratedRegex(@"(?:\$|£|\b(?:USD|GBP|CHF)) ?\d")]
    private static partial Regex OtherCurrency();

    [GeneratedRegex(@"^(?:BE ?0?|[A-Z]{2})\d{9}(?:B\d\d)?$", RegexOptions.IgnoreCase)]
    private static partial Regex VatNumber();

    [GeneratedRegex(@"\D")]
    private static partial Regex NotADigit();

    [GeneratedRegex(@"\b(?:factuur|facture|invoice|factura)[ \-]*(?:nummer|numéro|numero|number|nr\b|no\b|n[°ºo](?!\p{L})|#)|factuurreferentie|betaaloverzichtnummer|invoice reference|(?:nummer|numéro|numero|number|\bnr\.?|\bn[°ºo]\.?)(?: van)?(?: de)?(?: la)?[ \-]*(?:factuur|facture|invoice|factura)(?: ventas)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex StrongNumberLabel();

    [GeneratedRegex(@"\b(?:factuur|facture|invoice|factura)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WeakNumberLabel();

    // Other names for the number of the invoice, in case it has no clearer one. "Uw referentie" is the customer's.
    [GeneratedRegex(@"\b(?:document|afschrift)[ \-]*(?:nummer|number|nr\b|no\b)\.?(?:/-?\p{L}+)?|^(?:nummer|numéro|number|nr\.?|(?:onze |our )?referentie|(?:our )?reference|(?:ons|onze) kenmerk|(?:notre|nos) réf[\p{L}.]*)[\s.]*(?::|$)", RegexOptions.IgnoreCase)]
    private static partial Regex DocumentLabel();

    [GeneratedRegex(@"\bmededeling\b[^:\d]{0,30}:|^(?:mededeling|betalingskenmerk|betaalreferentie|communication|payment reference)\s*(?::|$)", RegexOptions.IgnoreCase)]
    private static partial Regex ReferenceLabel();

    [GeneratedRegex(@"(?<=\d) / (?=\d+(?![\d./\-]))")]
    private static partial Regex SpacedSlash();

    [GeneratedRegex(@"\bstatus\s*:\s*(?:paid|betaald|payé)|(?:is|werd) (?:reeds|al) betaald|already (?:been )?paid|(?:reeds|al) voldaan|volledig betaald|betaald met|betaling voldaan|paid (?:with|by|on)\b|fully paid|déjà payé", RegexOptions.IgnoreCase)]
    private static partial Regex IsPaid();

    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9\-/._]*[.,;:]?$", RegexOptions.IgnoreCase)]
    private static partial Regex Code();

    [GeneratedRegex(@"factuur ?datum|factuur-/betaaldatum|betaaloverzichtdatum|documentdatum|document date|documentn(?:umme)?r\.?/-?datum|uitgiftedatum|datum van (?:af|uit)gifte|datum (?:van de )?factuur|date (?:de (?:la )?)?facture|date de facturation|date d'émission|invoice date|date of issue|fecha (?:de )?factura", RegexOptions.IgnoreCase)]
    private static partial Regex IssueLabel();

    [GeneratedRegex(@"^(?:datum|date|fecha)\b(?=[\s.]*(?:$|:|\d))|^(?:factuur|facture|invoice)$", RegexOptions.IgnoreCase)]
    private static partial Regex WeakDateLabel();

    [GeneratedRegex(@"verval|verschuldigdheidsdatum|uiterlijk|uiterste betaal|échéance|echeance|date limite|due date|date due|\bdue\b(?! to)|payable (?:by|before)|betaling v[oó][oó]r\b|pay by|due by|vencimiento|te betalen (?:[^\d:]{0,25} )?(?:v[oó][oó]r|tegen)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DueLabel();

    [GeneratedRegex(@"\b(\d{1,3}) ?(?:kalenderdagen|werkdagen|dagen|dgn|jours|days|días|dias)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Term();

    [GeneratedRegex(@"betaal|betal|paiement|payable|payment|\bpago\b|vervalt", RegexOptions.IgnoreCase)]
    private static partial Regex PaymentWord();

    [GeneratedRegex(@"klacht|betwist|protest|contest|réclam|disput|complain|korting|escompte|discount", RegexOptions.IgnoreCase)]
    private static partial Regex ComplaintWord();

    [GeneratedRegex(@"(?<!zonder |sans )domicili[eë]ring|sepa[ \-]mandaat|mandat sepa|domiciliation|domiciliaci[oó]n|automatische incasso|ge[iï]ncasseerd|sepa[ \-]incasso|automatisch (?:worden )?(?:afgeschreven|geïnd)|direct debit|prélèvement|remesa bancaria", RegexOptions.IgnoreCase)]
    private static partial Regex DirectDebit();

    [GeneratedRegex(@"(?:begunstigde|bénéficiaire|beneficiary)\s*(?:\(IBAN\))?", RegexOptions.IgnoreCase)]
    private static partial Regex PayeeAccount();

    // "... from your account BE12": what comes before the account number.
    [GeneratedRegex(@"\b(?:uw|jouw|je|your|votre|su) (?:bank ?)?(?:rekening(?:nummer)?|account|compte|cuenta)(?: (?:met )?(?:nummer|nr\.?|number|numéro))?[ :(]*(?:IBAN)?[ :(]*$", RegexOptions.IgnoreCase)]
    private static partial Regex YourAccount();

    [GeneratedRegex(@"(?:domicili\p{L}+|incasso|direct debit|prélèvement)\s*:?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex DirectDebitAccount();
}
