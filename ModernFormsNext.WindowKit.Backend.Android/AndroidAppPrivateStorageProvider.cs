using ModernFormsNext.WindowKit.Platform.Storage;

namespace ModernFormsNext.WindowKit.Backend.Android;

// Read both locations again for each session. Android can move package storage.
internal sealed class AndroidAppPrivateStorageProvider(
    Func<string?> filesDirectory, Func<string?> cacheDirectory) : IAppPrivateStorageProvider
{
    public (string? Data, string? Cache) GetParents() => (filesDirectory(), cacheDirectory());
}
