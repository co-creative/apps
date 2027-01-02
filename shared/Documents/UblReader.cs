using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Net.Code.Identifiers;
using Net.Code.Identifiers.Belgium;

namespace CoCreative.Apps.Documents;

/// <summary>Reads an electronic invoice in UBL, the format of Peppol.</summary>
public static class UblReader
{
    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";

    /// <summary>The invoice, or null when this isn't a UBL invoice.</summary>
    public static Invoice? Read(byte[] xml)
    {
        XElement root;
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            root = XElement.Load(reader);
        }
        catch (XmlException)
        {
            return null;
        }

        if (root.Name.LocalName == "CreditNote")
        {
            return new Invoice(InvoiceSource.Ubl) { Warnings = ["This is a credit note: there is nothing to pay."] };
        }

        if (root.Name.LocalName != "Invoice" || root.Element(Cbc + "ID") is null)
        {
            return null;
        }

        var warnings = new List<string>();
        var payable = root.Element(Cac + "LegalMonetaryTotal")?.Element(Cbc + "PayableAmount");
        decimal? amount = decimal.TryParse(payable?.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
        if (payable?.Attribute("currencyID")?.Value is { } currency && currency != "EUR")
        {
            warnings.Add(string.Create(CultureInfo.InvariantCulture, $"The amount is {amount} {currency}. A payment code is always in euro."));
            amount = null;
        }
        else if (amount <= 0)
        {
            warnings.Add("There is nothing left to pay on this invoice.");
            amount = null;
        }

        var means = root.Elements(Cac + "PaymentMeans").ToList();
        var accounts = means.Elements(Cac + "PayeeFinancialAccount").ToList();
        var party = root.Element(Cac + "PayeeParty") ?? root.Element(Cac + "AccountingSupplierParty")?.Element(Cac + "Party");
        var number = Text(root.Element(Cbc + "ID"));
        var bic = accounts.Elements(Cac + "FinancialInstitutionBranch").Elements(Cbc + "ID").FirstOrDefault();
        return new Invoice(InvoiceSource.Ubl)
        {
            Names = (Text(party?.Element(Cac + "PartyLegalEntity")?.Element(Cbc + "RegistrationName"))
                ?? Text(party?.Element(Cac + "PartyName")?.Element(Cbc + "Name"))) is { } name ? [name] : [],
            Ibans = accounts.Elements(Cbc + "ID").Select(id => Iban.TryParse(id.Value, out var iban) ? iban : (Iban?)null).OfType<Iban>().Distinct().ToList(),
            Bic = Bic.TryParse(Text(bic), out var parsed) ? parsed : null,
            Amount = amount,
            Reference = Text(means.Elements(Cbc + "PaymentID").FirstOrDefault()) ?? number,
            Number = number,
            IssueDate = Date(root.Element(Cbc + "IssueDate")),
            DueDate = Date(root.Element(Cbc + "DueDate")),
            Warnings = warnings,
        };
    }

    private static DateOnly? Date(XElement? element) =>
        DateOnly.TryParseExact(Text(element), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static string? Text(XElement? element) => string.IsNullOrWhiteSpace(element?.Value) ? null : element.Value.Trim();
}
