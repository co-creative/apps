// Reads a folder of real invoices and shows what changed since the results were last accepted. The invoices and the
// results are private: keep the folder outside this repository.
//
//   dotnet run --project tools/InvoiceCheck -- <folder> [--own "My Company"] [--accept]
//
// Check the first results by hand, correct expected.tsv where the reader is wrong, and it is the measure from then on.
using System.Globalization;
using System.Text;
using System.Text.Json;
using CoCreative.Apps.Documents;

Console.OutputEncoding = Encoding.UTF8;
if (args.Length == 0 || !Directory.Exists(args[0]))
{
    Console.Error.WriteLine("Usage: InvoiceCheck <folder> [--own <name>] [--accept]");
    return 2;
}

string[] fields = ["Name", "Iban", "Amount", "Reference", "Number", "Issued", "Due"];
string[] own = [.. args.Zip(args.Skip(1)).Where(p => p.First == "--own").Select(p => p.Second)];
var expectedFile = Path.Combine(args[0], "expected.tsv");

var results = new SortedDictionary<string, string[]>(StringComparer.Ordinal);
foreach (var file in Directory.EnumerateFiles(args[0]).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".pdf" or ".xml"))
{
    try
    {
        var i = await new InvoiceReader(new SavedOcr(file + ".ocr.json")).ReadAsync(await File.ReadAllBytesAsync(file), own);
        results[Path.GetFileName(file)] =
        [
            i.SupplierName ?? "", i.Ibans.Count > 0 ? i.Ibans[0].ToString() : "", i.Amount?.ToString(CultureInfo.InvariantCulture) ?? "",
            i.Reference ?? "", i.Number ?? "", $"{i.IssueDate:yyyy-MM-dd}", $"{i.DueDate:yyyy-MM-dd}",
        ];
    }
    catch (InvoiceException e)
    {
        Console.WriteLine($"{Path.GetFileName(file)}: {e.Message}");
    }
}

if (args.Contains("--accept") || !File.Exists(expectedFile))
{
    var target = args.Contains("--accept") ? expectedFile : Path.Combine(args[0], "results.tsv");
    File.WriteAllLines(target, results.Select(r => string.Join('\t', r.Value.Prepend(r.Key))).Prepend(string.Join('\t', fields.Prepend("File"))));
    Console.WriteLine($"{results.Count} invoices read. Wrote {target}");
    return 0;
}

var expected = File.ReadLines(expectedFile).Skip(1).Select(l => l.Split('\t')).ToDictionary(c => c[0], c => c[1..]);
var known = results.Where(r => expected.ContainsKey(r.Key)).ToList();
foreach (var (file, actual) in known)
{
    foreach (var (field, was, now) in fields.Zip(expected[file], actual).Where(x => x.Second != x.Third))
    {
        Console.WriteLine($"{file}  {field}: expected '{was}', read '{now}'");
    }
}

for (var i = 0; i < fields.Length; i++)
{
    Console.WriteLine($"{fields[i],-10} {known.Count(r => expected[r.Key][i] == r.Value[i])} of {known.Count} right");
}

return known.All(r => expected[r.Key].SequenceEqual(r.Value)) ? 0 : 1;

/// <summary>
/// What the browser read earlier from a scan, because Tesseract only runs there: the result of read() in ocr.js, in a
/// file next to the invoice. Without that file a scan has no text.
/// </summary>
internal sealed class SavedOcr(string path) : IOcr
{
    private sealed record Saved(string[] Texts, double[] Boxes, int Pages, double Confidence);

    public Task<OcrResult> ReadAsync(byte[] file, bool isPdf, Action<string>? progress)
    {
        if (!File.Exists(path))
        {
            return Task.FromResult(new OcrResult(DocumentText.From([]), 0, 0));
        }

        var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(path), JsonSerializerOptions.Web)!;
        var words = saved.Texts.Zip(saved.Boxes.Chunk(5), (text, b) => new PageWord(text, (int)b[0], b[1], b[2], b[3], b[4]));
        return Task.FromResult(new OcrResult(DocumentText.From(words), saved.Pages, saved.Confidence));
    }
}
