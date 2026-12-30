using System.Drawing;
using ControlGallery.Panels;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using ModernFormsNext.Virtualization;
using Xunit;
using SkiaSharp;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext.Testing.Tests;

public sealed class CardTests
{
    [Fact]
    public void MountedContrastChangesRepaintAndReleaseSubscriptionsOnEveryExit()
    {
        using var host = ModernFormsTestHost.Create();
        var settings = host.Services.Settings;
        var observers = typeof(TestPlatformSettings).GetField("changed",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var root = new Panel();
        using var card = root.Controls.Add(new Card { Variant = CardVariant.Flat });
        int Listeners() => (observers.GetValue(settings) as Delegate)?.GetInvocationList()
            .Count(handler => ReferenceEquals(handler.Target, card)) ?? 0;
        card.Style.BackgroundColor = SKColors.White;
        card.Style.ForegroundColor = SKColors.Black;
        card.Style.Border.Radius = 0;
        Assert.Equal(0, Listeners());
        var window = host.Show(root, 300, 190);
        Assert.Equal(1, Listeners());
        using var surface = new HighDpiRegressionTests.PersistentSurface(window);
        surface.PaintFull();
        Assert.Equal(SKColors.White, surface.Bitmap.GetPixel(80, 0));
        window.Backend.ConsumePendingInvalidations();
        settings.SetPreferences(new PlatformColorValues { ContrastPreference = ColorContrastPreference.High });
        Assert.True(window.Backend.PendingInvalidationRegion.HasValue);
        surface.Paint(window.Backend.PendingInvalidationRegion.Value);
        Assert.Equal(SKColors.Black, surface.Bitmap.GetPixel(80, 0));
        root.Controls.Remove(card);
        Assert.Equal(0, Listeners());
        settings.SetPreferences();
        root.Controls.Add(card);
        Assert.Equal(1, Listeners());
        surface.PaintFull();
        Assert.Equal(SKColors.White, surface.Bitmap.GetPixel(80, 0));
        card.Visible = false;
        Assert.Equal(0, Listeners());
        card.Visible = true;
        Assert.Equal(1, Listeners());
        var disposed = root.Controls.Add(new Card());
        disposed.Dispose();
        Assert.DoesNotContain(((Delegate)observers.GetValue(settings)!).GetInvocationList(), h => ReferenceEquals(h.Target, disposed));
        window.Close();
        Assert.Equal(0, Listeners());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChildMeasurementCanReparentSiblingsAndRebindContent(bool table)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        Panel layout = table ? new TableLayoutPanel { RowCount = 1, ColumnCount = 1 } : new FlowLayoutPanel();
        layout.Dock = DockStyle.Fill;
        root.Controls.Add(layout);
        var destination = root.Controls.Add(new Panel());
        var card = layout.Controls.Add(new Card { AutoSize = true });
        var first = card.Controls.Add(new Button { Dock = DockStyle.Top, Height = 40 });
        var second = card.Controls.Add(new Button { Dock = DockStyle.Top, Height = 50 });
        var child = card.Controls.Add(new MeasuringChild { AutoSize = true, Dock = DockStyle.Top });
        var window = host.Show(root, 460, 320);
        window.LayoutUntilStable();
        child.Measure = () =>
        {
            destination.Controls.Add(first);
            card.Controls.Remove(second);
            second.Dispose();
            card.Text = "Rebound";
        };
        layout.PerformLayout();
        window.LayoutUntilStable();
        Assert.Same(destination, first.Parent);
        Assert.True(second.IsDisposed);
        Assert.Same(child, Assert.Single(card.Controls));
        Assert.True(child.Top > 13);
        Assert.Equal(child.Bottom + 13, card.PreferredSize.Height);
        Assert.True(card.Height >= child.Bottom);
        child.Measure = () => throw new InvalidOperationException("callback");
        Assert.Equal("callback", Assert.Throws<InvalidOperationException>(() => card.GetPreferredSize(new Size(180, 0))).Message);
        layout.PerformLayout();
        Assert.Equal(child.Bottom + 13, card.PreferredSize.Height);
    }

    [Fact]
    public void DisposingCardDuringMeasurementRetiresSiblingQueries()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new FlowLayoutPanel();
        var card = root.Controls.Add(new Card { AutoSize = true });
        var first = card.Controls.Add(new MeasuringChild { AutoSize = true });
        var last = card.Controls.Add(new MeasuringChild { AutoSize = true });
        host.Show(root, 300, 240);
        first.Measure = () => Assert.Fail("Queried retired child");
        last.Measure = card.Dispose;
        card.GetPreferredSize(new Size(160, 0));
        Assert.True(first.IsDisposed && last.IsDisposed);
    }

