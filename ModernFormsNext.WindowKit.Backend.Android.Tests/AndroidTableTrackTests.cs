using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using ModernFormsNext.WindowKit.Platform;
using ModernFormsNext.WindowKit.Platform.Accessibility;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

[Collection(AndroidTextInputUiCollection.Name)]
public sealed class AndroidTableTrackTests
{
    [Theory]
    [InlineData(1f, 1f, false)]
    [InlineData(2.25f, 2f, true)]
    public void DensityTextAndAppearanceKeepPointerAndAccessibleActionsOnTheSameCell(float density, float textScale, bool dark)
    {
        var preferences = AndroidAccessibilityPreferences.Create(true, textScale, 0, dark);
        var theme = preferences.ColorValues!.ThemeVariant == PlatformThemeVariant.Dark ? BuiltInThemes.Dark : BuiltInThemes.Light;
        var color = theme.Colors[ThemeTokens.Colors.Background.Name];
        using var table = new TableLayoutPanel { ColumnCount = 2, RowCount = 1 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1, 80, 120));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 1, 44, 72));
        var button = new Button { Text = "Go", Margin = Padding.Empty, Dock = DockStyle.Fill };
        button.Style.FontSize = (int)(BuiltInThemes.Base.Typography[ThemeTokens.Typography.Button.Name].Size * preferences.TextScale!.Value);
        table.Style.BackgroundColor = new SKColor(color.R, color.G, color.B);
        table.Controls.Add(button, 0, 0);
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        using var surface = new SkiaControlSurface(table);
        surface.Resize(320, 100);
        using var bitmap = new SKBitmap((int)(320 * density), (int)(100 * density));
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(density);
        surface.Render(canvas, density);
        Assert.Equal(new System.Drawing.Rectangle(0, 0, 120, 72), button.Bounds);
        Assert.Equal(table.Style.BackgroundColor, bitmap.GetPixel((int)(300 * density), (int)(90 * density)));
        int x = (int)AndroidDensityConverter.ToLogical(110 * density, density);
        int y = (int)AndroidDensityConverter.ToLogical(40 * density, density);
        surface.ProcessPointer(ControlSurfacePointerAction.Down, x, y);
        surface.ProcessPointer(ControlSurfacePointerAction.Up, x, y);
        Assert.Equal(1, clicks);
        var peer = ((IPlatformAccessibilityHost)surface).AccessibilityRoot!.GetChild(0)!;
        Assert.True(AndroidAccessibilityMapper.PerformAction(peer, AndroidAccessibilityMapper.ActionClick, null));
        Assert.Equal(2, clicks);
        surface.Resize(160, 100);
        Assert.Equal(80, button.Width);
    }
}
