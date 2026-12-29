using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class ControlStyleLifetimeTests
{
    [Fact]
    public void InvalidOrThrowingInitializerDoesNotRegisterAHandler()
    {
        using var host = ModernFormsTestHost.Create();
        Collect();
        int baseline = HandlerCount();
        var error = new InvalidOperationException();
        Assert.Throws<ArgumentNullException>("setDefaults", () => new ControlStyle(null, null!));
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() =>
            new ControlStyle(null, _ => throw error)));
        Assert.Equal(baseline, HandlerCount());
    }

    [Fact]
    public void DroppedStyleAndCapturedStateAreCollectible()
    {
        using var host = ModernFormsTestHost.Create();
        var (style, state) = CreateTransientStyle(() => { });

        Collect();

        Assert.False(style.IsAlive);
        Assert.False(state.IsAlive);
    }

    [Fact]
    public void CollectedStylesLeaveNoHandlersEvenWithoutThemeChanges()
    {
        using var host = ModernFormsTestHost.Create();
        Collect();
        int baseline = HandlerCount();
        int calls = 0;
        for (int cycle = 1; cycle <= 3; cycle++)
        {
            for (int i = 0; i < 100; i++)
                CreateTransientStyle(() => calls++);

            Collect();
            Assert.Equal(baseline, HandlerCount());
            Assert.Equal(cycle * 100, calls);
        }

        Theme.SetBuiltInTheme(BuiltInTheme.Dark);
        Theme.SetBuiltInTheme(BuiltInTheme.Light);
        Assert.Equal(300, calls);
    }

    [Fact]
    public void LiveDefaultsAndInheritedPixelsFollowBuiltInThemeChanges()
    {
        using var host = ModernFormsTestHost.Create();
        Theme.SetBuiltInTheme(BuiltInTheme.Light);
        var panel = new Panel();
        var window = host.Show(panel, 100, 60);
        var header = new ControlStyle(Control.DefaultStyle, style =>
        {
            style.BackgroundColor = Theme.AccentColor;
        });
        var child = new ControlStyle(header);
        var hover = Button.DefaultStyleHover;
        var light = Theme.BackgroundColor;
        var lightAccent = Theme.AccentColor;
        using var before = window.CaptureRenderedSnapshot();
        Assert.Equal(light, before.GetPixel(50, 30));
        Assert.Equal(lightAccent, child.GetBackgroundColor());

        Collect();
        Theme.SetBuiltInTheme(BuiltInTheme.Dark);

        Assert.NotEqual(light, Theme.BackgroundColor);
        Assert.NotEqual(lightAccent, Theme.AccentColor);
        Assert.Equal(Theme.AccentColor, child.GetBackgroundColor());
        Assert.Equal(Theme.AccentColor, hover.BackgroundColor);
        Assert.Equal(Theme.BackgroundColor, Control.DefaultStyle.BackgroundColor);
        using var after = window.CaptureRenderedSnapshot();
        Assert.Equal(Theme.BackgroundColor, after.GetPixel(50, 30));

        Theme.SetBuiltInTheme(BuiltInTheme.Light);
        Assert.Equal(lightAccent, child.GetBackgroundColor());
        Assert.Equal(lightAccent, hover.BackgroundColor);
        using var restored = window.CaptureRenderedSnapshot();
        Assert.Equal(light, restored.GetPixel(50, 30));
    }

    [Fact]
    public void BatchedNotificationsPreserveOrderDuplicatesAndReentrantEdits()
    {
        using var host = ModernFormsTestHost.Create();
        var calls = new List<string>();
        void First(object? sender, EventArgs args)
        {
            Assert.Null(sender);
            Assert.Same(EventArgs.Empty, args);
            calls.Add("first");
        }
        void Last(object? sender, EventArgs args) => calls.Add("last");

        Theme.ThemeChanged += First;
        try
        {
            int count = 0;
            var style = new ControlStyle(null, _ =>
            {
                calls.Add("style");
                if (++count == 2)
                {
                    Theme.ThemeChanged -= Last;
                    Theme.ThemeChanged += First;
                }
            });
            Assert.Equal(["style"], calls);
            calls.Clear();
            Theme.ThemeChanged += Last;
            Collect();

            Theme.BeginUpdate();
            try
            {
                Theme.AccentColor = Theme.AccentColor;
                Theme.ForegroundColor = Theme.ForegroundColor;
                Assert.Empty(calls);
            }
            finally
            {
                Theme.EndUpdate();
            }

            Assert.Equal(["first", "style", "last"], calls);
            calls.Clear();
            Theme.AccentColor = Theme.AccentColor;
            Assert.Equal(["first", "style", "first"], calls);
            calls.Clear();
            Theme.ThemeChanged -= First;
            Theme.AccentColor = Theme.AccentColor;
            Assert.Equal(["first", "style"], calls);
            GC.KeepAlive(style);
        }
        finally
        {
            Theme.ThemeChanged -= First;
            Theme.ThemeChanged -= First;
            Theme.ThemeChanged -= Last;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Style, WeakReference State) CreateTransientStyle(Action onApply)
    {
        // Include a back-reference so retaining just the callback would also root the style.
        var state = new List<ControlStyle>();
        var style = new ControlStyle(null, current =>
        {
            state.Add(current);
            onApply();
        });
        return (new WeakReference(style), new WeakReference(state));
    }

    private static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    // Callback counts alone cannot distinguish removed entries from dormant weak handlers.
    private static int HandlerCount()
    {
        var field = typeof(Theme).GetField(nameof(Theme.ThemeChanged), BindingFlags.Static | BindingFlags.NonPublic)!;
        return ((EventHandler?)field.GetValue(null))?.GetInvocationList().Length ?? 0;
    }
}
