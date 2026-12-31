using System.Drawing;
using System.Runtime.CompilerServices;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Xunit;
using PersistentSurface = ModernFormsNext.Testing.Tests.HighDpiRegressionTests.PersistentSurface;

namespace ModernFormsNext.Testing.Tests;

public sealed class AdornerLayerTests
{
    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void OverlappingDecorationsShareTransformedPixelsHitsAndOneAccessibleAction(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var field = root.Controls.Add(new TextBox { Bounds = new(20, 20, 160, 48), TranslationX = 12, Text = "private" });
        var tool = new Button { Size = new(40, 32), Text = "?", AccessibleName = "Help", AccessibleDescription = "Show help" };
        int invoked = 0;
        tool.Click += (_, _) => invoked++;
        var passive = new Swatch { Size = new(40, 32) };
        var top = field.Adorners.Attach("warning", passive, zIndex: 9);
        var action = field.Adorners.Attach("help", tool, interactive: true);
        var window = host.Show(root, new TestViewport(320, 180, scale));
        host.Services.Settings.SetPreferences(new PlatformColorValues {
            ContrastPreference = ColorContrastPreference.High, BackgroundColor = Color.Black, ForegroundColor = Color.White
        });
        // Logical origin (20 + 12, 20), trailing edge 192, vertical center 44.
        using (var image = window.CaptureRenderedSnapshot())
        {
            Assert.Equal(SKColors.Lime, image.GetPixel((int)(172 * scale), (int)(44 * scale)));
            Assert.NotEqual(SKColors.Lime, image.GetPixel((int)(146 * scale), (int)(44 * scale)));
        }
        Assert.False(passive.CanSelect);
        Assert.Empty(field.Controls);
        Assert.Equal(1, field.AccessibilityObject.GetChildCount());
        var peer = field.AccessibilityObject.GetChild(0)!;
        Assert.Same(tool.AccessibilityObject, peer);
        Assert.Equal("Show help", peer.Description);
        Assert.True(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(1, invoked);
        window.Input.Click(new Point(172, 44));
        Assert.Equal(2, invoked);
        field.RightToLeft = RightToLeft.Yes;
        Assert.Equal(new Point(0, 8), tool.Location);
        using (var image = window.CaptureRenderedSnapshot())
            Assert.Equal(SKColors.Lime, image.GetPixel((int)(52 * scale), (int)(44 * scale)));
        window.Input.Click(new Point(172, 44));
        Assert.True(field.Focused);
        window.Input.Tab();
        Assert.True(tool.Focused);
        window.Input.PressKey(Keys.Space);
        Assert.Equal(3, invoked);
        tool.Visible = false;
        window.Input.Click(new Point(52, 44));
        Assert.True(field.Focused);
        Assert.Equal(0, field.AccessibilityObject.GetChildCount());
        Assert.Equal(3, invoked);
        tool.Visible = true;
        window.Input.PointerDown(new Point(52, 44));
        Assert.True(tool.Capture);
        action.Dispose();
        Assert.False(root.Capture);
        Assert.True(field.Focused);
        Assert.Null(tool.Parent);
        Assert.True(top.IsAttached);
        tool.Dispose();
    }

    [Fact]
    public void ScrollTabAndWindowTransferKeepAlignmentAndRetireInput()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var tabs = root.Controls.Add(new TabControl { Dock = DockStyle.Fill });
        var first = tabs.AddTab("First");
        var second = tabs.AddTab("Second", false);
        var scroll = first.Controls.Add(new ScrollableControl { AutoScroll = true, Bounds = new(0, 0, 300, 120) });
        var field = scroll.Controls.Add(new TextBox { Bounds = new(20, 140, 200, 40) });
        var tool = new Button { Size = new(32, 32), Text = "?" };
        var action = field.Adorners.Attach("tool", tool, offset: new(-4, 0), interactive: true);
        var marker = field.Adorners.Attach("warning", new Label { Text = "!", Size = new(20, 20) }, ContentAlignment.TopLeft);
        var window = host.Show(root, new TestViewport(480, 300));
        scroll.VerticalScrollProperties.Value = 60;
        Assert.InRange(field.Top, 0, 100);
        window.Input.Click(tool);
        Assert.True(tool.Focused);
        tabs.SelectedTabPage = second;
        Assert.False(tool.Focused);
        Assert.False(tool.Visible);
        Assert.Equal(0, field.AccessibilityObject.GetChildCount());
        second.Controls.Add(field);
        field.Bounds = new(10, 20, 240, 48);
        Assert.Equal(new Point(204, 8), tool.Location);
        window.Input.Click(tool);
        Assert.True(tool.Focused);
        var other = new Panel();
        var otherWindow = host.Show(other, new TestViewport(400, 200, 2));
        other.Controls.Add(field);
        Assert.False(tool.Focused);
        Assert.Equal(192, tool.DeviceDpi);
        otherWindow.Input.Click(tool);
        Assert.True(tool.Focused);
        action.Dispose();
        Assert.True(field.Focused);
        Assert.False(tool.IsDisposed);
        field.Dispose();
        Assert.False(marker.IsAttached);
        Assert.False(field.Capture);
        tool.Dispose();
    }

