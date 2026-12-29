using System.Drawing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TextMeasurerRenderingTests
{
    [Theory]
    [InlineData(ContentAlignment.TopLeft, 1d)]
    [InlineData(ContentAlignment.MiddleCenter, 1.5d)]
    [InlineData(ContentAlignment.BottomRight, 2d)]
    public void PaintedGlyphsAndPointerHitsAgreeWithBothCaretRows(ContentAlignment alignment, double scale)
    {
        using var host = ModernFormsTestHost.Create();
        using var font = SKTypeface.FromFamilyName("Segoe UI");
        using var surface = new TextSurface(alignment, font);
        using var window = host.Show(surface, new TestViewport(320, 200, scale));
        using var snapshot = window.CaptureRenderedSnapshot();
        var bounds = surface.Field;
        int clicked = -1;
        surface.MouseDown += (_, e) => clicked = TextMeasurer.HitTest(TextSurface.Caption, bounds,
            font, surface.PixelSize, bounds.Size, alignment, e.Location).ClosestCodePointIndex;

        foreach (int index in new[] { 1, 6 })
        {
            var start = Caret(index);
            var end = Caret(index + 1);
            int ink = 0;
            for (int y = start.Top; y < start.Bottom; y++)
                for (int x = start.Left; x < end.Left; x++)
                    if (snapshot.GetPixel(x, y).Red < 100)
                        ink++;
            Assert.True(ink > 0, $"Expected ink between carets {index} and {index + 1}.");
            window.Input.Click(new Point((int)Math.Round(start.Left / scale),
                (int)Math.Round((start.Top + start.Height / 2) / scale)));
            Assert.Equal(index, clicked);
        }

        Rectangle Caret(int index) => TextMeasurer.GetCursorLocation(TextSurface.Caption, bounds,
            font, surface.PixelSize, bounds.Size, alignment, index);
    }

    private sealed class TextSurface(ContentAlignment alignment, SKTypeface font) : Control
    {
        internal const string Caption = "MMMM\nMMMM";
        internal int PixelSize => LogicalToDeviceUnits(20);
        internal Rectangle Field => new(LogicalToDeviceUnits(31), LogicalToDeviceUnits(25),
            LogicalToDeviceUnits(250), LogicalToDeviceUnits(150));

        protected override void OnPaintBackground(PaintEventArgs e) => e.Canvas.Clear(SKColors.White);

        protected override void OnPaint(PaintEventArgs e) =>
            e.Canvas.DrawText(Caption, font, PixelSize, Field, SKColors.Black, alignment);
    }
}
