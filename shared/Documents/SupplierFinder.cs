using System.Text.RegularExpressions;

namespace CoCreative.Apps.Documents;

/// <summary>
/// Finds who sent the invoice. An invoice names two parties, and neither the place nor the order tells which is which.
/// So this collects every name with an address or a legal form, and scores what is typical for a sender or a customer.
/// </summary>
internal static partial class SupplierFinder
{
    /// <summary>The possible senders, the most likely first. Names in <paramref name="ownNames"/> are left out.</summary>
    public static IReadOnlyList<string> Find(DocumentText document, IReadOnlyCollection<string> ownNames)
    {
        var first = document.Lines.Where(l => l.Page == 1).ToList();
        if (first.Count == 0)
        {
            return [];
        }

        var middle = (first.SelectMany(l => l.Segments).Min(s => s.Left) + first.SelectMany(l => l.Segments).Max(s => s.Right)) / 2;
        var contacts = string.Join(' ', Contact().Matches(document.Text).Select(m => m.Value.ToLowerInvariant()));
        var customers = document.Lines.Where(l => CustomerWord().IsMatch(l.Text))
            .Select(l => LegalName(CustomerWord().Replace(l.Text, " "))).OfType<string>().Select(Key).ToHashSet();
        var own = ownNames.Select(Key).Where(k => k.Length > 0).ToList();

        var found = Labelled(first).Select(name => (Name: name, Score: 8)).Concat(Blocks(first, document.WordHeight)
            .Select(block => (Name: NameOf(block), Block: block))
            .Where(c => c.Name is not null)
            .Select(c => (Name: c.Name!, Score: Score(c.Name!, c.Block))))
            .Where(c => Key(c.Name).Length > 1 && !own.Contains(Key(c.Name)))
            .GroupBy(c => Key(c.Name))
            // A sender often repeats its own name.
            .Select(g => (g.First().Name, Score: g.Max(c => c.Score) + (g.Count() > 1 ? 1 : 0)))
            .OrderByDescending(c => c.Score)
            .Select(c => c.Name)
            .ToList();

        // A shop can show its name only as a logo, but the address of its site is in the text.
        return found.Count > 0 ? found : Contact().Matches(document.Text).Select(m => Site(m.Value)).Where(h => h is not null && !MailProvider().IsMatch(h) && !own.Contains(Key(h[..h.LastIndexOf('.')])))
            .GroupBy(h => h!).OrderByDescending(g => Occurrences(document.Text, g.Key)).Select(g => g.Key).Take(2).ToList();

        int Score(string name, List<Segment> block)
        {
            var score = 0;
            var text = string.Join('\n', block.Select(s => s.Text));
            score += LegalName(name) is not null ? 2 : 0;
            score += InvoiceTextParser.HasIban(text) ? 4 : 0;
            score += ContactWord().IsMatch(text) ? 3 : 0;
            score += Words(name).Any(w => w.Length >= 4 && contacts.Contains(w, StringComparison.Ordinal)) ? 3 : 0;
            score += block[0].Left < middle ? 1 : 0;
            score += block.Any(s => SupplierLabel().IsMatch(s.Text)) ? 5 : 0;
            // The bank of the sender is often named next to the account number.
            score -= BankWord().IsMatch(name) ? 5 : 0;
            score -= customers.Contains(Key(name)) || block.Any(s => CustomerLabel().IsMatch(s.Text)) ? 6 : 0;
            return score;
        }
    }

    // "Supplier: Peeters BV", with the name in the next column.
    private static IEnumerable<string> Labelled(List<TextLine> lines) =>
        from line in lines
        from i in Enumerable.Range(0, line.Segments.Count - 1)
        where SupplierLabel().IsMatch(line.Segments[i].Text) && line.Segments[i].Text.EndsWith(':')
        let name = line.Segments[i + 1].Text
        where name.Length <= 60 && !name.Contains(':') && !CustomerLabel().IsMatch(name) && !OtherWord().IsMatch(name)
        select LegalName(name) ?? name;

    private static string? Site(string contact)
    {
        var host = contact.ToLowerInvariant().Split('@')[^1].Replace("https://", "", StringComparison.Ordinal).Replace("http://", "", StringComparison.Ordinal).Split('/')[0].TrimEnd('.', ',');
        host = host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
        return host.Contains('.') ? host : null;
    }

    private static int Occurrences(string text, string part) => text.Split(part, StringSplitOptions.None).Length + text.Split(part.ToUpperInvariant()).Length;

    public static bool IsSameName(string one, string other) => Key(one).Length > 0 && Key(one) == Key(other);

    // Lines that start at the same place, close below each other.
    private static List<List<Segment>> Blocks(List<TextLine> lines, double height)
    {
        var open = new List<(List<Segment> Segments, double Bottom)>();
        var all = new List<List<Segment>>();
        foreach (var line in lines)
        {
            foreach (var segment in line.Segments)
            {
                var i = open.FindIndex(b => Math.Abs(b.Segments[^1].Left - segment.Left) <= height && line.Top - b.Bottom <= 3 * height && line.Top >= b.Bottom - height);
                if (i >= 0)
                {
                    open[i].Segments.Add(segment);
                    open[i] = (open[i].Segments, line.Bottom);
                }
                else
                {
                    var block = new List<Segment> { segment };
                    all.Add(block);
                    open.Add((block, line.Bottom));
                }
            }
        }

        return all;
    }

