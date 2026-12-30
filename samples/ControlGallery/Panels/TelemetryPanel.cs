using System.ComponentModel;
using ModernFormsNext;
using ModernFormsNext.DataBinding;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Demonstrates passive indicators sharing a simulated peripheral on the UI thread.</summary>
public sealed class TelemetryPanel : Panel
{
    /// <summary>Creates default and customized indicators with buttons to simulate source changes.</summary>
    public TelemetryPanel()
    {
        BindingContext = new BindingContext();
        var device = new Device();
        Controls.Add(new Label { Bounds = new(16, 8, 540, 32), Text = "Battery and signal   /   default and customized" });
        var battery = Controls.Add(new BatteryIndicator { Left = 16, Top = 52 });
        var signal = Controls.Add(new SignalIndicator { Left = 16, Top = 108 });
        var power = Controls.Add(new BatteryIndicator {
            Bounds = new(152, 52, 280, 40), SegmentCount = 8, ShowValue = true,
            LowThreshold = 30, HighColor = SKColors.Teal, AccessibleName = "Tablet power"
        });
        var link = Controls.Add(new SignalIndicator {
            Bounds = new(152, 108, 280, 40), Presentation = SignalStyle.Arcs, SegmentCount = 4,
            ShowValue = true, StrokeWidth = 4, AccessibleName = "Tablet connection"
        });
        foreach (var c in new TelemetryIndicator[] { battery, signal, power, link })
        {
            c.DataBindings.Add(nameof(c.Value), device, nameof(device.Level), true, DataSourceUpdateMode.Never);
            c.DataBindings.Add(nameof(c.State), device, nameof(device.State), true, DataSourceUpdateMode.Never);
            if (c is BatteryIndicator b)
                b.DataBindings.Add(nameof(b.Charging), device, nameof(device.Charging), true, DataSourceUpdateMode.Never);
        }
        Button Action(string text, int x, int y) => Controls.Add(new Button { Text = text, Bounds = new(x, y, 144, 36) });
        Action("Next level", 16, 168).Click += (_, _) => device.Advance();
        Action("Charging", 168, 168).Click += (_, _) => device.Toggle();
        Action("Next state", 320, 168).Click += (_, _) => device.Cycle();
        Action("Contrast", 16, 216).Click += (_, _) => power.HighContrast = link.HighContrast = !link.HighContrast;
        Action("Reset colors", 168, 216).Click += (_, _) => power.ResetColors();
    }

    private sealed class Device : INotifyPropertyChanged
    {
        public double Level { get; private set; } = 60;
        public TelemetryState State { get; private set; }
        public bool Charging { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;
        internal void Advance()
        {
            Level = Level == 100 ? 0 : Level + 20;
            PropertyChanged?.Invoke(this, new(nameof(Level)));
        }
        internal void Toggle()
        {
            Charging = !Charging;
            PropertyChanged?.Invoke(this, new(nameof(Charging)));
        }
        internal void Cycle()
        {
            State = (TelemetryState)(((int)State + 1) % 4);
            PropertyChanged?.Invoke(this, new(nameof(State)));
        }
    }
}
