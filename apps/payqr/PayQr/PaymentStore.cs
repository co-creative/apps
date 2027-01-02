using System.Globalization;
using CoCreative.Apps.Storage;
using Net.Code.ADONet;
using Net.Code.EpcQr;

namespace PayQr;

/// <summary>A saved payment. Dates are ISO text and the amount is in cents, because SQLite has no types for them.</summary>
[MapFromDataRecord]
public partial record Payment(int Id, string Name, string Iban, string? Bic, long? Cents, string? Reference, string? DueOn, string? PaidOn, string? Number, string? IssuedOn)
{
    public decimal? Amount => Cents / 100m;
    public DateOnly? Due => Parse(DueOn);
    public DateOnly? Paid => Parse(PaidOn);
    public DateOnly? Issued => Parse(IssuedOn);

    private static DateOnly? Parse(string? date) => date is null ? null : DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}

/// <summary>A name of the user: the customer on an invoice, so never the payee.</summary>
[MapFromDataRecord]
public partial record OwnName(string Name);

public sealed class PaymentStore(AppDatabase database)
{
    public static DatabaseSettings Settings { get; } = new("payqr", 0x50415951, // "PAYQ"
    [
        """
        CREATE TABLE Payment (
            Id INTEGER PRIMARY KEY,
            Name TEXT NOT NULL,
            Iban TEXT NOT NULL,
            Bic TEXT,
            Cents INTEGER,
            Reference TEXT,
            DueOn TEXT,
            PaidOn TEXT
        )
        """,
        """
        ALTER TABLE Payment ADD COLUMN Number TEXT;
        ALTER TABLE Payment ADD COLUMN IssuedOn TEXT;
        CREATE TABLE OwnName (Name TEXT PRIMARY KEY);
        """,
    ]);

    public Task<List<Payment>> AllAsync() => database.ReadAsync(async db =>
    {
        var payments = new List<Payment>();
        await foreach (var payment in db.Sql("SELECT Id, Name, Iban, Bic, Cents, Reference, DueOn, PaidOn, Number, IssuedOn FROM Payment ORDER BY PaidOn IS NOT NULL, DueOn IS NULL, DueOn, Id DESC").AsEnumerableAsync<Payment>())
        {
            payments.Add(payment);
        }

        return payments;
    });

    /// <summary>Adds the payment, or changes it when <paramref name="id"/> is given. Returns its id.</summary>
    public async Task<int> SaveAsync(int? id, EpcPayment payment, DateOnly? due, string? number = null, DateOnly? issued = null)
    {
        await database.WriteAsync(async db =>
        {
            id ??= await db.Sql("SELECT COALESCE(MAX(Id), 0) + 1 FROM Payment").AsScalarAsync<int>();
            await db.Sql("""
                INSERT INTO Payment (Id, Name, Iban, Bic, Cents, Reference, DueOn, Number, IssuedOn)
                VALUES (@Id, @Name, @Iban, @Bic, @Cents, @Reference, @DueOn, @Number, @IssuedOn)
                ON CONFLICT (Id) DO UPDATE SET Name = excluded.Name, Iban = excluded.Iban, Bic = excluded.Bic,
                    Cents = excluded.Cents, Reference = excluded.Reference, DueOn = excluded.DueOn,
                    Number = excluded.Number, IssuedOn = excluded.IssuedOn
                """)
                // One by one: trimming removes the properties that WithParameters(new { ... }) would look for.
                .WithParameter("Id", id.Value)
                .WithParameter("Name", payment.Name)
                .WithParameter("Iban", payment.Iban.ToString())
                .WithParameter("Bic", payment.Bic?.ToString())
                .WithParameter("Cents", payment.Amount is { } amount ? (long?)(amount * 100) : null)
                .WithParameter("Reference", payment.Remittance?.Value)
                .WithParameter("DueOn", Text(due))
                .WithParameter("Number", string.IsNullOrWhiteSpace(number) ? null : number.Trim())
                .WithParameter("IssuedOn", Text(issued))
                .AsNonQueryAsync();
        });
        return id!.Value;
    }

    public Task SetPaidAsync(int id, DateOnly? paid) => database.WriteAsync(db =>
        db.Sql("UPDATE Payment SET PaidOn = @paid WHERE Id = @id").WithParameter("paid", Text(paid)).WithParameter("id", id).AsNonQueryAsync());

    public Task DeleteAsync(int id) => database.WriteAsync(db =>
        db.Sql("DELETE FROM Payment WHERE Id = @id").WithParameter("id", id).AsNonQueryAsync());

    public Task<List<string>> OwnNamesAsync() => database.ReadAsync(async db =>
    {
        var names = new List<string>();
        await foreach (var own in db.Sql("SELECT Name FROM OwnName ORDER BY Name").AsEnumerableAsync<OwnName>())
        {
            names.Add(own.Name);
        }

        return names;
    });

    public Task AddOwnNameAsync(string name) => database.WriteAsync(db =>
        db.Sql("INSERT OR IGNORE INTO OwnName (Name) VALUES (@name)").WithParameter("name", name).AsNonQueryAsync());

    public Task RemoveOwnNameAsync(string name) => database.WriteAsync(db =>
        db.Sql("DELETE FROM OwnName WHERE Name = @name").WithParameter("name", name).AsNonQueryAsync());

    private static string? Text(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
