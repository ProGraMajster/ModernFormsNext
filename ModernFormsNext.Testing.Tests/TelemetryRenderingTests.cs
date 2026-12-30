using ControlGallery.Panels;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TelemetryRenderingTests
{
    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void SegmentCentersRespectExactThresholdsAndAdjacentValues(double dpi)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var signal = root.Controls.Add(new SignalIndicator {
            Width = 100, Height = 60, BackColor = SKColors.White, OutlineColor = SKColors.Black,
            LowColor = SKColors.Red, MediumColor = SKColors.Blue, HighColor = SKColors.Green,
            MediumThreshold = 60
        });
        var window = host.Show(root, new TestViewport(120, 80, dpi));
        void Check(double value, string expected)
        {
            signal.Value = value;
            using var image = window.CaptureRenderedSnapshot();
            // Each center is six logical pixels below its own top edge or farther.
            int[] centers = [10, 30, 50, 70, 90];
            for (int i = 0; i < 5; i++)
            {
                var color = expected[i] switch {
                    'R' => SKColors.Red, 'B' => SKColors.Blue, 'G' => SKColors.Green, _ => SKColors.White
                };
                Assert.Equal(color, image.GetPixel((int)(centers[i] * dpi), (int)(54 * dpi)));
            }
        }
        Check(0, ".....");
        Check(double.Epsilon, "R....");
        Check(Math.BitDecrement(20), "R....");
        Check(20, "R....");
        Check(Math.BitIncrement(20), "BB...");
        Check(Math.BitDecrement(60), "BBB..");
        Check(60, "BBB..");
        Check(Math.BitIncrement(60), "GGGG.");
        Check(100, "GGGGG");
        signal.LowThreshold = 60;
        Check(60, "RRR..");
        signal.ResetColors();
        Assert.Null(signal.OutlineColor);
        Assert.Null(signal.LowColor);
        Assert.Null(signal.MediumColor);
        Assert.Null(signal.HighColor);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void CompactMonochromeMarkersAndVerticalBatterySurviveLargeText(double dpi)
    {
        using var host = ModernFormsTestHost.Create();
        var options = new ThemeApplyOptions { TextScale = 2, Transition = new ThemeTransitionOptions { Duration = TimeSpan.Zero } };
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Light, options).Success);
        var root = new Panel();
        var battery = root.Controls.Add(new BatteryIndicator {
            Width = 24, Height = 60, Orientation = Orientation.Vertical, ShowValue = true,
            Value = 40, HighContrast = true, MediumColor = SKColors.Magenta, BackColor = SKColors.White
        });
        var window = host.Show(root, new TestViewport(100, 100, dpi));
        SKColor Pixel(RenderedSnapshot image, double x, double y) => image.GetPixel((int)(x * dpi), (int)(y * dpi));
        using (var frame = window.CaptureRenderedSnapshot())
        {
            Assert.Equal(Theme.ForegroundColor, Pixel(frame, 12, 52));
            Assert.Equal(SKColors.White, Pixel(frame, 12, 20));
            using var paused = window.CaptureRenderedSnapshot();
            Assert.Equal(frame.CopyPixels(), paused.CopyPixels());
        }
        battery.BackColor = SKColors.Black;
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, options).Success);
        using (var dark = window.CaptureRenderedSnapshot())
            Assert.Equal(Theme.ForegroundColor, Pixel(dark, 12, 52));
        battery.Height = 24;
        battery.Value = 0;
        bool Ink(int x, int y)
        {
            using var frame = window.CaptureRenderedSnapshot();
            return Pixel(frame, x, y) != SKColors.Black;
        }
        Assert.False(Ink(5, 5));
        battery.State = TelemetryState.Unknown;
        Assert.True(Ink(6, 12));
        Assert.False(Ink(9, 12));
        battery.State = TelemetryState.Unavailable;
        Assert.True(Ink(9, 12));
        Assert.False(Ink(7, 7));
        battery.State = TelemetryState.Disconnected;
        Assert.True(Ink(7, 7));
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void ArcsAndBatteryFlagsUseDistinctGeometryWithoutColor(double dpi)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var arc = root.Controls.Add(new SignalIndicator {
            Width = 100, Height = 50, Presentation = SignalStyle.Arcs, Value = 40, StrokeWidth = 4,
            BackColor = SKColors.White, OutlineColor = SKColors.Black, MediumColor = SKColors.Black
        });
        var battery = root.Controls.Add(new BatteryIndicator {
            Top = 60, Width = 100, Height = 40, Value = 80, BackColor = SKColors.White,
            OutlineColor = SKColors.Black, HighColor = SKColors.Black, LowColor = SKColors.Black
        });
        var window = host.Show(root, new TestViewport(120, 120, dpi));
        using (var image = window.CaptureRenderedSnapshot())
        {
            // The middle ray crosses only the first two complete arcs. Empty arcs have end ticks.
            foreach (int y in new[] { 35, 45 }) Assert.Equal(SKColors.Black, image.GetPixel((int)(50 * dpi), (int)(y * dpi)));
            foreach (int y in new[] { 5, 15, 25 }) Assert.Equal(SKColors.White, image.GetPixel((int)(50 * dpi), (int)(y * dpi)));
        }
        battery.LowBattery = true;
        using var low = window.CaptureRenderedSnapshot();
        battery.Charging = true;
        using var both = window.CaptureRenderedSnapshot();
        // The exclamation moves left by one slot, with a lightning bolt in the right slot.
        bool Ink(RenderedSnapshot image, int x, int y) => image.GetPixel((int)(x * dpi), (int)(y * dpi)) != SKColors.White;
        Assert.True(Ink(low, 91, 74));
        Assert.False(Ink(low, 86, 80));
        Assert.True(Ink(both, 73, 74));
        Assert.True(Ink(both, 86, 80));
        battery.LowBattery = false;
        using var charging = window.CaptureRenderedSnapshot();
        Assert.False(Ink(charging, 73, 74));
        Assert.True(Ink(charging, 86, 80));
    }

    [Fact]
    public void GalleryButtonsDriveBothBoundExamplesAndKeepInputFocus()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new TelemetryPanel();
        var window = host.Show(panel, new TestViewport(540, 300, 1.5));
        void Click(string text) => window.Input.Click(panel.Controls.OfType<Button>().Single(b => b.Text == text));
        var indicators = panel.Controls.OfType<TelemetryIndicator>().ToArray();
        Assert.Equal(4, indicators.Length);
        Assert.All(indicators, c => Assert.Equal(60, c.Value));
        Click("Next level");
        Assert.All(indicators, c => Assert.Equal(80, c.Value));
        Click("Charging");
        Assert.All(indicators.OfType<BatteryIndicator>(), c => Assert.True(c.Charging));
        Click("Next state");
        Assert.All(indicators, c => Assert.Equal(TelemetryState.Unknown, c.State));
        Click("Contrast");
        Click("Reset colors");
        Assert.All(indicators.OfType<BatteryIndicator>(), c => Assert.Null(c.HighColor));
        window.Input.Click(indicators[0]);
        Assert.All(indicators, c => Assert.False(c.Focused));
        using var frame = window.CaptureRenderedSnapshot();
        Assert.Equal(810, frame.PixelWidth);
    }
}
