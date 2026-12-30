using System.Globalization;
using System.Text.RegularExpressions;

namespace CoCreative.Apps.Documents;

/// <summary>Finds a date in text as people write it in Dutch, French, English or Spanish. The day comes before the month.</summary>
internal static partial class DateFinder
{
    // By their first letters, without accents. A longer beginning goes before a shorter one: "juin" and "juil" before "ju".
    private static readonly (string Start, int Month)[] Months =
    [
        ("jan", 1), ("ene", 1), ("fe", 2), ("maart", 3), ("mrt", 3), ("mars", 3), ("mar", 3), ("ap", 4), ("av", 4), ("ab", 4),
        ("mei", 5), ("mai", 5), ("may", 5), ("juin", 6), ("jun", 6), ("juil", 7), ("jul", 7), ("au", 8), ("ao", 8), ("ag", 8),
        ("s", 9), ("o", 10), ("n", 11), ("d", 12),
    ];

    public static DateOnly? Find(string text)
    {
        foreach (Match match in AnyDate().Matches(text))
        {
            var year = match.Groups["y"].Value;
            var month = match.Groups["name"].Success ? MonthOf(match.Groups["name"].Value) : int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture);
            var written = $"{(year.Length == 2 ? "20" + year : year)}-{month:00}-{match.Groups["d"].Value.PadLeft(2, '0')}";
            if (DateOnly.TryParseExact(written, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) && date.Year is >= 2000 and < 2100)
            {
                return date;
            }
        }

        return null;
    }

    private static int MonthOf(string name)
    {
        var plain = name.ToLowerInvariant().Replace('é', 'e').Replace('û', 'u');
        return Months.First(m => plain.StartsWith(m.Start, StringComparison.Ordinal)).Month;
    }

    private const string MonthNames =
        "januari|februari|maart|april|mei|juni|juli|augustus|september|oktober|november|december"
        + "|janvier|f[ée]vrier|mars|avril|mai|juin|juillet|ao[uû]t|septembre|octobre|novembre|d[ée]cembre"
        + "|january|february|march|may|june|july|august|october"
        + "|enero|febrero|marzo|abril|mayo|junio|julio|agosto|septiembre|octubre|noviembre|diciembre"
        + "|jan|feb|f[ée]vr|mrt|mar|apr|avr|jun|jul|juil|aug|sept|sep|okt|oct|nov|dec|d[ée]c";

    [GeneratedRegex(@"(?<![\d/.\-])(?:(?<y>\d{4})-(?<m>\d{1,2})-(?<d>\d{1,2})"
        + @"|(?<d>\d{1,2}) ?[/\-.] ?(?<m>\d{1,2}) ?[/\-.] ?(?<y>\d{4}|\d{2})"
        + @"|(?<d>\d{1,2})(?:er|e|st|nd|rd|th)?[ \-](?:de )?(?<name>" + MonthNames + @")\b\.?,?[ \-](?:de )?(?<y>\d{4})"
        + @"|\b(?<name>" + MonthNames + @")\b\.? (?<d>\d{1,2})(?:st|nd|rd|th)?,? (?<y>\d{4}))(?![\d/\-]|\.\d)", RegexOptions.IgnoreCase)]
    private static partial Regex AnyDate();
}