    private sealed class MeasuringChild : Control
    {
        internal Action? Measure;
        public override Size GetPreferredSize(Size proposedSize)
        {
            var callback = Measure;
            Measure = null;
            callback?.Invoke();
            return new Size(120, 38);
        }
    }

    [Fact]
    public void UnboundedHeaderWithIconStaysOnOneLineAtFractionalScale()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(16, 16);
        var card = new Card { Text = "Read the report", LeadingImage = icon };
        host.Show(card, new TestViewport(340, 180, 2.25));
        var natural = card.PreferredSize;
        Assert.True(natural.Width > 100);
        Assert.Equal(74, natural.Height);
        Assert.True(card.GetPreferredSize(new Size(90, 0)).Height > natural.Height);
    }

    [Fact]
    public void NestedScrollRevealsAnActionAndKeepsItClickableAfterLayout()
    {
        using var host = ModernFormsTestHost.Create();
        var outer = new Panel { AutoScroll = true };
        var card = outer.Controls.Add(new Card { Bounds = new(20, 320, 180, 140), AutoScroll = true,
            Text = "Nested", Interactive = true, Command = new DelegateCommand(() => Assert.Fail("Parent action")) });
        var target = card.Controls.Add(new Button { Bounds = new(32, 280, 80, 32) });
        int clicks = 0;
        target.Click += (_, _) => clicks++;
        var window = host.Show(outer, 240, 210);
        window.LayoutUntilStable();
        Assert.True(outer.ScrollControlIntoView(target));
        Assert.True(outer.VerticalScrollProperties.Value > 0);
        Assert.True(card.VerticalScrollProperties.Value > 0);
        card.PerformLayout();
        window.Input.Click(target);
        Assert.Equal(1, clicks);
        Assert.True(target.Focused);
    }

    [Fact]
    public void ModeChangesCancelCapturedPressAndClickUsesTheCurrentBinding()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var card = root.Controls.Add(new Card { Interactive = true });
        var window = host.Show(root, 340, 210);
        window.Input.PointerDown(new Point(40, 40));
        Assert.True(card.Capture);
        card.Interactive = false;
        Assert.False(root.Capture);
        Assert.False(card.Focused);
        Assert.False(card.IsHovering);
        window.Input.PointerUp(new Point(40, 40));
        card.Interactive = true;
        card.Command = new DelegateCommand(() => Assert.Fail("Retired command"));
        object? argument = null;
        card.Click += (_, _) =>
        {
            card.Command = new DelegateCommand(p => argument = p);
            card.CommandParameter = "current";
        };
        card.PerformClick();
        Assert.Equal("current", argument);
        card.Dispose();
        card.PerformClick();
        Assert.Throws<ObjectDisposedException>(() => card.Command = null);
    }

    [Fact]
    public void ReentrantChildRemovalKeepsOnlyTheFinalOwnerAndBorrowedImage()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var card = root.Controls.Add(new Card());
        var other = root.Controls.Add(new Card());
        var final = root.Controls.Add(new Panel());
        host.Show(root, 600, 400);
        var button = card.Controls.Add(new Button());
        button.ParentChanged += (_, _) =>
        {
            if (button.Parent is null && !button.IsDisposed) final.Controls.Add(button);
        };
        other.Controls.Add(button);
        Assert.Same(final, button.Parent);
        Assert.DoesNotContain(button, other.Controls);
        Assert.DoesNotContain(button, card.Controls);
        using var first = new SKBitmap(4, 4);
        using var second = new SKBitmap(4, 4);
        card.LeadingImage = first;
        card.LeadingImage = second;
        card.Dispose();
        Assert.Equal(4, first.Width);
        Assert.Equal(4, second.Width);
        Assert.False(button.IsDisposed);
    }

    [Fact]
    public void HighContrastAndReducedMotionUseSharedSettingsAndLiveTheme()
    {
        using var host = ModernFormsTestHost.Create();
        host.Services.AnimationSettings.SetPreferences(reducedMotion: true);
        host.Services.Settings.SetPreferences(new PlatformColorValues { ContrastPreference = ColorContrastPreference.High });
        var root = new Panel();
        var card = root.Controls.Add(new Card { Text = "Profile", Variant = CardVariant.Flat, Interactive = true });
        card.StyleHover.BackgroundColor = SKColors.Navy;
        card.StyleTransitions.Add(VisualState.Normal, VisualState.Hover, new VisualStateTransition { Duration = TimeSpan.FromSeconds(2) });
        var button = card.Controls.Add(new Button { Dock = DockStyle.Fill });
        var window = host.Show(root, 310, 210);
        window.LayoutUntilStable();
        int before = button.Top;
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 2 }).Success);
        window.LayoutUntilStable();
        Assert.True(button.Top > before);
        window.Input.Move(new Point(30, 24));
        Assert.Same(card.StyleHover, card.CurrentStyle);
        using var frame = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Navy, frame.GetPixel(260, 12));
        Assert.Equal(card.CurrentStyle.GetForegroundColor(), frame.GetPixel(120, 0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void ContentOnlyAndFooterUseNormalDockAnchorAndOwnership(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var card = root.Controls.Add(new Card { Dock = DockStyle.Fill });
        var body = card.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var window = host.Show(root, new TestViewport(300, 220, scale));
        window.LayoutUntilStable();
        Assert.Equal(new Rectangle(13, 13, 274, 194), body.Bounds);
        Assert.Single(card.Controls);
        var footer = card.Controls.Add(new Button { Dock = DockStyle.Bottom, Height = 38 });
        var anchored = card.Controls.Add(new Button { Bounds = new(160, 40, 80, 32), Anchor = AnchorStyles.Top | AnchorStyles.Right });
        window.LayoutUntilStable();
        Assert.Equal(169, footer.Top);
        Assert.Equal(footer.Top, body.Bottom);
        window.Resize(380, 240);
        Assert.Equal(240, anchored.Left);
        Assert.Equal(189, footer.Top);
        footer.Dock = DockStyle.None;
        root.Controls.Add(footer);
        window.LayoutUntilStable();
        Assert.Equal(227, body.Bottom);
        card.Dispose();
        Assert.True(body.IsDisposed && anchored.IsDisposed);
        Assert.False(footer.IsDisposed);
    }

    [Fact]
    public void LargeWrappingHeaderAndAutoSizeRespondToWidthAndLiveChildren()
    {
        using var host = ModernFormsTestHost.Create();
        var flow = new FlowLayoutPanel { AutoScroll = true };
        var card = flow.Controls.Add(new Card { AutoSize = true, MaximumSize = new(180, 0),
            Text = "A long title that must wrap at narrow widths", RightToLeft = RightToLeft.Yes });
        card.Style.FontSize = 24;
        var body = card.Controls.Add(new Button { Dock = DockStyle.Top, Height = 48, Width = 130 });
        var window = host.Show(flow, 240, 160);
        window.LayoutUntilStable();
        Assert.True(body.Top > 65);
        Assert.True(body.Bottom <= card.Height);
        int tall = card.Height;
        card.Text = "";
        window.LayoutUntilStable();
        Assert.True(card.Height < tall);
        Assert.Equal(13, body.Top);
        var extra = card.Controls.Add(new Button { Height = 33, Dock = DockStyle.Bottom });
        window.LayoutUntilStable();
        Assert.True(extra.Top >= body.Bottom);
        card.Controls.Remove(extra);
        Assert.False(extra.IsDisposed);
        extra.Dispose();
        window.LayoutUntilStable();
        Assert.Equal(74, card.PreferredSize.Height);
    }

    [Fact]
    public void TableCellAndHeaderResizeAndPreserveContentFocus()
    {
        using var host = ModernFormsTestHost.Create();
        var table = new TableLayoutPanel { RowCount = 1, ColumnCount = 1 };
        // An implicit AutoSize column can keep the 280-unit default card even in a
        // 170-unit viewport. Constrain the actual cell on every font backend.
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var card = new Card { Text = "A long title which occupies several lines", Dock = DockStyle.Fill };
        card.Style.FontSize = 20;
        table.Controls.Add(card, 0, 0);
        var action = card.Controls.Add(new Button { Dock = DockStyle.Fill });
        var window = host.Show(table, 170, 260);
        window.LayoutUntilStable();
        Assert.Equal(164, card.Width);
        float naturalWidth = TextMeasurer.MeasureText(card.Text, card).Width;
        Assert.True(naturalWidth > action.Width);
        int narrow = action.Top;
        window.Input.Click(action);
        Assert.True(action.Focused);
        window.Resize(600, 260);
        window.LayoutUntilStable();
        Assert.Equal(594, card.Width);
        Assert.True(naturalWidth < action.Width);
        Assert.True(action.Top < narrow);
        Assert.True(action.Focused);
        card.Subtitle = "Details";
        Assert.True(action.Bottom <= card.Height);
    }

    [Fact]
    public void PassiveAndInteractiveActionsFollowFocusAndAccessibleInvocation()
    {
        using var host = ModernFormsTestHost.Create();
        var card = new Card { Text = "Open", Subtitle = "Details" };
        var button = card.Controls.Add(new Button { Dock = DockStyle.Bottom });
        int child = 0, clicks = 0, calls = 0;
        card.Command = new DelegateCommand(() => calls++);
        card.Click += (_, _) => clicks++;
        button.Click += (_, _) => child++;
        var window = host.Show(card, 290, 180);
        var peer = card.AccessibilityObject;
        Assert.Equal(AccessibleRole.Grouping, peer.Role);
        Assert.Equal("Details", peer.Description);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        window.Input.Click(new Point(35, 25));
        Assert.False(card.Focused);
        Assert.Equal(0, clicks);
        card.Interactive = true;
        window.Input.Click(button);
        Assert.Equal(1, child);
        Assert.Equal(0, calls);
        var point = new Point(40, 24);
        window.Input.Move(point);
        Assert.Equal(VisualState.Hover, card.VisualState);
        window.Input.PointerDown(point);
        Assert.Equal(VisualState.Pressed, card.VisualState);
        window.Input.PointerUp(point);
        Assert.Equal(1, calls);
        window.Input.PressKey(Keys.Space);
        window.Input.PressKey(Keys.Enter);
        Assert.Equal(3, calls);
        Assert.True(peer.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(4, calls);
        Assert.Equal(calls, clicks);
        card.Command = new DelegateCommand(() => Assert.Fail("Unavailable"), () => false);
        Assert.False(peer.PerformAction(AccessibleActions.Invoke));
        window.Input.Click(button);
        Assert.Equal(2, child);
        Assert.True(button.Focused);
    }

    [Fact]
    public void ReentrantRemovalAndThrowingClickRetireActivationWithoutStaleExecution()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var card = root.Controls.Add(new Card { Interactive = true });
        var window = host.Show(root, 400, 240);
        int executed = 0;
        card.Command = new DelegateCommand(() => executed++);
        int stage = 0;
        card.Click += (_, _) =>
        {
            card.PerformClick();
            if (++stage == 1) root.Controls.Remove(card);
            else if (stage == 2) throw new InvalidOperationException();
        };
        window.Input.Click(card);
        Assert.False(root.Capture);
        Assert.Null(card.Parent);
        root.Controls.Add(card);
        Assert.Throws<InvalidOperationException>(card.PerformClick);
        Assert.Equal(0, executed);
        card.PerformClick();
        Assert.Equal(1, executed);
    }

    [Fact]
    public void GalleryMountsAllFourExamplesAndSeparatesFooterFromSelection()
    {
        using var host = ModernFormsTestHost.Create();
        var gallery = new CardPanel();
        var window = host.Show(gallery, 700, 520);
        window.LayoutUntilStable();
        var cards = gallery.Controls.OfType<Card>().ToArray();
        Assert.Equal(4, cards.Length);
        Assert.Contains("street trees", cards[0].Controls[0].Text);
        var check = Assert.IsType<CheckBox>(cards[1].Controls[0]);
        window.Input.Click(check);
        Assert.False(check.Checked);
        Assert.Equal("128", cards[2].Controls[0].Text);
        Assert.NotNull(cards[2].Shadow);
        window.Input.Click(cards[3]);
        Assert.True(cards[3].IsSelected);
        var button = cards[3].Controls[0];
        window.Input.Click(button);
        Assert.Equal("Completed", button.Text);
        Assert.True(cards[3].IsSelected);
        using var frame = window.CaptureRenderedSnapshot();
        Assert.Equal(700, frame.PixelWidth);
    }

    [Fact]
    public void VirtualizedCardsExecuteOnlyTheReboundCommand()
    {
        using var host = ModernFormsTestHost.Create();
        var factory = new Cards();
        var list = new CollectionView { ItemSize = new(260, 96), CacheItemCount = 1,
            ItemTemplate = factory, ItemsSource = Enumerable.Range(0, 1000).ToArray() };
        var window = host.Show(list, 320, 300);
        foreach (int index in new[] { 300, 600, 900 })
        {
            list.ScrollToItem(index);
            window.LayoutUntilStable();
            factory.Live[index].PerformClick();
            Assert.Equal(index, factory.Last);
        }
        var snapshot = list.GetVirtualizationSnapshot();
        Assert.True(snapshot.ReusedContainerCount > 0);
        Assert.InRange(snapshot.RealizedContainerCount, 1, 10);
    }

    private sealed class Cards : IItemContainerFactory<Control>
    {
        internal readonly Dictionary<int, Card> Live = new();
        internal int Last = -1;
        public Control CreateContainer() => new Card { Interactive = true };
        public void PrepareContainer(Control container, int index)
        {
            var card = Live[index] = (Card)container;
            card.Text = $"Row {index}";
            card.Command = new DelegateCommand(() => Last = index);
        }
        public void ClearContainer(Control container, int previousIndex)
        {
            Live.Remove(previousIndex);
            ((Card)container).Command = null;
        }
        public void DiscardContainer(Control container) => container.Dispose();
    }
}
