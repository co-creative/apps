using System.Text.RegularExpressions;
using CoCreative.Apps.Documents;
using Net.Code.EpcQr;

namespace PayQr;

/// <summary>The payment as the user types it.</summary>
public sealed partial class PaymentForm
{
    /// <summary>The saved payment this is about, if any.</summary>
    public int? Id { get; set; }

    public string? Name { get; set; }
    public string? Iban { get; set; }
    public string? Bic { get; set; }
    public string? Amount { get; set; }
    public string? Reference { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? Number { get; set; }
    public DateOnly? IssueDate { get; set; }

    public static PaymentForm From(Invoice invoice) => new()
    {
        Name = invoice.SupplierName,
        Iban = invoice.Ibans.Count > 0 ? invoice.Ibans[0].ToString("F") : null,
        Bic = invoice.Bic?.ToString(),
        Amount = invoice.Amount is { } amount ? Format.Amount(amount) : null,
        Reference = invoice.Reference,
        DueDate = invoice.DueDate,
        Number = invoice.Number,
        IssueDate = invoice.IssueDate,
    };

    public static PaymentForm From(Payment payment) => new()
    {
        Id = payment.Id,
        Name = payment.Name,
        // An account that was saved with an earlier version can be refused now: then it is shown as it is, with the error.
        Iban = Net.Code.Identifiers.Iban.TryParse(payment.Iban, out var iban) ? iban.ToString("F") : payment.Iban,
        Bic = payment.Bic,
        Amount = payment.Amount is { } amount ? Format.Amount(amount) : null,
        Reference = payment.Reference,
        DueDate = payment.Due,
        Number = payment.Number,
        IssueDate = payment.Issued,
    };

    /// <summary>The payment, or null when something is missing or wrong. <paramref name="errors"/> has a message by field.</summary>
    public EpcPayment? Check(out IReadOnlyDictionary<string, string> errors)
    {
        var found = new Dictionary<string, string>();
        errors = found;

        var hasIban = Net.Code.Identifiers.Iban.TryParse(Iban, out var iban);
        if (!hasIban && !IsEmpty(Iban))
        {
            found[nameof(Iban)] = "This isn't a valid account number. Check it for a typing error.";
        }

        Net.Code.Identifiers.Bic? bic = null;
        if (!IsEmpty(Bic))
        {
            if (Net.Code.Identifiers.Bic.TryParse(Bic, out var parsed))
            {
                bic = parsed;
            }
            else
            {
                found[nameof(Bic)] = "This isn't a valid BIC. You can leave it empty.";
            }
        }

        decimal? amount = null;
        if (!IsEmpty(Amount))
        {
            if (Format.TryParseAmount(Amount!, out var value) && value is >= 0.01m and <= 999_999_999.99m)
            {
                amount = value;
            }
            else
            {
                found[nameof(Amount)] = "This isn't an amount, such as 121,00.";
            }
        }

        EpcRemittance? remittance = null;
        var reference = Reference?.Trim() ?? "";
        if (EpcRemittance.TryParseStructured(reference, out var structured))
        {
            remittance = structured;
        }
        else if (Structured().IsMatch(reference))
        {
            found[nameof(Reference)] = "The check digits of this reference are wrong. Check it for a typing error.";
        }
        else if (reference.Length > 140)
        {
            found[nameof(Reference)] = "A reference has at most 140 characters.";
        }
        else if (reference.Length > 0)
        {
            remittance = EpcRemittance.Unstructured(reference);
        }

        if (!hasIban || IsEmpty(Name) || found.Count > 0)
        {
            return null;
        }

        var payment = new EpcPayment { Name = Name!.Trim(), Iban = iban, Bic = bic, Amount = amount, Remittance = remittance };
        foreach (var error in payment.Validate())
        {
            found.TryAdd(error.Field, error.Message);
        }

        return found.Count == 0 ? payment : null;
    }

    private static bool IsEmpty(string? text) => string.IsNullOrWhiteSpace(text);

    // Meant as a structured reference, so never sent as free text when it is wrong.
    [GeneratedRegex(@"^(?:[+*]{3}.*|\d{3}/\d{4}/\d{5}|RF\d{2}[ A-Z0-9]+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Structured();
}
