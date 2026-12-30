using System.Text;
using Net.Code.Pdf.Templating;

namespace CoCreative.Apps.Documents.Tests;

public class InvoiceReaderTests
{
    private const string Template = """
        # Peeters BV

        Factuur 2026-0412

        :::table rowsFrom=lines
        | Omschrijving | Bedrag |
        |--------------|-------:|
        | {{ description }} | {{ amount }} |
        :::

        Te betalen: 121,00 EUR

        IBAN BE71 0961 2345 6769

        Mededeling +++090/9337/55493+++
        """;

    [Test]
    public async Task Reads_the_text_of_a_PDF_without_OCR()
    {
        var ocr = new FakeOcr("");
        var invoice = await new InvoiceReader(ocr).ReadAsync(Pdf());

        await Assert.That(invoice.Source).IsEqualTo(InvoiceSource.PdfText);
        await Assert.That(invoice.SupplierName).IsEqualTo("Peeters BV");
        await Assert.That(invoice.Amount).IsEqualTo(121.00m);
        await Assert.That(invoice.Reference).IsEqualTo("+++090/9337/55493+++");
        await Assert.That(invoice.Ibans.Single().ToString()).IsEqualTo("BE71096123456769");
        await Assert.That(ocr.Calls).IsEqualTo(0);
        await Assert.That(invoice.Steps.Count).IsEqualTo(2);
        await Assert.That(invoice.Steps[1].Result).Contains("used");
    }

    [Test]
    public async Task Prefers_the_electronic_invoice_in_a_PDF()
    {
        var pdf = Pdf(new RenderSettings
        {
            Attachments = [new PdfAttachment("invoice.xml", Encoding.UTF8.GetBytes(Ubl()), "application/xml")],
        });
        var invoice = await new InvoiceReader(new FakeOcr("")).ReadAsync(pdf);

        await Assert.That(invoice.Source).IsEqualTo(InvoiceSource.Ubl);
        await Assert.That(invoice.Amount).IsEqualTo(242.50m);
    }

    [Test]
    public async Task Reads_a_UBL_file()
    {
        var invoice = await new InvoiceReader(new FakeOcr("")).ReadAsync(Encoding.UTF8.GetBytes("\ufeff" + Ubl()));

        await Assert.That(invoice.SupplierName).IsEqualTo("Peeters BV");
        await Assert.That(invoice.Ibans.Single().ToString()).IsEqualTo("BE71096123456769");
        await Assert.That(invoice.Bic.ToString()).IsEqualTo("GKCCBEBB");
        await Assert.That(invoice.Reference).IsEqualTo("+++090/9337/55493+++");
        await Assert.That(invoice.DueDate).IsEqualTo(new DateOnly(2027, 1, 13));
        await Assert.That(invoice.IssueDate).IsEqualTo(new DateOnly(2026, 12, 14));
    }

    [Test]
    public async Task An_amount_in_another_currency_is_not_used()
    {
        var invoice = UblReader.Read(Encoding.UTF8.GetBytes(Ubl("USD")))!;
        await Assert.That(invoice.Amount).IsNull();
        await Assert.That(invoice.Warnings.Single()).Contains("USD");
    }

    [Test]
    public async Task Uses_OCR_for_an_image_and_for_a_PDF_without_text()
    {
        var ocr = new FakeOcr("Te betalen 50,00\nBE71 0961 2345 6769");
        var reader = new InvoiceReader(ocr);

        var photo = await reader.ReadAsync([0xFF, 0xD8, 0xFF]);
        var scan = await reader.ReadAsync(DocumentTemplate.Parse("1").Render(new { }));

        await Assert.That(photo.Source).IsEqualTo(InvoiceSource.Ocr);
        await Assert.That(scan.Source).IsEqualTo(InvoiceSource.Ocr);
        await Assert.That(scan.Amount).IsEqualTo(50.00m);
        await Assert.That(ocr.Calls).IsEqualTo(2);
        await Assert.That(photo.Steps.Single().Result).IsEqualTo("93% sure of the characters.");
        await Assert.That(scan.Steps.Count).IsEqualTo(3);
    }

    [Test]
    public async Task Other_XML_is_refused() =>
        await Assert.That(() => new InvoiceReader(new FakeOcr("")).ReadAsync("<html></html>"u8.ToArray())).Throws<InvoiceException>();

    private static byte[] Pdf(RenderSettings? settings = null)
    {
        var data = new { Lines = new[] { new { Description = "Herstelling", Amount = "100,00" }, new { Description = "BTW", Amount = "21,00" } } };
        var template = DocumentTemplate.Parse(Template);
        return settings is null ? template.Render(data) : template.Render(data, settings);
    }

    private static string Ubl(string currency = "EUR") => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"
                 xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2"
                 xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
          <cbc:ID>2026-0412</cbc:ID>
          <cbc:IssueDate>2026-12-14</cbc:IssueDate>
          <cbc:DueDate>2027-01-13</cbc:DueDate>
          <cac:AccountingSupplierParty><cac:Party>
            <cac:PartyLegalEntity><cbc:RegistrationName>Peeters BV</cbc:RegistrationName></cac:PartyLegalEntity>
          </cac:Party></cac:AccountingSupplierParty>
          <cac:PaymentMeans>
            <cbc:PaymentMeansCode>30</cbc:PaymentMeansCode>
            <cbc:PaymentID>+++090/9337/55493+++</cbc:PaymentID>
            <cac:PayeeFinancialAccount>
              <cbc:ID>BE71096123456769</cbc:ID>
              <cac:FinancialInstitutionBranch><cbc:ID>GKCCBEBB</cbc:ID></cac:FinancialInstitutionBranch>
            </cac:PayeeFinancialAccount>
          </cac:PaymentMeans>
          <cac:LegalMonetaryTotal><cbc:PayableAmount currencyID="{currency}">242.50</cbc:PayableAmount></cac:LegalMonetaryTotal>
        </Invoice>
        """;

    private sealed class FakeOcr(string text) : IOcr
    {
        public int Calls { get; private set; }

        public Task<OcrResult> ReadAsync(byte[] file, bool isPdf, Action<string>? progress)
        {
            Calls++;
            return Task.FromResult(new OcrResult(DocumentText.FromPlainText(text), 1, 93.4));
        }
    }
}
