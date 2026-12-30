using Microsoft.JSInterop;

namespace CoCreative.Apps.Storage;

/// <summary>Gives the user a file made in the browser.</summary>
public sealed class FileDownload(IJSRuntime js)
{
    public async Task SaveAsync(string fileName, string contentType, byte[] content)
    {
        try
        {
            await using var module = await js.InvokeAsync<IJSObjectReference>("import", "./_content/CoCreative.Apps.Storage/storage.js");
            await module.InvokeVoidAsync("download", fileName, contentType, content);
        }
        catch (JSException e)
        {
            throw new StorageException("The file couldn't be downloaded: " + e.Message, e);
        }
    }
}
