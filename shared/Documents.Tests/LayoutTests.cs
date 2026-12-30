namespace CoCreative.Apps.Documents.Tests;

/// <summary>Invoices of which the layout matters. Made up, but with the layouts of real ones.</summary>
public class LayoutTests
{
    [Test]
    public async Task Reads_values_below_the_headers_of_a_table()
    {
        var invoice = Parse(
            (17, 50, "BONDWERK vzw"), (17, 62, "Kaai 37"), (17, 74, "1000 Brussel"), (17, 92, "Tel : +3225550100"),
            (286, 92, "Mijn Firma"), (286, 104, "Dorpsstraat 1"), (286, 140, "3500 HASSELT"), (17, 165, "FACTUUR"),
            (17, 210, "KLANTNUMMER"), (153, 210, "FACTUURDATUM"), (289, 210, "FACTUURNUMMER"), (425, 210, "UW REFERENTIE"),
            (17, 231, "0669000000"), (153, 231, "18/12/2026"), (289, 231, "26920999"), (425, 231, "Lidmaatschap"),
            (17, 249, "UW BTW-NUMMER"), (153, 249, "VERVALDATUM"), (289, 249, "BETAALVOORWAARDE"),
            (17, 270, "BE0669000000"), (153, 270, "19/12/2026"), (289, 270, "DOMICILIERING"),
            (367, 620, "Totaal factuur"), (480, 620, "337,59"));

        await Assert.That(invoice.SupplierName).IsEqualTo("BONDWERK vzw");
        await Assert.That(invoice.Number).IsEqualTo("26920999");
        await Assert.That(invoice.IssueDate).IsEqualTo(new DateOnly(2026, 12, 18));
        await Assert.That(invoice.DueDate).IsEqualTo(new DateOnly(2026, 12, 19));
        await Assert.That(invoice.Amount).IsEqualTo(337.59m);
        await Assert.That(invoice.Evidence[nameof(Invoice.Number)]).IsEqualTo("FACTUURNUMMER / 26920999");
        await Assert.That(invoice.Warnings.Single()).Contains("direct debit");
    }

    // The sender has no legal form, and the customer opposite does.
    private static readonly (double, double, string)[] SideBySide =
    [
        (298, 40, "Factuur 202699"),
        (42, 150, "Jan Tuinman"), (298, 150, "MIJN FIRMA BV"), (42, 160, "Dorpsstraat 11"), (298, 160, "Dorpsstraat 1"),
        (42, 170, "3700 Tongeren"), (298, 170, "3500 Hasselt"),
        (42, 750, "tuinman@example.com"),
    ];

    [Test]
    public async Task The_sender_and_the_customer_side_by_side_are_two_names()
    {
        var invoice = Parse(SideBySide);
        await Assert.That(invoice.SupplierName).IsEqualTo("Jan Tuinman");
        await Assert.That(string.Join("|", invoice.Names)).IsEqualTo("Jan Tuinman|MIJN FIRMA BV");
    }

    [Test]
    [Arguments("Mijn Firma")]
    [Arguments("mijn-firma bvba")]
    public async Task An_own_name_is_never_the_payee(string own) =>
        await Assert.That(InvoiceTextParser.Parse(Layout(SideBySide), InvoiceSource.PdfText, [own]).Names).IsEquivalentTo(["Jan Tuinman"]);

    [Test]
    public async Task The_customer_number_can_be_among_the_details_of_the_sender()
    {
        (double, double, string)[] layout =
        [
            (34, 119, "Mijn-firma Bvba"), (313, 116, "winkel.example b.v."), (34, 128, "Dhr. Jan Janssens"), (313, 128, "Winkelweg 100, 3528 BJ Utrecht"),
            (34, 140, "DORPSSTRAAT 1"), (313, 137, "BTW nr. NL: NL000000000B01"), (34, 152, "3500 HASSELT"), (313, 149, "IBAN: NL91ABNA0417164300"),
            (313, 161, "Factuurdatum: 26 augustus 2026"), (313, 173, "Klantnummer: 3000000000"),
        ];
        await Assert.That(Parse(layout).SupplierName).IsEqualTo("winkel.example b.v.");
        await Assert.That(InvoiceTextParser.Parse(Layout(layout), InvoiceSource.PdfText, ["Mijn Firma BV"]).Names).IsEquivalentTo(["winkel.example b.v."]);
    }

