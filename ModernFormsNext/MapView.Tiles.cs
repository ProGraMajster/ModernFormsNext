using ModernFormsNext.WindowKit.Backend;
using ModernFormsNext.WindowKit.Threading;
using SkiaSharp;

namespace ModernFormsNext;

public sealed partial class MapView
{
    // A viewport owns at most 64 decoded 256 KiB images. Retiring a request doesn't
    // free its worker slot until the provider actually returns, even across source swaps.
    private const int TileLimit = 64;
    private const int WorkerLimit = 4;
    private readonly Dictionary<MapTile, SKBitmap> tiles = [];
    private readonly Queue<MapTile> pending = [];
    private readonly List<(MapTile Key, SKRect Bounds)> placements = [];
    private readonly List<Request> workers = [];
    private bool allowCache;
    private bool planned;
    private int frameVersion;

    /// <summary>Drops current imagery, cancels outstanding work and retries on the next paint.
    /// Missing tiles and failures otherwise remain blank until the viewport changes.</summary>
    public void ReloadTiles()
    {
        RetireTiles(clear: true);
        Invalidate();
    }

    private void RetireTiles(bool clear)
    {
        frameVersion++;
        planned = false;
        placements.Clear();
        pending.Clear();
        foreach (Request worker in workers) worker.Retire();
        if (!clear) return;
        foreach (var image in tiles.Values) image.Dispose();
        tiles.Clear();
    }

    private void PlanTiles()
    {
        int level = (int)zoom;
        int count = 1 << level;
        double side = WorldSize / count;
        double left = Width * .5 - center.X * WorldSize;
        double top = Height * .5 - center.Y * WorldSize;
        int x0 = (int)Math.Floor(-left / side);
        int y0 = Math.Max(0, (int)Math.Floor(-top / side));
        int x1 = (int)Math.Ceiling((Width - left) / side);
        int y1 = Math.Min(count, (int)Math.Ceiling((Height - top) / side));
        // Crop extreme surfaces around the camera rather than allocating per viewport area.
        if (x1 - x0 > 8) { x0 = (x0 + x1 - 8) / 2; x1 = x0 + 8; }
        if (y1 - y0 > 8) { y0 = (y0 + y1 - 8) / 2; y1 = y0 + 8; }
        HashSet<MapTile> visible = [];
        for (int y = y0; y < y1; y++)
        for (int x = x0; x < x1; x++)
        {
            var key = new MapTile(level, x & (count - 1), y, mapStyle);
            placements.Add((key, new SKRect((float)(left + x * side), (float)(top + y * side),
                (float)(left + (x + 1) * side), (float)(top + (y + 1) * side))));
            if (visible.Add(key) && !tiles.ContainsKey(key)) pending.Enqueue(key);
        }
        if (tiles.Count + pending.Count > TileLimit)
        {
            foreach (var key in tiles.Keys.Where(k => !visible.Contains(k)).ToArray())
            {
                tiles[key].Dispose();
                tiles.Remove(key);
            }
        }
        planned = true;
        Pump();
    }

    private void Pump()
    {
        workers.RemoveAll(static worker => worker.PostFailed);
        while (provider != null && workers.Count < WorkerLimit && pending.TryDequeue(out var key))
        {
            var request = new Request(this, key);
            workers.Add(request);
            request.Start(provider);
        }
    }

    private void Complete(Request request)
    {
        if (!workers.Remove(request)) return;
        SKBitmap? image = request.Take();
        if (!Mounted)
        {
            image?.Dispose();
            RetireTiles(clear: true);
            return;
        }
        if (image != null)
        {
            tiles.Add(request.Key, image);
            Invalidate();
        }
        Pump();
    }

    private sealed class Request(MapView view, MapTile key)
    {
        private readonly WeakReference<MapView> owner = new(view);
        private readonly IPlatformDispatcher? dispatcher = PlatformServiceRegistry.GetService<IPlatformDispatcher>();
        private readonly Dispatcher ui = Dispatcher.UIThread;
        private readonly CancellationTokenSource stop = new();
        private readonly object sync = new();
        private SKBitmap? result;
        private bool retired;
        private bool finished;
        private Task? cancellation;
        internal MapTile Key => key;
        internal volatile bool PostFailed;

        internal void Start(IMapProvider source) => _ = Task.Run(async () =>
        {
            SKBitmap? image = null;
            try
            {
                stop.Token.ThrowIfCancellationRequested();
                image = await source.LoadTileAsync(Key, stop.Token).ConfigureAwait(false);
                if (image is { Width: 256, Height: 256, RowBytes: 1024, ColorType: SKColorType.Bgra8888,
                    AlphaType: SKAlphaType.Premul } && image.GetPixels() != IntPtr.Zero)
                {
                    lock (sync)
                    {
                        if (!retired)
                        {
                            result = image;
                            image = null;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Provider errors may include a credential-bearing URL or precise location.
                // Leave the tile blank until an explicit reload or a new viewport.
            }
            finally
            {
                image?.Dispose();
                Task? callbacks;
                lock (sync)
                {
                    finished = true;
                    callbacks = cancellation;
                }
                // Count cancellation callbacks against the same concurrency limit. A provider
                // may still register callbacks on its token until LoadTileAsync has returned.
                if (callbacks != null) await callbacks.ConfigureAwait(false);
                stop.Dispose();
            }
            try
            {
                if (dispatcher != null) dispatcher.Post(Deliver);
                else ui.Post(Deliver);
            }
            catch (Exception)
            {
                // A rejected dispatch owns no display result. Return the slot on the original
                // UI dispatcher, or reap it on the next plan if the dispatcher has shut down.
                Take()?.Dispose();
                PostFailed = true;
                try { ui.Post(Deliver); }
                catch (Exception) { /* No UI queue remains. Pump also observes PostFailed. */ }
            }
        });

        private void Deliver()
        {
            if (owner.TryGetTarget(out var map)) map.Complete(this);
            else Take()?.Dispose();
        }

        internal SKBitmap? Take()
        {
            lock (sync)
            {
                var image = result;
                result = null;
                return image;
            }
        }

        internal void Retire()
        {
            lock (sync)
            {
                if (retired) return;
                retired = true;
                // A queued dispatcher callback may never run during shutdown.
                result?.Dispose();
                result = null;
                if (!finished) cancellation = CancelAsync();
            }
        }

        private async Task CancelAsync()
        {
            try { await stop.CancelAsync().ConfigureAwait(false); }
            catch (Exception) { /* A provider's cancellation callback failed. */ }
        }
    }
}
