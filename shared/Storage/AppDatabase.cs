using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

namespace CoCreative.Apps.Storage;

/// <summary>What makes the database of an app its own.</summary>
/// <param name="App">The app's folder name. Also names the file.</param>
/// <param name="ApplicationId">SQLite's application_id: tells a backup of this app from another SQLite file.</param>
/// <param name="Migrations">SQL that brings the database from version n to n + 1. Only ever add to the end.</param>
public sealed record DatabaseSettings(string App, int ApplicationId, IReadOnlyList<string> Migrations);

/// <summary>
/// The SQLite database of an app. SQLite works on a file in memory; after every write the complete file goes to the
/// <see cref="ISnapshotStore"/>. That is simple and safe, and fast enough up to some tens of megabytes.
/// </summary>
public sealed class AppDatabase(DatabaseSettings settings, ISnapshotStore store) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"{settings.App}-{Guid.NewGuid():N}.db");
    private readonly string _name = $"{settings.App}/{settings.App}.db";
    private bool _isOpen;

    public string App => settings.App;

    /// <summary>Raised when all data was replaced by a backup.</summary>
    public event Action? Replaced;

    public Task<T> ReadAsync<T>(Func<IDb, Task<T>> read) => RunAsync(async () =>
    {
        await using var db = Connect(_path);
        return await read(db);
    });

    /// <summary>Runs <paramref name="write"/> in a transaction and saves the result. When either fails, nothing changes.</summary>
    public Task WriteAsync(Func<IDb, Task> write) => RunAsync(async () =>
    {
        var before = await File.ReadAllBytesAsync(_path);
        try
        {
            await using (var db = Connect(_path))
            {
                await using var transaction = await db.BeginTransactionAsync();
                await write(db);
                await transaction.CommitAsync();
            }

            await store.SaveAsync(_name, await File.ReadAllBytesAsync(_path));
        }
        catch
        {
            await File.WriteAllBytesAsync(_path, before);
            throw;
        }

        return true;
    });

    /// <summary>The complete database, as an ordinary SQLite file.</summary>
    public Task<byte[]> ExportAsync() => RunAsync(() => File.ReadAllBytesAsync(_path));

    /// <summary>Replaces all data by a backup. A file that isn't a good backup of this app changes nothing.</summary>
    public async Task ImportAsync(byte[] backup)
    {
        await RunAsync(async () =>
        {
            var candidate = _path + ".import";
            try
            {
                await File.WriteAllBytesAsync(candidate, backup);
                await CheckAsync(candidate);
                await MigrateAsync(candidate);
                await store.SaveAsync(_name, await File.ReadAllBytesAsync(candidate));
                File.Move(candidate, _path, overwrite: true);
            }
            finally
            {
                File.Delete(candidate);
            }

            return true;
        });
        Replaced?.Invoke();
    }

    public void Dispose()
    {
        File.Delete(_path);
        _gate.Dispose();
    }

    private async Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        await _gate.WaitAsync();
        try
        {
            if (!_isOpen)
            {
                await OpenAsync();
                _isOpen = true;
            }

            return await action();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task OpenAsync()
    {
        if (!await store.AcquireAsync(_name))
        {
            throw new StorageException("This app is already open in another tab. Close that tab and reload this one.");
        }

        if (await store.LoadAsync(_name) is { } saved)
        {
            await File.WriteAllBytesAsync(_path, saved);
        }

        await MigrateAsync(_path);
    }

    private async Task MigrateAsync(string path)
    {
        await using var db = Connect(path);
        var version = await db.Sql("PRAGMA user_version").AsScalarAsync<int>();
        if (version > settings.Migrations.Count)
        {
            throw new StorageException("This data was saved by a newer version of the app. Reload the page to get that version.");
        }

        if (version == settings.Migrations.Count)
        {
            return;
        }

        await using var transaction = await db.BeginTransactionAsync();
        foreach (var migration in settings.Migrations.Skip(version))
        {
            await db.Sql(migration).AsNonQueryAsync();
        }

        // PRAGMA takes no parameters; both values are integers.
        await db.Sql($"PRAGMA application_id = {settings.ApplicationId}").AsNonQueryAsync();
        await db.Sql($"PRAGMA user_version = {settings.Migrations.Count}").AsNonQueryAsync();
        await transaction.CommitAsync();
    }

    private async Task CheckAsync(string path)
    {
        try
        {
            await using var db = Connect(path);
            if (await db.Sql("PRAGMA application_id").AsScalarAsync<int>() != settings.ApplicationId)
            {
                throw new StorageException($"This file isn't a backup of {settings.App}.");
            }

            if (await db.Sql("PRAGMA quick_check").AsScalarAsync<string>() != "ok")
            {
                throw new StorageException("This backup is damaged.");
            }
        }
        catch (SqliteException e)
        {
            throw new StorageException("This file isn't a backup: it can't be read as an SQLite database.", e);
        }
    }

    // Without pooling the file is closed, and so complete, when the Db is disposed.
    private static Db Connect(string path) => new($"Data Source={path};Pooling=False", SqliteFactory.Instance);
}
