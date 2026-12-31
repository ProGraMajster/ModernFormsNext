using ModernFormsNext;
using SkiaSharp;

// A deliberately non-cooperative source used at level zero on the two platform hosts.
internal sealed class DelayedMapProvider : IMapProvider
{
    private readonly TaskCompletionSource<SKBitmap?> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal readonly TaskCompletionSource<CancellationToken> Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal CancellationToken Token { get; private set; }
    public string Attribution => "Offline";
    public bool AllowMemoryCache => false;
    public MapCapabilities Capabilities => MapCapabilities.Offline;

    public ValueTask<SKBitmap?> LoadTileAsync(MapTile tile, CancellationToken cancellationToken)
    {
        Token = cancellationToken;
        if (!Started.TrySetResult(cancellationToken)) throw new InvalidOperationException("Duplicate tile.");
        return new(result.Task);
    }

    internal SKBitmap Finish()
    {
        var bitmap = new SKBitmap(256, 256, SKColorType.Bgra8888, SKAlphaType.Premul);
        bitmap.Erase(SKColors.Red);
        result.SetResult(bitmap);
        return bitmap;
    }
}
