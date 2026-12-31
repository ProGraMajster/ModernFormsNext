using System.Drawing;
using ModernFormsNext.Animations;
using ModernFormsNext.Drawing;
using ModernFormsNext.WindowKit.Input;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class ControlCaptureTests
{
    // This deterministic host must stay on its creation thread. Encoding requires no dispatcher pump.
    private static CaptureResult Finish(Task<CaptureResult> task) =>
        task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();

    private static CaptureResult Capture(Control target, CaptureOptions? options = null) =>
        Finish(ControlCapture.CaptureAsync(target, options ?? new()));

    private static void Denied(Control target, CaptureStatus status, CaptureOptions? options = null)
    {
        using var result = Capture(target, options);
        Assert.Equal(status, result.Status);
        Assert.True(result.Png.IsEmpty);
        Assert.Equal(0, result.PixelWidth);
    }

    private static SKBitmap Decode(CaptureResult result)
    {
        Assert.Equal(CaptureStatus.Success, result.Status);
        return SKBitmap.Decode(result.Png.ToArray());
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1.5, 2)]
    [InlineData(2, 0.5)]
    public void MountedLabelAndPanelExcludeFrontSibling(double density, double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var panel = root.Controls.Add(new Panel { Bounds = new(10, 10, 100, 60), BackgroundBrush = new SolidColorBrush(SKColors.Blue) });
        var label = panel.Controls.Add(new Label { AutoSize = false, Bounds = new(10, 10, 80, 40),
            Text = "ABC", BackgroundBrush = new SolidColorBrush(SKColors.Lime) });
        root.Controls.Add(new Witness { Bounds = panel.Bounds });
        var window = host.Show(root, new TestViewport(160, 100, density));
        using var screen = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Magenta, screen.GetPixel((int)(30 * density), (int)(30 * density)));
        uint revision = label.CachedPixelRevision;
        using var png = Capture(panel, new() { Scale = scale });
        using var bitmap = Decode(png);
        Assert.Equal((int)(100 * scale), bitmap.Width);
        Assert.Equal((int)(60 * scale), bitmap.Height);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(2, 2));
        Assert.Equal(SKColors.Lime, bitmap.GetPixel((int)(80 * scale), (int)(40 * scale)));
        using var text = Capture(label);
        using var image = Decode(text);
        Assert.Equal(80, image.Width);
        Assert.Equal(SKColors.Lime, image.GetPixel(70, 30));
        Assert.Contains(image.Pixels, p => p != SKColors.Lime && p != SKColors.Magenta);
        Assert.Equal(revision, label.CachedPixelRevision);
        Assert.Same(panel, label.Parent);
    }

    [Fact]
    public void ScrolledViewportClipsNegativeChildWithoutScrollingAgain()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel { AutoScroll = true };
        var band = root.Controls.Add(new Witness { Bounds = new(0, 0, 40, 50) });
        root.Controls.Add(new Witness { Bounds = new(0, 160, 40, 20) });
        host.Show(root, 120, 80).LayoutUntilStable();
        root.VerticalScrollProperties.Value = 30;
        Assert.Equal(-30, band.Top);
        using var cropped = Capture(band);
        using var image = Decode(cropped);
        Assert.Equal(20, image.Height);
        Assert.Equal(SKColors.Magenta, image.GetPixel(10, 10));
        using var page = Capture(root);
        using var pixels = Decode(page);
        Assert.Equal(SKColors.Magenta, pixels.GetPixel(10, 10));
        Assert.NotEqual(SKColors.Magenta, pixels.GetPixel(10, 30));
        Assert.Equal(30, root.VerticalScrollProperties.Value);
    }

    [Fact]
    public void OwnedAlphaBackgroundAndLimits()
    {
        using var host = ModernFormsTestHost.Create();
        var target = new Witness { Color = new SKColor(255, 0, 0, 128) };
        host.Show(target, 32, 32);
        Denied(target, CaptureStatus.LimitExceeded, new() { MaximumPixels = 1023 });
        Assert.Equal(0, target.Calls);
        Denied(target, CaptureStatus.LimitExceeded, new() { MaximumBytes = 1 });
        Denied(target, CaptureStatus.Unsupported, new() { FullContent = true });
        using var alpha = Capture(target);
        using var image = Decode(alpha);
        Assert.Equal(target.Color, image.GetPixel(8, 8));
        using var filled = Capture(target, new() { Background = SKColors.Blue });
        using var opaque = Decode(filled);
        Assert.Equal(new SKColor(128, 0, 127), opaque.GetPixel(8, 8));
        var bytes = alpha.Png;
        alpha.Dispose();
        Assert.True(alpha.Png.IsEmpty);
        Assert.All(bytes.ToArray(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void ProtectedSettingsNeverPaintEvenThroughCacheEffectsClipAndScroll()
    {
        using var host = ModernFormsTestHost.Create();
        var page = new Panel { AutoScroll = true };
        var settings = page.Controls.Add(new Panel { Bounds = new(0, 0, 100, 180) });
        var secret = settings.Controls.Add(new Witness { Bounds = new(5, 5, 60, 60),
            Shadow = new Shadow(Color.Black, 2), Ripple = new RippleEffect(), Rotation = 15 });
        var window = host.Show(page, 160, 120);
        using var warm = window.CaptureRenderedSnapshot();
        Assert.True(secret.Calls > 0);
        settings.IsCaptureProtected = true;
        settings.ClipGeometry = new EllipseGeometry(new RectangleF(0, 0, 80, 80));
        page.VerticalScrollProperties.Value = 10;
        secret.Invalidate();
        secret.Calls = 0;
        Denied(page, CaptureStatus.Protected);
        Denied(secret, CaptureStatus.Protected);
        Assert.Equal(0, secret.Calls);
    }

    [Fact]
    public void NeitherPasswordHintsNorNativeIslandsRevealUnderlyingPaint()
    {
        using var host = ModernFormsTestHost.Create();
        var page = new Witness();
        var editor = page.Controls.Add(new TextBox { Text = "synthetic", PasswordCharacter = '*' });
        host.Show(page, 180, 90);
        Denied(page, CaptureStatus.Protected);
        editor.PasswordCharacter = null;
        editor.TextInputOptions = new() { Scope = TextInputScope.Password };
        Denied(editor, CaptureStatus.Protected);
        page.Controls.Remove(editor);
        editor.Dispose();
        var island = page.Controls.Add(new NativeViewHost { Bounds = new(10, 10, 40, 30) });
        Denied(page, CaptureStatus.Unsupported);
        Denied(island, CaptureStatus.Unsupported);
        Assert.Equal(0, page.Calls);
    }

    [Fact]
    public void ReentrantAncestorPolicyChangeStopsBeforeChildAndDoesNotConsumeDamage()
    {
        using var host = ModernFormsTestHost.Create();
        var parent = new Panel();
        var target = parent.Controls.Add(new Witness { Bounds = new(0, 0, 70, 70) });
        var child = target.Controls.Add(new Witness { Bounds = new(0, 0, 30, 30) });
        host.Show(parent, 100, 100);
        target.BeforeChildren = () =>
        {
            Denied(target, CaptureStatus.Busy);
            parent.IsCaptureProtected = true;
            parent.IsCaptureProtected = false;
        };
        Denied(target, CaptureStatus.Stale);
        Assert.Equal(0, child.Calls);
        Assert.True(target.NeedsPaint);
        target.BeforeChildren = () => target.Width++;
        Denied(target, CaptureStatus.Stale);
        Assert.Equal(0, child.Calls);
    }

    [Theory]
    [InlineData("policy")]
    [InlineData("dispose")]
    [InlineData("close")]
    [InlineData("reparent")]
    [InlineData("password")]
    [InlineData("keyboard")]
    [InlineData("insertNative")]
    [InlineData("insertPrivate")]
    [InlineData("peer")]
    [InlineData("state")]
    [InlineData("cancel")]
    public void RevocationAfterEncodeNeverPublishes(string action)
    {
        using var host = ModernFormsTestHost.Create();
        var parent = new Panel();
        var target = parent.Controls.Add(new Witness { Bounds = new(0, 0, 60, 60) });
        var editor = parent.Controls.Add(new TextBox { Bounds = new(0, 70, 80, 20) });
        var policy = parent.Controls.Add(new PolicyWitness { Bounds = new(70, 0, 20, 20) });
        var window = host.Show(parent, 100, 100);
        using var encoded = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        using var cancel = new CancellationTokenSource();
        var task = ControlCapture.CaptureAsync(target, new()
        {
            EncodedForTesting = () => { encoded.Set(); Assert.True(resume.Wait(TimeSpan.FromSeconds(10))); }
        }, cancel.Token);
        try
        {
            Assert.True(encoded.Wait(TimeSpan.FromSeconds(10)));
            Denied(target, CaptureStatus.Busy);
            switch (action)
            {
                case "policy": parent.IsCaptureProtected = true; break;
                case "dispose": target.Dispose(); break;
                case "close": window.Close(); break;
                case "reparent": target.Parent = null; target.Parent = parent; break;
                case "password": editor.PasswordCharacter = '*'; break;
                case "keyboard": editor.TextInputOptions = new() { Scope = TextInputScope.Password }; break;
                case "insertNative": parent.Controls.Add(new NativeViewHost()); break;
                case "insertPrivate": parent.Controls.Add(new Panel { IsCaptureProtected = true }); break;
                case "peer":
                    policy.Sensitive = true;
                    policy.AccessibilityObject.NotifyClients(Accessibility.AccessibleEvents.StateChange);
                    break;
                case "state":
                    policy.Protected = true;
                    policy.NotifyAccessibilityClients(Accessibility.AccessibleEvents.StateChange);
                    break;
                case "cancel": cancel.Cancel(); break;
            }
        }
        finally { resume.Set(); }
        if (action == "cancel") Assert.ThrowsAny<OperationCanceledException>(() => Finish(task));
        else
        {
            using var result = Finish(task);
            Assert.Equal(CaptureStatus.Stale, result.Status);
            Assert.True(result.Png.IsEmpty);
        }
    }

    [Fact]
    public void GradientShaderAndLiveSurfaceRemainUsable()
    {
        var brush = new LinearGradientBrush { Start = new(0, 0), End = new(1, 0) };
        brush.GradientStops.AddRange([new GradientStop(Color.Black, 0), new GradientStop(Color.White, 1)]);
        using var target = new Panel { BackgroundBrush = brush };
        using var surface = new SkiaControlSurface(target);
        surface.Resize(100, 40);
        for (int i = 0; i < 3; i++)
        {
            using var result = Capture(target);
            using var image = Decode(result);
            Assert.InRange(image.GetPixel(5, 5).Red, 0, 25);
            Assert.InRange(image.GetPixel(95, 5).Red, 230, 255);
        }
        using var live = new SKBitmap(100, 40);
        using var canvas = new SKCanvas(live);
        surface.Render(canvas);
        Assert.InRange(live.GetPixel(95, 5).Red, 230, 255);
        surface.Dispose();
        Denied(target, CaptureStatus.Unavailable);
    }

    [Fact]
    public void LargeVirtualSourceDoesNotExpandAndUnsupportedAncestorsNeverPaint()
    {
        using var host = ModernFormsTestHost.Create();
        var list = new CollectionView { ItemSize = new(120, 24), ItemsSource = Enumerable.Range(0, 100_000).ToArray() };
        host.Show(list, 240, 144).LayoutUntilStable();
        var first = list.GetItemContainer(0);
        Assert.NotNull(first);
        Denied(list, CaptureStatus.Unsupported, new() { FullContent = true });
        using var result = Capture(list);
        Assert.Equal(CaptureStatus.Success, result.Status);
        Assert.Same(first, list.GetItemContainer(0));
        Assert.Null(list.GetItemContainer(99_999));
        Assert.InRange(list.RealizedRange.Count, 1, 100);
        list.Rotation = 45;
        Denied(first, CaptureStatus.Unsupported);
    }

    [Fact]
    public void ExceptionCancellationAndWrongThreadLeaveNoActiveJob()
    {
        using var host = ModernFormsTestHost.Create();
        var target = new Witness();
        host.Show(target, 100, 100);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => Finish(ControlCapture.CaptureAsync(target, new(), cancelled.Token)));
        Assert.Throws<InvalidOperationException>(() => Finish(Task.Run(() => Capture(target))));
        Assert.Equal(0, target.Calls);
        target.BeforeChildren = () => throw new InvalidOperationException("synthetic");
        Assert.Throws<InvalidOperationException>(() => Capture(target));
        target.BeforeChildren = null;
        using var result = Capture(target);
        Assert.Equal(CaptureStatus.Success, result.Status);
    }

    [Fact]
    public void CustomAccessibleSecretAndPolicyChangeFromCallbackFailClosed()
    {
        using var host = ModernFormsTestHost.Create();
        var page = new Panel();
        var secret = page.Controls.Add(new PrivateWitness { Bounds = new(0, 0, 30, 30) });
        host.Show(page, 80, 80);
        Denied(page, CaptureStatus.Protected);
        secret.OnPrivacyRead = () => page.IsCaptureProtected = true;
        Denied(secret, CaptureStatus.Stale);
        Assert.Equal(0, secret.Calls);
    }

    [Fact]
    public void RebuiltPaintArgumentsCannotFallBackToLiveChildCache()
    {
        using var host = ModernFormsTestHost.Create();
        var parent = new RebuildingParent();
        var child = parent.Controls.Add(new Witness { Bounds = new(0, 0, 32, 32) });
        host.Show(parent, 80, 80);
        Denied(parent, CaptureStatus.Stale);
        Assert.Equal(0, child.Calls);
    }

    [Fact]
    public void DescendantClipAndTranslationComposeInsideFreshSurface()
    {
        using var host = ModernFormsTestHost.Create();
        var page = new Witness { Color = SKColors.Blue };
        var child = page.Controls.Add(new Witness { Bounds = new(10, 10, 40, 40),
            TranslationX = 20, ClipGeometry = new EllipseGeometry(new RectangleF(0, 0, 40, 40)) });
        host.Show(page, 100, 80);
        using var result = Capture(page);
        using var bitmap = Decode(result);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(15, 25));
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(31, 11));
        Assert.Equal(SKColors.Magenta, bitmap.GetPixel(50, 30));
        Denied(child, CaptureStatus.Unsupported);
    }

    [Fact]
    public void SourceAreaAndDepthAreBoundedBeforeRasterAllocation()
    {
        using var host = ModernFormsTestHost.Create();
        var page = new Panel();
        var big = page.Controls.Add(new Witness { Bounds = new(0, 0, 4096, 2048) });
        host.Show(page, 100, 100);
        Denied(big, CaptureStatus.LimitExceeded);
        Assert.Equal(0, big.Calls);
        Control deepest = page;
        for (int i = 0; i < 66; i++) deepest = deepest.Controls.Add(new Control { Size = new(5, 5) });
        Denied(page, CaptureStatus.LimitExceeded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MaskProviderPasswordNeverReachesPainter(bool system)
    {
        using var host = ModernFormsTestHost.Create();
        var page = new Witness();
        var mask = page.Controls.Add(new MaskedTextBox("0000") { Text = "1234" });
        host.Show(page, 180, 90);
        if (system) mask.UseSystemPasswordChar = true;
        else mask.PasswordChar = '*';
        Denied(page, CaptureStatus.Protected);
        Denied(mask, CaptureStatus.Protected);
        Assert.Equal(0, page.Calls);
    }

    [Fact]
    public void FreshStockPixelsDoNotReadOrRepairWarmLiveBuffers()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        using var oldImage = new SKBitmap(20, 20);
        using var newImage = new SKBitmap(20, 20);
        oldImage.Erase(SKColors.Magenta);
        newImage.Erase(SKColors.Lime);
        var picture = panel.Controls.Add(new PictureBox { Bounds = new(0, 0, 20, 20), Image = oldImage });
        var label = panel.Controls.Add(new Label { Bounds = new(30, 0, 100, 30), AutoSize = false,
            BackgroundBrush = new SolidColorBrush(SKColors.Magenta) });
        var plain = panel.Controls.Add(new TextBox { Bounds = new(0, 40, 140, 36), Text = "AAA" });
        var rich = panel.Controls.Add(new RichTextBox { Bounds = new(0, 90, 140, 48), Text = "AAA" });
        var window = host.Show(panel, 180, 160);
        using var warm = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Magenta, warm.GetPixel(10, 10));
        Assert.Equal(SKColors.Magenta, warm.GetPixel(80, 15));
        var gradient = new LinearGradientBrush { Start = new(0, 0), End = new(1, 0) };
        gradient.GradientStops.AddRange([new GradientStop(Color.Blue, 0), new GradientStop(Color.Lime, 1)]);
        label.BackgroundBrush = gradient;
        picture.Image = newImage;
        plain.Text = rich.Text = "XXXXXXX";
        Control[] targets = [panel, picture, label, plain, rich];
        var before = targets.Select(c => (Pixels: c.GetBackBuffer().Pixels, c.CachedPixelRevision, c.NeedsPaint)).ToArray();
        using var result = Capture(panel);
        using var fresh = Decode(result);
        Assert.Equal(SKColors.Lime, fresh.GetPixel(10, 10));
        Assert.True(fresh.GetPixel(35, 15).Blue > 220);
        Assert.True(fresh.GetPixel(125, 15).Green > 220);
        for (int i = 0; i < targets.Length; i++)
        {
            Assert.Equal(before[i].Pixels, targets[i].GetBackBuffer().Pixels);
            Assert.Equal(before[i].CachedPixelRevision, targets[i].CachedPixelRevision);
            Assert.Equal(before[i].NeedsPaint, targets[i].NeedsPaint);
        }
        foreach (var editor in new Control[] { plain, rich })
        {
            using var encoded = Capture(editor);
            using var rendered = Decode(encoded);
            Assert.False(editor.GetBackBuffer().Pixels.SequenceEqual(rendered.Pixels));
        }
        using var after = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Lime, after.GetPixel(10, 10));
        Assert.True(after.GetPixel(35, 15).Blue > 220);
    }

    [Fact]
    public void OtherWindowPrivacyDoesNotEnterTheSelectedHost()
    {
        using var host = ModernFormsTestHost.Create();
        var secret = new Witness { IsCaptureProtected = true };
        var unrelated = new Panel();
        unrelated.Controls.Add(secret);
        var other = host.Show(unrelated, 80, 80);
        secret.Visible = false;
        var target = new Witness { Color = SKColors.Green };
        host.Show(target, 90, 90);
        using var result = Capture(target);
        using var image = Decode(result);
        Assert.Equal(SKColors.Green, image.GetPixel(45, 45));
        Assert.Equal(0, secret.Calls);
        Denied(unrelated, CaptureStatus.Protected);
        other.Close();
    }

    private sealed class PolicyWitness : Witness
    {
        internal bool Sensitive, Protected;
        protected override Accessibility.AccessibleObject CreateAccessibilityInstance() => new Peer(this);
        private sealed class Peer(PolicyWitness owner) : ControlAccessibleObject(owner)
        {
            public override bool IsSensitive => owner.Sensitive;
            public override Accessibility.AccessibleStates State => owner.Protected
                ? Accessibility.AccessibleStates.Protected : base.State;
        }
    }

    [Fact]
    public void PresentationAndBorderAtFractionalDensityRespectTheViewport()
    {
        using var host = ModernFormsTestHost.Create();
        var page = new Panel { AutoScroll = true };
        var label = page.Controls.Add(new Label { AutoSize = false, Bounds = new(0, 0, 80, 48),
            Padding = new Padding(8), BackgroundBrush = new SolidColorBrush(SKColors.Lime) });
        label.Style.Border.Width = 4;
        label.Style.Border.Color = SKColors.Blue;
        page.Controls.Add(new Control { Bounds = new(0, 200, 20, 20) });
        host.Show(page, new TestViewport(160, 120, 1.25)).LayoutUntilStable();
        page.VerticalScrollProperties.Value = 12;
        Assert.Equal(-12, label.Top);
        using var result = Capture(label, new() { Scale = 1.25 });
        using var image = Decode(result);
        Assert.Equal(100, image.Width);
        Assert.Equal(45, image.Height);
        Assert.Equal(SKColors.Blue, image.GetPixel(2, 20));
        Assert.Equal(SKColors.Lime, image.GetPixel(30, 2));
        Assert.Equal(SKColors.Blue, image.GetPixel(30, 43));
        label.Opacity = .5f;
        Denied(label, CaptureStatus.Unsupported);
        label.Opacity = 1;
        label.LayoutTransition = new LayoutTransition { Duration = TimeSpan.FromSeconds(1), Easing = Easings.Linear };
        label.Left += 20;
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.True(label.HasDistinctPresentationBounds);
        Denied(label, CaptureStatus.Unsupported);
    }

    [Fact]
    public void ReentrantRendererAndDirectBufferAccessCannotReadOtherControls()
    {
        using var host = ModernFormsTestHost.Create();
        var page = new Panel();
        var target = page.Controls.Add(new RedirectPainter { Bounds = new(0, 0, 40, 40) });
        var unrelated = page.Controls.Add(new Label { Text = "synthetic", Bounds = new(50, 0, 100, 40) });
        host.Show(page, 200, 100);
        target.Redirect = e => Renderers.RenderManager.Render(unrelated, e);
        Denied(target, CaptureStatus.Stale);
        target.Redirect = e => Renderers.RenderManager.Render(target, new PaintEventArgs(e.Info, e.Canvas, e.Scaling));
        Denied(target, CaptureStatus.Stale);
        target.Redirect = _ => unrelated.GetBackBuffer();
        Denied(target, CaptureStatus.Stale);
        Assert.Equal(0u, unrelated.CachedPixelRevision);
    }

    [Fact]
    public void StockPageGenerationIsRefusedBeforeAnyPainter()
    {
        using var host = ModernFormsTestHost.Create();
        var page = new Witness();
        page.Controls.Add(new PrintPreviewControl { Bounds = new(0, 0, 40, 40) });
        host.Show(page, 200, 100);
        Denied(page, CaptureStatus.Unsupported);
        Assert.Equal(0, page.Calls);
    }

    private sealed class RedirectPainter : Panel
    {
        internal Action<PaintEventArgs>? Redirect;
        protected override void OnPaint(PaintEventArgs e) => Redirect?.Invoke(e);
    }

    private sealed class RebuildingParent : Control
    {
        protected override void OnPaint(PaintEventArgs e) => base.OnPaint(new PaintEventArgs(e.Info, e.Canvas, e.Scaling));
    }

    private sealed class PrivateWitness : Witness
    {
        internal Action? OnPrivacyRead;
        protected override Accessibility.AccessibleObject CreateAccessibilityInstance() => new Peer(this);
        private sealed class Peer(PrivateWitness control) : ControlAccessibleObject(control)
        {
            public override bool IsSensitive
            {
                get { control.OnPrivacyRead?.Invoke(); return true; }
            }
        }
    }

    private class Witness : Control
    {
        internal int Calls;
        internal SKColor Color = SKColors.Magenta;
        internal Action? BeforeChildren;
        protected override void OnPaintBackground(PaintEventArgs e) { Calls++; e.Canvas.Clear(Color); }
        protected override void OnPaint(PaintEventArgs e) { BeforeChildren?.Invoke(); base.OnPaint(e); }
    }
}
