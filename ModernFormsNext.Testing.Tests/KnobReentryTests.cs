using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.DataBinding;
using Xunit;
using static ModernFormsNext.ControlSurfacePointerAction;

namespace ModernFormsNext.Testing.Tests;

public sealed class KnobReentryTests
{
    private sealed class Source { public decimal Amount { get; set; } }

    public static IEnumerable<object[]> Interruptions()
    {
        foreach (bool surface in new[] { true, false })
            foreach (string origin in new[] { "code", "pointer", "accessibility" })
                foreach (string action in new[] { "replace", "hide", "disable", "reparent", "dispose", "throw", "new gesture" })
                    yield return [surface, origin, action];
    }

    [Theory]
    [MemberData(nameof(Interruptions))]
    public void MountedInvalidationCannotPublishLateChanges(bool surface, string origin, string action)
    {
        using var host = ModernFormsTestHost.Create();
        using var root = new Panel { BindingContext = new BindingContext() };
        var knob = root.Controls.Add(new Knob { Size = new(160, 160), Maximum = 360, SweepAngle = 360 });
        using var touch = surface ? new SkiaControlSurface(root) : null;
        touch?.Resize(320, 240);
        using var form = surface ? null : new Form { UseSystemDecorations = true };
        form?.Controls.Add(root);
        root.Dock = DockStyle.Fill;
        var window = form is null ? null : host.Show(form, 320, 240);
        window?.LayoutUntilStable();
        void Send(ControlSurfacePointerAction kind, int x, int y)
        {
            if (touch is not null) touch.ProcessPointer(7, kind, x, y);
            else window!.Input.Touch(7, kind, new Point(x + form!.DisplayRectangle.Left, y + form.DisplayRectangle.Top));
        }
        var source = new Source();
        knob.DataBindings.Add(nameof(Knob.Value), source, nameof(Source.Amount), true, DataSourceUpdateMode.OnPropertyChanged);
        var events = new List<string>();
        var peer = knob.AccessibilityObject;
        peer.ClientNotification += (_, e) => {
            if (e.EventId == AccessibleEvents.ValueChange) events.Add($"announce {knob.Value:0}");
        };
        knob.ValueChanged += (_, _) => events.Add($"change {knob.Value:0}");
        knob.ValueCommitted += (_, _) => events.Add($"commit {knob.Value:0}");
        bool entered = false;
        var failure = new InvalidOperationException("interrupted");
        knob.Invalidated += (_, _) =>
        {
            if (entered || knob.Value != 90) return;
            entered = true;
            events.Add("invalidate");
            switch (action)
            {
                case "replace": knob.Value = 41; break;
                case "hide": knob.Visible = false; knob.Visible = true; break;
                case "disable": knob.Enabled = false; knob.Enabled = true; break;
                case "reparent": root.Controls.Remove(knob); root.Controls.Add(knob); break;
                case "dispose": knob.Dispose(); break;
                case "throw": throw failure;
                case "new gesture": Send(Down, 140, 80); break;
            }
        };
        void Edit()
        {
            if (origin == "code") knob.Value = 90;
            else if (origin == "accessibility") peer.PerformAction(AccessibleActions.SetValue, 90d);
            else
            {
                Send(Down, 140, 80);
                Assert.True(knob.Capture);
                Send(Move, 80, 140);
            }
        }
        if (action == "throw") Assert.Same(failure, Assert.Throws<InvalidOperationException>(Edit));
        else Edit();
        Assert.True(entered);
        Assert.Equal(action == "new gesture", knob.Capture);
        var expected = new List<string> { "change 90", "announce 90", "invalidate" };
        if (action == "replace") expected.AddRange(["change 41", "announce 41"]);
        if (action == "new gesture")
        {
            Send(Move, 80, 140);
            expected.AddRange(["change 180", "announce 180", "commit 180"]);
        }
        Send(Up, 80, 140);
        Assert.Equal(expected, events);
        Assert.Equal(action == "replace" ? 41 : action == "new gesture" ? 180 : 90, source.Amount);
        Assert.False(knob.Capture);
    }
}