    [Test]
    public async Task The_customer_can_be_on_the_left()
    {
        var invoice = Parse(
            (28, 25, "MIJN FIRMA BV"), (425, 25, "OLIEHANDEL (BELGIUM) N.V."), (28, 43, "DORPSSTRAAT 1"), (425, 34, "KAAI 100"),
            (28, 52, "3500 HASSELT"), (425, 43, "2018 ANTWERPEN"), (425, 70, "RPR : ANTWERPEN"), (425, 79, "BANK : BE71096123456769"),
            (28, 170, "KLANT : 320196 MIJN FIRMA BV"));
        await Assert.That(invoice.SupplierName).IsEqualTo("OLIEHANDEL (BELGIUM) N.V.");
        await Assert.That(invoice.Names).Count().IsEqualTo(2);
    }

    [Test]
    public async Task Small_print_does_not_hide_the_value_below_a_header()
    {
        var words = Layout((78, 270, "Nº Factura Ventas"), (225, 270, "Fecha"), (89, 289, "CM01/999"), (203, 289, "01 de Octubre de 2026"));
        var small = Enumerable.Range(0, 200).Select(i => new PageWord("letra", 1, 40 + (i % 20 * 25), 700 + (i / 20 * 6), 60 + (i % 20 * 25), 703 + (i / 20 * 6)));
        var all = words.Lines.SelectMany(l => l.Segments.Select(s => new PageWord(s.Text, 1, s.Left, l.Bottom - 5, s.Right, l.Bottom))).Concat(small);
        var invoice = InvoiceTextParser.Parse(DocumentText.From(all), InvoiceSource.PdfText);

        await Assert.That(invoice.Number).IsEqualTo("CM01/999");
        await Assert.That(invoice.IssueDate).IsEqualTo(new DateOnly(2026, 10, 1));
    }

    [Test]
    public async Task A_value_a_little_higher_than_its_label_is_on_the_same_line()
    {
        var invoice = Parse((42, 248, "Vervaldatum:"), (144, 245, "2/10/2026"), (42, 236, "Datum:"), (144, 233, "1/10/2026"));
        await Assert.That(invoice.DueDate).IsEqualTo(new DateOnly(2026, 10, 2));
        await Assert.That(invoice.IssueDate).IsEqualTo(new DateOnly(2026, 10, 1));
    }

    [Test]
    [Arguments("13/01/2027")]
    [Arguments("13-1-27")]
    [Arguments("13.01.2027")]
    [Arguments("2027-01-13")]
    [Arguments("13 januari 2027")]
    [Arguments("13 janvier 2027")]
    [Arguments("13 Jan. 2027")]
    [Arguments("13 de enero de 2027")]
    public async Task Reads_dates_as_people_write_them(string date) =>
        await Assert.That(Parse((42, 40, "Vervaldatum: " + date)).DueDate).IsEqualTo(new DateOnly(2027, 1, 13));

    [Test]
    [Arguments("Factuur 14/12/2026", null)]
    [Arguments("Factuur € 121,00", null)]
    [Arguments("Factuurnummer 2026 0412", "2026 0412")]
    [Arguments("Factuur nr: 2026-001", "2026-001")]
    [Arguments("Facture n° F-2026/88", "F-2026/88")]
    public async Task Reads_the_invoice_number(string text, string? expected) =>
        await Assert.That(Parse((42, 40, text)).Number).IsEqualTo(expected);

    [Test]
    [Arguments("Betaling binnen 30 dagen", true)]
    [Arguments("Klachten over de betaling binnen 8 dagen", false)]
    public async Task Counts_a_payment_term_from_the_invoice_date(string text, bool isTerm) =>
        await Assert.That(Parse((42, 40, "Factuurdatum 01/12/2026"), (42, 60, text)).DueDate).IsEqualTo(isTerm ? new DateOnly(2026, 12, 31) : null);

    [Test]
    [Arguments("Domiciliëring: BE71 0961 2345 6769")]
    [Arguments("Rekening BE71096123456769XXXX")]
    public async Task The_account_that_a_direct_debit_uses_is_not_the_payee(string text) =>
        await Assert.That(Parse((42, 40, text)).Ibans).IsEmpty();

    [Test]
    [Arguments("September 27, 2026")]
    [Arguments("Sep 27, 2026")]
    [Arguments("27-sep.-2026")]
    public async Task Reads_other_ways_to_write_a_date(string date) =>
        await Assert.That(Parse((42, 40, "Date of issue: " + date)).IssueDate).IsEqualTo(new DateOnly(2026, 9, 27));

    [Test]
    [Arguments("Documentnr./-datum: 2218847999/ 12.09.2026", "2218847999")]
    [Arguments("Documentnr./-datum: 2218847999 / 12.09.2026", "2218847999")]
    [Arguments("Factuurreferentie: AB-R2026.0001", "AB-R2026.0001")]
    [Arguments("Nummer: 2026 / 3299", "2026/3299")]
    [Arguments("Uw referentie: 12345", null)]
    public async Task Reads_other_names_of_the_invoice_number(string text, string? expected) =>
        await Assert.That(Parse((42, 40, text)).Number).IsEqualTo(expected);

