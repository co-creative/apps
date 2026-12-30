using Net.Code.ADONet;

namespace CoCreative.Apps.Storage.Tests;

public class AppDatabaseTests
{
    private const string CreateNote = "CREATE TABLE Note (Text TEXT NOT NULL)";
    private const string AddColour = "ALTER TABLE Note ADD COLUMN Colour TEXT NOT NULL DEFAULT 'red'";

    [Test]
    public async Task Data_is_there_on_the_next_visit()
    {
        var store = new MemoryStore();
        using (var first = Open(store))
        {
            await AddAsync(first, "milk");
        }

        using var second = Open(store);
        await Assert.That(await CountAsync(second)).IsEqualTo(1);
    }

    [Test]
    public async Task A_write_that_throws_changes_nothing()
    {
        using var database = Open(new MemoryStore());
        await AddAsync(database, "milk");

        await Assert.That(() => database.WriteAsync(async db =>
        {
            await db.Sql("INSERT INTO Note VALUES ('bread')").AsNonQueryAsync();
            throw new InvalidOperationException();
        })).Throws<InvalidOperationException>();

        await Assert.That(await CountAsync(database)).IsEqualTo(1);
    }

    [Test]
    public async Task A_write_that_cant_be_saved_changes_nothing()
    {
        var store = new MemoryStore();
        using var database = Open(store);
        await AddAsync(database, "milk");
        store.IsFull = true;

        await Assert.That(() => AddAsync(database, "bread")).Throws<StorageException>();

        await Assert.That(await CountAsync(database)).IsEqualTo(1);
    }

    [Test]
    public async Task A_second_tab_is_refused()
    {
        var store = new MemoryStore { IsOpenElsewhere = true };
        using var database = Open(store);
        await Assert.That(() => CountAsync(database)).Throws<StorageException>();
    }

    [Test]
    public async Task Older_data_is_migrated()
    {
        var store = new MemoryStore();
        using (var old = Open(store))
        {
            await AddAsync(old, "milk");
        }

        using var current = Open(store, CreateNote, AddColour);
        var colour = await current.ReadAsync(db => db.Sql("SELECT Colour FROM Note").AsScalarAsync<string>());
        await Assert.That(colour).IsEqualTo("red");
    }

    [Test]
    public async Task Newer_data_is_refused_and_kept()
    {
        var store = new MemoryStore();
        using (var current = Open(store, CreateNote, AddColour))
        {
            await current.WriteAsync(db => db.Sql("INSERT INTO Note (Text) VALUES ('milk')").AsNonQueryAsync());
        }

        var saved = store.Files.Values.Single();
        using var old = Open(store);
        await Assert.That(() => CountAsync(old)).Throws<StorageException>();
        await Assert.That(store.Files.Values.Single()).IsSameReferenceAs(saved);
    }

    [Test]
    public async Task A_backup_replaces_the_data()
    {
        using var source = Open(new MemoryStore());
        await AddAsync(source, "milk");
        await AddAsync(source, "bread");
        var store = new MemoryStore();
        using (var target = Open(store))
        {
            await AddAsync(target, "old");
            await target.ImportAsync(await source.ExportAsync());
            await Assert.That(await CountAsync(target)).IsEqualTo(2);
        }

        using var next = Open(store);
        await Assert.That(await CountAsync(next)).IsEqualTo(2);
    }

    [Test]
    public async Task Another_file_is_refused_and_the_data_kept()
    {
        using var database = Open(new MemoryStore());
        await AddAsync(database, "milk");
        using var otherApp = new AppDatabase(new DatabaseSettings("other", 99, [CreateNote]), new MemoryStore());
        await AddAsync(otherApp, "secret");

        await Assert.That(async () => await database.ImportAsync(await otherApp.ExportAsync())).Throws<StorageException>();
        await Assert.That(() => database.ImportAsync("not a database, only some text"u8.ToArray())).Throws<StorageException>();
        await Assert.That(() => database.ImportAsync([])).Throws<StorageException>();

        await Assert.That(await CountAsync(database)).IsEqualTo(1);
    }

    private static AppDatabase Open(MemoryStore store, params string[] migrations) =>
        new(new DatabaseSettings("notes", 42, migrations.Length == 0 ? [CreateNote] : migrations), store);

    private static Task AddAsync(AppDatabase database, string text) => database.WriteAsync(db =>
        db.Sql("INSERT INTO Note (Text) VALUES (@text)").WithParameter("text", text).AsNonQueryAsync());

    private static Task<int> CountAsync(AppDatabase database) =>
        database.ReadAsync(db => db.Sql("SELECT COUNT(*) FROM Note").AsScalarAsync<int>());

    private sealed class MemoryStore : ISnapshotStore
    {
        public Dictionary<string, byte[]> Files { get; } = [];
        public bool IsFull { get; set; }
        public bool IsOpenElsewhere { get; init; }

        public ValueTask<bool> AcquireAsync(string name) => new(!IsOpenElsewhere);

        public ValueTask<byte[]?> LoadAsync(string name) => new(Files.GetValueOrDefault(name));

        public ValueTask SaveAsync(string name, byte[] content)
        {
            if (IsFull)
            {
                throw new StorageException("full");
            }

            Files[name] = content;
            return ValueTask.CompletedTask;
        }
    }
}
