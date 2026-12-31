using System.Drawing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed partial class ColorPickerTests
{
    private static IEnumerable<Control> Children(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (Control nested in Children(child)) yield return nested;
        }
    }

    private static TextBox Field(Control root, string name) =>
        Children(root).OfType<TextBox>().Single(c => c.AccessibleName == name);

    [Fact]
    public void KeyboardHexAlphaLockInvalidDraftAndLiveSource()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { Value = new SKColor(11, 22, 33, 37) };
        var window = host.Show(picker, 740, 540);
        var hex = Field(picker, "Hex");
        var log = new List<string>();
        picker.PreviewChanged += (_, _) => log.Add("preview");
        picker.Committed += (_, _) => log.Add("commit");
        void Type(string text)
        {
            window.Input.Focus(hex);
            window.Input.PressKey(Keys.Control | Keys.A);
            window.Input.TextInput(text);
            Assert.Equal(text, hex.Text);
        }
        Type("#12");
        window.Input.PressKey(Keys.Enter);
        Assert.Equal("#250B1621", hex.Text);
        Type("aa00FF");
        window.Input.PressKey(Keys.Enter);
        Assert.Equal(new SKColor(170, 0, 255, 37), picker.Value);
        Assert.Equal("#25AA00FF", hex.Text);
        picker.AlphaEnabled = false;
        Type("00000000");
        window.Input.PressKey(Keys.Enter);
        Assert.Equal("#AA00FF", hex.Text);
        Type("#00");
        picker.Value = new SKColor(1, 2, 3, 0);
        window.Input.PressKey(Keys.Enter);
        Assert.Equal("#010203", hex.Text);
        Assert.Equal(new SKColor(1, 2, 3, 0), picker.Value);
        Assert.Equal(["preview", "commit"], log);
    }

    [Fact]
    public void TransparentClearResetPresetCancelAndLockedAlphaAreDistinct()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { AllowEmpty = true, DefaultColor = SKColors.Red };
        picker.AddPresets("Brand", ("Sea", SKColors.Blue));
        var window = host.Show(picker, 760, 700);
        var log = new List<(string, SKColor?)>();
        picker.PreviewChanged += (_, _) => log.Add(("preview", picker.PreviewValue));
        picker.Committed += (_, _) => log.Add(("commit", picker.Value));
        SKColor zero = new(0, 0, 0, 0);
        picker.Preview(zero);
        picker.Commit();
        picker.Commit();
        picker.AlphaEnabled = false;
        picker.Clear();
        picker.Reset();
        window.Input.Click(Children(picker).Single(c => c.AccessibleName == "Brand Sea"));
        picker.Cancel();
        picker.Clear();
        picker.Commit();
        Assert.Null(picker.Value);
        Assert.Equal([("preview", zero), ("commit", zero), ("preview", (SKColor?)null),
            ("preview", SKColors.Red.WithAlpha(0)), ("preview", SKColors.Blue.WithAlpha(0)),
            ("preview", zero), ("preview", null), ("commit", null)], log);
    }

    [Fact]
    public void RetainedHueBlackGrayAndByteRoundTrip()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { Value = new SKColor(128, 128, 128, 0) };
        var window = host.Show(picker, 760, 540);
        void Enter(string name, string text)
        {
            var field = Field(picker, name);
            window.Input.Focus(field);
            field.Text = text;
            window.Input.PressKey(Keys.Enter);
        }
        Enter("Hue", "240");
        Enter("Saturation", "100");
        Assert.Equal(new SKColor(0, 0, 128, 0), picker.Value);
        Enter("Brightness", "0");
        Enter("Alpha", "1");
        Enter("Brightness", "100");
        Assert.Equal(new SKColor(0, 0, 255, 1), picker.Value);
        foreach (byte r in new byte[] { 0, 1, 127, 128, 254, 255 })
        {
            var source = new SKColor(r, 255, 77, r);
            picker.Value = source;
            foreach (var field in Children(picker).OfType<TextBox>())
                Enter(field.AccessibleName!, field.Text);
            Assert.Equal(source, picker.Value);
        }
    }

    [Fact]
    public void ReentrantSourceDisposalAndCollapseRetireStaleEdits()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker();
        var window = host.Show(picker, 740, 520);
        var red = Field(picker, "Red");
        window.Input.Focus(red);
        red.Text = "17";
        picker.PreviewChanged += (_, _) =>
        {
            picker.Commit();
            picker.Preview(SKColors.Red);
            picker.Expanded = false;
            picker.Value = SKColors.Blue;
        };
        picker.PreviewChanged += (_, _) => Assert.Fail("Stale selection");
        picker.Committed += (_, _) => Assert.Fail("Stale commit");
        window.Input.PressKey(Keys.Enter);
        Assert.Equal(SKColors.Blue, picker.Value);
        host.ProcessPendingWork();
        Assert.False(picker.Expanded);
        Assert.False(red.Visible);
        Assert.True(Children(picker).Single(c => c.Text == "More").Focused);
        picker.Value = SKColors.Green;
        picker.Expanded = true;
        Assert.Equal("0", red.Text);
        var other = new ColorPicker();
        other.PreviewChanged += (_, _) => other.Dispose();
        other.PreviewChanged += (_, _) => Assert.Fail("Disposed callback");
        other.Reset();
        other.Preview(SKColors.Red);
        Assert.True(other.IsDisposed);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2.25, 1.5)]
    public void RingTouchAndGeometry(double scale, double text)
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { UseHueRing = true, Value = SKColors.Red,
            Font = new Font(Theme.UIFont.FamilyName, (float)(Theme.FontSize * text)) };
        var window = host.Show(picker, new TestViewport(920, 740, scale));
        Control ring = Children(picker).Single(c => c.AccessibleName == "Hue ring");
        Control body = ring.Parent!;
        var visible = body.Controls.Cast<Control>().Where(c => c.Visible).ToArray();
        foreach (var control in visible)
        {
            Assert.True(new Rectangle(Point.Empty, body.Size).Contains(control.Bounds), control.AccessibleName);
            Assert.DoesNotContain(visible, other => other != control && other.Bounds.IntersectsWith(control.Bounds));
        }
        using var pixels = window.CaptureRenderedSnapshot();
        Point origin = ring.PointToScreen(Point.Empty), root = picker.PointToScreen(Point.Empty);
        Point target = new((int)((origin.X - root.X) / scale + 24), (int)((origin.Y - root.Y) / scale + ring.Height / 2));
        window.Input.Touch(1, ControlSurfacePointerAction.Down, target);
        window.Input.Touch(1, ControlSurfacePointerAction.Up, target);
        Assert.Equal(0, picker.PreviewValue!.Value.Red);
        Assert.InRange(picker.PreviewValue.Value.Green, 250, 255);
        Assert.InRange(picker.PreviewValue.Value.Blue, 250, 255);
        Assert.Equal("Red", Field(picker, "Red").AccessibilityObject.Name);
        picker.Size = new(380, 420);
        Assert.True(Field(picker, "Red").Top >= ring.Bottom);
    }

    [Fact]
    public void GalleryPreviewAndCommitUseTheActualThemeAndCompactTrigger()
    {
        using var host = ModernFormsTestHost.Create();
        var gallery = new ControlGallery.Panels.ColorPickerPanel();
        var window = host.Show(gallery, 900, 800);
        var inline = gallery.Controls.OfType<ColorPicker>().Single(p => !p.Compact);
        var compact = gallery.Controls.OfType<ColorPicker>().Single(p => p.Compact);
        var original = Theme.AccentColor;
        window.Input.Click(Children(inline).Single(c => c.AccessibleName == "Accent Plum"));
        Assert.Equal(SKColors.Purple, inline.PreviewContent!.BackColor);
        Assert.Equal(original, Theme.AccentColor);
        window.Input.Click(Children(inline).Single(c => c.Text == "Apply"));
        Assert.Equal(SKColors.Purple, Theme.AccentColor);
        Assert.Equal(SKColors.Purple, compact.Value);
        var trigger = compact.Controls.OfType<Button>().Single();
        window.Input.Click(trigger);
        Assert.True(compact.IsOpen);
        compact.Preview(SKColors.Green);
        Application.ActivePopupWindow!.Hide();
        Assert.False(compact.IsOpen);
        Assert.Equal(SKColors.Purple, compact.PreviewValue);
        Assert.True(trigger.Focused);
        compact.OpenPopup();
        compact.Preview(SKColors.Green);
        compact.Commit();
        Assert.False(compact.IsOpen);
        Assert.Equal(SKColors.Green, Theme.AccentColor);
        Assert.Equal(SKColors.Green, inline.Value);
        compact.OpenPopup();
        compact.Dispose();
        Assert.Null(Application.ActivePopupWindow);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ModalColorDialogReusesPickerAndPreservesNonNullContract(bool accept)
    {
        using var host = ModernFormsTestHost.Create();
        using var owner = new Form();
        host.Show(owner);
        var api = new ColorDialog { Color = SKColors.Green };
        var result = api.ShowDialog(owner);
        var dialog = Application.OpenForms.OfType<ColorDialogForm>().Single();
        var picker = dialog.Controls.OfType<ColorPicker>().Single();
        Assert.False(picker.AllowEmpty);
        picker.Preview(new SKColor(1, 2, 3, 0));
        dialog.Controls.OfType<Button>().Single(b => b.Text == (accept ? "OK" : "Cancel")).PerformClick();
        host.ProcessPendingWork();
        Assert.True(result.IsCompletedSuccessfully);
        Assert.Equal(accept ? DialogResult.OK : DialogResult.Cancel, await result);
        Assert.Equal(accept ? new SKColor(1, 2, 3, 0) : SKColors.Green, api.Color);
        Assert.DoesNotContain(dialog, Application.OpenForms);
    }

    [Fact]
    public void SpectrumEditorsMatchIndependentTriangularWaveOracle()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { Value = SKColors.Red.WithAlpha(17) };
        host.Show(picker, 800, 620);
        var box = Children(picker).OfType<ColorBox>().Single();
        var strip = Children(picker).OfType<HueSlider>().Single();
        foreach (int hue in new[] { 0, 19, 60, 120, 179, 240, 300, 359 })
        foreach (float saturation in new[] { 0f, .37f, 1f })
        foreach (float brightness in new[] { 0f, .71f, 1f })
        {
            strip.Hue = hue;
            box.Saturation = saturation;
            box.Value = brightness;
            byte Channel(int shift)
            {
                double k = (shift + hue / 60d) % 6;
                double wave = Math.Clamp(Math.Min(k, 4 - k), 0, 1);
                return (byte)Math.Round(255d * brightness * (1 - saturation * wave));
            }
            Assert.Equal(new SKColor(Channel(5), Channel(3), Channel(1), 17), picker.PreviewValue);
        }
        var track = Children(picker).OfType<TrackBar>().Single(c => c.AccessibleName == "Red slider");
        track.Value = 1;
        Assert.Equal(1, picker.PreviewValue!.Value.Red);
        Assert.Equal("1", Field(picker, "Red").Text);
        picker.Cancel();
        Assert.Equal(SKColors.Red.WithAlpha(17), picker.PreviewValue);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 1.5)]
    [InlineData(2.25, 1)]
    [InlineData(2.25, 1.5)]
    public void ThemesRenderReadableHexAndDistinctTransparentTiles(double dpi, double textScale)
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { Value = new SKColor(255, 17, 101, 0), CheckerColor = SKColors.Magenta };
        var window = host.Show(picker, new TestViewport(880, 680, dpi));
        foreach (var theme in new[] { BuiltInThemes.Dark, BuiltInThemes.Light })
        {
            Assert.True(ThemeManager.Current.Apply(theme, new ThemeApplyOptions { TextScale = textScale }).Success);
            var hex = Field(picker, "Hex");
            var swatch = Children(picker).Single(c => c.AccessibleName == "Preview #00FF1165");
            using var pixels = window.CaptureRenderedSnapshot();
            Point origin = picker.PointToScreen(Point.Empty);
            Point Offset(Control c)
            {
                var p = c.PointToScreen(Point.Empty);
                return new Point(p.X - origin.X, p.Y - origin.Y);
            }
            var tile = Offset(swatch);
            Assert.Equal(SKColors.Magenta, pixels.GetPixel(tile.X + swatch.LogicalToDeviceUnits(3), tile.Y + swatch.LogicalToDeviceUnits(3)));
            Assert.NotEqual(SKColors.Magenta, pixels.GetPixel(tile.X + swatch.LogicalToDeviceUnits(10), tile.Y + swatch.LogicalToDeviceUnits(3)));
            Rectangle area = hex.PaddedClientRectangle;
            area.Offset(Offset(hex));
            Assert.True(new Rectangle(0, 0, pixels.PixelWidth, pixels.PixelHeight).Contains(area));
            double min = 1, max = 0;
            static double Linear(byte value) => value <= 10 ? value / 3294.6 : Math.Pow((value / 255d + .055) / 1.055, 2.4);
            for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                var c = pixels.GetPixel(x, y);
                double luminance = .2126 * Linear(c.Red) + .7152 * Linear(c.Green) + .0722 * Linear(c.Blue);
                min = Math.Min(min, luminance);
                max = Math.Max(max, luminance);
            }
            Assert.True((max + .05) / (min + .05) >= 4.5, $"Hex contrast {min} to {max}");
            Assert.Equal("#00FF1165", hex.Text);
            Assert.True(hex.document.GetTextBlock().MeasuredWidth <= area.Width);
            Assert.True(hex.document.GetTextBlock().MeasuredHeight <= area.Height);
        }
    }

    [Fact]
    public void IndependentSectionsLockedAlphaAndContentLifetime()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new ColorPicker { ShowAlphaSlider = false, ShowChannelSliders = false, ShowHexPrefix = false };
        host.Show(picker, 760, 600);
        Assert.DoesNotContain(Children(picker).OfType<TrackBar>(), t => t.Visible);
        Assert.True(Field(picker, "Alpha").Visible);
        picker.ShowAlphaInput = false;
        picker.ShowAlphaSlider = true;
        Assert.Equal("Alpha slider", Children(picker).OfType<TrackBar>().Single(t => t.Visible).AccessibleName);
        picker.ShowRgb = false;
        picker.ShowChannelSliders = true;
        Assert.False(Field(picker, "Red").Visible);
        Assert.True(Field(picker, "Hue").Visible);
        Assert.Equal(4, Children(picker).OfType<TrackBar>().Count(t => t.Visible));
        picker.AlphaEnabled = false;
        Assert.Equal("FFFFFF", Field(picker, "Hex").Text);
        picker.Value = new SKColor(12, 34, 56, 0);
        picker.Preview(SKColors.White);
        Assert.Equal(new SKColor(255, 255, 255, 0), picker.PreviewValue);
        using var detached = new Button();
        var owned = new Label();
        picker.PreviewContent = detached;
        Assert.Throws<ArgumentException>(() => picker.ActionContent = detached);
        picker.PreviewContent = owned;
        Assert.Null(detached.Parent);
        picker.Dispose();
        Assert.True(owned.IsDisposed);
        Assert.False(detached.IsDisposed);
    }
}