    [Test]
    public async Task The_total_of_a_column_is_at_its_end()
    {
        var invoice = Parse(
            (138, 40, "BTW%"), (448, 40, "Totaal incl. BTW"), (138, 54, "6"), (460, 54, "13,32"), (138, 68, "21"), (460, 68, "13,74"),
            (138, 82, "Totaal"), (460, 82, "27,06"));
        await Assert.That(invoice.Amount).IsEqualTo(27.06m);
    }

    [Test]
    public async Task An_amount_next_to_a_total_goes_before_the_column_of_a_header()
    {
        var invoice = Parse((57, 40, "Product"), (517, 40, "Totaal"), (57, 55, "Krant"), (520, 55, "€52,50"), (57, 80, "Korting"), (520, 80, "-€21,00"),
            (421, 200, "Totaal:"), (543, 200, "€31,50"));
        await Assert.That(invoice.Amount).IsEqualTo(31.50m);
    }

    [Test]
    public async Task General_terms_are_not_a_label()
    {
        var invoice = Parse((42, 40, "TOTAAL :"), (400, 40, "133,97 €"), (42, 700, "Bij late betaling is een vergoeding verschuldigd van 10% met een minimum van 4.000,00 EUR per factuur"));
        await Assert.That(invoice.Amount).IsEqualTo(133.97m);
    }

    [Test]
    public async Task A_date_about_the_contract_is_not_the_due_date()
    {
        var invoice = Parse((42, 40, "Datum: 03/10/2026"), (42, 60, "Opzeggen kan voor de jaarlijkse vervaldag op 01/10/2025."), (42, 80, "Gelieve binnen de 30 dagen te betalen."));
        await Assert.That(invoice.DueDate).IsEqualTo(new DateOnly(2026, 11, 2));
    }

    [Test]
    public async Task A_label_tells_who_is_who()
    {
        var beside = Parse((100, 40, "SUPPLIER:"), (268, 40, "SOCIAAL FONDS"), (100, 60, "CUSTOMER:"), (268, 60, "MIJN FIRMA BV"));
        var above = Parse((43, 40, "From:"), (313, 40, "To:"), (43, 52, "Domeinen International"), (313, 52, "Mijn Firma BVBA"), (43, 64, "7 rue Haute"), (313, 64, "Dorpsstraat 1"),
            (43, 76, "L - 8070 Bertrange"), (313, 76, "3500 Hasselt"));
        await Assert.That(beside.SupplierName).IsEqualTo("SOCIAAL FONDS");
        await Assert.That(above.SupplierName).IsEqualTo("Domeinen International");
    }

    [Test]
    [Arguments("Laadpas is een handelsnaam van Groep Drie B.V.", "Groep Drie B.V.")]
    [Arguments("rekening BE71096123456769 (Alarmen Janssens BVBA,", "Alarmen Janssens BVBA")]
    public async Task A_name_does_not_include_the_sentence_around_it(string text, string expected) =>
        await Assert.That(Parse((42, 40, text)).SupplierName).IsEqualTo(expected);

    [Test]
    public async Task The_bank_is_not_the_payee()
    {
        var invoice = Parse((527, 37, "Betaaldienst B.V."), (486, 61, "1015 Amsterdam"), (63, 811, "IBAN NL91ABNA0417164300 Voorbeeldbank Europe PLC"));
        await Assert.That(invoice.SupplierName).IsEqualTo("Betaaldienst B.V.");
    }

    [Test]
    public async Task Without_a_name_the_site_is_the_best_guess() =>
        await Assert.That(Parse((42, 40, "Factuur 2026-1"), (42, 60, "info@kralenwinkel.example")).SupplierName).IsEqualTo("kralenwinkel.example");

    [Test]
    public async Task Tells_that_an_invoice_is_paid() =>
        await Assert.That(Parse((42, 40, "Deze factuur is volledig betaald.")).Warnings.Single()).Contains("paid already");

    [Test]
    [Arguments("Wordt aangeboden via uw SEPA mandaat met uw rekening BE71096123456769 (BIC = GKCCBEBB).")]
    [Arguments("Wij innen dit van uw bankrekening: BE71 0961 2345 6769")]
    [Arguments("We will charge your account BE71 0961 2345 6769")]
    public async Task Your_own_account_is_not_the_payee(string text)
    {
        var invoice = Parse((42, 40, text));
        await Assert.That(invoice.Ibans).IsEmpty();
        await Assert.That(string.Join(" ", invoice.Warnings)).Contains("your own");
    }

