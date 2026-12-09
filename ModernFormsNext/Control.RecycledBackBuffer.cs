using System.Drawing;
using ModernFormsNext.Diagnostics;
using SkiaSharp;

namespace ModernFormsNext;

public partial class Control
{
    internal bool TryTakeBackBuffer(long availableBytes, out RecycledBackBuffer retired)
    {
        retired = default;
        if (GetState(States.BackBufferPainting) || back_buffer is not { } buffer)
            return false;
        long bytes = (long)buffer.RowBytes * buffer.Height;
        if (bytes <= 0 || bytes > availableBytes)
            return false;

        retired = new(buffer, TakePerformanceBackBuffer(), ScaleFactor, bytes);
        back_buffer = null;
        return true;
    }

    internal bool TryRestoreBackBuffer(in RecycledBackBuffer retired)
    {
        var bitmap = retired.Bitmap;
        var size = ScaledSize;
        if (back_buffer is not null || IsDisposed || Disposing || !Visible ||
            retired.Scale != ScaleFactor || bitmap.Width != size.Width || bitmap.Height != size.Height)
            return false;

        // A new item has a new paint identity even if the storage is identical. Clear
        // old pixels and keep the original allocation lease until the bitmap really dies.
        bitmap.Erase(SKColors.Transparent);
        if (retired.Lease.IsTracked)
            Properties.AddValue(s_performanceBackBufferProperty, retired.Lease);
        back_buffer = bitmap;
        SetState(States.IsDirty, true);
        return true;
    }

    internal readonly record struct RecycledBackBuffer(
        SKBitmap Bitmap, PerformanceResourceToken Lease, SizeF Scale, long Bytes) : IDisposable
    {
        public void Dispose()
        {
            Bitmap.Dispose();
            Lease.Dispose();
        }
    }
}
