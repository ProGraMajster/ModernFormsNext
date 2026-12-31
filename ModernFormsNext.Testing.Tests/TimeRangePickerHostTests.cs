using System.Drawing;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class TimeRangePickerHostTests
{
    private static readonly TimeRange Night = new(new(22, 0), new(6, 0));
    private static Button Opener(TimeRangePicker picker) => picker.Controls.GetAllControls().OfType<Button>().Single();
    private static TimePicker[] Fields(Control view) => view.Controls.OfType<TimePicker>().ToArray();

    [Theory]
    [InlineData(1d, "en-US", "hh:mm:ss tt", "10:00:00 PM", "12:00:00 AM")]
    [InlineData(2.25d, "pl-PL", "HH:mm:ss", "22:00:00", "00:00:00")]
    public void RealSpinnersKeepDraftAcrossKeyboardReflowAndAccessibleMidnight(double scale,
        string culture, string format, string start, string midnight)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form { UseSystemDecorations = true };
        var picker = form.Controls.Add(new TimeRangePicker { Value = Night, CultureName = culture, Format = format,
            StepSeconds = 30, StartPrompt = "From", EndPrompt = "Until", Rules = new() { AllowOpenEnds = false } });
        var window = host.Show(form, new TestViewport(580, 340, scale));
        window.LayoutUntilStable();
        var view = picker.Controls.GetAllControls().Single(c => c.Visible);
        var fields = Fields(view);
        Assert.Equal(start, fields[0].Text);
        Assert.Equal(fields[0].Top, fields[1].Top);
        Assert.True(fields[0].Right < fields[1].Left);
        Assert.True(picker.FocusEndpoint());
        window.Input.PressKey(Keys.Up);
        Assert.Equal(new TimeOnly(22, 0, 30), picker.PendingValue.Start);
        window.Input.PressKey(Keys.F6);
        Assert.True(fields[1].Editor.Focused);
        window.Input.PressKey(Keys.Space);
        Assert.Equal("Both times required", picker.ValidationError);
        window.Input.PressKey(Keys.Enter);
        Assert.Equal(Night, picker.Value);
        picker.Size = new(320, 252);
        window.LayoutUntilStable();
        Assert.True(fields[0].Bottom <= fields[1].Top);
        Assert.True(fields[1].Editor.Focused);
        Assert.Equal("Both times required", picker.ValidationError);
        var end = fields[1].AccessibilityObject.GetChild(0)!;
        Assert.Equal("Until", end.Name);
        Assert.True(end.PerformAction(AccessibleActions.SetValue, midnight));
        Assert.Equal(TimeOnly.MinValue, picker.PendingValue.End);
        var peer = picker.AccessibilityObject.GetChild(0)!;
        Assert.Contains(Enumerable.Range(0, peer.GetChildCount()), i => peer.GetChild(i)?.Name == "Next day");
        using var image = window.CaptureRenderedSnapshot();
        Assert.Equal(scale, image.RenderScale);
        Assert.Equal(Night, picker.Value);
        window.Input.PressKey(Keys.Enter);
        Assert.Equal(new TimeRange(new(22, 0, 30), TimeOnly.MinValue), picker.Value);
        window.Input.PressKey(Keys.Up);
        window.Input.PressKey(Keys.Escape);
        Assert.Equal(picker.Value, picker.PendingValue);
    }

    [Theory]
    [InlineData("Escape")]
    [InlineData("Outside")]
    [InlineData("Hide")]
    [InlineData("Close")]
    [InlineData("Dispose")]
    [InlineData("Apply")]
    [InlineData("Cancel")]
    public void PopupUsesRealTouchAndRetiresCapturedTree(string action)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form { UseSystemDecorations = true };
        var picker = form.Controls.Add(new TimeRangePicker { PopupMode = true, Bounds = new(0, 0, 320, 44), Value = Night });
        var outside = form.Controls.Add(new Button { Bounds = new(0, 300, 160, 40) });
        var window = host.Show(form, 600, 400);
        int changes = 0;
        picker.ValueChanged += (_, _) => { Assert.False(picker.IsPopupOpen); changes++; };
        window.Input.Click(Opener(picker));
        var popup = Assert.IsType<TestPopupHost>(window.ActivePopup);
        popup.LayoutUntilStable();
        var view = Assert.Single(popup.Window.Controls);
        var fields = Fields(view);
        Assert.True(fields[0].Editor.Focused);
        void Tap(Control control)
        {
            var point = new Point(control.Left + control.Width / 2, control.Top + control.Height / 2);
            popup.Input.Touch(3, ControlSurfacePointerAction.Down, point);
            popup.Input.Touch(3, ControlSurfacePointerAction.Up, point);
        }
        Button Command(string name) => view.Controls.OfType<Button>().Single(b => b.Text == name);
        Tap(fields[1]);
        Assert.True(fields[1].Editor.Focused);
        Tap(Command("Clear"));
        Assert.Equal(default, picker.PendingValue);
        picker.ApplyPreset(Night);
        Tap(Command("Swap"));
        Assert.Equal(new TimeRange(Night.End, Night.Start), picker.PendingValue);
        Assert.Equal(0, changes);
        switch (action)
        {
            case "Escape": popup.Input.PressKey(Keys.Escape); break;
            case "Outside": window.Input.Click(outside); break;
            case "Hide": form.Hide(); break;
            case "Close": form.Close(); break;
            case "Dispose": picker.Dispose(); break;
            default: Tap(Command(action)); break;
        }
        Assert.True(popup.IsClosed);
        Assert.True(view.IsDisposed);
        Assert.Equal(action == "Apply" ? 1 : 0, changes);
        if (picker.IsDisposed) return;
        Assert.Equal(action == "Apply" ? new TimeRange(Night.End, Night.Start) : Night, picker.Value);
        Assert.Equal(picker.Value, picker.PendingValue);
        if (action is "Escape" or "Cancel" or "Apply") Assert.True(Opener(picker).Focused);
        if (action == "Outside") Assert.True(outside.Focused);
    }

    [Fact]
    public void ReopeningFromChangePreservesReplacementAndItsFocus()
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new TimeRangePicker { PopupMode = true };
        var window = host.Show(picker, 440, 48);
        Assert.True(picker.OpenPopup());
        var old = window.ActivePopup!;
        picker.ValueChanged += (_, _) => { Assert.True(picker.FocusEndpoint(true)); picker.Swap(); };
        picker.ApplyPreset(Night);
        Assert.True(picker.Confirm());
        Assert.True(old.IsClosed);
        var current = Assert.IsType<TestPopupHost>(window.ActivePopup);
        Assert.True(Fields(Assert.Single(current.Window.Controls))[1].Editor.Focused);
        Assert.Equal(new TimeRange(Night.End, Night.Start), picker.PendingValue);
        picker.Cancel();
        Assert.Equal(Night, picker.PendingValue);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InlineDraftRetiresWithOwnerEvenWithoutVisibilityPropagation(bool close)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var picker = form.Controls.Add(new TimeRangePicker { Value = Night });
        host.Show(form, 560, 320);
        Assert.True(picker.FocusEndpoint());
        host.Input.PressKey(Keys.Up);
        Assert.NotEqual(Night, picker.PendingValue);
        if (close) form.Close();
        else form.Hide();
        Assert.Equal(Night, picker.PendingValue);
    }

    [Fact]
    public void PopupCloseObserverCanRedirectFocusWithoutStaleRestoration()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var picker = form.Controls.Add(new TimeRangePicker { PopupMode = true, Bounds = new(0, 0, 440, 48) });
        var target = form.Controls.Add(new Button { Top = 80 });
        var window = host.Show(form, 540, 240);
        window.Input.Click(Opener(picker));
        window.ActivePopup!.Window.Closed += (_, _) => target.Select();
        picker.Cancel();
        Assert.True(target.Focused);
        Assert.Null(window.ActivePopup);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReenablingEmptyFieldsCannotResurrectDiscardedReadings(bool cancel)
    {
        using var host = ModernFormsTestHost.Create();
        var picker = new TimeRangePicker();
        var window = host.Show(picker, 480, 156);
        int changes = 0;
        picker.ValueChanged += (_, _) => changes++;
        picker.ApplyPreset(Night);
        if (cancel) picker.Cancel();
        else
        {
            picker.Clear();
            Assert.True(picker.Confirm());
        }
        Assert.True(picker.FocusEndpoint());
        window.Input.PressKey(Keys.Space);
        window.Input.PressKey(Keys.F6);
        window.Input.PressKey(Keys.Space);
        Assert.Equal(new TimeRange(TimeOnly.MinValue, TimeOnly.MinValue), picker.PendingValue);
        Assert.Equal(default, picker.Value);
        Assert.Equal(0, changes);
    }
}
