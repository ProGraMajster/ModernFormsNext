using System.Drawing;
using System.Reflection;
using ModernFormsNext.WindowKit.Input;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class FocusRectangleTests
{
    [Fact]
    public void RepeatedDrawsReleaseDashWrappersBeforeReturning()
    {
        using var bitmap = new SKBitmap(64, 32);
        using var canvas = new SKCanvas(bitmap);
        var baseline = RegisteredEffects();

        // Prove the probe sees a real, independently owned native dash handle.
        using (var probe = SKPathEffect.CreateDash([1f, 1f], 0))
            Assert.Contains(probe, RegisteredEffects());

        for (int batch = 0; batch < 16; batch++)
        {
            for (int i = 0; i < 256; i++)
                canvas.DrawFocusRectangle(new Rectangle(2, 2, 60, 28), i % 3);

            var outstanding = RegisteredEffects().Except(baseline).Count();
            Assert.True(outstanding == 0, $"{outstanding} extra path effect wrappers after {(batch + 1) * 256} draws.");
        }
    }

    // SkiaSharp 4.158.1 registers wrappers by native handle. Read under its own
    // lock (finalizers can remove entries even with test parallelism disabled).
    // Keep this version-specific probe here so rendering needs no instrumentation.
    private static SKPathEffect[] RegisteredEffects()
    {
        var registry = typeof(SKObject).Assembly.GetType("SkiaSharp.HandleDictionary", throwOnError: true)!;
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var entries = (Dictionary<nint, WeakReference>)registry.GetField("instances", flags)!.GetValue(null)!;
        var field = registry.GetField("instancesLock", flags)!;
        var gate = field.GetValue(null);
        var exit = field.FieldType.GetMethod("ExitReadLock")!;
        field.FieldType.GetMethod("EnterReadLock")!.Invoke(gate, null);
        try
        {
            return entries.Values.Select(entry => entry.Target).OfType<SKPathEffect>().ToArray();
        }
        finally
        {
            exit.Invoke(gate, null);
        }
    }

    [Theory]
    [InlineData(1f, 0)]
    [InlineData(1.5f, 2)]
    [InlineData(2f, 1)]
    public void BothOverloadsPreserveWhiteStrokeAndBlackDashPhase(float scale, int inset)
    {
        using var expected = new SKBitmap(100, 64);
        using var actual = new SKBitmap(100, 64);
        using var reference = new SKCanvas(expected);
        using var canvas = new SKCanvas(actual);
        reference.Scale(scale);
        canvas.Scale(scale);
        reference.Clear(SKColors.Coral);
        var bounds = new Rectangle(3, 5, 39, 21);
        var rect = new SKRect(3 + inset, 5 + inset, 41 - inset, 25 - inset);
        using var dash = SKPathEffect.CreateDash([1f, 1f], 0);
        using var white = new SKPaint { Color = SKColors.White, IsStroke = true, StrokeWidth = 1 };
        using var black = new SKPaint { Color = SKColors.Black, IsStroke = true, StrokeWidth = 1, PathEffect = dash };
        reference.DrawRect(SKRect.Inflate(rect, -0.5f, -0.5f), white);
        reference.DrawRect(rect, black);

        canvas.Clear(SKColors.Coral);
        canvas.DrawFocusRectangle(bounds, inset);
        Assert.Equal(expected.Pixels, actual.Pixels);
        canvas.Clear(SKColors.Coral);
        canvas.DrawFocusRectangle(3, 5, 39, 21, inset);
        Assert.Equal(expected.Pixels, actual.Pixels);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TabAndShiftTabPaintCuesOnCheckBoxAndButton(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form();
        var button = form.Controls.Add(new Button { Text = "Save", TabIndex = 0 });
        var check = form.Controls.Add(new CheckBox { Text = "Keep", Top = 60, TabIndex = 1 });
        using var window = host.Show(form, new TestViewport(320, 180, scale));
        button.Select();
        window.Input.PressKey(Keys.Tab);
        AssertCue(check);
        window.Input.PressKey(Keys.Shift | Keys.Tab);
        AssertCue(button);

        void AssertCue(Control control)
        {
            Assert.True(control.Selected);
            Assert.True(control.ShowFocusCues);
            using var visible = window.CaptureRenderedSnapshot();
            form.ShowFocusCues = false;
            control.Invalidate();
            using var hidden = window.CaptureRenderedSnapshot();
            Assert.False(visible.CopyPixels().AsSpan().SequenceEqual(hidden.CopyPixels()));
        }
    }
}
