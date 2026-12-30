using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Util;

namespace CoCreative.Apps.Documents;

/// <summary>What a PDF holds, besides its looks.</summary>
/// <param name="Text">The text with its layout. Empty for a scan.</param>
/// <param name="XmlFiles">The attached XML files, such as an electronic invoice.</param>
public sealed record PdfContent(DocumentText Text, IReadOnlyList<byte[]> XmlFiles);

public static class PdfReader
{
    /// <summary>The first pages have what a payment needs; the rest is often general terms.</summary>
    public const int MaxPages = 5;

    public static PdfContent Read(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        var xml = document.Advanced.TryGetEmbeddedFiles(out var files)
            ? files.Where(f => f.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)).Select(f => f.Memory.ToArray()).ToList()
            : [];
        return new PdfContent(DocumentText.From(document.GetPages().Take(MaxPages).SelectMany(Words)), xml);
    }

    // Text on its side, such as registration details in the margin, would end up between the other words.
    private static IEnumerable<PageWord> Words(Page page) => DefaultWordExtractor.Instance.GetWords(Once(page.Letters))
        .Where(w => w.TextOrientation is TextOrientation.Horizontal or TextOrientation.Other)
        .Select(w =>
        {
            // The base line, because the box of a word depends on its letters: compare "van", "Prijs" and "-".
            var bottom = page.Height - w.Letters[0].StartBaseLine.Y;
            // Some fonts don't tell the size of their letters.
            var height = w.BoundingBox.Height > 0.1 ? w.BoundingBox.Height : w.Letters[0].PointSize / 2;
            return new PageWord(Readable(w.Text), page.Number, w.BoundingBox.Left, bottom - height, w.BoundingBox.Right, bottom);
        });

    // Some programs make text bold by drawing it twice, a hair apart.
    private static List<Letter> Once(IReadOnlyList<Letter> letters)
    {
        var places = new Dictionary<(string, double), List<double>>();
        var once = new List<Letter>(letters.Count);
        foreach (var letter in letters)
        {
            var (x, y) = (letter.StartBaseLine.X, letter.StartBaseLine.Y);
            var near = 0.3 * Math.Abs(letter.EndBaseLine.X - x);
            var key = (letter.Value, Math.Round(y));
            if (!places.TryGetValue(key, out var others))
            {
                places[key] = others = [];
            }

            if (!others.Exists(o => Math.Abs(o - x) < near))
            {
                once.Add(letter);
            }

            others.Add(x);
        }

        return once;
    }

    // A character that the font can't name, in the middle of a word, is nearly always a special hyphen.
    private static string Readable(string text) =>
        string.Concat(text.Select((c, i) => char.IsControl(c) || c is '\u2010' or '\u2011' ? (i > 0 && i < text.Length - 1 ? "-" : "") : c.ToString()));
}
