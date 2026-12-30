namespace Validator.Tests;

public class NumberKindTests
{
    [Test]
    public async Task Every_example_is_recognised_as_only_its_own_kind()
    {
        foreach (var kind in NumberKind.All)
        {
            var found = NumberKind.Detect(kind.Example);
            await Assert.That(found.Select(f => f.Kind.Name)).IsEquivalentTo([kind.Name]);
            await Assert.That(found[0].Verdict.Error).IsNull();
        }
    }

    [Test]
    [Arguments("IBAN", "be71 0961 2345 6769")]
    [Arguments("IBAN", "NL91 ABNA 0417 1643 00")]
    [Arguments("IBAN", "GB82-WEST-1234-5698-7654-32")]
    [Arguments("IBAN", "MT84MALT011000012345MTLCAST001S")]
    [Arguments("BIC", "DEUTDEFF500")]
    [Arguments("Structured reference", "***090/9337/55493***")]
    [Arguments("Structured reference", "090933755493")]
    [Arguments("Structured reference", "+++000/0000/09797+++")]
    [Arguments("Enterprise or VAT number", "BE0202239951")]
    [Arguments("Enterprise or VAT number", "202.239.951")]
    [Arguments("SEPA creditor identifier", "FR72ZZZ123456")]
    [Arguments("Payment card", "5555555555554444")]
    [Arguments("Payment card", "378282246310005")]
    [Arguments("EAN / barcode", "4006381333931")]
    [Arguments("EAN / barcode", "036000291452")]
    [Arguments("EAN / barcode", "96385074")]
    [Arguments("ISBN", "0-8044-2957-X")]
    public async Task Recognises_a_valid_number(string kind, string text)
    {
        var found = NumberKind.Detect(text);
        await Assert.That(found.Select(f => f.Kind.Name)).Contains(kind);
        await Assert.That(found.All(f => f.Verdict.IsValid)).IsTrue();
    }

    [Test]
    [Arguments("IBAN", "BE72 0961 2345 6769", "needs 71")]
    [Arguments("IBAN", "BE71 0961 2345 676", "has 16 characters, and this has 15")]
    [Arguments("IBAN", "XX71 0961 2345 6769", "XX isn't")]
    [Arguments("IBAN", "BE71 0961 2345 676é", "only letters and digits")]
    [Arguments("BIC", "GEBAQQBB", "QQ")]
    [Arguments("Structured reference", "+++090/9337/55494+++", "needs 93")]
    [Arguments("Structured reference", "+++090/9337/5549+++", "12 digits, and this has 11")]
    [Arguments("Creditor reference", "RF19 5390 0754 7034", "needs 18")]
    [Arguments("Enterprise or VAT number", "BE 0202.239.952", "needs 51")]
    [Arguments("Enterprise or VAT number", "2202239951", "establishment")]
    [Arguments("Establishment number", "2.000.000.338", "needs 39")]
    [Arguments("Establishment number", "0202239951", "starts with 2 to 8")]
    [Arguments("SEPA creditor identifier", "DE97ZZZ09999999999", "needs 98")]
    [Arguments("Energy meter (EAN)", "541448820000123450", "check digit")]
    [Arguments("Energy meter (EAN)", "641448820000123450", "starts with 54")]
    [Arguments("National register number", "85.07.30-033.29", "28 (born before 2000)")]
    [Arguments("Payment card", "4111 1111 1111 1112", "needs 1")]
    [Arguments("EAN / barcode", "5412345678909", "needs 8")]
    [Arguments("ISBN", "978-0-306-40615-8", "needs 7")]
    [Arguments("ISBN", "9790306406157", "978 or 979")]
    public async Task Says_what_is_wrong(string kind, string text, string error)
    {
        var verdict = Check(kind, text);
        await Assert.That(verdict.Error).IsNotNull().And.Contains(error);
    }

    [Test]
    public async Task A_Belgian_IBAN_also_needs_a_right_account_number()
    {
        var iban = "BE" + CheckDigits.Iso97("BE", "096123456768") + "096123456768";
        await Assert.That(Check("IBAN", iban).Error).IsNotNull().And.Contains("the last two");
    }

    [Test]
    [Arguments("850730033", false, "30/07/1985", "male")]
    [Arguments("050615002", true, "15/06/2005", "female")]
    [Arguments("854730033", false, "30/07/1985", "male")]
    [Arguments("852730033", false, "30/07/1985", "not known")]
    [Arguments("850000033", false, "1985, date not known", "male")]
    [Arguments("000229001", true, "29/02/2000", "male")]
    public async Task Reads_a_national_register_number(string digits, bool from2000, string born, string sex)
    {
        var verdict = Check("National register number", digits + CheckDigits.Complement97((from2000 ? "2" : "") + digits));
        await Assert.That(verdict.Error).IsNull();
        await Assert.That(verdict.Facts).Contains(new Line("Born", born));
        await Assert.That(verdict.Facts).Contains(new Line("Registered sex", sex));
    }

    [Test]
    [Arguments("850231033", false)] // 31 February
    [Arguments("000229001", false)] // 1900 wasn't a leap year
    [Arguments("990101001", true)] // 2099
    [Arguments("851330033", false)] // month 13
    [Arguments("856130033", false)] // month 61
    [Arguments("850730000", false)]
    public async Task Refuses_an_impossible_national_register_number(string digits, bool from2000)
    {
        var verdict = Check("National register number", digits + CheckDigits.Complement97((from2000 ? "2" : "") + digits));
        await Assert.That(verdict.Error).IsNotNull().And.StartsWith("The check digits are right");
    }

    [Test]
    [Arguments("Enterprise or VAT number", "0202239951", "0208:0202239951")]
    [Arguments("ISBN", "0306406152", "9780306406157")]
    [Arguments("ISBN", "9780306406157", "0306406152")]
    [Arguments("IBAN", "BE71096123456769", "BE71 0961 2345 6769")]
    public async Task Gives_the_other_ways_to_write_it(string kind, string text, string form) =>
        await Assert.That(Check(kind, text).Forms.Select(f => f.Value)).Contains(form);

    [Test]
    [Arguments("")]
    [Arguments("0")]
    [Arguments("BE")]
    [Arguments("abc é ٣٣٣")]
    [Arguments("99999999999999999999999999999999999999999999")]
    public async Task Every_kind_survives_any_text(string text)
    {
        await Assert.That(NumberKind.Detect(text)).IsEmpty();
        foreach (var kind in NumberKind.All)
        {
            await Assert.That(kind.Check(Text.Compact(text)).IsValid).IsFalse();
        }
    }

    [Test]
    public async Task Numbers_are_parsable_values()
    {
        await Assert.That(EnterpriseNumber.Parse("BE 0202.239.951")).IsEqualTo(EnterpriseNumber.Parse("202239951"));
        await Assert.That(Isbn.Parse("0-306-40615-2")).IsEqualTo(Isbn.Parse("978-0-306-40615-7"));
        await Assert.That(IbanNumber.Parse("BE71096123456769").ToString()).IsEqualTo("BE71 0961 2345 6769");
        await Assert.That(IbanNumber.TryParse(null, null, out var none)).IsFalse();
        await Assert.That(none.ToString()).IsEqualTo("");
        await Assert.That(() => CardNumber.Parse("4111 1111 1111 1112")).Throws<FormatException>();
    }

    private static Verdict Check(string kind, string text) => NumberKind.All.Single(k => k.Name == kind).Check(Text.Compact(text));
}
