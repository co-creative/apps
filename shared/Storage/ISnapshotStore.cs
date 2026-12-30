namespace CoCreative.Apps.Storage;

/// <summary>Where the complete database file is kept between visits.</summary>
public interface ISnapshotStore
{
    /// <summary>Takes the database for this tab. False when another tab has it.</summary>
    ValueTask<bool> AcquireAsync(string name);

    /// <summary>The saved file, or null when there is none.</summary>
    ValueTask<byte[]?> LoadAsync(string name);

    /// <summary>Replaces the saved file: completely, or not at all.</summary>
    ValueTask SaveAsync(string name, byte[] content);
}

/// <summary>A problem with the stored data. The message is meant for the user.</summary>
public sealed class StorageException(string message, Exception? innerException = null) : Exception(message, innerException);
