using System.Globalization;

namespace CoCreative.Apps.Documents.Tests;

public class InvoiceTextParserTests
{
    [Test]
    public async Task Reads_a_Dutch_invoice()
    {
        var invoice = Parse("""
            Loodgieterij Peeters BV
            Kerkstraat 12, 2000 Antwerpen
            BTW BE 0403.170.701
            Factuur 2026-0412
            Factuurdatum: 14/12/2026 Vervaldatum: 13/01/2027
            Herstelling lekkage badkamer 1.100,00
            Totaal excl. btw 1.100,00
            BTW 21% 231,00
            Totaal te betalen: € 1.331,00
            IBAN: BE71 0961 2345 6769 BIC: GKCCBEBB
            Gestructureerde mededeling: +++090/9337/55493+++
            """);

        await Assert.That(invoice.SupplierName).IsEqualTo("Loodgieterij Peeters BV");
        await Assert.That(invoice.Ibans.Single().ToString()).IsEqualTo("BE71096123456769");
        await Assert.That(invoice.Bic.ToString()).IsEqualTo("GKCCBEBB");
        await Assert.That(invoice.Amount).IsEqualTo(1331.00m);
        await Assert.That(invoice.Reference).IsEqualTo("+++090/9337/55493+++");
        await Assert.That(invoice.Number).IsEqualTo("2026-0412");
        await Assert.That(invoice.DueDate).IsEqualTo(new DateOnly(2027, 1, 13));
        await Assert.That(invoice.Warnings).IsEmpty();
    }

    [Test]
    public async Task Reads_a_French_invoice_without_a_structured_reference()
    {
        var invoice = Parse("""
            Boulangerie Dupont SRL
            Facture n° F-2026/88
            Total HTVA 100,00 €
            TVA 6 % 6,00 €
            Total TVAC 106,00 €
            Échéance : 31.01.2027
            Compte BE71096123456769
            """);

        await Assert.That(invoice.SupplierName).IsEqualTo("Boulangerie Dupont SRL");
        await Assert.That(invoice.Amount).IsEqualTo(106.00m);
        await Assert.That(invoice.Reference).IsEqualTo("F-2026/88");
        await Assert.That(invoice.DueDate).IsEqualTo(new DateOnly(2027, 1, 31));
        await Assert.That(invoice.Ibans).Count().IsEqualTo(1);
    }

    [Test]
    public async Task A_reference_with_wrong_check_digits_is_reported_and_not_used()
    {
        // As Tesseract read it from a poor scan: 090 became 000.
        var invoice = Parse("Invoice INV-7\n+++000/9337/55493+++");

        await Assert.That(invoice.Reference).IsEqualTo("INV-7");
        await Assert.That(invoice.Warnings.Single()).Contains("+++000/9337/55493+++");
    }

    [Test]
    public async Task An_account_number_with_wrong_check_digits_is_not_used() =>
        await Assert.That(Parse("IBAN BE72 0961 2345 6769").Ibans).IsEmpty();

    [Test]
    public async Task All_account_numbers_are_kept_once()
    {
        var invoice = Parse("KBC BE71 0961 2345 6769\nING: NL91ABNA0417164300 of BE71096123456769");
        await Assert.That(invoice.Ibans.Select(i => i.ToString())).IsEquivalentTo(["BE71096123456769", "NL91ABNA0417164300"]);
    }

    [Test]
    [Arguments("Totaal te betalen € 1.234,56", "1234.56")]
    [Arguments("Amount due: EUR 1,234.56", "1234.56")]
    [Arguments("À payer 1 234,56 €", "1234.56")]
    [Arguments("Te betalen voor 13/01/2027: 99,95", "99.95")]
    [Arguments("Te betalen\n€ 45,00", "45.00")]
    [Arguments("Totaal 121,00\nReeds betaald 21,00\nNog te betalen 100,00", "100.00")]
    [Arguments("Totaal incl. 21,00% btw 121,00", "121.00")]
    public async Task Finds_the_amount_to_pay(string text, string expected) =>
        await Assert.That(Parse(text).Amount).IsEqualTo(decimal.Parse(expected, CultureInfo.InvariantCulture));

    [Test]
    public async Task Tells_in_which_line_each_value_was_found()
    {
        var invoice = Parse("Peeters BV\nFactuur 2026-1\nTe betalen\n€ 45,00\nVervaldatum 13/01/2027\nRekening BE71 0961 2345 6769");

        await Assert.That(invoice.Evidence[nameof(Invoice.SupplierName)]).IsEqualTo("Peeters BV");
        await Assert.That(invoice.Evidence[nameof(Invoice.Amount)]).IsEqualTo("Te betalen / € 45,00");
        await Assert.That(invoice.Evidence[nameof(Invoice.Reference)]).IsEqualTo("Factuur 2026-1");
        await Assert.That(invoice.Evidence[nameof(Invoice.DueDate)]).IsEqualTo("Vervaldatum 13/01/2027");
        await Assert.That(invoice.Evidence[nameof(Invoice.Ibans)]).IsEqualTo("Rekening BE71 0961 2345 6769");
        await Assert.That(Parse("Hallo").Evidence).IsEmpty();
    }

    [Test]
    public async Task Nothing_is_found_in_other_text()
    {
        var invoice = Parse("Beste klant,\nbedankt voor uw bezoek in 2026.");
        await Assert.That(invoice.Ibans).IsEmpty();
        await Assert.That(invoice.Amount).IsNull();
        await Assert.That(invoice.Reference).IsNull();
        await Assert.That(invoice.SupplierName).IsNull();
    }

    private static Invoice Parse(string text) => InvoiceTextParser.Parse(DocumentText.FromPlainText(text), InvoiceSource.PdfText);
}