    [Test]
    public async Task An_amount_that_is_marked_as_without_VAT_is_not_the_amount_to_pay()
    {
        var invoice = Parse((149, 40, "Totaalbedrag van deze factuur:"), (427, 40, "97,86"), (499, 40, "incl. btw"),
            (149, 57, "Gelieve te betalen vóór: 25/01/2027"), (440, 57, "76,25"), (480, 57, "(Bedrag btw excl.)"));
        await Assert.That(invoice.Amount).IsEqualTo(97.86m);
        await Assert.That(invoice.DueDate).IsEqualTo(new DateOnly(2027, 1, 25));
    }

    [Test]
    public async Task A_fee_in_the_terms_is_not_the_amount_to_pay()
    {
        var invoice = Parse((24, 485, "Te betalen"), (535, 485, "36,21 EUR"), (24, 700, "verschuldigde bedragen met een minimum van 40,00 €."));
        await Assert.That(invoice.Amount).IsEqualTo(36.21m);
    }

    [Test]
    public async Task Reads_the_account_number_in_the_boxes_of_a_transfer_form()
    {
        var boxes = "BE71096123456769".Select((c, i) => ((double)(100 + (i * 14)), 728.0, c.ToString()));
        await Assert.That(Parse([(17, 728, "Compte bénéficiaire (IBAN)"[..6]), .. boxes]).Ibans).IsEmpty();
        await Assert.That(Parse([(17, 728, "Begunstigde"), .. boxes]).Ibans.Single().ToString()).IsEqualTo("BE71096123456769");
    }

    [Test]
    public async Task The_name_of_the_account_holder_is_the_payee()
    {
        var invoice = Parse((44, 274, "www.overheid.example/"), (44, 284, "belastingen"), (201, 539, "Op naam van:"), (360, 539, "Voorbeeldse Belastingdienst"));
        await Assert.That(invoice.SupplierName).IsEqualTo("Voorbeeldse Belastingdienst");
    }

    [Test]
    public async Task The_invoice_can_ask_for_another_number_as_the_reference() =>
        await Assert.That(Parse((42, 40, "Factuur 2026-1"), (42, 60, "met als mededeling uw bestelnummer : AB4ZQ72.")).Reference).IsEqualTo("AB4ZQ72");

    [Test]
    [Arguments("US$ 146,80")]
    [Arguments("$146.80")]
    [Arguments("USD 146.80")]
    public async Task An_amount_in_another_currency_is_not_used(string amount)
    {
        var invoice = Parse((42, 40, "Totaal"), (400, 40, amount));
        await Assert.That(invoice.Amount).IsNull();
        await Assert.That(invoice.Warnings.Single()).Contains("isn't in euro");
    }

    [Test]
    public async Task A_VAT_number_is_not_the_invoice_number() =>
        await Assert.That(Parse((38, 162, "Factuurnummer"), (500, 162, "BE0123456789")).Number).IsNull();

    [Test]
    public async Task Small_capitals_are_one_word()
    {
        PageWord[] words = [new("V", 1, 280, 40, 286, 47), new("ERVALDATUM", 1, 286.1, 41, 334, 47), new("3", 1, 280, 51, 285, 58), new("april", 1, 288, 51, 305, 58), new("2027", 1, 308, 51, 328, 58)];
        await Assert.That(InvoiceTextParser.Parse(DocumentText.From(words), InvoiceSource.PdfText).DueDate).IsEqualTo(new DateOnly(2027, 4, 3));
    }

    [Test]
    public async Task Dots_can_lead_from_a_label_to_its_value()
    {
        var invoice = Parse((288, 40, "FACTUUR"), (288, 60, "Nummer . . . . . .: 101599"), (288, 70, "Datum . . . . . .: 16/03-2027"), (288, 80, "Betaling voor . . .: 15/04-27"));
        await Assert.That(invoice.Number).IsEqualTo("101599");
        await Assert.That(invoice.IssueDate).IsEqualTo(new DateOnly(2027, 3, 16));
        await Assert.That(invoice.DueDate).IsEqualTo(new DateOnly(2027, 4, 15));
    }

    private static Invoice Parse(params (double, double, string)[] texts) => InvoiceTextParser.Parse(Layout(texts), InvoiceSource.PdfText);

    // Each text at its place, with letters 5 wide and 7 high.
    private static DocumentText Layout(params (double Left, double Bottom, string Text)[] texts) => DocumentText.From(texts.SelectMany(t =>
    {
        var left = t.Left;
        return t.Text.Split(' ').Select(word =>
        {
            var placed = new PageWord(word, 1, left, t.Bottom - 7, left + (word.Length * 5), t.Bottom);
            left += (word.Length + 1) * 5;
            return placed;
        }).ToList();
    }));
}