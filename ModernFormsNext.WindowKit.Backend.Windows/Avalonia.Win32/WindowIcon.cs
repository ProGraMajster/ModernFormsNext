using System;
using SkiaSharp;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

internal interface IWindowIconApi
{
    nint Create(SKBitmap source);
    void Install(nint icon);
    nint Current { get; }
    void Release(nint icon);
}

/// <summary>Owns only HICONs created for one HWND, never class icons or external replacements.</summary>
internal sealed class WindowIcon(IWindowIconApi api)
{
    private nint owned;
    private bool changing;
    private bool destroyed;

    internal void Replace(SKBitmap? source)
    {
        ObjectDisposedException.ThrowIf(destroyed, this);
        if (changing)
            throw new InvalidOperationException("A window icon change is already in progress.");

        changing = true;
        nint candidate = 0;
        try
        {
            if (source is not null)
            {
                candidate = api.Create(source);
                if (candidate == 0)
                    throw new InvalidOperationException("Could not create a native window icon.");
            }

            // Either synchronous send can reenter native destruction. Never query
            // a recycled HWND or publish a candidate after its window has gone.
            ObjectDisposedException.ThrowIf(destroyed, this);
            api.Install(candidate);
            ObjectDisposedException.ThrowIf(destroyed, this);
            nint current = api.Current;
            ObjectDisposedException.ThrowIf(destroyed, this);
            if (current != candidate)
                throw new InvalidOperationException("The window did not accept the requested icon.");

            // Retire the previous allocation only after its replacement is visible.
            (candidate, owned) = (owned, candidate);
        }
        finally
        {
            changing = false;
            if (candidate != 0) api.Release(candidate);
            if (destroyed) ReleaseOwned();
        }
    }

    internal void WindowDestroyed()
    {
        destroyed = true;
        // WM_NCDESTROY may be nested inside WM_SETICON. Keep both handles
        // alive until the native operation that is still using them unwinds.
        if (!changing) ReleaseOwned();
    }

    private void ReleaseOwned()
    {
        nint previous = owned;
        owned = 0;
        if (previous != 0) api.Release(previous);
    }
}
