using CoCreative.Apps.Storage;
using Net.Code.EpcQr;
using Net.Code.Identifiers;
using Net.Code.Identifiers.Belgium;

namespace PayQr.Tests;

public class PaymentStoreTests
{
    private static readonly EpcPayment Example = new()
    {
        Name = "Peeters BV",
        Iban = Iban.Parse("BE71 0961 2345 6769"),
        Amount = 1331.10m,
        Remittance = StructuredCommunication.Parse("+++090/9337/55493+++"),
    };

    [Test]
    public async Task Keeps_a_payment()
    {
        var store = Open();
        await store.SaveAsync(null, Example, new DateOnly(2027, 1, 13));

        var saved = (await store.AllAsync()).Single();
        await Assert.That(saved.Amount).IsEqualTo(1331.10m);
        await Assert.That(saved.Due).IsEqualTo(new DateOnly(2027, 1, 13));
        await Assert.That(saved.Paid).IsNull();

        // And back into the form: the same payment.
        await Assert.That(PaymentForm.From(saved).Check(out _)).IsEqualTo(Example);
    }

    [Test]
    public async Task Saving_again_changes_the_payment_and_keeps_the_paid_date()
    {
        var store = Open();
        var id = await store.SaveAsync(null, Example, null);
        await store.SetPaidAsync(id, new DateOnly(2027, 1, 10));
        await store.SaveAsync(id, Example with { Amount = null }, null);

        var saved = (await store.AllAsync()).Single();
        await Assert.That(saved.Amount).IsNull();
        await Assert.That(saved.Paid).IsEqualTo(new DateOnly(2027, 1, 10));
    }

    [Test]
    public async Task Unpaid_payments_come_first_by_due_date()
    {
        var store = Open();
        var paid = await store.SaveAsync(null, Example with { Name = "paid" }, new DateOnly(2026, 1, 1));
        await store.SetPaidAsync(paid, new DateOnly(2026, 1, 1));
        await store.SaveAsync(null, Example with { Name = "no date" }, null);
        await store.SaveAsync(null, Example with { Name = "later" }, new DateOnly(2027, 2, 1));
        await store.SaveAsync(null, Example with { Name = "soon" }, new DateOnly(2027, 1, 1));

        await Assert.That(string.Join(", ", (await store.AllAsync()).Select(p => p.Name))).IsEqualTo("soon, later, no date, paid");
    }

    [Test]
    public async Task Keeps_the_invoice_number_and_date()
    {
        var store = Open();
        await store.SaveAsync(null, Example, null, " 2026-0412 ", new DateOnly(2026, 12, 14));

        var form = PaymentForm.From((await store.AllAsync()).Single());
        await Assert.That(form.Number).IsEqualTo("2026-0412");
        await Assert.That(form.IssueDate).IsEqualTo(new DateOnly(2026, 12, 14));
    }

    [Test]
    public async Task Remembers_own_names()
    {
        var store = Open();
        await store.AddOwnNameAsync("Mijn Firma BV");
        await store.AddOwnNameAsync("Mijn Firma BV");
        await Assert.That(await store.OwnNamesAsync()).IsEquivalentTo(["Mijn Firma BV"]);

        await store.RemoveOwnNameAsync("Mijn Firma BV");
        await Assert.That(await store.OwnNamesAsync()).IsEmpty();
    }

    [Test]
    public async Task Data_of_the_first_version_is_kept()
    {
        var files = new MemoryStore();
        using (var old = new AppDatabase(PaymentStore.Settings with { Migrations = [PaymentStore.Settings.Migrations[0]] }, files))
        {
            await old.WriteAsync(db => db.Sql("INSERT INTO Payment (Id, Name, Iban, Cents) VALUES (1, 'Peeters BV', 'BE71096123456769', 100)").AsNonQueryAsync());
        }

        var saved = (await new PaymentStore(new AppDatabase(PaymentStore.Settings, files)).AllAsync()).Single();
        await Assert.That(saved.Name).IsEqualTo("Peeters BV");
        await Assert.That(saved.Number).IsNull();
    }

    [Test]
    public async Task Deletes_a_payment()
    {
        var store = Open();
        await store.DeleteAsync(await store.SaveAsync(null, Example, null));
        await Assert.That(await store.AllAsync()).IsEmpty();
    }

    private static PaymentStore Open() => new(new AppDatabase(PaymentStore.Settings, new NoStore()));

    private sealed class MemoryStore : ISnapshotStore
    {
        private byte[]? _content;
        public ValueTask<bool> AcquireAsync(string name) => new(true);
        public ValueTask<byte[]?> LoadAsync(string name) => new(_content);
        public ValueTask SaveAsync(string name, byte[] content)
        {
            _content = content;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class NoStore : ISnapshotStore
    {
        public ValueTask<bool> AcquireAsync(string name) => new(true);
        public ValueTask<byte[]?> LoadAsync(string name) => new((byte[]?)null);
        public ValueTask SaveAsync(string name, byte[] content) => ValueTask.CompletedTask;
    }
}
