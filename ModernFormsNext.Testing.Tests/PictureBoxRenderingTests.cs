using System.Drawing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class PictureBoxRenderingTests
{
    [Theory]
    [InlineData(PictureBoxSizeMode.CenterImage, 20, 0, 0, 0, 20, 20, 50, 40, 20, 20)]
    [InlineData(PictureBoxSizeMode.CenterImage, 20, 12, 4, 8, 20, 10, 48, 47, 20, 10)]
    [InlineData(PictureBoxSizeMode.CenterImage, 0, 0, 20, 12, 20, 10, 30, 39, 20, 10)]
    [InlineData(PictureBoxSizeMode.CenterImage, 0, 0, 0, 0, 21, 11, 40, 45, 21, 11)]
    [InlineData(PictureBoxSizeMode.Zoom, 20, 12, 4, 8, 20, 10, 20, 33, 76, 38)]
    [InlineData(PictureBoxSizeMode.Zoom, 20, 12, 4, 8, 10, 20, 38, 12, 40, 80)]
    [InlineData(PictureBoxSizeMode.Zoom, 0, 0, 20, 12, 20, 10, 0, 24, 80, 40)]
    [InlineData(PictureBoxSizeMode.Zoom, 0, 0, 0, 0, 20, 10, 0, 25, 100, 50)]
    [InlineData(PictureBoxSizeMode.StretchImage, 20, 12, 4, 8, 20, 10, 20, 12, 76, 80)]
    public void ImageOccupiesExpectedPixels(PictureBoxSizeMode mode, int left, int top, int right, int bottom,
        int sourceWidth, int sourceHeight, int x, int y, int width, int height)
    {
        using var bitmap = new SKBitmap(sourceWidth, sourceHeight);
        bitmap.Erase(SKColors.Magenta);
        using var host = ModernFormsTestHost.Create();
        var picture = new PictureBox { Image = bitmap, SizeMode = mode, Padding = new Padding(left, top, right, bottom) };
        TestWindowHost window = host.Show(picture, 100, 100);

        AssertImage(window, new Rectangle(x, y, width, height));
    }

    [Fact]
    public void OversizedImageClipsAtControlEdges()
    {
        using var bitmap = new SKBitmap(160, 20);
        bitmap.Erase(SKColors.Magenta);
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        root.Controls.Add(new PictureBox {
            Bounds = new Rectangle(30, 10, 100, 100),
            Image = bitmap,
            SizeMode = PictureBoxSizeMode.CenterImage,
            Padding = new Padding(20, 12, 0, 0)
        });
        TestWindowHost window = host.Show(root, 180, 120);

        AssertImage(window, new Rectangle(30, 56, 100, 20));
    }

    [Theory]
    [InlineData(PictureBoxSizeMode.CenterImage, 80, 68, 20, 20)]
    [InlineData(PictureBoxSizeMode.Zoom, 30, 18, 120, 120)]
    public void ResizingAtFractionalScaleUsesDevicePadding(PictureBoxSizeMode mode, int x, int y, int width, int height)
    {
        using var bitmap = new SKBitmap(20, 20);
        bitmap.Erase(SKColors.Magenta);
        using var host = ModernFormsTestHost.Create();
        var picture = new PictureBox { Image = bitmap, SizeMode = mode, Padding = new Padding(20, 12, 0, 8) };
        TestWindowHost window = host.Show(picture, new TestViewport(80, 80, 1.5));
        window.Resize(100, 100);

        AssertImage(window, new Rectangle(x, y, width, height));
    }

    [Theory]
    [InlineData(PictureBoxSizeMode.CenterImage, 48, 47, 32, 43, 20, 10)]
    [InlineData(PictureBoxSizeMode.Zoom, 20, 33, 4, 29, 76, 38)]
    public void MovingPaddingRepaintsWithoutResizing(PictureBoxSizeMode mode, int x, int y,
        int nextX, int nextY, int width, int height)
    {
        using var bitmap = new SKBitmap(20, 10);
        bitmap.Erase(SKColors.Magenta);
        using var host = ModernFormsTestHost.Create();
        var picture = new PictureBox { Image = bitmap, SizeMode = mode, Padding = new Padding(20, 12, 4, 8) };
        TestWindowHost window = host.Show(picture, 100, 100);
        AssertImage(window, new Rectangle(x, y, width, height));

        picture.Padding = new Padding(4, 8, 20, 12);

        AssertImage(window, new Rectangle(nextX, nextY, width, height));
    }

    [Fact]
    public void SwitchingToZoomRepaintsThePaddedImage()
    {
        using var bitmap = new SKBitmap(20, 20);
        bitmap.Erase(SKColors.Magenta);
        using var host = ModernFormsTestHost.Create();
        var picture = new PictureBox {
            Image = bitmap,
            SizeMode = PictureBoxSizeMode.CenterImage,
            Padding = new Padding(20, 0, 0, 0)
        };
        TestWindowHost window = host.Show(picture, 100, 100);
        AssertImage(window, new Rectangle(50, 40, 20, 20));

        picture.SizeMode = PictureBoxSizeMode.Zoom;

        AssertImage(window, new Rectangle(20, 10, 80, 80));
    }

    private static void AssertImage(TestWindowHost window, Rectangle expected)
    {
        using RenderedSnapshot frame = window.CaptureRenderedSnapshot();
        for (int y = 0; y < frame.PixelHeight; y++)
            for (int x = 0; x < frame.PixelWidth; x++)
                if (expected.Contains(x, y) != (frame.GetPixel(x, y) == SKColors.Magenta))
                    Assert.Fail($"Unexpected image coverage at ({x}, {y}) for {expected}.");
    }
}
