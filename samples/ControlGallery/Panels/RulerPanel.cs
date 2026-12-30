using System;
using System.ComponentModel;
using System.Drawing;
using ModernFormsNext;
using ModernFormsNext.DataBinding;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Coordinates a pannable crosshair with two rulers and a moving scale.</summary>
public sealed class RulerPanel : Panel
{
    private readonly Viewport viewport = new();
    private readonly Ruler horizontal, vertical;
    private readonly Button units;
    private bool tenths;

    /// <summary>Creates a passive default scale and three editors sharing one world coordinate.</summary>
    public RulerPanel()
    {
        BindingContext = new BindingContext();
        Controls.Add(new Ruler { Bounds = new(12, 8, 110, 36), AccessibleName = "Default scale" });
        units = Controls.Add(new Button { Text = "Use tenths", Bounds = new(132, 8, 115, 36) });
        units.Click += (_, _) => {
            tenths = !tenths;
            units.Text = tenths ? "Use units" : "Use tenths";
            foreach (var ruler in Controls)
                if (ruler is Ruler { Editable: true } axis)
                    axis.UnitFormatter = tenths ? value => $"{value * 10:G5} t" : null;
        };
        var reset = Controls.Add(new Button { Text = "Reset", Bounds = new(254, 8, 82, 36) });
        Controls.Add(new Label { Text = "Drag the grid to pan. Drag the scale below to read.", Bounds = new(12, 48, 440, 28) });
        horizontal = AddAxis("Horizontal reading");
        vertical = AddAxis("Vertical reading");
        vertical.Orientation = Orientation.Vertical;
        var moving = AddAxis("Fixed cursor");
        moving.FixedCursor = true;
        moving.Marker = RulerMarker.Triangle;
        var grid = Controls.Add(new GridSurface { AccessibleName = "Shared coordinate" });
        Point down = default;
        double x = 0, y = 0;
        grid.MouseDown += (_, e) => {
            down = e.Location;
            x = horizontal.Origin;
            y = vertical.Origin;
        };
        grid.MouseMove += (_, e) => {
            if (grid.Capture)
                Pan(x - (e.X - down.X) / grid.ScaleFactor.Width / horizontal.Zoom,
                    y - (e.Y - down.Y) / grid.ScaleFactor.Height / vertical.Zoom);
        };
        reset.Click += (_, _) => {
            viewport.Value = 25;
            Pan(0, 0);
            if (tenths) units.PerformClick();
        };
        grid.Draw = e => {
            using var paint = new SKPaint { Color = Theme.BorderLowColor };
            float scale = grid.ScaleFactor.Width;
            float Pixel(double position) => (float)Math.Round(position * scale) + .5f;
            foreach (var tick in horizontal.GetVisibleTicks())
                if (tick.IsMajor) e.Canvas.DrawLine(Pixel(tick.Position), 0, Pixel(tick.Position), grid.ScaledHeight, paint);
            foreach (var tick in vertical.GetVisibleTicks())
                if (tick.IsMajor) e.Canvas.DrawLine(0, Pixel(tick.Position), grid.ScaledWidth, Pixel(tick.Position), paint);
            paint.Color = Theme.AccentColor;
            paint.StrokeWidth = 2 * scale;
            float cx = Pixel(horizontal.ValueToPosition(viewport.Value)), cy = Pixel(vertical.ValueToPosition(viewport.Value));
            e.Canvas.DrawLine(cx, 0, cx, grid.ScaledHeight, paint);
            e.Canvas.DrawLine(0, cy, grid.ScaledWidth, cy, paint);
        };
        viewport.PropertyChanged += (_, _) => grid.Invalidate();
        void Pan(double left, double top)
        {
            horizontal.Origin = Math.Clamp(left, -500, 500);
            vertical.Origin = Math.Clamp(top, -500, 500);
            grid.Invalidate();
        }
        void Arrange()
        {
            int width = Math.Max(1, Width - 88), height = Math.Max(1, Height - 186);
            horizontal.Bounds = new(76, 76, width, 40);
            vertical.Bounds = new(0, 116, 76, height);
            grid.Bounds = new(76, 116, width, height);
            moving.Bounds = new(76, 126 + height, width, 48);
        }
        SizeChanged += (_, _) => Arrange();
        Arrange();
    }

    private Ruler AddAxis(string name)
    {
        var axis = Controls.Add(new Ruler { AccessibleName = name, Minimum = -1000, Maximum = 1000,
            Zoom = 4, Editable = true, SnapToTicks = true });
        axis.DataBindings.Add(nameof(Ruler.Value), viewport, nameof(Viewport.Value), true, DataSourceUpdateMode.OnPropertyChanged);
        return axis;
    }

    private sealed class GridSurface : Control
    {
        internal Action<PaintEventArgs>? Draw { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Draw?.Invoke(e);
        }
    }

    private sealed class Viewport : INotifyPropertyChanged
    {
        private double value = 25;
        public double Value
        {
            get => value;
            set
            {
                if (this.value == value) return;
                this.value = value;
                PropertyChanged?.Invoke(this, new(nameof(Value)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
