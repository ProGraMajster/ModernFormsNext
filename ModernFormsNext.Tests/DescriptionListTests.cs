using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Xunit;

namespace ModernFormsNext.Tests;

[Collection("Clipboard")]
public sealed class DescriptionListTests
{
    private sealed class Item(string key, decimal number) : INotifyPropertyChanged
    {
        public string Key => key;
        public int Subscribers => PropertyChanged?.GetInvocationList().Length ?? 0;
        public event PropertyChangedEventHandler? PropertyChanged;
        public decimal Number
        {
            get => number;
            set { number = value; PropertyChanged?.Invoke(this, new(nameof(Number))); }
        }
    }

    [Fact]
    public void ObservableReplacementDetachesOldItemsAndCopiesOnlyCurrentFormattedText()
    {
        var memory = ClipboardTestService.GetOrRegister();
        memory.Text = "untouched";
        var first = new Item("Rate", 1.5m);
        var second = new Item("Private", 8);
        var source = new ObservableCollection<Item> { first, second };
        var list = new DescriptionList { Culture = CultureInfo.GetCultureInfo("de-DE") };
        using var surface = new SkiaControlSurface(list);
        var actions = new List<object?>();
        var command = new DelegateCommand(actions.Add);
        list.Bind(source, item => new DescriptionField(item.Key, item.Key, item.Number)
        {
            Formatter = (value, culture) => ((decimal)value).ToString("F2", culture) + " Hz",
            AllowCopy = item.Key == "Rate", Action = item.Key == "Rate" ? command : null
        });
        Assert.Equal(1, first.Subscribers);
        var buttons = list.Controls.OfType<Button>().ToArray();
        Assert.Equal(2, buttons.Length);
        Assert.Equal("1,50 Hz", list.GetFields()[0].Value.Text);
        first.Number = 3.25m;
        buttons[0].PerformClick();
        Assert.Equal("3,25 Hz", memory.Text);
        var stale = buttons[0].Command!;
        source[0] = new("Rate", 7.5m);
        Assert.Equal(0, first.Subscribers);
        source.RemoveAt(1);
        Assert.Equal(0, second.Subscribers);
        first.Number = 8;
        memory.Text = "safe";
        stale.Execute(null);
        Assert.Equal("safe", memory.Text);
        buttons[0].PerformClick();
        buttons[1].PerformClick();
        Assert.Equal("7,50 Hz", memory.Text);
        Assert.Equal(7.5m, Assert.Single(actions));
        list.SetFields(new DescriptionField("Rate", "Restricted", "do not copy"),
            new DescriptionField("empty", "Missing", null) { AllowCopy = true },
            new DescriptionField("hidden", "Secret", "secret") { Hidden = true, AllowCopy = true,
                Formatter = (_, _) => throw new Exception(), ContentFactory = () => throw new Exception() });
        Assert.Equal(0, source[0].Subscribers);
        Assert.Equal("—", list.GetFields()[1].Value.Text);
        Assert.Equal(4, list.Controls.Count);
        Assert.DoesNotContain(list.Controls, c => c is Button || c.Text == "secret");
        Assert.All(buttons, b => { Assert.True(b.IsDisposed); b.PerformClick(); });
        Assert.Equal("7,50 Hz", memory.Text);
        Assert.Single(actions);
        list.Bind(source, i => i.Key, i => i.Key, i => i.Number);
        list.Dispose();
        Assert.Equal(0, source[0].Subscribers);
        source.Clear();
    }

