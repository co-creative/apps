namespace CoCreative.Apps.Documents;

/// <summary>A word and its place on the page. Positions go down and to the right, in any unit.</summary>
/// <param name="Bottom">The line the word stands on, as exactly as the source knows it.</param>
public sealed record PageWord(string Text, int Page, double Left, double Top, double Right, double Bottom);

/// <summary>Words that belong together on a line: a cell of a table, a label, or a line of an address.</summary>
public sealed record Segment(string Text, double Left, double Right)
{
    /// <summary>Whether one is above the other, at least partly.</summary>
    public bool IsInColumnOf(Segment other) => Left < other.Right && other.Left < Right;
}

public sealed record TextLine(int Page, double Top, double Bottom, IReadOnlyList<Segment> Segments)
{
    /// <summary>The line as text, with wide spaces between the segments.</summary>
    public string Text { get; } = string.Join("   ", Segments.Select(s => s.Text));
}

/// <summary>
/// The text of a document with its layout. A PDF and OCR only give words at positions; this finds the lines, and the
/// columns in each line.
/// </summary>
public sealed class DocumentText
{
    private DocumentText(IReadOnlyList<TextLine> lines, double wordHeight)
    {
        Lines = lines;
        WordHeight = wordHeight;
        Text = string.Join('\n', lines.Select(l => l.Text));
    }

    public IReadOnlyList<TextLine> Lines { get; }

    /// <summary>The usual height of a word: a measure for distances, because the unit differs by source. Small print makes it small.</summary>
    public double WordHeight { get; }

    public string Text { get; }

    public static DocumentText From(IEnumerable<PageWord> words)
    {
        var all = words.Where(w => !string.IsNullOrWhiteSpace(w.Text)).ToList();
        if (all.Count == 0)
        {
            return new DocumentText([], 1);
        }

        var height = all.Select(w => w.Bottom - w.Top).Order().ElementAt(all.Count / 2);
        var lines = new List<TextLine>();
        var line = new List<PageWord>();
        foreach (var word in all.OrderBy(w => w.Page).ThenBy(w => w.Bottom))
        {
            // A label and its value are often a little apart, in height too. The next line is at least a word height away.
            if (line.Count > 0 && (word.Page != line[0].Page || word.Bottom - line[0].Bottom > 0.6 * height))
            {
                lines.Add(ToLine(line, height));
                line.Clear();
            }

            line.Add(word);
        }

        lines.Add(ToLine(line, height));
        return new DocumentText(lines, height);
    }

    /// <summary>For text without positions: every line is one segment.</summary>
    public static DocumentText FromPlainText(string text) => From(text.Split('\n')
        .Select((line, i) => new PageWord(line.Trim(), 1, 0, i * 12, line.Trim().Length * 5, (i * 12) + 7)));

    /// <summary>What is directly below the segment, such as the value below the header of a table.</summary>
    public Segment? Below(TextLine line, Segment segment) => AllBelow(line, segment)
        .MaxBy(s => Math.Min(s.Right, segment.Right) - Math.Max(s.Left, segment.Left));

    /// <summary>Everything in the first line below the segment, at least partly in its column.</summary>
    public IReadOnlyList<Segment> AllBelow(TextLine line, Segment segment)
    {
        var near = 4 * Math.Max(WordHeight, line.Bottom - line.Top);
        for (var i = IndexOf(line) + 1; i < Lines.Count && Lines[i].Page == line.Page && Lines[i].Top - line.Bottom <= near; i++)
        {
            var below = Lines[i].Segments.Where(s => s.IsInColumnOf(segment)).ToList();
            if (below.Count > 0)
            {
                return below;
            }
        }

        return [];
    }

    /// <summary>The rest of the column below a header, up to a larger white space.</summary>
    public IEnumerable<Segment> Column(TextLine header, Segment segment)
    {
        var previous = header;
        foreach (var line in Lines.Skip(IndexOf(header) + 1).TakeWhile(l => l.Page == header.Page))
        {
            if (line.Top - previous.Bottom > 4 * Math.Max(WordHeight, previous.Bottom - previous.Top))
            {
                yield break;
            }

            foreach (var cell in line.Segments.Where(s => s.IsInColumnOf(segment)))
            {
                yield return cell;
            }

            previous = line;
        }
    }

    private int IndexOf(TextLine line)
    {
        for (var i = 0; i < Lines.Count; i++)
        {
            if (ReferenceEquals(Lines[i], line))
            {
                return i;
            }
        }

        return Lines.Count;
    }

    // Much less than a space: small capitals after a large first letter, or letters that are spaced a little.
    private static bool IsOneWord(Segment before, PageWord word, double height) =>
        (word.Text.Length <= 2 || before.Text.Length - before.Text.LastIndexOf(' ') <= 3)
        && word.Left - before.Right < 0.15 * Math.Max(height, word.Bottom - word.Top);

    private static TextLine ToLine(List<PageWord> words, double height)
    {
        var segments = new List<Segment>();
        foreach (var word in words.OrderBy(w => w.Left))
        {
            if (segments.Count > 0 && word.Left - segments[^1].Right <= 1.3 * Math.Max(height, word.Bottom - word.Top))
            {
                var last = segments[^1];
                segments[^1] = new Segment(last.Text + (IsOneWord(last, word, height) ? "" : " ") + word.Text, last.Left, Math.Max(last.Right, word.Right));
            }
            else
            {
                segments.Add(new Segment(word.Text, word.Left, word.Right));
            }
        }

        return new TextLine(words[0].Page, words.Min(w => w.Top), words.Max(w => w.Bottom), segments);
    }
}
