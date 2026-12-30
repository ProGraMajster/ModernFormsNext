using System.ComponentModel;
using System.Globalization;
using ModernFormsNext.Accessibility;
using ModernFormsNext.DataBinding;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class TelemetryIndicatorTests
{
    private sealed class Source : INotifyPropertyChanged
    {
        public double Level { get; set; }
        public bool Charging { get; set; }
        public TelemetryState State { get; set; }
        public event PropertyChangedEventHandler? PropertyChanged;
        public void Send(string property) => PropertyChanged?.Invoke(this, new(property));
        public bool Observed => PropertyChanged != null;
    }

    [Fact]
    public void BoundReadingsClampAndDetachBeforeReplacementAndDisposal()
    {
        var old = new Source { Level = 44 };
        var next = new Source { Level = 18 };
        using var c = new BatteryIndicator { BindingContext = new BindingContext() };
        Binding Bind(Source source, string target, string member) =>
            c.DataBindings.Add(target, source, member, true, DataSourceUpdateMode.Never);
        Bind(old, nameof(c.Value), nameof(old.Level));
        Bind(old, nameof(c.Charging), nameof(old.Charging));
        Bind(old, nameof(c.State), nameof(old.State));
        int readings = 0, charging = 0, states = 0;
        c.ValueChanged += (_, _) => readings++;
        c.ChargingChanged += (_, _) => charging++;
        c.StateChanged += (_, _) => states++;
        c.CreateControl();
        Assert.Equal(44, c.Value);
        foreach (double level in new[] { 44, -3, 0, 101, 100, 120 })
        {
            old.Level = level;
            old.Send(nameof(old.Level));
            Assert.Equal(Math.Clamp(level, 0, 100), c.Value);
        }
        Assert.Equal(3, readings);
        Assert.Equal(120, old.Level);
        old.Charging = true;
        old.Send(nameof(old.Charging));
        old.Send(nameof(old.Charging));
        Assert.Contains("charging", c.AccessibilityObject.Value);
        old.State = TelemetryState.Disconnected;
        old.Send(nameof(old.State));
        old.Charging = false;
        old.Send(nameof(old.Charging));
        Assert.Equal("Disconnected", c.AccessibilityObject.Value);
        Assert.Equal((2, 1), (charging, states));
        c.DataBindings.Clear();
        Assert.False(old.Observed);
        var replacement = Bind(next, nameof(c.Value), nameof(next.Level));
        Assert.Equal(18, c.Value);
        old.Level = 66;
        old.Send(nameof(old.Level));
        Assert.Equal(18, c.Value);
        c.DataBindings.Remove(replacement);
        Assert.False(next.Observed);
        Bind(next, nameof(c.Value), nameof(next.Level));
        c.Dispose();
        Assert.False(next.Observed);
        next.Level = 90;
        next.Send(nameof(next.Level));
        Assert.Equal(18, c.Value);
    }

    [Fact]
    public void NestedUpdatesExposeOnlyFinalReadingAndSuppressHiddenChanges()
    {
        using var c = new BatteryIndicator { Value = 60 };
        var events = new List<string>();
        var peer = c.AccessibilityObject;
        peer.ClientNotification += (_, e) => events.Add(e.EventId.ToString());
        c.ValueChanged += (_, _) =>
        {
            events.Add($"reading {c.Value}");
            if (c.Value == 40) c.Value = 20;
        };
        c.Value = 40;
        Assert.Equal(["reading 40", "reading 20", "ValueChange", "RangeValueChanged", "StateChange"], events);
        Assert.Contains("low battery", peer.Value);
        events.Clear();
        c.State = TelemetryState.Unknown;
        c.Value = 99;
        c.Charging = true;
        Assert.Equal(["ValueChange", "RangeAvailabilityChanged", "StateChange", "reading 99"], events);
        Assert.Null(peer.RangeValue);
        events.Clear();
        c.State = TelemetryState.Available;
        Assert.Equal(["ValueChange", "RangeAvailabilityChanged", "RangeValueChanged", "StateChange"], events);
        events.Clear();
        c.LowBattery = true;
        c.LowBattery = true;
        Assert.Equal(["ValueChange", "StateChange"], events);
        c.LowBattery = false;
        Assert.Equal(99, peer.RangeValue!.Value.Value);
        Assert.DoesNotContain("low", peer.Value);
        Assert.Contains("charging", peer.Value);
    }

    [Fact]
    public void ReadOnlyStatesNeverMasqueradeAsZero()
    {
        foreach (TelemetryIndicator c in new TelemetryIndicator[] { new SignalIndicator(), new BatteryIndicator() })
        using (c)
        {
            var peer = c.AccessibilityObject;
            Assert.Equal(c is SignalIndicator ? "Signal" : "Battery", peer.Name);
            Assert.False(c.CanSelect || c.TabStop);
            Assert.Equal(AccessibleActions.None, peer.SupportedActions);
            Assert.False(peer.PerformAction(AccessibleActions.SetValue, 43));
            Assert.Equal(0, peer.RangeValue!.Value.Value);
            Assert.True(peer.RangeValue.Value.IsReadOnly);
            foreach (var state in new[] { TelemetryState.Unknown, TelemetryState.Unavailable, TelemetryState.Disconnected })
            {
                c.State = state;
                Assert.Null(peer.RangeValue);
                Assert.Equal(state.ToString(), peer.Value);
            }
            c.State = TelemetryState.Available;
            Assert.StartsWith(0d.ToString("P0", CultureInfo.CurrentCulture), peer.Value);
        }
    }

    [Theory]
    [InlineData(1, Orientation.Horizontal)]
    [InlineData(1, Orientation.Vertical)]
    [InlineData(32, Orientation.Horizontal)]
    [InlineData(32, Orientation.Vertical)]
    public void ExtremeCompactLayoutsRespectTheClipAndPreserveMissingMarkers(int segments, Orientation orientation)
    {
        using var image = new SKBitmap(36, 36);
        using var canvas = new SKCanvas(image);
        canvas.Translate(2, 2);
        var args = new PaintEventArgs(image.Info, canvas, 1);
        var sentinel = SKColors.Magenta;
        foreach (var c in new TelemetryIndicator[] {
            new BatteryIndicator { LowBattery = true, Charging = true },
            new SignalIndicator(), new SignalIndicator { Presentation = SignalStyle.Arcs }
        })
        using (c)
        {
            c.StrokeWidth = c.Spacing = 32;
            c.Orientation = orientation;
            c.SegmentCount = segments;
            c.OutlineColor = c.LowColor = c.HighColor = SKColors.Black;
            for (int width = 2; width <= 32; width++)
            foreach (int height in new[] { 2, width, 32, 34 - width })
            {
                c.Size = new(width, height);
                var masks = new HashSet<string>();
                foreach (var (state, level) in new[] { (TelemetryState.Available, 0), (TelemetryState.Unknown, 0),
                    (TelemetryState.Unavailable, 0), (TelemetryState.Disconnected, 0), (TelemetryState.Available, 100) })
                {
                    c.Value = level;
                    c.State = state;
                    canvas.Clear(sentinel);
                    c.RaisePaint(args);
                    // Include both guard pixels around every edge, without clipping the test canvas.
                    bool outside = false, painted = false;
                    Span<char> mask = new char[width * height];
                    for (int y = 0; y < 36; y++)
                    for (int x = 0; x < 36; x++)
                    {
                        if (image.GetPixel(x, y) == sentinel) continue;
                        if (x < 2 || y < 2 || x >= 2 + width || y >= 2 + height) outside = true;
                        else { mask[(y - 2) * width + x - 2] = 'X'; painted = true; }
                    }
                    Assert.False(outside);
                    if (Math.Min(width, height) >= 16)
                    {
                        Assert.True(painted);
                        Assert.True(masks.Add(new string(mask)), $"{c.GetType().Name} {(c as SignalIndicator)?.Presentation} {width}x{height} {state} {c.Value}");
                    }
                }
            }
        }
    }

    [Fact]
    public void InvalidInputsAreAtomicAndThresholdEventsAreDistinct()
    {
        using var c = new SignalIndicator();
        int events = 0;
        c.MediumThresholdChanged += (_, _) => events++;
        c.LowThresholdChanged += (_, _) => events++;
        foreach (double bad in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Value = bad);
            Assert.Throws<ArgumentOutOfRangeException>(() => c.LowThreshold = bad);
            Assert.Throws<ArgumentOutOfRangeException>(() => c.MediumThreshold = bad);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => c.MediumThreshold = 19);
        Assert.Throws<ArgumentOutOfRangeException>(() => c.LowThreshold = 51);
        Assert.Throws<ArgumentOutOfRangeException>(() => c.State = (TelemetryState)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => c.Presentation = (SignalStyle)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => c.Orientation = (Orientation)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => c.SegmentCount = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => c.SegmentCount = 33);
        Assert.Throws<ArgumentOutOfRangeException>(() => c.Spacing = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => c.StrokeWidth = 0);
        Assert.Equal((0d, 20d, 50d, 0), (c.Value, c.LowThreshold, c.MediumThreshold, events));
        c.LowThreshold = 50;
        c.LowThreshold = 50;
        c.MediumThreshold = 100;
        Assert.Equal(2, events);
    }
}
