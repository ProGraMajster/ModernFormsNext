using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SkiaSharp;
using static ModernFormsNext.WindowKit.Backend.Windows.Win32.Interop.UnmanagedMethods;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32
{
    internal partial class WindowImpl
    {
        private readonly int _windowThread = Environment.CurrentManagedThreadId;
        private WindowIcon? _icon;
        private bool _destroying;

        public IEnumerable<object> Surfaces => new object[] { Handle, /* _gl, */ _framebuffer };

        /// <inheritdoc/>
        public void SetIcon(SKBitmap? icon)
        {
            VerifyWindowThread();
            ObjectDisposedException.ThrowIf(_destroying || _hwnd == 0, this);
            (_icon ??= new WindowIcon(new NativeIconApi(_hwnd))).Replace(icon);
        }

        private void VerifyWindowThread()
        {
            if (_windowThread != Environment.CurrentManagedThreadId)
                throw new InvalidOperationException("Use the thread that created the window.");
        }

        private sealed class NativeIconApi(nint hwnd) : IWindowIconApi
        {
            public nint Create(SKBitmap source)
            {
                using var bitmap = source.ToBitmap();
                return bitmap.GetHicon();
            }

            // WM_SETICON returns the previous handle, which could be borrowed.
            // Zero is a valid return even on success. Read back the window slot.
            public void Install(nint icon) => SendMessageW(hwnd, WindowsMessage.WM_SETICON, (nint)Icons.ICON_BIG, icon);
            public nint Current => SendMessageW(hwnd, WindowsMessage.WM_GETICON, (nint)Icons.ICON_BIG, 0);
            public nint Small => SendMessageW(hwnd, WindowsMessage.WM_GETICON, (nint)Icons.ICON_SMALL, 0);
            public void Release(nint icon) => DestroyIcon(icon);
        }

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern nint SendMessageW(nint hwnd, WindowsMessage message, nint slot, nint icon);
    }
}
