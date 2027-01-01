using System.Drawing;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TextDecorationRenderingTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2)]
    [InlineData(2.25)]
    public void LinesScaleOnceAndFollowLiveResources(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var label = new Label {
            Text = "HHHH", Font = new Font("Segoe UI", 32, FontStyle.Underline | FontStyle.Strikeout),
            UnderlineThickness = 4, StrikethroughThickness = 2, StrikethroughColor = SKColors.Blue,
            ForeColor = SKColors.Black, BackColor = SKColors.White, TextAlign = ContentAlignment.MiddleLeft
        };
        label.Resources["accent"] = SKColors.Red;
        label.SetResourceReference(nameof(Control.UnderlineColor), "accent");
        var window = host.Show(label, new TestViewport(260, 100, scale));
        using var before = window.CaptureRenderedSnapshot();
        var lower = Band(before, SKColors.Red);
        var upper = Band(before, SKColors.Blue);
        Assert.InRange(lower.Height, (int)(4 * scale) - 1, (int)Math.Ceiling(4 * scale));
        Assert.InRange(upper.Height, Math.Max(1, (int)(2 * scale) - 1), (int)Math.Ceiling(2 * scale));
        Assert.True(upper.Bottom < lower.Top && upper.Width == lower.Width && lower.Width > 30);
        label.Resources["accent"] = SKColors.Green;
        using var replaced = window.CaptureRenderedSnapshot();
        Assert.Equal(lower, Band(replaced, SKColors.Green));
        Assert.True(Band(replaced, SKColors.Red).IsEmpty);
        label.Enabled = false;
        using var disabled = window.CaptureRenderedSnapshot();
        Assert.True(Band(disabled, SKColors.Green).IsEmpty);
        label.Enabled = true;
        host.Services.Settings.SetPreferences(new PlatformColorValues { ContrastPreference = ColorContrastPreference.High });
        using var contrast = window.CaptureRenderedSnapshot();
        Assert.True(Band(contrast, SKColors.Green).IsEmpty);
        Assert.True(Band(contrast, SKColors.Blue).IsEmpty);
    }

    [Fact]
    public void RichSelectionControlsPresenceWithoutChangingAccessibleContent()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new RichTextBox {
            Text = "LEFT gap RIGHT", Font = new Font("Segoe UI", 24), UnderlineColor = SKColors.Red,
            UnderlineThickness = 3, StrikethroughColor = SKColors.Blue, StrikethroughThickness = 3
        };
        editor.Select(0, 4);
        editor.SelectionFont = new Font("Segoe UI", 24, FontStyle.Underline);
        editor.Select(9, 5);
        editor.SelectionFont = new Font("Segoe UI", 24, FontStyle.Strikeout);
        var window = host.Show(editor, new TestViewport(480, 120));
        using var snapshot = window.CaptureRenderedSnapshot();
        var left = Band(snapshot, SKColors.Red);
        var right = Band(snapshot, SKColors.Blue);
        Assert.True(left.Width > 20 && right.Width > 20 && left.Right < right.Left);
        Assert.Equal("RIGHT", editor.SelectedText);
        Assert.Equal("LEFT gap RIGHT", editor.AccessibilityObject.TextProvider!.DocumentRange.GetText());
    }

    [Fact]
    public void ImplicitTabHeaderRepaintsWhenOwnerLineChanges()
    {
        using var host = ModernFormsTestHost.Create();
        var tabs = new TabControl { Font = new Font("Segoe UI", 22, FontStyle.Underline), UnderlineThickness = 2 };
        tabs.AddTab("Header");
        var window = host.Show(tabs, new TestViewport(340, 120));
        using var before = window.CaptureRenderedSnapshot();
        Assert.True(Band(before, SKColors.Red).IsEmpty);
        tabs.UnderlineColor = SKColors.Red;
        using var after = window.CaptureRenderedSnapshot();
        Assert.True(Band(after, SKColors.Red).Width > 20);
    }

    [Fact]
    public void LinkBehaviorCanSuppressCustomUnderline()
    {
        using var host = ModernFormsTestHost.Create();
        var link = new LinkLabel { Text = "Open help", UnderlineColor = SKColors.Red, UnderlineThickness = 3 };
        var window = host.Show(link, new TestViewport(260, 90));
        using var shown = window.CaptureRenderedSnapshot();
        Assert.True(Band(shown, SKColors.Red).Width > 20);
        link.LinkBehavior = LinkBehavior.NeverUnderline;
        using var hidden = window.CaptureRenderedSnapshot();
        Assert.True(Band(hidden, SKColors.Red).IsEmpty);
    }

    [Fact]
    public void ThicknessOnlyUsesTheActiveThemeForeground()
    {
        using var host = ModernFormsTestHost.Create();
        var manager = ThemeManager.Current;
        Assert.True(manager.Apply(BuiltInThemes.Light).Success);
        var label = new Label {
            Text = "Theme change", Font = new Font("Segoe UI", 24, FontStyle.Underline),
            UnderlineThickness = 3, BackColor = SKColors.Gray
        };
        var window = host.Show(label, new TestViewport(320, 90));
        var light = Theme.ForegroundColor;
        using var before = window.CaptureRenderedSnapshot();
        Assert.True(Band(before, light).Width > 40);
        Assert.True(manager.Apply(BuiltInThemes.Dark).Success);
        Assert.NotEqual(light, Theme.ForegroundColor);
        using var after = window.CaptureRenderedSnapshot();
        Assert.True(Band(after, Theme.ForegroundColor).Width > 40);
        Assert.True(Band(after, light).IsEmpty);
    }

    private static Rectangle Band(RenderedSnapshot image, SKColor color)
    {
        int left = image.PixelWidth, top = image.PixelHeight, right = -1, bottom = -1;
        for (int y = 0; y < image.PixelHeight; y++)
        for (int x = 0; x < image.PixelWidth; x++)
        {
            if (image.GetPixel(x, y) != color) continue;
            left = Math.Min(left, x);
            top = Math.Min(top, y);
            right = Math.Max(right, x);
            bottom = Math.Max(bottom, y);
        }
        return right < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }
}