    [Fact]
    public void FactoryOwnershipAndAtomicValidationSurviveReentryAndRejectedSourceChanges()
    {
        using var list = new DescriptionList();
        var item = new Item("stable", 1);
        var source = new ObservableCollection<Item> { item };
        int calls = 0;
        Func<Control> factory = () => { calls++; return new Button(); };
        list.Bind(source, i => new DescriptionField(i.Key, i.Key, i.Number) { ContentFactory = factory, AllowCopy = true });
        var control = Assert.Single(list.GetFields()).Value;
        item.Number = 2;
        Assert.Equal(1, calls);
        Assert.Same(control, Assert.Single(list.GetFields()).Value);
        var field = new DescriptionField("a", "A", 4);
        Assert.Throws<ArgumentException>(() => list.SetFields(field, field with { Hidden = true }));
        Assert.Throws<ArgumentException>(() => list.SetFields(field with { Key = " " }));
        Assert.Throws<ArgumentException>(() => list.SetFields(field with { Span = 0 }));
        var staged = new Label();
        Assert.Throws<InvalidOperationException>(() => list.SetFields(field with { ContentFactory = () => staged },
            field with { Key = "b", ContentFactory = () => { list.SetFields(); return new Label(); } }));
        Assert.True(staged.IsDisposed);
        Assert.False(control.IsDisposed);
        Assert.Throws<ArgumentException>(() => source.Add(new("stable", 3)));
        Assert.False(list.Controls.OfType<Button>().Last().Enabled);
        source.RemoveAt(1);
        Assert.True(list.Controls.OfType<Button>().Last().Enabled);
        Assert.Same(control, Assert.Single(list.GetFields()).Value);
        source.Clear();
        Assert.True(control.IsDisposed);
        Assert.Empty(list.Controls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AcceptedCopyCompletesAgainstOneSnapshotAfterRebinding(bool fault)
    {
        var clipboard = ClipboardTestService.GetOrRegister();
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sent = new List<string?>();
        clipboard.DeferredWrite = text => { sent.Add(text); return pending.Task; };
        try
        {
            using var list = new DescriptionList();
            using var surface = new SkiaControlSurface(list);
            var field = new DescriptionField("record", "Record", "Archive A") { AllowCopy = true };
            list.SetFields(field);
            var button = Assert.Single(list.Controls.OfType<Button>());
            var accepted = list.TryCopyAsync("record");
            Assert.False(accepted.IsCompleted);
            list.SetFields(field with { Value = "Archive B", AllowCopy = false });
            button.PerformClick();
            Assert.False(await list.TryCopyAsync("record"));
            surface.Dispose();
            list.Dispose();
            if (fault) pending.SetException(new IOException("busy"));
            else pending.SetResult();
            Assert.Equal(!fault, await accepted);
            Assert.Equal("Archive A", Assert.Single(sent));
        }
        finally { clipboard.DeferredWrite = null; }
    }

    [Fact]
    public void InvalidKeyMutationAndCaughtReentryDoNotPublishPartialRecords()
    {
        using var list = new DescriptionList();
        using var root = new Panel();
        root.Controls.Add(list);
        var item = new Item("one", 1);
        var source = new ObservableCollection<Item> { item };
        string key = "one";
        list.Bind(source, i => key, i => i.Key, i => i.Number);
        var original = Assert.Single(list.GetFields());
        key = "two";
        Assert.Throws<ArgumentException>(() => item.Number = 2);
        Assert.Equal("1", original.Value.Text);
        key = "one";
        list.RefreshFields();
        Assert.Equal("2", original.Value.Text);
        Assert.Throws<InvalidOperationException>(() => list.SetFields(new DescriptionField("a", "A", 1)
            { ContentFactory = () => root }));
        Assert.False(root.IsDisposed);
        Assert.Throws<InvalidOperationException>(() => list.Bind(source, i =>
        {
            Assert.Throws<InvalidOperationException>(() => list.SetFields());
            return new DescriptionField("other", i.Key, i.Number);
        }));
        Assert.Same(original.Value, Assert.Single(list.GetFields()).Value);
        item.Number = 3;
        Assert.Equal("3", original.Value.Text);
    }

    [Fact]
    public void CallbackFailureCannotLeavePreviousCommandLiveOrRetainPartialBinding()
    {
        using var list = new DescriptionList();
        using var surface = new SkiaControlSurface(list);
        var calls = new List<object?>();
        var source = new ObservableCollection<Item> { new("key", 1) };
        Func<Control> factory = () => new Label();
        var command = new DelegateCommand(calls.Add);
        list.Bind(source, i => new DescriptionField(i.Key, i.Key, i.Number) { ContentFactory = factory, Action = command });
        var oldAction = Assert.Single(list.Controls.OfType<Button>());
        var oldValue = list.GetFields()[0].Value;
        oldValue.TextChanged += (_, _) => list.SetFields();
        var staged = new Label();
        Assert.Throws<InvalidOperationException>(() => list.SetFields(
            new DescriptionField("key", "New", 2) { ContentFactory = factory, Action = command },
            new DescriptionField("extra", "Extra", 3) { ContentFactory = () => staged }));
        oldAction.PerformClick();
        Assert.Empty(calls);
        Assert.Equal(0, source[0].Subscribers);
        Assert.True(staged.IsDisposed);
        Assert.Empty(list.GetFields());
        list.SetFields(new DescriptionField("recovered", "Valid", 1));
        Assert.Equal("recovered", Assert.Single(list.GetFields()).Key);
    }

    [Fact]
    public void DisposalFromControlAddedStopsPublishingAndReleasesStagedChildren()
    {
        using var list = new DescriptionList();
        var item = new Item("key", 1);
        var staged = new Label();
        list.ControlAdded += (_, _) => list.Dispose();
        list.Bind(new[] { item }, i => new DescriptionField(i.Key, i.Key, i.Number)
            { ContentFactory = () => staged, AllowCopy = true });
        Assert.True(list.IsDisposed);
        Assert.True(staged.IsDisposed);
        Assert.Equal(0, item.Subscribers);
        Assert.All(list.Controls, child => Assert.True(child.IsDisposed));
    }

    [Fact]
    public void ThrowingSizeCallbackReleasesThePublishedSourceAndKeepsOriginalError()
    {
        using var list = new DescriptionList();
        var source = new Item("a", 1);
        var custom = new Button();
        custom.SizeChanged += (_, _) => throw new IOException("size observer");
        var error = Assert.Throws<IOException>(() => list.Bind(new[] { source }, i =>
            new DescriptionField(i.Key, i.Key, i.Number) { ContentFactory = () => custom, AllowCopy = true }));
        Assert.Equal("size observer", error.Message);
        Assert.True(custom.IsDisposed);
        Assert.Equal(0, source.Subscribers);
        Assert.Empty(list.Controls);
    }

    [Fact]
    public void ReparentFromTextCallbackRetainsTheNewOwnerAndRetiresPartialContent()
    {
        using var original = new Panel();
        using var replacement = new Panel();
        var list = original.Controls.Add(new DescriptionList());
        var value = new Label();
        value.TextChanged += (_, _) => replacement.Controls.Add(list);
        Assert.Throws<InvalidOperationException>(() => list.SetFields(
            new DescriptionField("a", "A", 1) { ContentFactory = () => value, AllowCopy = true }));
        Assert.Same(replacement, list.Parent);
        Assert.Empty(list.Controls);
        Assert.True(value.IsDisposed);
    }

    [Fact]
    public void RebindingInsideClickCannotExecuteEitherGeneration()
    {
        var memory = ClipboardTestService.GetOrRegister();
        memory.Text = "before";
        using var list = new DescriptionList();
        using var surface = new SkiaControlSurface(list);
        int calls = 0;
        var field = new DescriptionField("key", "Name", "original")
            { AllowCopy = true, Action = new DelegateCommand(() => calls++) };
        list.SetFields(field);
        foreach (var button in list.Controls.OfType<Button>().ToArray())
        {
            button.Click += (_, _) => list.SetFields(field with { Value = "replacement" });
            button.PerformClick();
        }
        Assert.Equal(0, calls);
        Assert.Equal("before", memory.Text);
    }

    [Fact]
    public void IndependentColumnEdgesSpanWrappingOrderRtlAndReset()
    {
        using var list = new DescriptionList { Width = 620, Height = 700, Columns = 3, MinimumColumnWidth = 180,
            Gap = 10, LabelPercent = 40, ShowColon = true };
        list.SetFields(new("a", "A", "One"), new DescriptionField("b", "B", "Two") { Span = 2 },
            new DescriptionField("c", "C", "https://example.invalid/" + new string('x', 200)) { FullWidth = true });
        var fields = list.GetFields();
        Assert.Equal("A:", fields[0].Label.Text);
        Assert.Equal((0, 80, 90, 200), (fields[0].Label.Left, fields[0].Label.Width, fields[0].Value.Left, fields[0].Value.Right));
        Assert.Equal((210, 620), (fields[1].Label.Left, fields[1].Value.Right));
        Assert.Equal((0, 620), (fields[2].Label.Left, fields[2].Value.Right));
        Assert.True(fields[2].Label.Top >= fields[0].Value.Bottom + 10);
        int height = fields[2].Value.Height;
        list.RightToLeft = RightToLeft.Yes;
        Assert.Equal((620, 420, 0), (fields[0].Label.Right, fields[0].Value.Left, fields[1].Value.Left));
        list.Stacked = true;
        list.Width = 180;
        Assert.True(fields[2].Value.Height > height);
        Assert.All(fields, pair => Assert.Equal(pair.Label.Bottom + 10, pair.Value.Top));
        Assert.Equal(new[] { "a", "b", "c" }, list.GetFields().Select(f => f.Key));
        Assert.Throws<ArgumentOutOfRangeException>(() => list.Gap = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => list.Columns = 65);
        Assert.Throws<ArgumentOutOfRangeException>(() => list.MinimumColumnWidth = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => list.LabelPercent = 100);
        Assert.Throws<InvalidEnumArgumentException>(() => list.ValueAlignment = (ContentAlignment)0);
        foreach (string name in new[] { "Columns", "Gap", "MinimumColumnWidth", "LabelPercent", "Stacked", "ShowColon" })
        {
            var property = TypeDescriptor.GetProperties(list)[name]!;
            Assert.True(property.CanResetValue(list));
            property.ResetValue(list);
            Assert.False(property.ShouldSerializeValue(list));
        }
        Assert.Equal((0, 8, 280, 0, false, false), (list.Columns, list.Gap, list.MinimumColumnWidth, list.LabelPercent, list.Stacked, list.ShowColon));
    }
}
