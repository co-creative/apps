using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace CoCreative.Apps.Documents;

/// <summary>An invoice couldn't be read. The message is meant for the user.</summary>
public sealed class InvoiceException(string message, Exception? innerException = null) : Exception(message, innerException);

/// <summary>Reads an invoice from a file. Tries the exact ways first: UBL, then the text of a PDF, then OCR.</summary>
public sealed class InvoiceReader(IOcr ocr)
{
    /// <summary>Whether two names are the same, apart from the legal form and the way of writing.</summary>
    public static bool IsSameName(string one, string other) => SupplierFinder.IsSameName(one, other);

    /// <summary>Reads the invoice. <see cref="Invoice.Steps"/> tells how.</summary>
    /// <param name="ownNames">Names of the user, who is the customer and so never the payee.</param>
    public async Task<Invoice> ReadAsync(byte[] file, IReadOnlyCollection<string>? ownNames = null, Action<string>? progress = null)
    {
        var steps = new List<ReadingStep>();
        Invoice invoice;
        if (file.AsSpan().StartsWith("%PDF"u8))
        {
            invoice = await ReadPdfAsync(file, ownNames, progress, steps);
        }
        else if (LooksLikeXml(file))
        {
            var watch = Stopwatch.StartNew();
            invoice = UblReader.Read(file) ?? throw new InvoiceException("This XML file isn't a UBL invoice.");
            steps.Add(new("Read the electronic invoice (UBL)", "Exact: nothing had to be guessed.", watch.Elapsed));
        }
        else
        {
            invoice = await RecogniseAsync(file, isPdf: false, ownNames, progress, steps);
        }

        return invoice with { Steps = steps };
    }

    private async Task<Invoice> ReadPdfAsync(byte[] file, IReadOnlyCollection<string>? ownNames, Action<string>? progress, List<ReadingStep> steps)
    {
        var watch = Stopwatch.StartNew();
        PdfContent content;
        try
        {
            content = PdfReader.Read(file);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // PdfPig throws many types for a damaged or protected PDF. pdf.js, before the OCR, may still open it.
            steps.Add(new("Opened the PDF to read its text", "Not possible: the PDF is damaged or protected.", watch.Elapsed));
            return await RecogniseAsync(file, isPdf: true, ownNames, progress, steps);
        }

        if (content.XmlFiles.Select(UblReader.Read).FirstOrDefault(i => i is not null) is { } electronic)
        {
            steps.Add(new("Looked for an electronic invoice (UBL) in the PDF", "Found and used. Exact: nothing had to be guessed.", watch.Elapsed));
            return electronic;
        }

        steps.Add(new("Looked for an electronic invoice (UBL) in the PDF", "There is none.", watch.Elapsed));
        watch.Restart();

        // A scan can have a little text, such as a stamp or a page number: without an account number, look at the image too.
        var fromText = InvoiceTextParser.Parse(content.Text, InvoiceSource.PdfText, ownNames);
        var length = $"{content.Text.Text.Length.ToString(CultureInfo.InvariantCulture)} characters";
        if (fromText.Ibans.Count > 0)
        {
            steps.Add(new("Read the text in the PDF", $"{length}, with an account number: used.", watch.Elapsed));
            return fromText;
        }

        steps.Add(new("Read the text in the PDF", content.Text.Text.Length == 0 ? "There is none: this is a scan." : $"{length}, but no account number.", watch.Elapsed));
        var fromImage = await RecogniseAsync(file, isPdf: true, ownNames, progress, steps);
        if (fromImage.Ibans.Count > 0 || content.Text.Text.Length < 100)
        {
            return fromImage;
        }

        steps.Add(new("Chose between the two", "No account number in the image either: used the text in the PDF.", TimeSpan.Zero));
        return fromText;
    }

    private async Task<Invoice> RecogniseAsync(byte[] file, bool isPdf, IReadOnlyCollection<string>? ownNames, Action<string>? progress, List<ReadingStep> steps)
    {
        var watch = Stopwatch.StartNew();
        var result = await ocr.ReadAsync(file, isPdf, progress);
        var pages = isPdf ? $"{result.Pages} {(result.Pages == 1 ? "page" : "pages")}, " : "";
        steps.Add(new(
            isPdf ? "Turned the pages into images and recognised the text (Tesseract)" : "Recognised the text in the image (Tesseract)",
            string.Create(CultureInfo.InvariantCulture, $"{pages}{result.Confidence:0}% sure of the characters."),
            watch.Elapsed));
        return InvoiceTextParser.Parse(result.Text, InvoiceSource.Ocr, ownNames);
    }

    private static bool LooksLikeXml(byte[] file)
    {
        var start = Encoding.UTF8.GetString(file.AsSpan(0, Math.Min(file.Length, 100))).TrimStart('\ufeff', ' ', '\r', '\n', '\t');
        return start.StartsWith('<');
    }
}
