using System.ComponentModel;
using System.Runtime.CompilerServices;
using ModernFormsNext.Animations;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class MarqueeTests
{
    private static int Active => AnimationScheduler.Default.GetDiagnostics().ActiveAnimationCount;

    private static MarqueeContent Bands(bool vertical = false) => new(vertical ? new(40, 200) : new(200, 40), canvas =>
    {
        using var paint = new SKPaint();
        SKColor[] colors = [SKColors.Red, SKColors.Green, SKColors.Blue, SKColors.Yellow];
        for (int i = 0; i < colors.Length; i++)
        {
            paint.Color = colors[i];
            canvas.DrawRect(vertical ? SKRect.Create(0, i * 50, 40, 50) : SKRect.Create(i * 50, 0, 50, 40), paint);
        }
    });

    private static SKColor Pixel(TestWindowHost window, int x, int y = 12)
    {
        // The public snapshot helper explicitly lays out every control before paint.
        using var shot = window.Backend.CaptureRenderedSnapshot(1_000_000);
        return shot.GetPixel(x, y);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void PaintedBandsFollowTimeAndClipWithoutLayoutOrSpeech(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var m = new Marquee { Content = Bands(), Text = "Four bands", Mode = MarqueeMode.Bounce,
            Padding = new Padding(8), Speed = 100, LeadPause = 100, EndPause = 300 };
        var window = host.Show(m, new TestViewport(116, 56, scale));
        SKColor Sample(int x) => Pixel(window, (int)(x * scale), (int)(18 * scale));
        Assert.Equal(SKColors.Red, Sample(12));
        Assert.NotEqual(SKColors.Red, Sample(4));
        Assert.NotEqual(SKColors.Blue, Sample(110));
        int layouts = 0, notifications = 0;
        m.Layout += (_, _) => layouts++;
        m.AccessibilityObject.ClientNotification += (_, _) => notifications++;
        foreach (int ms in new[] { 19, 81, 35, 465 }) host.Clock.Advance(TimeSpan.FromMilliseconds(ms));
        Assert.Equal(SKColors.Green, Sample(12));
        Assert.Equal(SKColors.Blue, Sample(62));
        host.Clock.Advance(TimeSpan.FromMilliseconds(700));
        Assert.Equal(SKColors.Blue, Sample(12));
        host.Clock.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(SKColors.Green, Sample(12));
        Assert.Equal(0, layouts);
        Assert.Equal(0, notifications);
        Assert.Equal("Four bands", m.AccessibilityObject.Value);
        m.RightToLeft = RightToLeft.Yes;
        Assert.Equal(SKColors.Blue, Sample(12));
        host.Clock.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(SKColors.Green, Sample(12));
        m.Reverse = true;
        Assert.Equal(SKColors.Red, Sample(12));
    }

    [Fact]
    public void ContinuousGapLargeStepAndReentrantCompletion()
    {
        using var host = ModernFormsTestHost.Create();
        var m = new Marquee { Content = Bands(), Gap = 20, Speed = 100, RepeatCount = 1000 };
        var window = host.Show(m, 100, 40);
        int count = 0;
        m.Completed += (_, _) => { count++; m.Mode = MarqueeMode.Single; m.Duration = 500; m.Play(); };
        host.Clock.Advance(TimeSpan.FromMilliseconds(2100));
        Assert.NotEqual(SKColors.Red, Pixel(window, 95));
        Assert.NotEqual(SKColors.Yellow, Pixel(window, 5));
        host.Clock.Advance(TimeSpan.FromMilliseconds(300));
        Assert.Equal(SKColors.Red, Pixel(window, 95));
        host.Clock.Advance(TimeSpan.FromMilliseconds(3_197_600));
        Assert.Equal(1, count);
        Assert.Equal(1, Active);
        host.Clock.Advance(TimeSpan.FromMilliseconds(250));
        Assert.Equal(SKColors.Green, Pixel(window, 5));
        host.Clock.Advance(TimeSpan.FromMilliseconds(250));
        Assert.Equal(2, count);
        m.Stop();
        Assert.Equal(0, Active);
    }

    [Fact]
    public void FocusHoverTouchAndReducedMotionHaveIndependentReadingState()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var m = root.Controls.Add(new Marquee { Content = Bands(), Bounds = new(0, 0, 100, 40) });
        var button = root.Controls.Add(new Button { Bounds = new(110, 0, 80, 40) });
        var window = host.Show(root, 200, 60);
        host.Input.Move(m);
        Assert.Equal(0, Active);
        m.Pause();
        host.Input.Move(button);
        Assert.Equal(0, Active);
        m.Resume();
        Assert.Equal(1, Active);
        Assert.True(host.Input.Focus(m));
        Assert.Equal(0, Active);
        host.Input.PressKey(Keys.End);
        Assert.Equal(SKColors.Blue, Pixel(window, 10));
        host.Input.PressKey(Keys.Home);
        Assert.Equal(SKColors.Red, Pixel(window, 10));
        Assert.True(host.Input.Focus(button));
        Assert.Equal(0, Active);
        m.Play();
        AnimationScheduler.Default.Policy.ReducedMotion = true;
        Assert.Equal(0, Active);
        host.Input.Touch(5, ControlSurfacePointerAction.Down, new(80, 10));
        host.Input.Touch(5, ControlSurfacePointerAction.Move, new(20, 10));
        host.Input.Touch(5, ControlSurfacePointerAction.Up, new(20, 10));
        Assert.Equal(SKColors.Green, Pixel(window, 10));
        host.Clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(SKColors.Green, Pixel(window, 10));
        AnimationScheduler.Default.Policy.ReducedMotion = false;
        Assert.Equal(0, Active);
    }

    [Fact]
    public void ThresholdReplacementAncestorDetachAndDisposalRetireRegistrations()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var parent = root.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var m = parent.Controls.Add(new Marquee { Content = Bands(), Bounds = new(0, 0, 100, 40), Speed = 100 });
        var window = host.Show(root, 300, 80);
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(SKColors.Green, Pixel(window, 8));
        m.Width = 200;
        Assert.Equal(0, Active);
        Assert.Equal(SKColors.Red, Pixel(window, 8));
        m.AlwaysScroll = true;
        Assert.Equal(1, Active);
        m.Width = 0;
        Assert.Equal(0, Active);
        m.Width = 100;
        m.AlwaysScroll = false;
        m.Content = null;
        m.Text = string.Concat(Enumerable.Repeat("日本語 العربية e\u0301 ", 512));
        Assert.Equal(1, Active);
        Assert.Equal(m.Text, m.AccessibilityObject.Value);
        m.Text = "Hi";
        Assert.Equal(0, Active);
        m.Content = Bands();
        parent.Visible = false;
        Assert.Equal(0, Active);
        parent.Visible = true;
        m.Enabled = false;
        Assert.Equal(0, Active);
        m.Enabled = true;
        Assert.Equal(1, Active);
        root.Controls.Remove(parent);
        Assert.Equal(0, Active);
        AnimationScheduler.Default.Policy.ReducedMotion = true;
        root.Controls.Add(parent);
        Assert.Equal(0, Active);
        AnimationScheduler.Default.Policy.ReducedMotion = false;
        Assert.Equal(1, Active);
        m.Dispose();
        Assert.Equal(0, Active);
        Assert.False(AnimationScheduler.Default.GetDiagnostics().IsTickSourceRunning);
    }

    [Fact]
    public void VerticalSingleResetsBeforeThrowingHandler()
    {
        using var host = ModernFormsTestHost.Create();
        var m = new Marquee { Content = Bands(true), Orientation = Orientation.Vertical,
            Mode = MarqueeMode.Single, Duration = 500, EndPause = 200 };
        int calls = 0;
        m.Completed += (_, _) => { calls++; throw new InvalidOperationException("Synthetic failure"); };
        var window = host.Show(m, 40, 100);
        host.Clock.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(SKColors.Blue, Pixel(window, 10));
        host.Clock.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(1, calls);
        Assert.Equal(SKColors.Red, Pixel(window, 10));
        Assert.Equal(0, Active);
        m.Resume();
        Assert.Equal(0, Active);
    }

    [Fact]
    public void GalleryReadReversePlayAndUnloadUseTheActualPanel()
    {
        using var host = ModernFormsTestHost.Create();
        var gallery = new ControlGallery.Panels.MarqueePanel();
        var window = host.Show(gallery, 400, 360);
        using var shot = window.CaptureRenderedSnapshot();
        Control Find(string id) => Assert.Single(gallery.Controls, c => c.AccessibleAutomationId == "marquee." + id);
        var status = Assert.IsType<Marquee>(Find("status"));
        Assert.Equal(3, Active);
        host.Input.Click(Find("read"));
        Assert.Equal(status.Text, Find("reading").Text);
        Assert.Equal(2, Active);
        host.Input.Click(Find("reverse"));
        Assert.True(status.Reverse);
        host.Input.Click(Find("play"));
        Assert.Equal(3, Active);
        gallery.UnloadPanel();
        window.Close();
        Assert.Equal(0, Active);
    }

    [Fact]
    public void AncestorFailureAndReparentCannotRetainPolicySubscription()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var parent = root.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var m = parent.Controls.Add(new Marquee { Content = Bands(), Width = 100 });
        host.Show(root, 240, 100);
        var policy = AnimationScheduler.Default.Policy;
        var listeners = typeof(AnimationPolicy).GetField("Changed",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        int Count() => ((Delegate?)listeners.GetValue(policy))?.GetInvocationList().Count(d => d.Target == m) ?? 0;
        Assert.Equal(1, Count());
        EventHandler interrupt = (_, _) => throw new InvalidOperationException("Synthetic interruption");
        parent.ParentChanged += interrupt;
        Assert.Throws<InvalidOperationException>(() => root.Controls.Remove(parent));
        Assert.Equal(0, Active);
        Assert.Equal(0, Count());
        parent.ParentChanged -= interrupt;
        root.Controls.Add(m);
        Assert.Equal(1, Count());
        Assert.Equal(1, Active);
        parent.Dispose();
        m.Dispose();
        Assert.Null(m.Content);
        Assert.Equal(0, Count());
        Assert.Equal(0, Active);
    }

    [Fact]
    public void InvalidSettingsRejectBeforeMutationAndVisualHasNoChildTargets()
    {
        using var m = new Marquee();
        using var button = new Button();
        Assert.Throws<InvalidOperationException>(() => m.Controls.Add(button));
        Assert.Null(button.Parent);
        Assert.Throws<ArgumentOutOfRangeException>(() => m.Speed = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => m.RepeatCount = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => m.Mode = (MarqueeMode)42);
        Assert.Throws<ArgumentOutOfRangeException>(() => m.Orientation = (Orientation)42);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MarqueeContent(new(10, 0), _ => { }));
        Assert.Throws<ArgumentNullException>(() => new MarqueeContent(new(10, 20), null!));
        Assert.Equal(48, m.Speed);
        Assert.Equal(0, m.RepeatCount);
        Assert.Equal(MarqueeMode.Continuous, m.Mode);
        Assert.Equal(Orientation.Horizontal, m.Orientation);
    }

    private static int ListenerCount()
    {
        var field = typeof(AnimationPolicy).GetField("Changed",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        return ((Delegate?)field.GetValue(AnimationScheduler.Default.Policy))?.GetInvocationList()
            .Count(d => d.Target is Marquee) ?? 0;
    }

    private sealed class PreviewSite(IComponent component) : ISite
    {
        public IComponent Component => component;
        public IContainer? Container => null;
        public bool DesignMode => true;
        public string? Name { get; set; }
        public object? GetService(Type type) => null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] Abandon()
    {
        var fresh = new Marquee { Content = Bands(), Width = 60 };
        fresh.Play();
        var preview = new Panel();
        preview.Site = new PreviewSite(preview);
        var child = preview.Controls.Add(new Marquee { Content = Bands(), Width = 60 });
        var tree = new Panel();
        var detached = tree.Controls.Add(new Marquee { Content = Bands(), Width = 60 });
        Assert.Equal((0, 0), (Active, ListenerCount()));
        using (var surface = new SkiaControlSurface(tree))
        {
            surface.Resize(240, 120);
            Assert.Equal((1, 1), (Active, ListenerCount()));
            tree.Controls.Remove(detached);
            Assert.Equal((0, 0), (Active, ListenerCount()));
            tree.Controls.Add(detached);
            Assert.Equal((1, 1), (Active, ListenerCount()));
        }
        detached.CancelPointerInteraction();
        Assert.Equal((0, 0), (Active, ListenerCount()));
        using (var surface = new SkiaControlSurface(preview))
        {
            surface.Resize(240, 120);
            Assert.Equal((0, 0), (Active, ListenerCount()));
        }
        return [new(fresh), new(child), new(preview), new(tree), new(detached)];
    }

    [Fact]
    public void AbandonedDetachedAndPreviewTreesDoNotRootThroughLivePolicy()
    {
        using var host = ModernFormsTestHost.Create();
        var abandoned = Abandon();
        host.Dispatcher.Drain();
        for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }
        Assert.All(abandoned, reference => Assert.False(reference.IsAlive));
        Assert.Equal((0, 0), (Active, ListenerCount()));
        GC.KeepAlive(AnimationScheduler.Default);
    }

    [Fact]
    public void HiddenWindowAndIndependentSurfaceHaveDistinctMountLifetimes()
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form();
        form.Controls.Add(new Marquee { Content = Bands(), Width = 60 });
        Assert.Equal((0, 0), (Active, ListenerCount()));
        host.Show(form, 320, 240);
        Assert.Equal((1, 1), (Active, ListenerCount()));
        using var other = new Marquee { Content = Bands(), Width = 100 };
        using (var surface = new SkiaControlSurface(other))
        {
            surface.Resize(100, 40);
            Assert.Equal((2, 2), (Active, ListenerCount()));
            form.Hide();
            Assert.Equal((1, 1), (Active, ListenerCount()));
            form.Show();
            Assert.Equal((2, 2), (Active, ListenerCount()));
        }
        Assert.Equal((1, 1), (Active, ListenerCount()));
        form.Close();
        Assert.Equal((0, 0), (Active, ListenerCount()));
    }

    [Fact]
    public void SecondaryTouchCannotStealDragAndCanceledMovesAreInert()
    {
        using var host = ModernFormsTestHost.Create();
        var m = new Marquee { Content = Bands() };
        var w = host.Show(m, 100, 40);
        host.Input.Touch(5, ControlSurfacePointerAction.Down, new(90, 10));
        host.Input.Touch(7, ControlSurfacePointerAction.Down, new(80, 10));
        host.Input.Touch(7, ControlSurfacePointerAction.Move, new(15, 10));
        Assert.Equal(SKColors.Red, Pixel(w, 5));
        host.Input.Touch(7, ControlSurfacePointerAction.Up, new(15, 10));
        host.Input.Touch(5, ControlSurfacePointerAction.Move, new(30, 10));
        Assert.Equal(SKColors.Green, Pixel(w, 5));
        host.Input.Touch(5, ControlSurfacePointerAction.Cancel, new(30, 10));
        host.Input.Touch(5, ControlSurfacePointerAction.Move, new(90, 10));
        host.Input.Touch(5, ControlSurfacePointerAction.Up, new(90, 10));
        Assert.Equal(SKColors.Green, Pixel(w, 5));
    }

    [Fact]
    public void DrawingFailureRestoresCanvasAndReplacementSurvivesCurrentPaint()
    {
        using var host = ModernFormsTestHost.Create();
        var m = new Marquee();
        var window = host.Show(m, 100, 40);
        m.Content = new(new(200, 40), canvas =>
        {
            canvas.Save();
            canvas.Translate(30, 40);
            throw new InvalidOperationException("Synthetic paint failure");
        });
        using var bitmap = new SKBitmap(100, 40);
        using var canvas = new SKCanvas(bitmap);
        int before = canvas.SaveCount;
        Assert.Throws<InvalidOperationException>(() => m.RaisePaint(new PaintEventArgs(bitmap.Info, canvas, 1)));
        Assert.Equal(before, canvas.SaveCount);
        Assert.Equal(SKMatrix.Identity, canvas.TotalMatrix);
        m.Content = new(new(200, 40), c =>
        {
            c.DrawColor(SKColors.Magenta);
            m.Content = Bands();
        });
        using var interrupted = window.Backend.CaptureRenderedSnapshot(1_000_000);
        Assert.Equal(SKColors.Red, Pixel(window, 5));
        Assert.Equal(1, Active);
    }

    [Fact]
    public void ForceFitAndExactFitUseIndependentDistancesAndRespectPausedPolicyChanges()
    {
        using var host = ModernFormsTestHost.Create();
        var m = new Marquee { AlwaysScroll = true, Mode = MarqueeMode.Bounce, Content = Bands(),
            LeadPause = 250, EndPause = 250, Duration = 1000 };
        var w = host.Show(m, 300, 40);
        host.Clock.Advance(TimeSpan.FromMilliseconds(200));
        Assert.Equal(SKColors.Red, Pixel(w, 10));
        host.Clock.Advance(TimeSpan.FromMilliseconds(550));
        Assert.NotEqual(SKColors.Red, Pixel(w, 10));
        Assert.Equal(SKColors.Red, Pixel(w, 60));
        m.Pause();
        var policy = AnimationScheduler.Default.Policy;
        policy.ReducedMotion = true;
        host.Clock.Advance(TimeSpan.FromDays(40));
        policy.ReducedMotion = false;
        Assert.Equal((0, 0), (Active, ListenerCount()));
        Assert.Equal(SKColors.Red, Pixel(w, 60));
        m.Resume();
        host.Clock.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(SKColors.Red, Pixel(w, 110));
        host.Clock.Advance(TimeSpan.FromMilliseconds(650));
        Assert.Equal(SKColors.Red, Pixel(w, 60));
        w.Resize(200, 40);
        Assert.Equal(SKColors.Red, Pixel(w, 10));
        // Forty whole days contain exactly 1,382,400 cycles of 2.5 seconds.
        host.Clock.Advance(TimeSpan.FromDays(40) + TimeSpan.FromMilliseconds(750));
        Assert.Equal(SKColors.Blue, Pixel(w, 10));
        m.Mode = MarqueeMode.Single;
        m.Reverse = true;
        host.Clock.Advance(TimeSpan.FromMilliseconds(750));
        Assert.Equal(SKColors.Red, Pixel(w, 110));
        host.Clock.Advance(TimeSpan.FromMilliseconds(750));
        Assert.Equal(SKColors.Red, Pixel(w, 10));
        Assert.Equal((0, 0), (Active, ListenerCount()));
    }

    [Fact]
    public void CancelCallbackCanReparentDisposeAndThrowWithoutRearmingOldOwner()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var m = root.Controls.Add(new Marquee { Content = Bands(), Width = 100 });
        using var detached = new Panel();
        host.Show(root, 200, 80);
        host.Input.Touch(4, ControlSurfacePointerAction.Down, new(20, 10));
        bool entered = false;
        m.MouseLeave += (_, _) =>
        {
            if (entered) return;
            entered = true;
            detached.Controls.Add(m);
            m.Dispose();
            throw new InvalidOperationException("Synthetic cancellation failure");
        };
        Assert.Throws<InvalidOperationException>(() => host.Input.Touch(4, ControlSurfacePointerAction.Cancel, new(20, 10)));
        Assert.True(entered);
        Assert.Equal((0, 0), (Active, ListenerCount()));
        host.Input.Touch(4, ControlSurfacePointerAction.Move, new(50, 10));
        host.Input.Touch(4, ControlSurfacePointerAction.Up, new(50, 10));
        Assert.Equal((0, 0), (Active, ListenerCount()));
    }
}
