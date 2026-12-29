using System.Globalization;
using System.Text;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class PseudoLocalizationTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("A", "[Á~]")]
    [InlineData("Open", "[Öpën~~]")]
    [InlineData("e\u0301😀👩🏽‍💻", "[e\u0301😀👩🏽‍💻~]")]
    [InlineData("A\r\n\tE\n\rÙ", "[Á~\r\n\tË~\n\rÙ~]")]
    [InlineData("{{a}}", "[{{á}}~]")]
    [InlineData("{0}", "[{0}]")]
    [InlineData("\u0600{0:yyyy}", "[\u0600{0:yyyy}~]")]
    [InlineData("&&&Open", "[&&&Opën~~]")]
    [InlineData("Exit&", "Exit&")]
    [InlineData("Exit&\nA", "Exit&\nA")]
    public void ExpandsLiteralElementsOnly(string input, string expected) =>
        Assert.Equal(expected, PseudoLocalization.Expand(input));

    [Fact]
    public void KeepsMnemonicAndEscapedAmpersand()
    {
        string text = PseudoLocalization.Expand("&Open && Exit");
        Assert.Equal("[&Opën && Ëxït~~~~]", text);
        Assert.True(Control.IsMnemonic('o', text));
        Assert.False(Control.IsMnemonic('E', text));
        Assert.False(Control.IsMnemonic('&', text));
    }

    [Fact]
    public void BoundsPaddingAcrossTheWholeEntry()
    {
        Assert.Throws<ArgumentNullException>(() => PseudoLocalization.Expand(null!));
        string input = new('a', 100_000);
        Assert.Equal("[" + new string('á', input.Length) + new string('~', 64) + "\nÁ]",
            PseudoLocalization.Expand(input + "\nA"));
        Assert.Equal("[\ud800~]", PseudoLocalization.Expand("\ud800"));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("pl-PL")]
    public void FormatsOriginalArgumentsAndEscapesInEitherCulture(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            const string items = "{{{0,12:000.00}}} {1,-16:yyyy-MM-dd} {2} {0:C2} {0:0.0' kg'} {{x}}";
            const string original = "File 😀 " + items;
            string expanded = PseudoLocalization.Expand(original);
            Assert.Equal("[Fïlë 😀 " + items + "~~~~~~]", expanded);
            object[] args = [12.5m, new DateTime(2026, 2, 3), @"C:\A&B\用户{0}.txt"];
            string expected = "[Fïlë 😀 " + string.Format(items, args) + "~~~~~~]";
            Assert.Equal(expected, string.Format(expanded, args));
            Assert.Equal(expected, string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(expanded), args));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("A {0")]
    [InlineData("A }")]
    [InlineData("A {0:{1}}")]
    [InlineData("A {0:0'{{'0'}}'}")]
    [InlineData(@"A {0:0\{0\}}")]
    [InlineData("A {name}")]
    public void LeavesMalformedTemplatesForTheCaller(string template)
    {
        Assert.Same(template, PseudoLocalization.Expand(template));
        Assert.Throws<FormatException>(() => CompositeFormat.Parse(template));
        Assert.Throws<FormatException>(() => string.Format(template, 1, 2));
    }

    [Theory]
    [InlineData(1d, false)]
    [InlineData(1d, true)]
    [InlineData(1.5d, false)]
    [InlineData(1.5d, true)]
    [InlineData(2d, false)]
    [InlineData(2d, true)]
    public void MeasuredWidthRestoresClippedClosingMarker(double scale, bool dark)
    {
        var catalog = new Dictionary<string, string> { ["save"] = "Save changes" };
        string Lookup(string key, bool expand = false) =>
            catalog.TryGetValue(key, out var value) ? expand ? PseudoLocalization.Expand(value) : value : key;

        Assert.Same(catalog["save"], Lookup("save"));
        Assert.Equal("missing", Lookup("missing", true));
        using var host = ModernFormsTestHost.Create();
        var immediate = new ThemeApplyOptions { Transition = new ThemeTransitionOptions { Enabled = false } };
        Assert.True(ThemeManager.Current.Apply(dark ? BuiltInThemes.Dark : BuiltInThemes.Light, immediate).Success);
        var paper = dark ? SKColors.Black : SKColors.White;
        var form = new Form { UseSystemDecorations = true };
        var panel = form.Controls.Add(new Panel { Bounds = new(0, 0, 320, 120), BackColor = paper });
        var label = panel.Controls.Add(new Label
        {
            Bounds = new(0, 0, 300, 48), Font = new Font("Arial", 16),
            ForeColor = dark ? SKColors.White : SKColors.Black, BackColor = paper,
            Multiline = false, AutoEllipsis = false, Text = Lookup("save")
        });
        using var window = host.Show(form, new TestViewport(320, 120, scale));
        Assert.Equal(scale, label.Scaling);
        // Compare every non-background pixel (including antialiasing) on this host.
        var normal = Ink(300);
        Assert.NotEmpty(normal);
        int narrow = MeasuredWidth();
        Assert.Equal(normal, Ink(narrow));

        label.Text = Lookup("save", true);
        var clipped = Ink(narrow);
        Assert.NotEmpty(clipped);
        var full = Ink(300);
        Assert.True(clipped.IsProperSubsetOf(full));
        Assert.Contains(full, pixel => pixel.X >= narrow * scale);
        Assert.DoesNotContain(clipped, pixel => pixel.X >= narrow * scale);

        // Isolate the closing bracket by painting the same prefix without it.
        string expanded = label.Text;
        Assert.EndsWith("]", expanded);
        label.Text = expanded[..^1];
        var prefix = Ink(300);
        var marker = full.Except(prefix).ToArray();
        Assert.NotEmpty(marker);
        Assert.All(marker, pixel => Assert.True(pixel.X >= narrow * scale));
        label.Text = expanded;
        int repaired = MeasuredWidth();
        Assert.InRange(repaired, narrow + 1, 299);
        Assert.Equal(full, Ink(repaired));

        int MeasuredWidth() => (int)Math.Ceiling(TextMeasurer.MeasureText(label.Text, label).Width / scale) + 4;

        HashSet<(int X, int Y, SKColor Color)> Ink(int width)
        {
            label.Width = width;
            using var frame = window.CaptureRenderedSnapshot();
            var ink = new HashSet<(int, int, SKColor)>();
            for (int y = 0; y < frame.PixelHeight; y++)
                for (int x = 0; x < frame.PixelWidth; x++)
                {
                    var pixel = frame.GetPixel(x, y);
                    if (pixel != paper)
                        ink.Add((x, y, pixel));
                }
            return ink;
        }
    }
}
