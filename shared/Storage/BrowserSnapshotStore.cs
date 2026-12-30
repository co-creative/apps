using Microsoft.JSInterop;

namespace CoCreative.Apps.Storage;

/// <summary>Keeps the file in the origin private file system (OPFS) of the browser. See wwwroot/storage.js.</summary>
public sealed class BrowserSnapshotStore(IJSRuntime js) : ISnapshotStore
{
    private IJSObjectReference? _module;

#pragma warning disable BL0016 // Not guarded: CallAsync has the try/catch, which the analyzer doesn't see.
    public ValueTask<bool> AcquireAsync(string name) => CallAsync(m => m.InvokeAsync<bool>("acquire", name));

    public ValueTask<byte[]?> LoadAsync(string name) => CallAsync(m => m.InvokeAsync<byte[]?>("load", name));

    public async ValueTask SaveAsync(string name, byte[] content) =>
        await CallAsync(m => m.InvokeAsync<bool>("save", name, content));
#pragma warning restore BL0016

    private async ValueTask<T> CallAsync<T>(Func<IJSObjectReference, ValueTask<T>> call)
    {
        try
        {
            _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./_content/CoCreative.Apps.Storage/storage.js");
            return await call(_module);
        }
        catch (JSException e)
        {
            throw new StorageException("The browser's storage doesn't work here: " + e.Message, e);
        }
    }
}
