using System.Runtime.InteropServices;
using ControlGallery.Panels;
using ModernFormsNext;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Threading;

internal static class ExpanderScenario
{
    internal static int Run()
    {
        using var form = new Form { Text = "Expander gallery", ClientSize = new(450, 480) };
        var root = form.Controls.Add(new PaintProbe { Dock = DockStyle.Fill });
        var gallery = root.Controls.Add(new ExpanderPanel { Dock = DockStyle.Fill });
        var section = (Expander)gallery.Controls[0];
        Exception? failure = null;
        form.Shown += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            try
            {
                nint hwnd = form.PlatformHandle.Handle;
                foreach (var theme in new[] { BuiltInThemes.Light, BuiltInThemes.Dark })
                {
                    if (!ThemeManager.Current.Apply(theme, new ThemeApplyOptions { TextScale = 1.5, Transition = new ThemeTransitionOptions { Enabled = false } }).Success)
                        throw new InvalidOperationException("Failed to apply scaled theme.");
                    int before = root.Paints;
                    root.Invalidate();
                    if (!RedrawWindow(hwnd, 0, 0, 0x0001 | 0x0100) || root.Paints <= before)
                        throw new InvalidOperationException("The HWND did not paint the gallery.");
                    section.ToggleButton.Select();
                    SendMessage(hwnd, 0x0100, 0x20, 1);
                    SendMessage(hwnd, 0x0101, 0x20, unchecked((nint)0xC0000001));
                    if (section.IsExpanded || section.Content!.Visible)
                        throw new InvalidOperationException("Space did not collapse the section.");
                    if (!section.AccessibilityObject.PerformAction(AccessibleActions.Expand) || !section.Content.Visible)
                        throw new InvalidOperationException("Accessible expansion did not restore the editor.");
                }
            }
            catch (Exception error) { failure = error; }
            finally { Application.Exit(); }
        });
        Application.Run(form);
        if (failure is not null) throw failure;
        Console.WriteLine("EXPANDER:PASS:HWND");
        return 0;
    }

    private sealed class PaintProbe : Panel
    {
        internal int Paints;
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            Paints++;
        }
    }

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(nint hwnd, nint update, nint region, uint flags);
}
