using System.Collections.ObjectModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Input;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class ChipTests
{
    private static Chip Filter(string key) => new() { Key = key, Text = key, Kind = ChipKind.Filter, Removable = true };
    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void CompactRtlLayoutAndCloseFocusSurviveFiltering(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup { RovingFocus = true, RightToLeft = RightToLeft.Yes, Spacing = 6 };
        var rows = new ObservableCollection<ChipItem>();
        int requests = 0;
        foreach (var key in new[] { "a", "b", "c" })
            rows.Add(new(key, () =>
            {
                var chip = Filter("الرسائل ذات الأولوية العالية في صندوق البريد");
                chip.RemovalRequested += (_, _) => requests++;
                return chip;
            }));
        group.ItemsSource = rows;
        var window = host.Show(group, new TestViewport(148, 180, scale));
        var first = (Chip)group.Controls[0];
        Assert.Equal(new Rectangle(3, 3, 142, 40), first.Bounds);
        Assert.Equal(new Rectangle(0, 0, 40, 40), first.CloseBounds);
        Assert.Equal(49, group.Controls[1].Top);
        host.Input.Click(new Point(122, 21));
        Assert.True(first.Checked);
        host.Input.PressKey(Keys.Left);
        Assert.Same(group.Controls[1], host.FocusedControl);
        host.Input.Tab();
        rows.RemoveAt(0);
        var retained = (Chip)group.Controls[0];
        Assert.Equal("b", retained.Key);
        Assert.Same(retained.AccessibilityObject.GetChild(0), host.FocusedControl?.AccessibilityObject);
        host.Input.PressKey(Keys.Space);
        Assert.Equal(1, requests);
        Assert.False(retained.Checked);
        window.Resize(76, 180);
        Assert.Equal(80, retained.Width);
        Assert.Equal(40, retained.CloseBounds.Width);
        group.HorizontalScrollProperties.Value = 5;
        Assert.Equal(5, group.HorizontalScrollProperties.Value);
        using var rendered = window.CaptureRenderedSnapshot();
        Assert.Equal((int)(76 * scale), rendered.PixelWidth);
    }

    [Fact]
    public void ActionVetoAndCloseNeverRunTheCommandAcrossInputMethods()
    {
        using var host = ModernFormsTestHost.Create();
        var command = new CountingCommand();
        var chip = new Chip { Kind = ChipKind.Action, Removable = true, Command = command };
        host.Show(chip, 180, 48);
        int vetoes = 0, closes = 0;
        chip.Invoking += (_, e) => { vetoes++; e.Cancel = true; };
        chip.RemovalRequested += (_, _) => closes++;
        var body = new Point(30, 20);
        var close = new Point(160, 20);
        foreach (var target in new[] { body, close })
        {
            host.Input.Click(target);
            host.Input.PressKey(Keys.Enter);
            host.Input.Touch(1, ControlSurfacePointerAction.Down, target);
            host.Input.Touch(1, ControlSurfacePointerAction.Up, target);
            host.FocusedControl!.AccessibilityObject.DoDefaultAction();
        }
        Assert.Equal((4, 4, 0), (vetoes, closes, command.Calls));
    }

    [Fact]
    public void ChoiceDisplacementIsAtomicAndNestedRequestsCannotOverrideIt()
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup { SelectionRequired = true, Multiple = true };
        var a = group.Controls.Add(new Chip { Key = "a", Kind = ChipKind.Choice });
        var b = group.Controls.Add(new Chip { Key = "b", Kind = ChipKind.Choice });
        var c = group.Controls.Add(Filter("c"));
        host.Show(group);
        Assert.Equal(AccessibleControlType.RadioButton, b.AccessibilityObject.ControlType);
        var events = new List<string>();
        b.CheckedChanging += (_, _) => { events.Add("new?"); Assert.False(c.Activate()); };
        a.CheckedChanging += (_, _) => events.Add("old?");
        a.CheckedChanged += (_, _) => { events.Add("old"); Assert.Equal(a.Checked ? "a" : "b", Assert.Single(group.SelectedKeys)); };
        b.CheckedChanged += (_, _) => events.Add("new");
        Assert.True(b.AccessibilityObject.PerformAction(AccessibleActions.Select));
        Assert.Equal(["new?", "old?", "old", "new"], events);
        Assert.False(b.Activate());
        Assert.True(c.Activate());
        Assert.Equal(["b", "c"], group.SelectedKeys);
        c.Visible = false;
        Assert.Equal("b", Assert.Single(group.SelectedKeys));
        b.Dispose();
        Assert.Equal("a", Assert.Single(group.SelectedKeys));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActionRebindingRejectsStaleReleasesAndUnsubscribes(bool touch)
    {
        using var host = ModernFormsTestHost.Create();
        var commands = new CountingCommand();
        var group = new ChipGroup();
        int closes = 0;
        ChipItem Entry(string key) => new(key, () =>
        {
            var chip = new Chip { Kind = ChipKind.Action, Command = commands, Removable = true, Text = key };
            chip.RemovalRequested += (_, _) => closes++;
            return chip;
        });
        var source = new ObservableCollection<ChipItem> { Entry("one") };
        group.ItemsSource = source;
        host.Show(group);
        Assert.Equal(1, commands.Subscribers);
        foreach (var p in new Point[] { new(15, 18), new(68, 18) })
        {
            if (touch) host.Input.Touch(3, ControlSurfacePointerAction.Down, p);
            else host.Input.PointerDown(p);
            var original = (Chip)group.Controls[0];
            var peer = original.AccessibilityObject;
            source[0] = Entry("one");
            if (touch) host.Input.Touch(3, ControlSurfacePointerAction.Up, p);
            else host.Input.PointerUp(p);
            Assert.True(original.IsDisposed);
            Assert.Equal(1, commands.Subscribers);
            Assert.False(peer.PerformAction(AccessibleActions.Invoke));
            Assert.Equal((0, 0), (commands.Calls, closes));
        }
        commands.Callback = () => source.Clear();
        var current = (Chip)group.Controls[0];
        current.AccessibilityObject.DoDefaultAction();
        Assert.True(current.IsDisposed);
        Assert.Equal((1, 0, 0), (commands.Calls, closes, commands.Subscribers));
        source.Add(Entry("new"));
        current = (Chip)group.Controls[0];
        current.Click += (_, _) => current.Command = new DelegateCommand(() => Assert.Fail());
        current.Activate();
        Assert.Equal(1, commands.Calls);
        Assert.Equal(0, commands.Subscribers);
    }

    private sealed class CountingCommand : System.Windows.Input.ICommand
    {
        internal int Subscribers, Calls;
        internal Action? Callback;
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) { Calls++; Callback?.Invoke(); }
        public event EventHandler? CanExecuteChanged { add => Subscribers++; remove => Subscribers--; }
    }

    [Fact]
    public void IndependentStylesSurviveThemeChangesAndResetToInheritedColors()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        var chip = panel.Controls.Add(Filter("x"));
        var other = panel.Controls.Add(new Button { Top = 100 });
        host.Show(panel);
        other.Select();
        chip.StyleChecked.BackgroundColor = SKColors.Gold;
        chip.StyleError.BackgroundColor = SKColors.Red;
        chip.StyleDisabled.BackgroundColor = SKColors.Gray;
        chip.StyleFocused.BackgroundColor = SKColors.Coral;
        chip.StyleHover.BackgroundColor = SKColors.SkyBlue;
        chip.StylePressed.BackgroundColor = SKColors.Blue;
        chip.Checked = true;
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark).Success);
        Assert.Equal(SKColors.Gold, chip.CurrentStyle.GetBackgroundColor());
        chip.StyleChecked.BackgroundColor = null;
        Assert.Equal(Theme.AccentColor, chip.CurrentStyle.GetBackgroundColor());
        chip.HasError = true;
        Assert.Equal(SKColors.Red, chip.CurrentStyle.GetBackgroundColor());
        chip.Select();
        Assert.Equal(SKColors.Coral, chip.CurrentStyle.GetBackgroundColor());
        host.Input.Move(new Point(20, 18));
        Assert.Equal(SKColors.SkyBlue, chip.CurrentStyle.GetBackgroundColor());
        host.Input.PointerDown(new Point(20, 18));
        Assert.Equal(SKColors.Blue, chip.CurrentStyle.GetBackgroundColor());
        host.Input.PointerUp(new Point(20, 18));
        chip.Enabled = false;
        Assert.Equal(SKColors.Gray, chip.CurrentStyle.GetBackgroundColor());
    }

    [Fact]
    public void ActualGalleryFiltersRemoveAndSwitchOverflow()
    {
        using var host = ModernFormsTestHost.Create();
        var gallery = new ControlGallery.Panels.ChipPanel();
        var window = host.Show(gallery, 650, 380);
        var filters = gallery.Controls.OfType<ChipGroup>().First();
        var status = gallery.Controls.OfType<Label>().Single();
        host.Input.Click(new Point(35, 95));
        Assert.Equal("Filters: Open", status.Text);
        var first = (Chip)filters.Controls[0];
        host.Input.Click(new Point(filters.Left + first.Right - 15, filters.Top + first.Top + 18));
        Assert.Equal("Removed Open", status.Text);
        Assert.Equal(3, filters.Controls.Count);
        host.Input.Click(gallery.Controls.OfType<Chip>().Single(c => c.Kind == ChipKind.Action));
        Assert.False(filters.WrapContents);
        Assert.Equal("Horizontal scrolling", status.Text);
        using var capture = window.CaptureRenderedSnapshot();
        Assert.Equal(650, capture.PixelWidth);
        first.Dispose();
    }


    [Theory]
    [InlineData(1, false)]
    [InlineData(2.25, true)]
    public void SeparateBodyAndCloseRoutes(double scale, bool rtl)
    {
        using var host = ModernFormsTestHost.Create();
        var chip = Filter("سلام بالعالم — Geschlossene Aufgaben");
        chip.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;
        var window = host.Show(chip, new TestViewport(132, 48, scale));
        int requests = 0, changes = 0, invokes = 0;
        bool cancel = true;
        chip.Removing += (_, e) => e.Cancel = cancel;
        chip.CheckedChanging += (_, e) => e.Cancel = cancel;
        chip.RemovalRequested += (_, _) => requests++;
        chip.CheckedChanged += (_, _) => changes++;
        chip.Invoking += (_, _) => invokes++;
        var body = chip.AccessibilityObject;
        var close = Assert.IsAssignableFrom<AccessibleObject>(body.GetChild(0));
        Assert.Equal(AccessibleControlType.CheckBox, body.ControlType);
        Assert.Equal(AccessibleControlType.Button, close.ControlType);
        Assert.Equal("Remove " + chip.Text, close.Name);
        var bodyPoint = new Point(rtl ? 110 : 22, 22);
        var closePoint = new Point(rtl ? 20 : 112, 22);
        void Touch(Point p)
        {
            host.Input.Touch(8, ControlSurfacePointerAction.Down, p);
            host.Input.Touch(8, ControlSurfacePointerAction.Up, p);
        }
        foreach (bool veto in new[] { true, false })
        {
            cancel = veto;
            host.Input.Click(bodyPoint);
            Touch(bodyPoint);
            chip.Select();
            host.Input.PressKey(Keys.Space);
            host.Input.PressKey(Keys.Enter);
            Assert.Equal(!veto, body.PerformAction(AccessibleActions.Toggle));
            Assert.Equal(veto ? 0 : 5, changes);
            host.Input.Tab();
            Assert.Same(close, host.FocusedControl?.AccessibilityObject);
            host.Input.PressKey(Keys.Enter);
            host.Input.PressKey(Keys.Space);
            host.Input.PressKey(Keys.Delete);
            host.Input.Click(closePoint);
            Touch(closePoint);
            Assert.Equal(!veto, close.PerformAction(AccessibleActions.Invoke));
            host.Input.PointerDown(closePoint);
            host.Input.PointerUp(bodyPoint);
            host.Input.PointerDown(bodyPoint);
            host.Input.PointerUp(closePoint);
            Assert.Equal(veto ? 0 : 6, requests);
            Assert.Equal(veto ? 0 : 5, changes);
            Assert.Equal(0, invokes);
        }
        chip.Removable = false;
        Assert.Equal(0, body.GetChildCount());
        Assert.False(close.PerformAction(AccessibleActions.Invoke));
        using var image = window.CaptureRenderedSnapshot();
        Assert.Equal((int)(132 * scale), image.PixelWidth);
        Assert.Empty(host.Dispatcher.UnhandledExceptions);
    }

    [Fact]
    public void RequiredAndMultipleMatchIndependentSetModel()
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup { SelectionRequired = true };
        var chips = Enumerable.Range(0, 7).Select(i => group.Controls.Add(Filter($"k{i}"))).ToArray();
        host.Show(group, 400, 180);
        var expected = new HashSet<int> { 0 };
        var random = new Random(773);
        foreach (bool multi in new[] { false, true })
        {
            group.Multiple = multi;
            for (int n = 0; n < 80; n++)
            {
                int i = random.Next(7);
                if (expected.Contains(i))
                {
                    if (expected.Count > 1) expected.Remove(i);
                }
                else
                {
                    if (!multi) expected.Clear();
                    expected.Add(i);
                }
                chips[i].Activate();
                Assert.Equal(expected.Order().Select(k => $"k{k}"), group.SelectedKeys);
            }
        }
        group.Multiple = false;
        var first = chips.Single(c => c.Checked);
        first.Enabled = false;
        Assert.False(first.Activate());
        Assert.False(first.Checked);
        var other = chips.Single(c => c.Checked);
        other.Visible = false;
        Assert.False(other.Checked);
        Assert.Single(group.SelectedKeys);
        var current = chips.Single(c => c.Checked);
        var target = chips.First(c => c.Enabled && c.Visible && !c.Checked);
        current.CheckedChanging += (_, e) => e.Cancel = true;
        Assert.False(target.Activate());
        Assert.True(current.Checked);
        Assert.Throws<ArgumentException>(() => group.Controls.Add(Filter(current.Key)));
    }

    [Fact]
    public void SourceReorderFilterAndReplacementRetireStaleInput()
    {
        using var host = ModernFormsTestHost.Create();
        var source = new ObservableCollection<ChipItem>();
        int requests = 0, changes = 0;
        ChipItem Item(string key) => new(key, () =>
        {
            var chip = Filter(key);
            chip.RemovalRequested += (_, _) => requests++;
            chip.CheckedChanged += (_, _) => changes++;
            return chip;
        });
        foreach (string key in new[] { "a", "b", "c" }) source.Add(Item(key));
        var group = new ChipGroup { SelectionRequired = true, ItemsSource = source, RovingFocus = true };
        host.Show(group, 400, 100);
        Chip At(int index) => (Chip)group.Controls[index];
        var previous = At(1);
        previous.Select();
        previous.Activate();
        var retired = previous.AccessibilityObject.GetChild(0)!;
        source.Move(1, 0);
        Assert.True(previous.IsDisposed);
        Assert.False(retired.PerformAction(AccessibleActions.Invoke));
        Assert.Same(At(0), host.FocusedControl);
        Assert.Equal("b", Assert.Single(group.SelectedKeys));
        host.Input.PressKey(Keys.Delete);
        Assert.Equal(1, requests);
        Assert.Equal(3, source.Count);
        source.RemoveAt(0);
        Assert.Equal("a", Assert.Single(group.SelectedKeys));
        Assert.Same(At(0), host.FocusedControl);
        var stale = new Point(At(1).Right - 10, At(1).Top + 15);
        host.Input.PointerDown(stale);
        int prior = changes;
        source[1] = Item("new");
        host.Input.PointerUp(stale);
        Assert.Equal((prior, 1), (changes, requests));
        Assert.Throws<ArgumentException>(() => source.Add(Item("a")));
        Assert.Equal(2, group.Controls.Count);
        source.RemoveAt(2);
        At(1).CheckedChanging += (_, _) => source.Clear();
        Assert.False(At(1).Activate());
        Assert.Empty(group.SelectedKeys);
        source.Add(Item("z"));
        Assert.Equal("z", Assert.Single(group.SelectedKeys));
        group.Dispose();
        source.Clear();
        Assert.True(At(0).IsDisposed);
    }

    [Fact]
    public void ActionCancellationAsyncAvailabilityAndReentrantDetachment()
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup();
        var chip = group.Controls.Add(new Chip { Text = "Run", Kind = ChipKind.Action, Removable = true });
        host.Show(group);
        var order = new List<string>();
        bool cancel = true;
        chip.Invoking += (_, e) => { order.Add("before"); e.Cancel = cancel; Assert.False(chip.Activate()); };
        chip.Click += (_, _) => order.Add("click");
        var pending = new TaskCompletionSource();
        chip.Command = new AsyncCommand(() => { order.Add("execute"); return pending.Task; });
        Assert.False(chip.Activate());
        cancel = false;
        Assert.True(chip.Activate());
        Assert.False(chip.Enabled);
        Assert.False(chip.Activate());
        var worker = new Thread(pending.SetResult);
        worker.Start();
        worker.Join();
        host.Dispatcher.Drain();
        Assert.True(chip.Enabled);
        Assert.Equal(["before", "before", "click", "execute"], order);
        chip.Command = new DelegateCommand(() => { group.Controls.Remove(chip); chip.Command = new DelegateCommand(() => Assert.Fail()); });
        Assert.True(chip.Activate());
        Assert.Empty(group.Controls);
        Assert.False(chip.Activate());
        chip.Dispose();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void WrapThenScrollAndRevealRovingFocus(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup { Spacing = 8, RovingFocus = true };
        var chips = Enumerable.Range(0, 5).Select(i => group.Controls.Add(new Chip { Key = "x" + i, Removable = true, Kind = ChipKind.Filter })).ToArray();
        var window = host.Show(group, new TestViewport(192, 220, scale));
        for (int i = 0; i < chips.Length; i++)
            Assert.Equal(new Rectangle(4 + i % 2 * 88, 4 + i / 2 * 48, 80, 40), chips[i].Bounds);
        window.Resize(490, 140);
        Assert.All(chips, c => Assert.Equal(4, c.Top));
        window.Resize(185, 130);
        group.WrapContents = false;
        group.PerformLayout();
        Assert.All(chips, c => Assert.Equal(4, c.Top));
        chips[1].Enabled = false;
        chips[2].Visible = false;
        chips[0].Select();
        host.Input.PressKey(Keys.Right);
        Assert.Same(chips[3], host.FocusedControl);
        host.Input.PressKey(Keys.End);
        Assert.Same(chips[4], host.FocusedControl);
        Assert.True(group.HorizontalScrollProperties.Value > 0);
        Assert.InRange(chips[4].Right, 1, 185);
        host.Input.PressKey(Keys.Home);
        Assert.Same(chips[0], host.FocusedControl);
        Assert.True(chips[0].TabStop);
        Assert.False(chips[4].TabStop);
        host.Input.PressKey(Keys.Delete);
        Assert.Same(chips[3], host.FocusedControl);
        Assert.Null(chips[0].Parent);
        chips[0].Dispose();
    }

    [Fact]
    public void OwnedContentAndBorrowedBitmapHaveDifferentLifetimes()
    {
        using var host = ModernFormsTestHost.Create();
        using var image = new SKBitmap(16, 16);
        var first = new Content();
        var second = new Content();
        var chip = new Chip { Icon = image, Text = "Content", Content = first };
        var window = host.Show(chip, 170, 40);
        using var snapshot = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Lime, snapshot.GetPixel(80, 20));
        chip.Content = second;
        Assert.Equal(1, first.Disposals);
        chip.Dispose();
        Assert.Equal(1, second.Disposals);
        image.Erase(SKColors.Red);
        Assert.Equal(SKColors.Red, image.GetPixel(0, 0));
    }

    private sealed class Content : IChipContent
    {
        internal int Disposals;
        public void Draw(Chip chip, SKCanvas canvas, Rectangle bounds) => canvas.DrawColor(SKColors.Lime);
        public void Dispose() => Disposals++;
    }
}
