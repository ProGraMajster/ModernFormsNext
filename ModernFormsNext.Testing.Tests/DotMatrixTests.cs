using System.Drawing;
using System.Globalization;
using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class DotMatrixTests
{
    private sealed class Provider(Func<string, string?> lookup) : IDotMatrixGlyphProvider, IDisposable
    {
        public List<string> Calls { get; } = [];
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
        public string? GetGlyph(string element, DotMatrixResolution resolution)
        {
            Calls.Add(element);
            return lookup(element);
        }
    }

    private static void Paint(DotMatrixDisplay display, SKBitmap bitmap, Rectangle? damage = null)
    {
        using var canvas = new SKCanvas(bitmap);
        if (damage is { } r) canvas.ClipRect(new(r.Left, r.Top, r.Right, r.Bottom));
        display.RaisePaint(new PaintEventArgs(bitmap.Info, canvas, display.Scaling), includeBackground: true);
        canvas.Flush();
    }

    [Fact]
    public void GlowAndDisposalReleasePolicyAndSettingsSubscriptionsWithoutStartingTimers()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var window = host.Show(root, 300, 80);
        var policy = AnimationScheduler.Default.Policy;
        var settings = host.Services.Settings;
        static int Subscriptions(object source, string field)
        {
            var info = source.GetType().GetField(field,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(info);
            return (info.GetValue(source) as Delegate)?.GetInvocationList().Length ?? 0;
        }
        using var initial = window.CaptureRenderedSnapshot();
        int baseline = Subscriptions(policy, "Changed");
        int preferences = Subscriptions(settings, "changed");
        int timers = host.GetDiagnostics().PendingDispatcherWorkCount;
        using var display = new DotMatrixDisplay { Text = "1", Glow = true };
        using var preview = new SKBitmap(220, 40);
        Paint(display, preview);
        Assert.Equal(baseline, Subscriptions(policy, "Changed"));
        Assert.Equal(preferences, Subscriptions(settings, "changed"));
        root.Controls.Add(display);
        using var first = window.CaptureRenderedSnapshot();
        Assert.Equal(baseline + 1, Subscriptions(policy, "Changed"));
        Assert.Equal(preferences + 1, Subscriptions(settings, "changed"));
        Assert.Equal(timers, host.GetDiagnostics().PendingDispatcherWorkCount);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
        display.Glow = false;
        Assert.Equal(baseline, Subscriptions(policy, "Changed"));
        display.Glow = true;
        using var second = window.CaptureRenderedSnapshot();
        Assert.Equal(baseline + 1, Subscriptions(policy, "Changed"));
        display.Dispose();
        Assert.Equal(baseline, Subscriptions(policy, "Changed"));
        Assert.Equal(preferences, Subscriptions(settings, "changed"));
    }

    [Theory]
    [InlineData("replace")]
    [InlineData("invalid")]
    [InlineData("throw")]
    [InlineData("resolution")]
    [InlineData("text")]
    [InlineData("reparent")]
    [InlineData("dispose")]
    public void ReentrantProviderCannotPublishAnObsoleteMaskOrGeometry(string action)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var other = root.Controls.Add(new Panel { Bounds = new(0, 70, 210, 60) });
        var window = host.Show(root, 240, 160);
        using var surface = new HighDpiRegressionTests.PersistentSurface(window);
        using var replacement = new Provider(_ => new string('1', 35));
        DotMatrixDisplay NewDisplay() => new() {
            Bounds = new(5, 5, 190, 50), Text = "8", BackColor = SKColors.Black,
            OnColor = SKColors.Lime, OffColor = SKColors.Red, TextAlign = ContentAlignment.TopLeft
        };
        using var display = root.Controls.Add(NewDisplay());
        bool first = true;
        using var original = new Provider(_ => {
            if (!first) return null;
            first = false;
            switch (action) {
                case "resolution": display.Resolution = new(8, 9); break;
                case "text": display.Text = "888"; display.FixedCells = 5; break;
                case "reparent": root.Controls.Remove(display); other.Controls.Add(display); break;
                case "dispose": display.Dispose(); break;
                default: display.GlyphProvider = replacement; break;
            }
            return action switch {
                "invalid" => "bad",
                "throw" => throw new InvalidOperationException(),
                _ => new string('0', 35)
            };
        });
        display.GlyphProvider = original;
        window.LayoutUntilStable();
        window.Backend.ConsumePendingInvalidations();
        surface.PaintFull();
        Assert.False(first);
        surface.Paint(Assert.IsType<WindowKit.Rect>(window.Backend.PendingInvalidationRegion));
        var actual = surface.Bitmap.Bytes;
        if (action == "dispose") {
            Assert.True(display.IsDisposed);
            Assert.Null(display.GlyphProvider);
            Assert.Single(original.Calls);
        }
        if (action is "replace" or "invalid" or "throw") Assert.Single(replacement.Calls);
        // Rebuild from scratch, so the oracle cannot reuse any cache populated by the callback.
        display.Parent?.Controls.Remove(display);
        if (action != "dispose") {
            var expected = (action == "reparent" ? other : root).Controls.Add(NewDisplay());
            if (action == "resolution") expected.Resolution = new(8, 9);
            if (action == "text") { expected.Text = "888"; expected.FixedCells = 5; }
            if (action is "replace" or "invalid" or "throw") expected.GlyphProvider = replacement;
        }
        root.Invalidate();
        other.Invalidate();
        window.LayoutUntilStable();
        surface.PaintFull();
        Assert.True(actual.AsSpan().SequenceEqual(surface.Bitmap.GetPixelSpan()));
    }

    [Theory]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(66)]
    public void BoundedSegmentationAgreesWithFullGraphemeBoundaries(int length)
    {
        foreach (string cluster in new[] {
            "a" + new string('\u0301', length - 1),
            "a" + new string('\u0301', length - 3) + "\U0001D165",
            "👩" + new string('\u0301', length - 5) + "\u200d💻"
        }) {
            string original = cluster + "😀";
            Assert.Equal(new[] { 0, length }, StringInfo.ParseCombiningCharacters(original));
            using var provider = new Provider(_ => null);
            using var display = new DotMatrixDisplay { GlyphProvider = provider, Text = original };
            using var bitmap = new SKBitmap(220, 40);
            Paint(display, bitmap);
            Assert.Equal(length > 64 ? new[] { "?" } : new[] { cluster, "😀" }, provider.Calls);
            Assert.Equal(length > 64, display.IsClipped);
            Assert.Equal(original, display.AccessibilityObject.Value);
            Assert.Equal(original, display.AccessibilityObject.Name);
            Assert.Equal(AccessibleActions.None, display.AccessibilityObject.SupportedActions);
        }
    }

    [Fact]
    public void DetachedDisplayAndBorrowedProviderAreCollectibleWithLiveSettingsAndPolicy()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var window = host.Show(root, 320, 100);
        var policy = AnimationScheduler.Default.Policy;
        var settings = host.Services.Settings;
        var refs = DetachWithoutDisposal(root, window);
        for (int i = 0; i < 3; i++) {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        Assert.False(refs.Display.IsAlive);
        Assert.False(refs.Provider.IsAlive);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
        settings.SetPreferences(textScale: 2);
        GC.KeepAlive(policy);
        GC.KeepAlive(settings);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static (WeakReference Display, WeakReference Provider) DetachWithoutDisposal(Panel root, TestWindowHost window)
    {
        var provider = new Provider(_ => null);
        var display = root.Controls.Add(new DotMatrixDisplay { Text = "1", Glow = true, GlyphProvider = provider });
        using var image = window.CaptureRenderedSnapshot();
        Assert.Single(provider.Calls);
        root.Controls.Remove(display);
        return (new(display), new(provider));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(2.25)]
    public void RetainedWindowDamageMatchesFreshPaintAcrossThemeAndGeometryChanges(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Light).Success);
        var root = new Panel();
        var display = root.Controls.Add(new DotMatrixDisplay {
            Bounds = new(17, 23, 190, 80), Text = "123456", ScalePolicy = DotMatrixScaling.Text
        });
        var window = host.Show(root, new TestViewport(360, 200, scale));
        window.LayoutUntilStable();
        using var surface = new HighDpiRegressionTests.PersistentSurface(window);
        surface.PaintFull();
        void Compare(Action mutate, bool oneCell = false)
        {
            window.Backend.ConsumePendingInvalidations();
            mutate();
            var damage = Assert.IsType<WindowKit.Rect>(window.Backend.PendingInvalidationRegion);
            if (oneCell) {
                Assert.InRange(damage.Width, 1, 36);
                using var profiler = Diagnostics.PerformanceProfiler.Start();
                surface.Paint(damage);
                var frame = Assert.Single(profiler.Capture().Frames);
                Assert.Equal(Diagnostics.PerformanceRedraw.PartialSurface, frame.RenderInfo.Redraw);
            } else surface.Paint(damage);
            byte[] partial = surface.Bitmap.Bytes;
            display.Invalidate();
            root.Invalidate();
            surface.PaintFull();
            Assert.True(partial.AsSpan().SequenceEqual(surface.Bitmap.GetPixelSpan()));
        }
        Compare(() => display.Text = "123496", true);
        Compare(() => display.Text = "12");
        Compare(() => display.TextAlign = ContentAlignment.BottomRight);
        Compare(() => Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark,
            new ThemeApplyOptions { TextScale = 2 }).Success));
        Assert.Equal(86 * scale, display.MatrixBounds.Width);
        Compare(() => display.FixedCells = 12);
        Assert.True(display.IsClipped);
        Compare(() => display.Resolution = new(4, 9));
        Compare(() => display.DotScale = .75f);
        Compare(() => display.Text = string.Empty);
        Compare(() => display.FixedCells = 0);
    }

    [Fact]
    public void LiveSystemContrastReplacesThePaletteAndRestoresItWithoutChangingText()
    {
        using var host = ModernFormsTestHost.Create();
        var display = new DotMatrixDisplay { Text = "8", TextAlign = ContentAlignment.TopLeft,
            BackColor = SKColors.Navy, Glow = true, Palette = new(SKColors.Lime, SKColors.Red),
            DotDiameter = 6, DotSpacing = 4, DotShape = DotMatrixShape.Square };
        var window = host.Show(display, 120, 80);
        using var before = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Lime, before.GetPixel(12, 2));
        host.Services.Settings.SetPreferences(new WindowKit.Platform.PlatformColorValues {
            ContrastPreference = WindowKit.Platform.ColorContrastPreference.High,
            BackgroundColor = Color.Black, ForegroundColor = Color.Yellow
        });
        using var high = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Yellow, high.GetPixel(12, 2));
        Assert.Equal(SKColors.Black, high.GetPixel(2, 2));
        Assert.Equal(SKColors.Black, high.GetPixel(8, 3));
        host.Services.Settings.SetPreferences();
        using var restored = window.CaptureRenderedSnapshot();
        Assert.True(before.CopyPixels().SequenceEqual(restored.CopyPixels()));
        Assert.Equal("8", display.AccessibilityObject.Value);
        Assert.False(display.HighContrast);
    }

    [Fact]
    public void SignedDecimalAndMissingGlyphMasksMatchHandDrawnRows()
    {
        var font = new DotMatrixFont();
        string Rows(string element) => font.GetGlyph(element, new());
        Assert.Equal("00000" + "00000" + "00100" + "11111" + "00100" + "00000" + "00000", Rows("+"));
        Assert.Equal("00000" + "00000" + "00000" + "11111" + "00000" + "00000" + "00000", Rows("−"));
        Assert.Equal(Rows("−"), Rows("-"));
        Assert.Equal("01110" + "10001" + "00001" + "00010" + "00100" + "00000" + "00100", Rows("😀"));
        Assert.Equal("000000011000110", Rows(".")[20..]);
        Assert.Equal("001100011000100", Rows(",")[20..]);
        Assert.Equal(Rows(","), Rows("٫"));
        Assert.Equal(10, "0123456789".Select(c => Rows(c.ToString())).Distinct().Count());
        Assert.Equal(new string('0', 35), Rows(" "));
    }

    [Fact]
    public void UniqueGraphemesEvictOldEntriesAndResolutionReplacementRebuildsGeometry()
    {
        using var provider = new Provider(_ => null);
        using var display = new DotMatrixDisplay { GlyphProvider = provider,
            BackColor = SKColors.Black, TextAlign = ContentAlignment.TopLeft, OnColor = SKColors.White };
        using var bitmap = new SKBitmap(220, 40);
        for (int i = 0; i <= 128; i++) {
            display.Text = char.ConvertFromUtf32(0x4e00 + i);
            Paint(display, bitmap);
        }
        display.Text = "一";
        Paint(display, bitmap);
        Assert.Equal(2, provider.Calls.Count(c => c == "一"));
        display.Resolution = new(1, 1);
        display.Text = "+";
        Paint(display, bitmap);
        Assert.Equal(SKColors.White, bitmap.GetPixel(1, 1));
        Assert.Equal(SKColors.Black, bitmap.GetPixel(9, 25));
        Assert.Equal(new RectangleF(0, 0, 3, 3), display.MatrixBounds);
        display.Resolution = new();
        Paint(display, bitmap);
        Assert.Equal(2, provider.Calls.Count(c => c == "+"));
        Assert.Equal(SKColors.White, bitmap.GetPixel(9, 13));
    }

    [Fact]
    public void GalleryRendersRealPanelAndIncrementsOnlyTheCustomCounter()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new DotMatrixPanel();
        var window = host.Show(panel, 400, 250);
        using var before = window.CaptureRenderedSnapshot();
        var displays = panel.Controls.OfType<DotMatrixDisplay>().ToArray();
        var counter = Assert.Single(displays, d => d.GlyphProvider != null);
        Assert.Equal(SKColors.Cyan, before.GetPixel(144, 104));
        window.Input.Click(Assert.Single(panel.Controls.OfType<Button>()));
        using var after = window.CaptureRenderedSnapshot();
        Assert.Equal("★ 0001", counter.Text);
        Assert.Equal("-12.5 °C", Assert.Single(displays, d => d.GlyphProvider == null).Text);
        Assert.False(before.CopyPixels().SequenceEqual(after.CopyPixels()));
    }

    [Fact]
    public void LiveDpiAndTextPolicyUseIndependentBoundsAndDotSamples()
    {
        using var host = ModernFormsTestHost.Create();
        var display = new DotMatrixDisplay { Text = "8", TextAlign = ContentAlignment.TopLeft,
            BackColor = SKColors.Black, OnColor = SKColors.White, OffColor = SKColors.Red, DotShape = DotMatrixShape.Square };
        var window = host.Show(display, 100, 80);
        foreach (double factor in new[] { 1, 1.25, 2.25, 1 }) {
            window.SetRenderScale(factor);
            using var image = window.CaptureRenderedSnapshot();
            Assert.Equal(new RectangleF(0, 0, (float)(19 * factor), (float)(27 * factor)), display.MatrixBounds);
            Assert.Equal(SKColors.Red, image.GetPixel(1, 1));
            Assert.Equal(SKColors.White, image.GetPixel((int)(5 * factor), 1));
            display.ScalePolicy = DotMatrixScaling.Device;
            Assert.Equal(19, display.MatrixBounds.Width);
            display.ScalePolicy = DotMatrixScaling.Text;
            display.Style.FontSize = 28;
            Assert.Equal(38 * factor, display.MatrixBounds.Width);
            display.ScalePolicy = DotMatrixScaling.Logical;
        }
        display.TextAlign = ContentAlignment.BottomRight;
        display.FixedCells = 3;
        Assert.Equal(new RectangleF(33, 53, 67, 27), display.MatrixBounds);
        window.Resize(40, 30);
        using var narrow = window.CaptureRenderedSnapshot();
        Assert.True(display.IsClipped);
        Assert.Equal(-27, display.MatrixBounds.Left);
        Assert.Equal(SKColors.White, narrow.GetPixel(26, 4));
        display.Text = "";
        Assert.Equal(67, display.MatrixBounds.Width);
        display.FixedCells = 0;
        Assert.Equal(RectangleF.Empty, display.MatrixBounds);
        Assert.False(display.IsClipped);
    }

    [Fact]
    public void DirtyRepaintMatchesFullAfterReplacementRemovalAlignmentClippingAndScale()
    {
        using var host = ModernFormsTestHost.Create();
        var display = new DotMatrixDisplay { Text = "12345", BackColor = SKColors.Black, ForeColor = SKColors.White };
        var window = host.Show(display, 160, 60);
        window.SetRenderScale(1.25);
        using var frame = window.CaptureRenderedSnapshot();
        using var retained = new SKBitmap(200, 75);
        Paint(display, retained);
        Rectangle damage = default;
        display.Invalidated += (_, e) => damage = damage.IsEmpty ? e.Value : Rectangle.Union(damage, e.Value);
        void Compare(Action update, bool partial = false)
        {
            damage = default;
            update();
            Assert.False(damage.IsEmpty);
            if (partial) Assert.InRange(damage.Width, 1, 34);
            Paint(display, retained, damage);
            using var full = new SKBitmap(200, 75);
            Paint(display, full);
            Assert.True(full.GetPixelSpan().SequenceEqual(retained.GetPixelSpan()));
        }
        Compare(() => display.Text = "12346", true);
        Compare(() => display.Text = "12");
        Compare(() => display.TextAlign = ContentAlignment.MiddleRight);
        Compare(() => display.Resolution = new(8, 10));
        Compare(() => display.DotScale = 2);
        Compare(() => display.ForeColor = SKColors.Yellow);
        Compare(() => display.FixedCells = 1);
        Compare(() => display.Text = "");
        Compare(() => display.FixedCells = 0);
    }

    [Fact]
    public void CompleteGraphemesAndOriginalPassiveValueSurviveFallbackAndClipping()
    {
        using var provider = new Provider(_ => null);
        using var display = new DotMatrixDisplay { GlyphProvider = provider, TextAlign = ContentAlignment.TopLeft,
            DotShape = DotMatrixShape.Square, OnColor = SKColors.White, OffColor = SKColors.Black };
        using var surface = new SkiaControlSurface(display);
        surface.Resize(320, 40);
        var events = new List<int>();
        display.TextChanged += (_, _) => events.Add(-1);
        display.AccessibilityObject.ClientNotification += (_, e) => events.Add((int)e.EventId);
        const string original = "−1.2,٣٫שعa\u0301👩‍💻\ud800";
        display.Text = original;
        display.Text = original;
        Assert.Equal(new[] { -1, (int)AccessibleEvents.NameChange, (int)AccessibleEvents.ValueChange }, events);
        using var bitmap = new SKBitmap(320, 40);
        Paint(display, bitmap);
        Assert.Equal(new[] { "−", "1", ".", "2", ",", "٣", "٫", "ש", "ع", "a\u0301", "👩‍💻", "?" }, provider.Calls);
        foreach (int cell in new[] { 5, 7, 8, 9, 10, 11 }) {
            Assert.Equal(SKColors.White, bitmap.GetPixel(cell * 24 + 9, 25));
            Assert.Equal(SKColors.Black, bitmap.GetPixel(cell * 24 + 9, 21));
        }
        display.FixedCells = 1;
        Assert.True(display.IsClipped);
        var node = display.AccessibilityObject;
        Assert.Equal(AccessibleControlType.Text, node.ControlType);
        Assert.Equal(AccessibleActions.None, node.SupportedActions);
        Assert.True(node.State.HasFlag(AccessibleStates.ReadOnly));
        Assert.False(node.PerformAction(AccessibleActions.SetValue, "edited"));
        node.Value = "edited";
        Assert.Equal(original, node.Name);
        Assert.Equal(original, node.Value);
        Assert.Equal(original, display.Text);
        Assert.Equal(3, events.Count);
    }

    [Fact]
    public void CounterReusesGlyphsAndSchedulesNoStaticWork()
    {
        using var host = ModernFormsTestHost.Create();
        using var provider = new Provider(_ => null);
        var display = new DotMatrixDisplay { GlyphProvider = provider, FixedCells = 4 };
        var window = host.Show(display, 100, 32);
        using var initial = window.CaptureRenderedSnapshot();
        int pending = host.GetDiagnostics().PendingDispatcherWorkCount;
        using var image = new SKBitmap(100, 32);
        for (int i = 0; i < 10000; i++) {
            display.Text = i.ToString("D4", CultureInfo.InvariantCulture);
            Paint(display, image);
            Assert.Equal(91, display.MatrixBounds.Width);
        }
        using var final = window.CaptureRenderedSnapshot();
        Assert.Equal(10, provider.Calls.Count);
        Assert.Equal(0, host.GetDiagnostics().ActiveAnimationCount);
        Assert.Equal(pending, host.GetDiagnostics().PendingDispatcherWorkCount);
        display.FixedCells = 0;
        display.Text = new string('x', 1000000);
        Assert.True(display.IsClipped);
        Assert.Equal(6139, display.MatrixBounds.Width);
        display.Text = "a" + new string('\u0301', 100000);
        Assert.True(display.IsClipped);
        Assert.Equal(19, display.MatrixBounds.Width);
        display.Resolution = new(16, 16);
        display.DotScale = 8;
        display.DotDiameter = display.DotSpacing = 64;
        display.FixedCells = 256;
        display.TextAlign = ContentAlignment.BottomRight;
        Paint(display, image);
        Assert.True(float.IsFinite(display.MatrixBounds.Left));
        Assert.Throws<ArgumentOutOfRangeException>(() => display.DotScale = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => display.FixedCells = int.MaxValue);
        Assert.Throws<ArgumentOutOfRangeException>(() => new DotMatrixResolution(0, 17));
    }

    [Fact]
    public void InvalidAndThrowingProvidersFallBackAndRemainCallerOwned()
    {
        using var display = new DotMatrixDisplay { Text = "8", BackColor = SKColors.Black, ForeColor = SKColors.White };
        using var reference = new SKBitmap(220, 40);
        using var image = new SKBitmap(220, 40);
        Paint(display, reference);
        using var bad = new Provider(_ => new string('1', 1000000));
        using var malformed = new Provider(_ => new string('x', 35));
        using var failure = new Provider(_ => throw new InvalidOperationException());
        using var good = new Provider(_ => new string('0', 35));
        foreach (var item in new[] { bad, malformed, failure, good }) {
            display.GlyphProvider = item;
            Paint(display, image);
            Assert.Single(item.Calls);
            Assert.Equal(item != good, image.GetPixelSpan().SequenceEqual(reference.GetPixelSpan()));
        }
        display.Dispose();
        Assert.False(good.Disposed);
        Assert.Null(display.GlyphProvider);
    }

    [Fact]
    public void PaletteOverridesAndMotionPreferenceRetainContrastWithoutHalos()
    {
        using var host = ModernFormsTestHost.Create();
        var display = new DotMatrixDisplay { Text = "8", TextAlign = ContentAlignment.TopLeft, DotDiameter = 6,
            DotSpacing = 4, DotShape = DotMatrixShape.Square, Palette = new(SKColors.Lime, SKColors.Gray),
            BackColor = SKColors.Black, ForeColor = SKColors.White };
        var window = host.Show(display, 100, 80);
        using var plain = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Lime, plain.GetPixel(12, 2));
        Assert.Equal(SKColors.Gray, plain.GetPixel(2, 2));
        display.Glow = true;
        using var halo = window.CaptureRenderedSnapshot();
        Assert.NotEqual(SKColors.Black, halo.GetPixel(8, 3));
        var policy = AnimationScheduler.Default.Policy;
        bool previous = policy.ApplicationReducedMotion;
        try {
            policy.ReducedMotion = true;
            using var reduced = window.CaptureRenderedSnapshot();
            Assert.True(plain.CopyPixels().SequenceEqual(reduced.CopyPixels()));
        } finally { policy.ReducedMotion = previous; }
        bool enabled = policy.AnimationsEnabled;
        try {
            policy.AnimationsEnabled = false;
            using var disabled = window.CaptureRenderedSnapshot();
            Assert.True(plain.CopyPixels().SequenceEqual(disabled.CopyPixels()));
        } finally { policy.AnimationsEnabled = enabled; }
        display.HighContrast = true;
        using var contrast = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Black, contrast.GetPixel(2, 2));
        Assert.Equal(SKColors.White, contrast.GetPixel(12, 2));
    }
}
