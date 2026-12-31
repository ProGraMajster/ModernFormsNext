using System;
using System.Drawing;
using ModernFormsNext;
using ModernFormsNext.Animations;
using SkiaSharp;

namespace ControlGallery.Panels;

// Both plots consume one elapsed fraction. Editing a curve never creates a timer
// or replaces a running animation, so the comparison stays synchronized.
internal sealed class EasingComparison : Panel
{
    private readonly ComboBox family;
    private readonly ComboBox direction;
    private readonly NumericUpDown exponent;
    private readonly NumericUpDown amplitude;
    private readonly NumericUpDown cycles;
    private readonly Label caption;
    private readonly Plot linear;
    private readonly Plot selected;
    private AnimationHandle? run;
    private bool reverse;

    internal EasingComparison()
    {
        Size = new(754, 304);
        family = Choice("Family", 0, 145, ["Power", "Sine", "Circular", "Exponential", "Back", "Elastic", "Bounce"]);
        direction = Choice("Direction", 152, 104, Enum.GetNames<EasingDirection>());
        exponent = Number("Exponent", 264, 16, 4);
        amplitude = Number("Amplitude", 375, 4, 0.5m);
        cycles = Number("Cycles / bounces", 486, 8, 3, true);
        var play = Controls.Add(new Button { Name = "PlayCurve", Text = "Play", Bounds = new(630, 26, 118, 36) });
        play.Click += (_, _) => Play();
        var back = Controls.Add(new Button { Name = "ReverseCurve", Text = "Reverse", Bounds = new(630, 70, 118, 36) });
        back.Click += (_, _) => { reverse = !reverse; Play(); };

        Caption("Linear reference", 0, 82, 300);
        caption = Caption("", 380, 82, 246);
        linear = Controls.Add(new Plot { Bounds = new(0, 116, 364, 180), AccessibleName = "Linear reference" });
        selected = Controls.Add(new Plot { Bounds = new(380, 116, 364, 180), Name = "SelectedPlot" });
        family.SelectedIndexChanged += (_, _) => RefreshCurve();
        direction.SelectedIndexChanged += (_, _) => RefreshCurve();
        exponent.ValueChanged += (_, _) => RefreshCurve();
        amplitude.ValueChanged += (_, _) => RefreshCurve();
        cycles.ValueChanged += (_, _) => RefreshCurve();
        RefreshCurve();
    }

    private Label Caption(string text, int x, int y, int width)
        => Controls.Add(new Label { Text = text, Bounds = new(x, y, width, 24) });

    private ComboBox Choice(string name, int left, int width, string[] values)
    {
        Caption(name, left, 0, width);
        var box = Controls.Add(new ComboBox { Name = name, AccessibleName = name, Bounds = new(left, 26, width, 36) });
        box.Items.AddRange(values);
        box.SelectedIndex = 0;
        return box;
    }

    private NumericUpDown Number(string name, int left, int max, decimal value, bool integer = false)
    {
        int width = integer ? 138 : 104;
        Caption(name, left, 0, width);
        return Controls.Add(new NumericUpDown
        {
            Name = name, AccessibleName = name, Bounds = new(left, 26, width, 36),
            Minimum = 0, Maximum = max, DecimalPlaces = integer ? 0 : 2, AllowDecimalValues = !integer,
            Increment = integer ? 1 : 0.25m, Value = value
        });
    }

    private void RefreshCurve()
    {
        if (family.SelectedIndex < 0 || direction.SelectedIndex < 0) return;
        string? kind = family.SelectedItem?.ToString();
        var mode = (EasingDirection)direction.SelectedIndex;
        exponent.Enabled = kind is "Power" or "Exponential";
        decimal minimum = kind == "Power" ? 1 : 0;
        if (exponent.Minimum != minimum) exponent.Minimum = minimum;
        amplitude.Enabled = kind is "Elastic" or "Back";
        decimal maximum = kind == "Elastic" ? 1 : 4;
        if (amplitude.Maximum != maximum) amplitude.Maximum = maximum;
        cycles.Enabled = kind is "Elastic" or "Bounce";
        EasingCurve curve = kind switch
        {
            "Sine" => EasingCurve.Sine(mode),
            "Circular" => EasingCurve.Circular(mode),
            "Exponential" => EasingCurve.Exponential(mode, (double)exponent.Value),
            "Back" => EasingCurve.Back(mode, (double)amplitude.Value),
            "Elastic" => EasingCurve.Elastic(mode, (double)amplitude.Value, (int)cycles.Value),
            "Bounce" => EasingCurve.Bounce(mode, (int)cycles.Value),
            _ => EasingCurve.Power(mode, (double)exponent.Value)
        };
        selected.Sample = curve.Sample;
        selected.AccessibleName = caption.Text = curve.Identifier;
        selected.Invalidate();
    }

    private void Play()
    {
        Stop();
        float end = reverse ? 0 : 1;
        float start = linear.Progress == end ? 1 - end : linear.Progress;
        run = AnimationScheduler.Default.Start(this, "Comparison", t =>
        {
            linear.Progress = selected.Progress = start + (end - start) * t;
            linear.Invalidate();
            selected.Invalidate();
        }, new AnimationOptions { Duration = TimeSpan.FromSeconds(Math.Abs(end - start) * 2) });
    }

    internal void Stop()
    {
        run?.Cancel();
        run = null;
    }

    protected override void OnParentChanged(EventArgs e)
    {
        if (Parent == null) Stop();
        base.OnParentChanged(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Stop();
        base.Dispose(disposing);
    }

    internal sealed class Plot : Control
    {
        internal Func<float, float> Sample { get; set; } = Easings.Linear;
        internal float Progress { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float width = e.LogicalToDeviceUnits(Width - 20);
            float height = e.LogicalToDeviceUnits(Height);
            float left = e.LogicalToDeviceUnits(10);
            float Y(float value) => height * (0.65f - 0.30f * value);
            using var paint = new SKPaint { IsAntialias = true, Color = Theme.BorderMidColor, StrokeWidth = (float)e.Scaling };
            foreach (float value in new[] { 0f, 1f })
                e.Canvas.DrawLine(left, Y(value), left + width, Y(value), paint);
            paint.Color = Theme.AccentColor2;
            paint.StrokeWidth *= 2;
            using var path = new SKPathBuilder();
            path.MoveTo(left, Y(0));
            for (int i = 1; i <= 256; i++)
            {
                float t = i / 256f;
                path.LineTo(left + width * t, Y(Sample(t)));
            }
            paint.Style = SKPaintStyle.Stroke;
            using var line = path.Detach();
            e.Canvas.DrawPath(line, paint);
            paint.Style = SKPaintStyle.Fill;
            e.Canvas.DrawCircle(left + width * Progress, Y(Sample(Progress)), e.LogicalToDeviceUnits(6), paint);
        }
    }
}
