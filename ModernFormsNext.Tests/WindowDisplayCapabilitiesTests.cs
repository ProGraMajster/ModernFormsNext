using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class WindowDisplayCapabilitiesTests
{
    [Theory]
    [InlineData(1920, 1080, DisplayOrientation.Landscape)]
    [InlineData(1080, 1920, DisplayOrientation.Portrait)]
    [InlineData(800, 800, DisplayOrientation.Unknown)]
    public void TheProjectionCopiesReportedMetricsAndUsesOnlyBoundsForOrientation(
        int width, int height, DisplayOrientation expected)
    {
        var bounds = new PixelRect(-1920, 0, width, height);
        var display = new Screen(1.5, bounds, new PixelRect(-1920, 0, 40, 100), false);

        var capabilities = WindowDisplayCapabilities.FromScreen(display);

        Assert.Equal(new PixelSize(width, height), capabilities.PixelSize);
        Assert.Equal(1.5, capabilities.Scaling);
        Assert.Equal(expected, capabilities.Orientation);
    }

    [Fact]
    public void MissingOrInvalidFactsDoNotProduceDefaultsThatLookObserved()
    {
        var missing = WindowDisplayCapabilities.FromScreen(null);
        Assert.Null(missing.PixelSize);
        Assert.Null(missing.Scaling);
        Assert.Equal(DisplayOrientation.Unknown, missing.Orientation);

        var bounds = new PixelRect(0, 0, 800, 600);
        var sizeOnly = WindowDisplayCapabilities.FromScreen(new Screen(double.NaN, bounds, bounds, true));
        Assert.Equal(new PixelSize(800, 600), sizeOnly.PixelSize);
        Assert.Null(sizeOnly.Scaling);
        Assert.Equal(DisplayOrientation.Landscape, sizeOnly.Orientation);

        var scaleOnly = WindowDisplayCapabilities.FromScreen(new Screen(2, default, default, true));
        Assert.Null(scaleOnly.PixelSize);
        Assert.Equal(2, scaleOnly.Scaling);
        Assert.Equal(DisplayOrientation.Unknown, scaleOnly.Orientation);
    }
}