    // The line with a legal form, or else the first line of an address.
    private static string? NameOf(List<Segment> block)
    {
        if (block.Select(s => LegalName(s.Text)).FirstOrDefault(n => n is not null) is { } legal)
        {
            return legal;
        }

        var address = block.FindIndex(s => Town().IsMatch(s.Text));
        return address <= 0 ? null : block.Take(address).Select(s => s.Text)
            .FirstOrDefault(t => t.Length is > 2 and <= 60 && !t.Any(char.IsDigit) && !t.Contains(':') && !t.Contains('@') && !t.Contains("www.", StringComparison.OrdinalIgnoreCase) && !OtherWord().IsMatch(t) && !CustomerLabel().IsMatch(t) && !SupplierLabel().IsMatch(t));
    }

    private static string? LegalName(string text)
    {
        var match = WithLegalForm().Match(text);
        return match.Success && match.Value.Length <= 60 ? NotInName().Replace(match.Value.Trim(), "") : null;
    }

    /// <summary>A name in lower case, without its legal form, spaces and punctuation, to compare it.</summary>
    private static string Key(string name) => string.Concat(Words(name));

    private static IEnumerable<string> Words(string name) => NotALetter().Split(LegalForm().Replace(name, "").ToLowerInvariant()).Where(w => w.Length > 0);

    private const string Forms = @"(?:B\.?V\.?B\.?A\.?|B\.?V\.?|N\.?V\.?|S\.?R\.?L\.?|S\.?P\.?R\.?L\.?|S\.?A\.?S\.?|S\.?A\.?R\.?L\.?|S\.?A\.?|S\.?L\.?U?\.?|C\.?V\.?(?:B\.?A\.?)?"
        + @"|V\.?Z\.?W\.?|A\.?S\.?B\.?L\.?|VOF|V\.O\.F\.|SNC|Comm\.?V\.?|SComm|GmbH|Ltd\.?|Limited|Inc\.?|LLC|PLC|plc|(?:[Bb]vba|[Bb]v|[Nn]v|[Vv]zw|[Aa]sbl|[Ss]rl|[Ss]prl|b\.v\.|n\.v\.|v\.z\.w\.))(?![\p{L}\d])";

    // At the end, also twice ("BVBA BV"), or in front ("BVBA Peeters").
    [GeneratedRegex(@"(?:[ ,]+" + Forms + @")+\s*$|^" + Forms + " ")]
    private static partial Regex LegalForm();

    // The words in a name start with a capital, except these. That keeps the rest of a sentence out.
    private const string SmallWords = "van|von|de|den|der|het|ten|ter|en|et|and|of|voor|for|du|des|la|le|les|al|di|y|e";

    // A name in lower case counts when it is the whole start of the line: "webshop.be bv".
    [GeneratedRegex(@"^\p{Ll}[\p{L}\d.\-]* " + Forms + @"|(?<![\p{L}\d])[\p{Lu}\d][\p{L}\d&'’.\-+®]*,?(?: (?:[\p{Lu}\d&+\-][\p{L}\d&'’.\-+®]*,?|\([^()]*\)|" + SmallWords + @")){0,6}? " + Forms)]
    private static partial Regex WithLegalForm();

    [GeneratedRegex(@"(?:^(?:[A-Z]{1,3} ?- ?|BEL )?|, ?)\d{4,5},? +\p{Lu}\p{L}+")]
    private static partial Regex Town();

    [GeneratedRegex(@"[^\s@]+@[^\s@]+\.\w+|(?:www\.|https?://)\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Contact();

    [GeneratedRegex(@"\b(?:tel|tél|teléfono|phone|gsm|fax|e-?mail|rpr|rpm|kvk)\b|@|www\.", RegexOptions.IgnoreCase)]
    private static partial Regex ContactWord();

    [GeneratedRegex(@"\b(?:klant|client|customer|cliente)\b[\s:]*\d*", RegexOptions.IgnoreCase)]
    private static partial Regex CustomerWord();

    // "Klantnummer: 123" is not an address, and is often among the details of the sender.
    [GeneratedRegex(@"^(?:(?:klant|client|customer|cliente)\b(?![ \-]*(?:nr|n[°ºo]|num|:? *\d))|bill(?:ed)? to|to\s*:?$|ontvanger|destinataire|verzekeringnemer|invoice to|factuur aan|facturatieadres|factur[ée]e? à|aan\b|t\.?a\.?v\b|attn|à l'attention|env[ií]o factura)", RegexOptions.IgnoreCase)]
    private static partial Regex CustomerLabel();

    [GeneratedRegex(@"bank\b|banque", RegexOptions.IgnoreCase)]
    private static partial Regex BankWord();

    [GeneratedRegex(@"^(?:from|van|de|(?:op|ten) name? van|op naam van|begunstigde|beneficiary|bénéficiaire|supplier|seller|sold by|leverancier|verkoper|afzender|verzender|fournisseur|vendeur|expéditeur|proveedor)\s*:?$", RegexOptions.IgnoreCase)]
    private static partial Regex SupplierLabel();

    [GeneratedRegex(@"^(?:gmail|hotmail|outlook|live|yahoo|telenet|skynet|proximus|icloud|scarlet)\.|^(?:peppol|europa)\.", RegexOptions.IgnoreCase)]
    private static partial Regex MailProvider();

    [GeneratedRegex(@"\b(?:item|line|artikel|product|factuur|facture|invoice|factura|datum|date|pagina|page|contact|btw|tva|vat|omschrijving|description|descripci[oó]n|totaal|total|iban|vennootschap|société anonyme|kantoor|telefoon|adres|address|adresse|plaats|\p{L}+jaar|rekening(?:nummer)?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OtherWord();

    [GeneratedRegex(@"^(?:\S*\d{4,}\S*|T\.?a\.?v\.?|Attn\.?:?|Aan) ", RegexOptions.IgnoreCase)]
    private static partial Regex NotInName();

    [GeneratedRegex(@"[^\p{L}\d]+")]
    private static partial Regex NotALetter();
}
