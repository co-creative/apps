using Net.Code.Identifiers;

namespace CoCreative.Apps.Documents;

/// <summary>How the text of an invoice was obtained, from the most to the least reliable.</summary>
public enum InvoiceSource
{
    /// <summary>An electronic invoice (UBL): exact.</summary>
    Ubl,
    /// <summary>The text in a PDF: exact characters, but their meaning is a guess.</summary>
    PdfText,
    /// <summary>Text recognised in an image: characters can be wrong.</summary>
    Ocr,
}

/// <summary>What was found on an invoice to pay it with. Anything can be missing.</summary>
public sealed record Invoice(InvoiceSource Source)
{
    /// <summary>Who may have sent it, the most likely first.</summary>
    public IReadOnlyList<string> Names { get; init; } = [];

    public string? SupplierName => Names.Count > 0 ? Names[0] : null;

    /// <summary>All valid account numbers, in the order of the document.</summary>
    public IReadOnlyList<Iban> Ibans { get; init; } = [];

    public Bic? Bic { get; init; }
    public decimal? Amount { get; init; }

    /// <summary>A Belgian structured communication, a creditor reference or a free text.</summary>
    public string? Reference { get; init; }

    public string? Number { get; init; }
    public DateOnly? IssueDate { get; init; }
    public DateOnly? DueDate { get; init; }

    /// <summary>What the user has to look at.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>The line of the document in which a value was found, by the name of the property. Empty for UBL.</summary>
    public IReadOnlyDictionary<string, string> Evidence { get; init; } = new Dictionary<string, string>();

    /// <summary>The text the values come from. Empty for UBL.</summary>
    public string Text { get; init; } = "";

    /// <summary>What was tried to read the document, in order.</summary>
    public IReadOnlyList<ReadingStep> Steps { get; init; } = [];
}

/// <summary>One attempt to read a document, for the user.</summary>
public sealed record ReadingStep(string Name, string Result, TimeSpan Duration);
