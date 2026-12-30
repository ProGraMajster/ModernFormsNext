using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext.Renderers;

internal sealed class AudioLevelMeterRenderer : Renderer<AudioLevelMeter>
{
    protected override void Render(AudioLevelMeter control, PaintEventArgs e)
    {
        var area = control.PaddedClientRectangle;
        bool vertical = control.Orientation == Orientation.Vertical;
        bool mirror = control.MirroredSpectrum;
        int count = mirror ? control.BandCount : control.ChannelCount;
        int cross = vertical ? area.Width : area.Height;
        int length = vertical ? area.Height : area.Width;
        if (count == 0 || cross <= 0 || length <= 0)
            return;

        int gap = control.LogicalToDeviceUnits(control.SegmentSpacing);
        int label = !mirror && control.ShowLabels ? Math.Min(length / 3, control.LogicalToDeviceUnits(vertical ? 28 : 64)) : 0;
        int extent = mirror ? length / 2 : length - label;
        if (extent == 0)
            return;

        int segments = Math.Min(control.Segments, Math.Max(1, extent / (gap + 1)));
        int marker = Math.Min(extent, Math.Max(1, control.LogicalToDeviceUnits(2)));
        SKColor low = control.LevelColor ?? Theme.AccentColor2;
        SKColor warning = control.WarningColor ?? Theme.WarningHighlightColor;
        SKColor clip = control.ClipColor ?? SKColors.Red;
        float warningStart = Map(control.WarningThreshold);
        float clipStart = Map(control.ClipThreshold);
        SKColor track = Theme.ControlMidColor;
        using var paint = new SKPaint();
        for (int i = 0; i < count; i++)
        {
            int start = i * cross / count;
            int width = (i + 1) * cross / count - start;
            if (width == 0)
                continue;
            width = Math.Max(1, width - gap);
            if (label > 0)
            {
                var bounds = vertical
                    ? new Rectangle(area.Left + start, area.Bottom - label, width, label)
                    : new Rectangle(area.Left, area.Top + start, label, width);
                e.Canvas.DrawText(control.Label(i), bounds, control, ContentAlignment.MiddleCenter, maxLines: 1, ellipsis: true);
            }

            var channel = mirror ? default : control.GetChannel(i);
            float amplitude = mirror ? control.Band(i) : channel.Display;
            int filled = (int)Math.Round(Map(amplitude) * extent);
            Draw(0, extent, track);
            for (int j = 0; j < segments; j++)
            {
                int from = j * extent / segments;
                if (from >= filled)
                    break;
                int end = Math.Min(filled, Math.Max(from + 1, (j + 1) * extent / segments - gap));
                float fraction = (float)j / segments;
                SKColor color = fraction >= clipStart ? clip :
                    fraction >= warningStart ? warning :
                    control.Gradient ? Blend(low, warning, fraction / warningStart) : low;
                Draw(from, end - from, color);
            }

            if (!mirror && channel.Peak > 0)
                Draw(Math.Clamp((int)(Map(channel.Peak) * extent) - marker, 0, extent - marker), marker, Theme.ForegroundColor);
            if (mirror ? amplitude >= control.ClipThreshold : channel.Clipped)
                Draw(extent - marker, marker, clip);

            void Draw(int offset, int size, SKColor color)
            {
                paint.Color = control.Enabled ? color : Theme.ForegroundDisabledColor.WithAlpha(color == track ? (byte)60 : (byte)255);
                int origin = mirror ? extent : label;
                if (vertical)
                {
                    e.Canvas.DrawRect(area.Left + start, area.Bottom - origin - offset - size, width, size, paint);
                    if (mirror)
                        e.Canvas.DrawRect(area.Left + start, area.Bottom - origin + offset, width, size, paint);
                }
                else
                {
                    e.Canvas.DrawRect(area.Left + origin + offset, area.Top + start, size, width, paint);
                    if (mirror)
                        e.Canvas.DrawRect(area.Left + origin - offset - size, area.Top + start, size, width, paint);
                }
            }
        }

        // LogP1 keeps subnormal positive thresholds distinct from zero.
        float Map(float value) => control.Logarithmic ? (float)(double.LogP1(9d * value) / Math.Log(10)) : value;
    }

    private static SKColor Blend(SKColor a, SKColor b, float amount)
    {
        byte Mix(byte x, byte y) => (byte)(x + (y - x) * amount);
        return new SKColor(Mix(a.Red, b.Red), Mix(a.Green, b.Green), Mix(a.Blue, b.Blue), Mix(a.Alpha, b.Alpha));
    }
}