    [Fact]
    public void NamesOwnershipResetAndRollbackSurviveReentrantCallbacks()
    {
        using var host = ModernFormsTestHost.Create();
        using var field = new TextBox { Size = new(240, 40) };
        using var other = new Panel();
        using var content = new Button { Size = new(32, 32) };
        using var replacement = new Label { Size = new(32, 20) };
        var initial = field.LogicalPaddedClientRectangle;
        var handle = field.Adorners.Attach("a", content, reserve: new(0, 0, 36, 0));
        Assert.Equal(initial.Width - 36, field.LogicalPaddedClientRectangle.Width);
        Assert.Equal(new Size(240, 40), field.Size);
        Assert.Throws<ArgumentException>(() => field.Adorners.Attach("a", replacement));
        Assert.Throws<ArgumentException>(() => field.Adorners.Attach(" ", replacement));
        Assert.Throws<InvalidOperationException>(() => other.Adorners.Attach("a", content));
        Assert.False(other.Adorners.Remove(handle));
        Assert.Null(replacement.Parent);
        content.ParentChanged += (_, _) =>
        {
            if (content.Parent != null) return;
            field.Adorners.Attach("a", replacement);
            throw new InvalidOperationException("retired");
        };
        Assert.Throws<InvalidOperationException>(handle.Dispose);
        handle.Dispose();
        Assert.False(handle.IsAttached);
        Assert.Same(field, replacement.Parent);
        Assert.Equal(initial, field.LogicalPaddedClientRectangle);
        Assert.True(field.Adorners.Remove("a"));
        Assert.False(field.Adorners.Remove("a"));
        replacement.ParentChanged += (_, _) => { if (replacement.Parent != null) throw new InvalidOperationException("attach"); };
        Assert.Throws<InvalidOperationException>(() => field.Adorners.Attach("b", replacement));
        Assert.Null(replacement.Parent);
        Assert.Equal(0, field.Adorners.Count);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void RetainedDamageMatchesFreshFramesAcrossClippingExpansionAndRemoval(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var field = root.Controls.Add(new TextBox { Bounds = new(20, 20, 180, 48), Text = "Entry" });
        using var label = new Label { Size = new(44, 32), Text = "Hint", BackColor = SKColors.White, ForeColor = SKColors.Black };
        var handle = field.Adorners.Attach("info", label, offset: new(8, 0));
        var window = host.Show(root, new TestViewport(300, 180, scale));
        using var surface = new PersistentSurface(window);
        surface.PaintFull();
        Check(() => label.Width = 120);
        Check(() => field.Width = 160);
        Check(() => field.TranslationX = 16);
        Check(() => label.Visible = false);
        Check(() => label.Visible = true);
        Check(handle.Dispose);

        void Check(Action change)
        {
            window.Backend.ConsumePendingInvalidations();
            change();
            Assert.True(window.Backend.PendingInvalidationRegion.HasValue);
            surface.Paint(window.Backend.PendingInvalidationRegion.Value);
            byte[] partial = surface.Bitmap.Bytes;
            root.Invalidate();
            field.Invalidate();
            label.Invalidate();
            surface.PaintFull();
            Assert.Equal(surface.Bitmap.Bytes, partial);
        }
    }

    [Fact]
    public void RecycledTemplateAndRetainedHandlesReleaseAllReferences()
    {
        using var host = ModernFormsTestHost.Create();
        var (handle, layer, field, content) = Recycle();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(field.IsAlive);
        Assert.False(content.IsAlive);
        Assert.False(handle.IsAttached);
        Assert.Equal(0, layer.Count);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (AdornerHandle, AdornerLayer, WeakReference, WeakReference) Recycle()
    {
        using var row = new Panel();
        var field = row.Controls.Add(new TextBox());
        var tool = new Button { Size = new(32, 32) };
        var handle = field.Adorners.Attach("tool", tool, interactive: true);
        row.ClearItemContainerBindings();
        Assert.True(tool.IsDisposed);
        Assert.Null(tool.Parent);
        return (handle, field.Adorners, new(field), new(tool));
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void GeometryClipAndOwnerEdgeRejectInvisibleHitsAndPixels(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var field = root.Controls.Add(new TextBox {
            Bounds = new(20, 20, 160, 48),
            ClipGeometry = new Drawing.RectangleGeometry(new RectangleF(0, 0, 144, 48))
        });
        var tool = new Swatch { Size = new(48, 32) };
        int hits = 0;
        tool.Click += (_, _) => hits++;
        field.Adorners.Attach("overflow", tool, offset: new(16, 0), interactive: true);
        var window = host.Show(root, new TestViewport(280, 160, scale));
        // The visual spans x=148..196. The clip ends at 164 and the owner at 180.
        using (var image = window.CaptureRenderedSnapshot())
        {
            Assert.Equal(SKColors.Lime, image.GetPixel((int)(156 * scale), (int)(44 * scale)));
            Assert.NotEqual(SKColors.Lime, image.GetPixel((int)(172 * scale), (int)(44 * scale)));
        }
        window.Input.Click(new Point(156, 44));
        window.Input.Click(new Point(172, 44));
        Assert.Equal(1, hits);
        field.ClipGeometry = null;
        window.Input.Click(new Point(172, 44));
        window.Input.Click(new Point(188, 44));
        Assert.Equal(2, hits);
        tool.Opacity = 0;
        window.Input.Click(new Point(156, 44));
        Assert.Equal(2, hits);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void HighContrastPassiveCaptionMatchesOrdinaryLabelOverSensitiveField(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var field = root.Controls.Add(new TextBox {
            Bounds = new(20, 20, 200, 48), PasswordCharacter = '*', Text = "hidden",
            RightToLeft = RightToLeft.Yes
        });
        var window = host.Show(root, new TestViewport(320, 180, scale));
        host.Services.Settings.SetPreferences(new PlatformColorValues {
            ContrastPreference = ColorContrastPreference.High, BackgroundColor = Color.Black, ForegroundColor = Color.White
        });
        Label Caption() => new() {
            Text = "Required", Size = new(112, 32), ForeColor = SKColors.White, BackColor = SKColors.Black,
            TextAlign = ContentAlignment.MiddleCenter, RightToLeft = RightToLeft.Yes
        };
        var label = Caption();
        field.Adorners.Attach("required", label, offset: new(-8, 0));
        var reference = root.Controls.Add(Caption());
        reference.Location = new(28, 100);
        using var image = window.CaptureRenderedSnapshot();
        int ink = 0;
        for (int y = 0; y < 32 * scale; y++)
        for (int x = 0; x < 112 * scale; x++)
        {
            var expected = image.GetPixel((int)(28 * scale) + x, (int)(100 * scale) + y);
            if (expected.Red > 180) ink++;
            Assert.Equal(expected, image.GetPixel((int)(28 * scale) + x, (int)(28 * scale) + y));
        }
        Assert.True(ink > 10);
        Assert.True(field.AccessibilityObject.IsSensitive);
        Assert.DoesNotContain("hidden", field.AccessibilityObject.Value ?? "");
        Assert.Equal(0, field.AccessibilityObject.GetChildCount());
    }

    [Fact]
    public void ReentrantRemovalDuringAttachAndDirectDisposalRetireOnlyTheirOwnRegistration()
    {
        using var host = ModernFormsTestHost.Create();
        var field = new TextBox();
        var window = host.Show(field, new TestViewport(280, 100));
        using var content = new Button { Size = new(40, 40) };
        content.ParentChanged += (_, _) => { if (content.Parent == field) field.Adorners.Remove("first"); };
        var removed = field.Adorners.Attach("first", content);
        Assert.False(removed.IsAttached);
        Assert.Null(content.Parent);
        var tool = new Button { Size = new(40, 40), Text = "?" };
        var registration = field.Adorners.Attach("action", tool, interactive: true);
        window.Input.Click(tool);
        Assert.True(tool.Focused);
        tool.Dispose();
        Assert.False(registration.IsAttached);
        Assert.Null(tool.Parent);
        Assert.False(tool.Capture);
        Assert.DoesNotContain(tool, field.Controls.GetAllControls());
    }

    [Fact]
    public void PassiveSubtreeRejectsKeyboardAndAccessibleActivation()
    {
        using var host = ModernFormsTestHost.Create();
        var field = new TextBox();
        var graphic = new Panel { Size = new(48, 40) };
        var button = graphic.Controls.Add(new Button { Dock = DockStyle.Fill, Text = "!" });
        field.Adorners.Attach("graphic", graphic);
        var window = host.Show(field, new TestViewport(280, 100));
        window.Input.Click(new Point(260, 50));
        Assert.True(field.Focused);
        button.Capture = true;
        Assert.False(field.Capture);
        button.Select();
        Assert.False(button.Focused);
        Assert.Equal(AccessibilityView.Hidden, button.AccessibilityObject.View);
        Assert.False(button.AccessibilityObject.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(0, field.AccessibilityObject.GetChildCount());
    }

    [Fact]
    public void VirtualizedRowDoesNotCarryDecorationsToTheNextItem()
    {
        using var host = ModernFormsTestHost.Create();
        var view = new CollectionView { ItemSize = new(200, 40) };
        host.Show(view, new TestViewport(320, 160));
        view.ItemsSource = Enumerable.Range(0, 1000).Select(i => $"Item {i}").ToArray();
        var viewTool = new Button { Size = new(32, 32), Text = "Sort" };
        view.Adorners.Attach("sort", viewTool, interactive: true);
        Assert.Equal(1001, view.AccessibilityObject.GetChildCount());
        Assert.Same(viewTool.AccessibilityObject, view.AccessibilityObject.GetChild(1000));
        var row = view.GetItemContainer(0)!;
        var tool = new Button { Text = "?", Size = new(32, 32) };
        var handle = row.Adorners.Attach("help", tool, interactive: true);
        view.ScrollToItem(800);
        Assert.False(handle.IsAttached);
        Assert.True(tool.IsDisposed);
        Assert.Null(tool.Parent);
        view.ScrollToItem(0);
        Assert.True(view.GetVirtualizationSnapshot().ReusedContainerCount > 0);
        Assert.Equal(0, view.GetItemContainer(0)!.Adorners.Count);
    }

    [Fact]
    public void ThrowingRemovalObserverCannotKeepDetachedActionAliveOnSurface()
    {
        using var host = ModernFormsTestHost.Create();
        using var field = new TextBox();
        // The surface subscribes after application code. Its cleanup must still run.
        field.ControlRemoved += (_, _) => throw new InvalidOperationException("observer");
        using var surface = new SkiaControlSurface(field);
        surface.Resize(250, 60);
        var weak = RemoveWithFailure(field);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(weak.IsAlive);
        GC.KeepAlive(surface);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference RemoveWithFailure(Control field)
    {
        var button = new Button { Size = new(36, 36) };
        var registration = field.Adorners.Attach("action", button, interactive: true);
        Assert.Equal("observer", Assert.Throws<InvalidOperationException>(registration.Dispose).Message);
        Assert.Null(button.Parent);
        Assert.False(registration.IsAttached);
        Assert.Equal(0, field.Adorners.Count);
        return new WeakReference(button);
    }

    private sealed class Swatch : Control
    {
        protected override void OnPaint(PaintEventArgs e) => e.Canvas.Clear(SKColors.Lime);
    }
}
