using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Backend.Android.Windowing;
using ModernFormsNext.WindowKit.Controls.Platform.Surfaces;
using ModernFormsNext.WindowKit.Input;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Platform.Accessibility;
using SkiaSharp;
using static ModernFormsNext.WindowKit.Backend.Android.Accessibility.AndroidAccessibilityMapper;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed partial class AndroidWindowingContractTests
{
    [Fact]
    public void MountedTelemetryTracksDensityThemeTouchAndCoalescedVirtualNodeEvents()
    {
        using var fixture = new Fixture();
        using var pixels = new SKBitmap(900, 675, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var form = new Form();
        var power = form.Controls.Add(new BatteryIndicator {
            Bounds = new(0, 0, 320, 80), Value = 70, ShowValue = true, AccessibleName = "Tablet"
        });
        var signal = form.Controls.Add(new SignalIndicator { Bounds = new(0, 90, 120, 48) });
        var button = form.Controls.Add(new Button { Text = "Refresh", Bounds = new(0, 160, 160, 60) });
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        var window = (AndroidWindowImpl)form.window;
        window.NativeSurfaces = [new TelemetryFramebuffer(pixels)];
        form.Show();
        fixture.Host.Geometry(window, new(400, 300), 2.25);
        Assert.Equal(2.25, form.Scaling);
        var host = (IPlatformAccessibilityHost)window.InputRoot!;
        using var session = new AndroidAccessibilitySession(host);
        session.Attach();
        int Id(string name) => session.Children(session.Root!).Single(i => session.Find(i)!.Name == name);
        int batteryId = Id("Tablet"), signalId = Id("Signal"), buttonId = Id("Refresh");
        AndroidAccessibilityProperties Battery() => Read(session.Find(batteryId)!);
        var previous = ThemeManager.Current.ActiveTheme ?? BuiltInThemes.Light;
        var oldScale = ThemeManager.Current.ActiveSnapshot?.TextScale ?? 1;
        void Apply(ThemeDefinition theme, double scale)
        {
            Assert.True(ThemeManager.Current.Apply(theme, new ThemeApplyOptions {
                TextScale = scale, Transition = new ThemeTransitionOptions { Duration = TimeSpan.Zero }
            }).Success);
            fixture.Loop.Drain();
        }
        try
        {
            foreach (bool dark in new[] { false, true })
            {
                var preferences = AndroidAccessibilityPreferences.Create(true, 2, 1, dark);
                window.ScaledDensity = window.RenderScaling * preferences.TextScale!.Value;
                power.HighContrast = preferences.ColorValues!.ContrastPreference == ColorContrastPreference.High;
                Apply(preferences.ColorValues.ThemeVariant == PlatformThemeVariant.Dark
                    ? BuiltInThemes.Dark : BuiltInThemes.Light, preferences.TextScale.Value);
                Assert.Equal(28, power.CurrentStyle.GetFontSize());
                power.BackColor = dark ? SKColors.Black : SKColors.White;
                window.Paint!(new Rect(window.ClientSize));
                Assert.Equal(Theme.ForegroundColor, pixels.GetPixel(45, 90));
                // Text is to the right of the battery. Its ink must survive the live theme change.
                Assert.Contains(Enumerable.Range(580, 134), x =>
                    Enumerable.Range(15, 150).Any(y => pixels.GetPixel(x, y) != power.BackColor));
                Assert.Equal(70, Battery().Range!.Value.Value);
            }

            session.DrainEvents();
            void AssertChange(int id)
            {
                var change = Assert.Single(session.DrainEvents(), e => e.Id == id);
                Assert.Equal((2048, 64), (change.Type, change.Changes));
            }
            power.LowBattery = power.Charging = true;
            AssertChange(batteryId);
            Assert.Contains("low battery, charging", Battery().StateDescription);
            power.State = TelemetryState.Disconnected;
            AssertChange(batteryId);
            Assert.Null(Battery().Range);
            Assert.Equal("Disconnected", Battery().StateDescription);
            power.State = TelemetryState.Disconnected;
            power.Value = 0;
            power.Charging = false;
            Assert.Empty(session.DrainEvents());
            power.State = TelemetryState.Available;
            AssertChange(batteryId);
            Assert.Equal(0, Battery().Range!.Value.Value);
            Assert.DoesNotContain("charging", Battery().StateDescription);
            signal.State = TelemetryState.Unknown;
            AssertChange(signalId);
            Assert.Null(Read(session.Find(signalId)!).Range);
            signal.State = TelemetryState.Available;
            AssertChange(signalId);
            Assert.Equal(0, Read(session.Find(signalId)!).Range!.Value.Value);
            var input = (IWindowSurfaceInput)window.InputRoot!;
            void Tap(int y)
            {
                input.Pointer(1, WindowSurfacePointerAction.Down, new(24, y));
                input.Pointer(1, WindowSurfacePointerAction.Up, new(24, y));
            }
            Tap(180);
            Assert.Equal(1, clicks);
            Assert.True(button.Focused);
            Tap(35);
            Tap(110);
            foreach (int id in new[] { batteryId, signalId })
            {
                Assert.False(session.Perform(id, ActionClick, null, true));
                Assert.False(session.Perform(id, ActionSetProgress, 50f, true));
                Assert.False(session.Perform(id, ActionFocus, null, true));
                Assert.True(session.Perform(id, ActionAccessibilityFocus, null, true));
                Assert.False(Read(session.Find(id)!).Focusable);
                Assert.True(button.Focused);
            }
            Assert.True(session.Perform(buttonId, ActionClick, null, true));
            Assert.Equal(2, clicks);
            session.Detach();
            power.Value = 42;
            Assert.Null(session.Find(batteryId));
            Assert.Empty(session.DrainEvents());
        }
        finally { Apply(previous, oldScale); }
    }

    private sealed class TelemetryFramebuffer(SKBitmap bitmap) : IFramebufferPlatformSurface
    {
        public ILockedFramebuffer Lock() => new LockedFramebuffer(bitmap.GetPixels(),
            new PixelSize(900, 675), bitmap.RowBytes, new Vector(216, 216), PixelFormat.Bgra8888, null);
    }
}
