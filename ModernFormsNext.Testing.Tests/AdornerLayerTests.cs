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

    [Theory]
    [InlineData("opacity")]
    [InlineData("owner edge")]
    [InlineData("ancestor clip")]
    [InlineData("scroll")]
    [InlineData("hidden")]
    public void UnavailableActionRetiresCaptureTabAndCachedPeerUntilVisible(string change)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var scroll = root.Controls.Add(new ScrollableControl { Bounds = new(0, 0, 320, 120), AutoScroll = true });
        var field = scroll.Controls.Add(new TextBox {
            Bounds = new(20, 20, 200, 48), PasswordCharacter = '*', Text = "synthetic"
        });
        scroll.Controls.Add(new Label { Bounds = new(0, 400, 20, 20) });
        var tool = new Button { Text = "?", AccessibleName = "Show help", Size = new(40, 32) };
        int calls = 0;
        tool.Click += (_, _) => calls++;
        field.Adorners.Attach("help", tool, interactive: true);
        var window = host.Show(root, new TestViewport(400, 240));
        var peer = field.AccessibilityObject.GetChild(0)!;
        Assert.Equal("Show help", peer.Name);
        Assert.True(field.AccessibilityObject.IsSensitive);
        Assert.DoesNotContain("synthetic", field.AccessibilityObject.Value ?? "");
        window.Input.PointerDown(new Point(196, 44));
        Assert.True(tool.Focused && root.Capture);
        void Unavailable(bool hide)
        {
            switch (change)
            {
                case "opacity": tool.Opacity = hide ? 0 : 1; break;
                case "owner edge": tool.TranslationX = hide ? 40 : 20; break;
                case "ancestor clip":
                    scroll.ClipGeometry = new Drawing.RectangleGeometry(new RectangleF(0, 0, hide ? 172 : 192, 120));
                    break;
                case "scroll": scroll.VerticalScrollProperties.Value = hide ? 80 : 0; break;
                case "hidden": scroll.Visible = !hide; break;
            }
        }
        Unavailable(true);
        Assert.False(tool.Focused);
        Assert.False(root.Capture);
        Assert.False(tool.CanSelect);
        Assert.Equal(AccessibilityView.Hidden, peer.View);
        Assert.Equal(0, field.AccessibilityObject.GetChildCount());
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        tool.Select();
        window.Input.Tab();
        Assert.False(tool.Focused);
        Assert.Equal(0, calls);
        Unavailable(false);
        Assert.Same(peer, field.AccessibilityObject.GetChild(0));
        Assert.Equal(1, field.AccessibilityObject.GetChildCount());
        field.Select();
        window.Input.Tab();
        Assert.True(tool.Focused);
        Assert.True(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(1, calls);
        window.Input.Click(new Point(change == "owner edge" ? 210 : 186, 44));
        Assert.Equal(2, calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappedSelectionAndCaretFollowMaximumInsetsAndResetAtFractionalDpi(bool rtl)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var field = root.Controls.Add(new TextBox {
            Bounds = new(16, 16, 240, 84), MultiLine = true, TextAlign = ContentAlignment.TopLeft,
            RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No,
            Text = string.Concat(Enumerable.Repeat("wide word ", 20)).TrimEnd()
        });
        var window = host.Show(root, new TestViewport(360, 180, 1.25));
        field.Select();
        var input = window.Input.TextInputClient!;
        field.document.SelectionColor = SKColors.Magenta;
        int end = field.Text.Length;
        Assert.True(input.SetSelection(end - 4, end));
        var initial = field.PaddedClientRectangle;
        int lines = field.document.GetTextBlock().Lines.Count;
        using var first = new Label { Size = new(16, 16) };
        using var second = new Label { Size = new(16, 16) };
        var a = field.Adorners.Attach("a", first, reserve: new(16, 0, 24, 0));
        var b = field.Adorners.Attach("b", second, reserve: new(8, 0, 72, 0));
        Assert.Equal(initial.Width - 110, field.PaddedClientRectangle.Width);
        Assert.True(field.document.GetTextBlock().Lines.Count > lines);
        Check();
        b.Dispose();
        Assert.Equal(initial.Width - 50, field.PaddedClientRectangle.Width);
        Check();
        a.Dispose();
        Assert.Equal(initial, field.PaddedClientRectangle);
        Assert.Equal(lines, field.document.GetTextBlock().Lines.Count);
        Check();

        void Check()
        {
            using var image = window.CaptureRenderedSnapshot();
            var state = input.GetState()!;
            Assert.Equal(end - 4, state.SelectionStart);
            Assert.Equal(end, state.SelectionEnd);
            var caret = state.CaretRectangle;
            var box = field.PaddedClientRectangle;
            Assert.InRange((caret.X - 16) * 1.25, box.Left - 1, box.Right + 1);
            Assert.InRange((caret.Y - 16) * 1.25, box.Top - 1, box.Bottom - 1);
            Assert.InRange((caret.Bottom - 16) * 1.25, box.Top + 1, box.Bottom + 1);
            // The field starts at (20, 20) device pixels. Search the entire field,
            // including both reserved bands, independently of the document layout.
            int selected = 0;
            for (int y = 0; y < 105; y++)
            for (int x = 0; x < 300; x++)
            {
                if (image.GetPixel(20 + x, 20 + y) != SKColors.Magenta) continue;
                Assert.True(box.Contains(x, y));
                selected++;
            }
            Assert.True(selected > 0);
            Assert.Equal(box.Width, field.document.Width);
            Assert.Equal(new Size(240, 84), field.Size);
        }
    }

    [Fact]
    public void ThrowingInvalidationDuringRemovalCannotLeaveOldWrapWidth()
    {
        using var host = ModernFormsTestHost.Create();
        var field = new TextBox { MultiLine = true, Text = "A short sentence that wraps." };
        var window = host.Show(field, new TestViewport(200, 100, 1.25));
        using var label = new Label { Size = new(32, 20) };
        int width = field.PaddedClientRectangle.Width;
        var handle = field.Adorners.Attach("help", label, reserve: new(0, 0, 64, 0));
        Assert.Equal(width - 80, field.document.Width);
        bool throwing = true;
        field.Invalidated += (_, _) =>
        {
            if (throwing && field.PaddedClientRectangle.Width == width)
            {
                throwing = false;
                throw new InvalidOperationException("invalidate");
            }
        };
        Assert.Throws<InvalidOperationException>(handle.Dispose);
        Assert.Equal(width, field.document.Width);
        Assert.False(handle.IsAttached);
        window.LayoutUntilStable();
        Assert.Equal(width, field.PaddedClientRectangle.Width);
    }

    [Fact]
    public void NewReservationWinsWhenInvalidationReusesTheName()
    {
        using var host = ModernFormsTestHost.Create();
        var field = new TextBox { MultiLine = true, Text = "Some wrapping words to test." };
        var window = host.Show(field, new TestViewport(240, 96, 1.25));
        int initial = field.PaddedClientRectangle.Width;
        using var first = new Label { Size = new(20, 20) };
        var original = field.Adorners.Attach("hint", first, reserve: new(0, 0, 64, 0));
        AdornerHandle? replacement = null;
        bool replace = true;
        field.Invalidated += (_, _) =>
        {
            if (!replace || field.PaddedClientRectangle.Width != initial) return;
            replace = false;
            replacement = field.Adorners.Attach("hint", new Label { Size = new(16, 16) }, reserve: new(0, 0, 32, 0));
        };
        original.Dispose();
        window.LayoutUntilStable();
        Assert.False(field.Adorners.Remove(original));
        Assert.True(replacement!.IsAttached);
        Assert.Equal(initial - 40, field.document.Width);
        Assert.Equal(field.PaddedClientRectangle.Width, field.document.Width);
        replacement.Dispose();
        Assert.Equal(initial, field.document.Width);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MovingDuringPaintCannotPresentOldPixelsOrRetainTheOldHost(bool moveOwner)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel { BackColor = SKColors.White };
        var other = new Panel { BackColor = SKColors.White };
        var field = root.Controls.Add(new TextBox { Bounds = new(20, 20, 200, 48) });
        var second = other.Controls.Add(new TextBox { Bounds = new(20, 20, 200, 48) });
        var visual = new Swatch { Size = new(40, 32) };
        var first = field.Adorners.Attach("warning", visual, interactive: true);
        var oldWindow = host.Show(root, new TestViewport(300, 160));
        var newWindow = host.Show(other, new TestViewport(300, 160, 2));
        using (oldWindow.CaptureRenderedSnapshot()) { }
        using (newWindow.CaptureRenderedSnapshot()) { }
        AdornerHandle? next = null;
        visual.Painting = () =>
        {
            visual.Painting = null;
            if (moveOwner) other.Controls.Add(field);
            else
            {
                first.Dispose();
                next = second.Adorners.Attach("warning", visual, interactive: true);
            }
        };
        visual.Invalidate();
        using var old = oldWindow.CaptureRenderedSnapshot();
        Assert.NotEqual(SKColors.Lime, old.GetPixel(200, 44));
        using var current = newWindow.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Lime, current.GetPixel(400, 88));
        Assert.Equal(moveOwner, first.IsAttached);
        Assert.True((next ?? first).IsAttached);
        root.Opacity = 0;
        Assert.True(visual.CanSelect);
        other.Opacity = 0;
        Assert.False(visual.CanSelect);
        other.Opacity = 1;
        Assert.True(visual.CanSelect);
        Assert.Equal(192, visual.DeviceDpi);
    }

    [Fact]
    public void LosingPresentationMayReplaceTheActionAndMoveItsOwner()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var other = new Panel();
        var field = root.Controls.Add(new TextBox { Bounds = new(24, 24, 220, 48) });
        var old = new Button { Size = new(36, 36) };
        var current = new Button { Size = new(48, 48) };
        var first = field.Adorners.Attach("action", old, interactive: true);
        var window = host.Show(root, new TestViewport(360, 240));
        var second = host.Show(other, new TestViewport(360, 240));
        AdornerHandle? next = null;
        old.LostFocus += (_, _) =>
        {
            first.Dispose();
            other.Controls.Add(field);
            next = field.Adorners.Attach("action", current, interactive: true);
        };
        window.Input.PointerDown(new Point(228, 48));
        Assert.True(old.Focused && old.Capture);
        old.Opacity = 0;
        Assert.True(next!.IsAttached);
        Assert.False(first.IsAttached);
        Assert.False(root.Capture || old.Capture || old.Focused);
        Assert.Null(old.Parent);
        Assert.Same(current.AccessibilityObject, field.AccessibilityObject.GetChild(0));
        second.Input.Click(current);
        Assert.True(current.Focused);
        old.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThrowingFocusObserverCannotLeaveAnotherClippedActionAvailable(bool nativeFirst)
    {
        using var host = ModernFormsTestHost.Create();
        using var form = new Form { UseSystemDecorations = true };
        var panel = form.Controls.Add(new Panel { Bounds = new(0, 0, 400, 160) });
        var field = panel.Controls.Add(new TextBox { Bounds = new(0, 0, 320, 60) });
        var window = host.Show(form);
        var factory = new NativeViewHostTests.Factory();
        void MountNative() => panel.Controls.Add(new NativeViewHost {
            Bounds = new(10, 80, 100, 48), PeerFactory = factory
        });
        if (nativeFirst) MountNative();
        var first = new Button { Size = new(36, 36) };
        var second = new Button { Size = new(36, 36) };
        field.Adorners.Attach("one", first, interactive: true);
        field.Adorners.Attach("two", second, ContentAlignment.MiddleLeft, interactive: true);
        if (!nativeFirst) MountNative();
        window.LayoutUntilStable();
        var session = Assert.Single(window.NativeViews.Sessions);
        window.Input.PointerDown(new Point(304, 30));
        Assert.True(first.Focused && first.Capture);
        Assert.True(session.Placement.Visible);
        var failure = new InvalidOperationException("observer");
        first.LostFocus += (_, _) => throw failure;
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => panel.Opacity = 0));
        // Read the live peer before layout, input or a second change can resynchronize it.
        Assert.False(session.Placement.Visible);
        Assert.False(first.Focused || first.Capture);
        Assert.False(second.CanSelect);
        Assert.False(second.AccessibilityObject.PerformAction(AccessibleActions.Invoke));
        panel.Opacity = 1;
        Assert.True(second.CanSelect);
        Assert.True(session.Placement.Visible);
        Assert.Equal(1, factory.Created);
    }

    [Fact]
    public void NativeObserverFailureStillShortCircuitsOtherObserversAndRetiresInput()
    {
        using var host = ModernFormsTestHost.Create();
        using var panel = new Panel();
        var field = panel.Controls.Add(new TextBox { Bounds = new(0, 0, 320, 60) });
        var window = host.Show(panel, new TestViewport(400, 160));
        var failure = new InvalidOperationException("presentation");
        bool laterCalled = false;
        void Fail(object? sender, EventArgs e) { if (panel.Opacity == 0) throw failure; }
        void Later(object? sender, EventArgs e) => laterCalled = true;
        panel.NativePresentationChanged += Fail;
        panel.NativePresentationChanged += Later;
        var button = new Button { Size = new(36, 36) };
        field.Adorners.Attach("help", button, interactive: true);
        window.Input.PointerDown(new Point(304, 30));
        Assert.True(button.Focused && button.Capture);
        laterCalled = false;
        try
        {
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => panel.Opacity = 0));
            Assert.False(laterCalled);
            Assert.False(button.Focused || button.Capture || button.CanSelect);
        }
        finally
        {
            panel.NativePresentationChanged -= Fail;
            panel.NativePresentationChanged -= Later;
        }
    }

    private sealed class Swatch : Control
    {
        internal Action? Painting { get; set; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Canvas.Clear(SKColors.Lime);
            Painting?.Invoke();
        }
    }
}
