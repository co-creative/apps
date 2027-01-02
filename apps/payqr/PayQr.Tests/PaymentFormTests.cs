using System.Globalization;

namespace PayQr.Tests;

public class PaymentFormTests
{
    [Test]
    public async Task A_complete_form_is_a_payment()
    {
        var payment = Form().Check(out var errors);

        await Assert.That(errors).IsEmpty();
        await Assert.That(payment!.ToPayload()).IsEqualTo("BCD\n002\n1\nSCT\n\nPeeters BV\nBE71096123456769\nEUR1331.00\n\n+++090/9337/55493+++");
    }

    [Test]
    public async Task An_empty_form_has_no_payment_and_no_errors()
    {
        await Assert.That(new PaymentForm().Check(out var errors)).IsNull();
        await Assert.That(errors).IsEmpty();
    }

    [Test]
    [Arguments(nameof(PaymentForm.Iban), "BE72 0961 2345 6769")]
    [Arguments(nameof(PaymentForm.Amount), "abc")]
    [Arguments(nameof(PaymentForm.Amount), "0")]
    [Arguments(nameof(PaymentForm.Amount), "-5")]
    [Arguments(nameof(PaymentForm.Bic), "X")]
    [Arguments(nameof(PaymentForm.Reference), "+++000/9337/55493+++")]
    [Arguments(nameof(PaymentForm.Reference), "000/9337/55493")]
    [Arguments(nameof(PaymentForm.Reference), "RF19 5390 0754 7034")]
    public async Task A_wrong_value_gives_an_error_and_no_payment(string field, string value)
    {
        var form = Form();
        typeof(PaymentForm).GetProperty(field)!.SetValue(form, value);

        await Assert.That(form.Check(out var errors)).IsNull();
        await Assert.That(errors.Keys).IsEquivalentTo([field]);
    }

    [Test]
    public async Task Other_text_is_a_free_reference()
    {
        var form = Form();
        form.Reference = "Invoice 2026-0412";
        await Assert.That(form.Check(out _)!.Remittance!.IsStructured).IsFalse();
    }

    [Test]
    [Arguments("121", "121.0")]
    [Arguments("121,5", "121.5")]
    [Arguments("€ 1.234,56", "1234.56")]
    [Arguments("1,234.56", "1234.56")]
    [Arguments("1.234", "1234.0")]
    [Arguments("1 234,56 EUR", "1234.56")]
    public async Task Reads_amounts_as_people_write_them(string text, string expected)
    {
        await Assert.That(Format.TryParseAmount(text, out var amount)).IsTrue();
        await Assert.That(amount).IsEqualTo(decimal.Parse(expected, CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task A_saved_account_that_is_refused_now_is_shown_with_its_error()
    {
        // The check digits are right, but a Belgian account has digits only. Earlier versions accepted it.
        var form = PaymentForm.From(new Payment(1, "Peeters BV", "BE32ABCD12345678", null, 100, null, null, null, null, null));

        await Assert.That(form.Iban).IsEqualTo("BE32ABCD12345678");
        await Assert.That(form.Check(out var errors)).IsNull();
        await Assert.That(errors.Keys).Contains(nameof(PaymentForm.Iban));
    }

    private static PaymentForm Form() => new()
    {
        Name = "Peeters BV",
        Iban = "BE71 0961 2345 6769",
        Amount = "1.331,00",
        Reference = "+++090/9337/55493+++",
    };
}
