using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Layout;
using ModernFormsNext.DataBinding;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TimeRangeOwnershipTests
{
    private static readonly TimeRange Night = new(new(22, 0), new(6, 0));
    private static readonly TimeRange Day = new(new(9, 0), new(15, 0));
    private static Control Inline(TimeRangePicker picker) => picker.Controls.GetAllControls().Single(c => c is not Button);
    private static TimePicker[] Fields(Control view) => view.Controls.OfType<TimePicker>().ToArray();
    private static Label Feedback(Control view) => view.Controls.OfType<Label>().Last();

    [Theory]
    [InlineData("Value")]
    [InlineData("Preset")]
    [InlineData("Rules")]
    [InlineData("Mode")]
    [InlineData("Detach")]
    [InlineData("Dispose")]
    public void ChildObserverSupersedesOuterSync(string action)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var parent = form.Controls.Add(new Panel { Dock = DockStyle.Fill });
        using var picker = parent.Controls.Add(new TimeRangePicker());
        host.Show(form, 600, 400);
        var view = Inline(picker);
        var fields = Fields(view);
        List<TimeRange> observed = [];
        picker.ValueChanged += (_, _) => observed.Add(picker.Value);
        bool fired = false;
        void Replace()
        {
            if (fired) return;
            fired = true;
            switch (action)
            {
                case "Value": picker.Value = Day; break;
                case "Preset": picker.ApplyPreset(Day); break;
                case "Rules": picker.Rules = new() { AllowOvernight = false }; break;
                case "Mode": picker.PopupMode = true; break;
                case "Detach": form.Controls.Remove(parent); break;
                case "Dispose": picker.Dispose(); break;
            }
        }
        if (action == "Preset") fields[0].TextChanged += (_, _) => Replace();
        else if (action == "Value") fields[0].Editor.Invalidated += (_, _) => Replace();
        else fields[0].TimeChanged += (_, _) => Replace();
        picker.ApplyPreset(Night);
        Assert.True(fired);
        if (action == "Dispose") { Assert.True(picker.IsDisposed); return; }
        var expected = action switch { "Preset" or "Value" => Day, "Rules" => Night, _ => default };
        Assert.Equal(expected, picker.PendingValue);
        Assert.Equal(expected, new TimeRange(fields[0].Time, fields[1].Time));
        Assert.Equal(action == "Value" ? Day : default, picker.Value);
        Assert.Equal(action == "Value" ? 1 : 0, observed.Count);
        Assert.Equal(action switch { "Preset" or "Value" => "Same day", "Rules" => "Overnight disabled", _ => "No times" },
            Feedback(view).AccessibilityObject.Name);
        picker.Value = picker.Value;
        Assert.Null(picker.ValidationError);
        Assert.Equal(picker.Value, picker.PendingValue);
    }

    [Fact]
    public void ThrowingChildStopsOriginalEditAndCanRecover()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new TimeRangePicker();
        host.Show(picker, 480, 156);
        var view = Inline(picker);
        var fields = Fields(view);
        var fault = new InvalidOperationException("child");
        EventHandler fail = (_, _) => throw fault;
        fields[0].TimeChanged += fail;
        Assert.Same(fault, Assert.Throws<InvalidOperationException>(() => picker.ApplyPreset(Night)));
        fields[0].TimeChanged -= fail;
        Assert.Equal(picker.PendingValue, new TimeRange(fields[0].Time, fields[1].Time));
        Assert.Equal("Next day", Feedback(view).Text);
        picker.ApplyPreset(Day);
        Assert.True(picker.Confirm());
        Assert.Equal(Day, picker.Value);
    }

    [Theory]
    [InlineData("Hide")]
    [InlineData("Detach")]
    [InlineData("Close")]
    [InlineData("Throw")]
    public void InvalidPopupReleasesOwnerAndIgnoresRetiredCommands(string action)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        using var ancestor = form.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var picker = ancestor.Controls.Add(new TimeRangePicker { PopupMode = true, Value = Night,
            Bounds = new(0, 0, 480, 48), Rules = new() { AllowOpenEnds = false } });
        var window = host.Show(form, 560, 340);
        int changes = 0;
        picker.ValueChanged += (_, _) => changes++;
        Assert.True(picker.OpenPopup());
        var old = window.ActivePopup!;
        var oldView = Assert.Single(old.Window.Controls);
        var command = oldView.Controls.OfType<Button>().Single(b => b.Text == "Clear").AccessibilityObject;
        picker.ApplyPreset(new(null, Night.End));
        Assert.NotNull(picker.ValidationError);
        switch (action)
        {
            case "Hide": ancestor.Hide(); break;
            case "Detach": form.Controls.Remove(ancestor); break;
            case "Close": old.Close(); break;
            case "Throw":
                var failure = new InvalidOperationException("closed");
                old.Window.Closed += (_, _) => throw failure;
                Assert.Same(failure, Assert.Throws<InvalidOperationException>(picker.Cancel));
                break;
        }
        Assert.True(old.IsClosed);
        Assert.True(oldView.IsDisposed);
        Assert.False(picker.IsPopupOpen);
        Assert.Null(picker.ValidationError);
        Assert.Equal(Night, picker.PendingValue);
        Assert.Equal("Next day", Feedback(Inline(picker)).Text);
        if (action == "Detach") form.Controls.Add(ancestor);
        if (action == "Hide") ancestor.Show();
        Assert.True(picker.OpenPopup());
        picker.ApplyPreset(Day);
        Assert.False(command.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(Day, picker.PendingValue);
        Assert.Equal(0, changes);
        picker.Cancel();
    }

    [Fact]
    public void EmptyPopupCancellationDropsBothRetainedValues()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new TimeRangePicker { PopupMode = true };
        var window = host.Show(picker, 480, 48);
        Assert.True(picker.OpenPopup());
        picker.ApplyPreset(Night);
        window.ActivePopup!.Input.PressKey(Keys.Escape);
        Assert.True(picker.OpenPopup());
        var input = window.ActivePopup!.Input;
        input.PressKey(Keys.Space);
        input.PressKey(Keys.F6);
        input.PressKey(Keys.Space);
        Assert.Equal(new TimeRange(TimeOnly.MinValue, TimeOnly.MinValue), picker.PendingValue);
        input.PressKey(Keys.Enter);
        Assert.False(picker.IsPopupOpen);
        Assert.Equal(new TimeRange(TimeOnly.MinValue, TimeOnly.MinValue), picker.Value);
    }

    [Fact]
    public void EnlargedTextFitsTheStackedFeedbackAndActionsAt225Percent()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form { UseSystemDecorations = true };
        var picker = form.Controls.Add(new TimeRangePicker { Value = Night });
        var window = host.Show(form, new TestViewport(600, 480, 2.25));
        Assert.True(ThemeManager.Current.Apply(BuiltInThemes.Dark, new ThemeApplyOptions { TextScale = 1.5 }).Success);
        Assert.True(picker.FocusEndpoint(true));
        picker.Size = new(360, 324);
        window.LayoutUntilStable();
        using var frame = window.CaptureRenderedSnapshot();
        Assert.Equal(2.25, frame.RenderScale);
        var view = Inline(picker);
        var fields = Fields(view);
        Assert.True(fields[1].Editor.Focused);
        Assert.True(fields[0].Bottom <= fields[1].Top);
        Assert.Equal("Next day", Feedback(view).AccessibilityObject.Name);
        foreach (var child in view.Controls.Where(c => c is Button or Label))
        {
            var layout = TextImageLayoutEngine.Layout(child);
            var size = TextMeasurer.MeasureText(child.Text, child, new Size(int.MaxValue, int.MaxValue));
            Assert.True(size.Width <= layout.Field.Width && size.Height <= layout.Field.Height,
                $"{child.Text} requires {size}, available {layout.Field}");
            Assert.True(view.ClientRectangle.Contains(child.ScaledBounds));
            Assert.DoesNotContain(view.Controls, other => other != child && child.Bounds.IntersectsWith(other.Bounds));
        }
    }

    [Fact]
    public void PopupChildAndOpenerCallbacksCannotOverwriteANewerDraft()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new TimeRangePicker { PopupMode = true, CultureName = "en-GB", Format = "HH:mm" };
        var window = host.Show(picker, 480, 48);
        var opener = picker.Controls.GetAllControls().OfType<Button>().Single();
        Assert.True(picker.OpenPopup());
        var view = Assert.Single(window.ActivePopup!.Window.Controls);
        var fields = Fields(view);
        bool replaced = false;
        fields[0].TimeChanged += (_, _) =>
        {
            if (replaced) return;
            replaced = true;
            picker.ApplyPreset(Day);
        };
        picker.ApplyPreset(Night);
        Assert.Equal(Day, new TimeRange(fields[0].Time, fields[1].Time));
        Assert.Equal("Same day", Feedback(view).Text);
        Assert.Contains("Pending 09:00", opener.AccessibleName);
        opener.TextChanged += (_, _) => { if (picker.PendingValue == Night) picker.Value = Day; };
        picker.ApplyPreset(Night);
        Assert.Equal(Day, picker.Value);
        Assert.True(view.IsDisposed);
        Assert.Contains("Committed 09:00", opener.AccessibleName);
        Assert.EndsWith("Same day", opener.Text);
    }

    [Fact]
    public void MountedBindingReceivesOnePairEvenWhenCloseThrowsAndModelStartsANewerDraft()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new TimeRangePicker { PopupMode = true, BindingContext = new BindingContext(),
            Value = Night, Format = "HH:mm", CultureName = "en-GB" };
        var model = new BoundHours(picker);
        var binding = picker.DataBindings.Add(nameof(picker.Value), model, nameof(model.Hours), true,
            DataSourceUpdateMode.OnPropertyChanged);
        var window = host.Show(picker, 480, 48);
        Assert.True(binding.IsBinding);
        Assert.True(picker.OpenPopup());
        var popup = window.ActivePopup!;
        var end = Fields(Assert.Single(popup.Window.Controls))[1].Editor;
        Assert.True(end.AccessibilityObject.PerformAction(AccessibleActions.SetValue, "00:00"));
        Assert.Empty(model.Writes);
        Assert.Equal(Night, picker.Value);
        var fault = new InvalidOperationException("close during apply");
        popup.Window.Closed += (_, _) => throw fault;
        Assert.Same(fault, Assert.Throws<InvalidOperationException>(() => picker.Confirm()));
        Assert.True(popup.IsClosed);
        Assert.Equal(new TimeRange(Night.Start, TimeOnly.MinValue), Assert.Single(model.Writes));
        Assert.Equal(model.Writes[0], picker.Value);
        Assert.Equal(Day, picker.PendingValue);
        Assert.Equal("Same day", Feedback(Inline(picker)).Text);
        picker.Value = picker.Value;
        Assert.Equal(picker.Value, picker.PendingValue);
        Assert.Single(model.Writes);
    }

    private sealed class BoundHours(TimeRangePicker picker)
    {
        internal readonly List<TimeRange> Writes = [];
        public TimeRange Hours
        {
            get => Writes.Count == 0 ? Night : Writes[^1];
            set { Writes.Add(value); picker.ApplyPreset(Day); }
        }
    }
}
