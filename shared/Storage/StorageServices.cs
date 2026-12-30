using Microsoft.Extensions.DependencyInjection;

namespace CoCreative.Apps.Storage;

public static class StorageServices
{
    public static IServiceCollection AddAppDatabase(this IServiceCollection services, DatabaseSettings settings) => services
        .AddSingleton(settings)
        .AddSingleton<ISnapshotStore, BrowserSnapshotStore>()
        .AddSingleton<AppDatabase>()
        .AddSingleton<FileDownload>();
}
