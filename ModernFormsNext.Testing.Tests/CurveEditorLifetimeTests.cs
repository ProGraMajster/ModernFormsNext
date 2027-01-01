using System.Collections;
using System.Drawing;
using System.Runtime.CompilerServices;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Platform;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class CurveEditorLifetimeTests
{
    private static readonly Point Center = new(200, 120);

    [Theory]
    [InlineData("model")]
    [InlineData("view")]
    [InlineData("selection")]
    [InlineData("accessible")]
    [InlineData("dispose")]
    public void InterruptingDragCannotOverwriteNestedMutation(string route)
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor();
        host.Show(editor, 400, 240);
        var initial = editor.Curve;
        var replacement = initial.Move(1, 0, .9);
        var point = editor.AccessibilityObject.GetChild(0)!;
        int commits = 0;
        editor.CurveChanged += (_, _) => commits++;
        host.Input.PointerDown(Center);
        bool first = true;
        editor.Invalidated += (_, _) =>
        {
            if (!first || editor.Capture) return;
            first = false;
            if (route == "dispose") editor.Dispose();
            else if (route == "view") editor.Zoom = 5;
            else if (route == "selection") editor.SelectedPoint = null;
            else editor.Curve = replacement;
        };
        switch (route)
        {
            case "view": editor.Zoom = 2; break;
            case "selection": editor.SelectedPoint = editor.Points[1]; break;
            case "accessible": Assert.False(point.PerformAction(AccessibleActions.SetValue, "0,0.2")); break;
            default: editor.Curve = initial.Move(1, 0, .2); break;
        }
        Assert.False(first);
        Assert.False(editor.Capture);
        if (route == "view") Assert.Equal(5, editor.Zoom);
        if (route == "selection") Assert.Null(editor.SelectedPoint);
        bool replaced = route is "model" or "accessible";
        Assert.Same(replaced ? replacement : initial, editor.Curve);
        Assert.Equal(replaced ? 1 : 0, commits);
    }

    [Theory]
    [InlineData(MouseButtons.Right)]
    [InlineData(MouseButtons.Middle)]
    public void OtherButtonReleaseDoesNotFinishLeftDrag(MouseButtons button)
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor();
        host.Show(editor, 400, 240);
        host.Input.PointerDown(Center);
        host.Input.PointerDown(Center, button);
        host.Input.PointerUp(Center, button);
        Assert.True(editor.Capture);
        host.Input.PointerUp(Center);
        Assert.Equal(3, editor.Points.Count);
        Assert.False(editor.Capture);
    }

    [Theory]
    [InlineData("labels")]
    [InlineData("rtl")]
    [InlineData("resize")]
    [InlineData("dpi")]
    public void GeometryRetiresPreviewImmediately(string change)
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor();
        var window = host.Show(editor, 400, 240);
        var saved = editor.Curve;
        host.Input.PointerDown(Center);
        switch (change)
        {
            case "labels": editor.ShowLabels = true; break;
            case "rtl": editor.RightToLeft = RightToLeft.Yes; break;
            case "resize": host.Resize(500, 300); break;
            case "dpi": window.SetRenderScale(2.25); break;
        }
        Assert.False(editor.Capture);
        host.Input.PointerUp(Center);
        Assert.Same(saved, editor.Curve);
    }

    [Fact]
    public void PointerFailureSurvivesThrowingCleanup()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor();
        host.Show(editor, 400, 240);
        host.Input.PointerDown(Center);
        var failure = new InvalidOperationException("pointer");
        editor.MouseMove += (_, _) => throw failure;
        bool armed = true;
        editor.Invalidated += (_, _) =>
        {
            if (armed && !editor.Capture) { armed = false; throw new ApplicationException("cleanup"); }
        };
        var ex = Record.Exception(() => host.Input.Move(new Point(220, 90)));
        Assert.False(armed);
        Assert.Same(failure, ex is AggregateException aggregate ? aggregate.InnerExceptions[0] : ex);
        Assert.False(editor.Capture);
    }

    [Theory]
    [InlineData("down")]
    [InlineData("move")]
    [InlineData("up")]
    public void FailedPointerCallbackLeavesReplacementGestureAlone(string route)
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor();
        host.Show(editor, 400, 240);
        var replacement = new Point(110, 90);
        bool entered = false;
        void Replace(object? sender, MouseEventArgs e)
        {
            if (entered) return;
            entered = true;
            editor.Curve = editor.Curve.Move(1, 0, .2);
            host.Input.PointerDown(replacement);
            throw new InvalidOperationException("outer");
        }
        if (route == "down") editor.MouseDown += Replace;
        else host.Input.PointerDown(Center);
        if (route == "move") editor.MouseMove += Replace;
        if (route == "up") editor.MouseUp += Replace;
        Assert.Throws<InvalidOperationException>(() =>
        {
            if (route == "down") host.Input.PointerDown(Center);
            if (route == "move") host.Input.Move(new Point(220, 105));
            if (route == "up") host.Input.PointerUp(Center);
        });
        Assert.True(editor.Capture);
        host.Input.PointerUp(replacement);
        Assert.Equal(3, editor.Points.Count);
        Assert.InRange(editor.Points[1].X, .24, .27);
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("ancestor")]
    [InlineData("sensitive")]
    [InlineData("protected")]
    [InlineData("throw")]
    public void RetainedPeersRecheckPrivacyOnEveryAccess(string policy)
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new PrivacyPanel();
        var editor = panel.Controls.Add(new CurveEditor { AccessibleName = "Opacity" });
        host.Show(panel);
        var root = editor.AccessibilityObject;
        var child = root.GetChild(0)!;
        Assert.Equal("0,0", child.Value);
        if (policy == "hidden") editor.AccessibilityView = AccessibilityView.Hidden;
        else if (policy == "ancestor") panel.AccessibilityView = AccessibilityView.Hidden;
        else panel.Policy = policy;
        Assert.Equal(0, root.GetChildCount());
        Assert.Null(root.GetSelected());
        foreach (var peer in new[] { root, child })
        {
            Assert.Null(peer.Name);
            Assert.Null(peer.Value);
            Assert.True(peer.Bounds.IsEmpty);
            Assert.Equal(AccessibleActions.None, peer.SupportedActions);
            Assert.False(peer.PerformAction(AccessibleActions.SetValue, "0,0.4"));
        }
        panel.Policy = "";
    }

    private sealed class PrivacyPanel : Panel
    {
        public string Policy = "";
        protected override AccessibleObject CreateAccessibilityInstance() => new Peer(this);
        private sealed class Peer(PrivacyPanel owner) : ControlAccessibleObject(owner)
        {
            public override bool IsSensitive => ((PrivacyPanel)Owner!).Policy switch
            {
                "throw" => throw new InvalidOperationException("classification"),
                "sensitive" => true,
                _ => false
            };
            public override AccessibleStates State => ((PrivacyPanel)Owner!).Policy == "protected" ? AccessibleStates.Protected : base.State;
        }
    }

    [Fact]
    public void EqualCountReplacementRetiresOldPeerAndAnnouncesReorder()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor();
        host.Show(editor);
        var root = editor.AccessibilityObject;
        var old = root.GetChild(0)!;
        int changes = 0;
        root.ClientNotification += (_, e) => { if (e.EventId == AccessibleEvents.Reorder) changes++; };
        editor.Curve = new([new(4, 0, 1), new(2, 1, 0)]);
        Assert.Equal(1, changes);
        Assert.Null(old.Name);
        Assert.Null(old.Value);
        Assert.Null(old.Parent);
        var same = root.GetChild(1);
        editor.Curve = new([new(2, 0, 1), new(4, 1, 0)]);
        Assert.Equal(2, changes);
        Assert.Same(same, root.GetChild(0));
    }

    [Fact]
    public void AccessibleActionCannotClaimSuccessAfterCallbackRetiresTarget()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor();
        host.Show(editor);
        var peer = editor.AccessibilityObject.GetChild(1)!;
        editor.CurveChanged += (_, _) => editor.Enabled = false;
        Assert.False(peer.PerformAction(AccessibleActions.SetValue, "1,0.5"));
        Assert.Equal(AccessibleActions.None, peer.SupportedActions);
        Assert.False(peer.PerformAction(AccessibleActions.Increment));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HistogramCopyYieldsToReentrantAssignment(bool onCount)
    {
        using var editor = new CurveEditor();
        editor.Histogram = new Bins(onCount, () => editor.Histogram = [.8]);
        Assert.Equal(.8, Assert.Single(editor.Histogram!));
        editor.Histogram = new Bins(onCount, editor.Dispose);
        Assert.Equal(.8, Assert.Single(editor.Histogram!));
    }

    private sealed class Bins(bool onCount, Action callback) : IReadOnlyList<double>
    {
        public double this[int index] => .4;
        public int Count { get { if (onCount) callback(); return 1; } }
        public IEnumerator<double> GetEnumerator()
        {
            if (!onCount) callback();
            yield return .4;
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public void SurfaceUnmountAndAncestorHideReleasePaletteSubscription()
    {
        using var host = ModernFormsTestHost.Create();
        var reference = Detach(host);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(reference.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Detach(ModernFormsTestHost host)
    {
        var parent = new Panel();
        var editor = parent.Controls.Add(new CurveEditor());
        int invalidations = 0;
        editor.Invalidated += (_, _) => invalidations++;
        void Verify(bool subscribed, double scale)
        {
            int before = invalidations;
            host.Services.Settings.SetPreferences(new PlatformColorValues { ContrastPreference = ColorContrastPreference.High }, scale);
            Assert.Equal(subscribed, invalidations > before);
        }
        using (var surface = new SkiaControlSurface(parent))
        {
            Verify(true, 1);
            parent.Visible = false;
            Verify(false, 1.25);
            parent.Visible = true;
            Verify(true, 1.5);
        }
        Verify(false, 2);
        return new WeakReference(editor);
    }

    [Fact]
    public void FocusRedirectAndNestedSelectionCannotAuthorizeAnObsoleteAction()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        var button = panel.Controls.Add(new Button { Left = 350 });
        var editor = panel.Controls.Add(new CurveEditor());
        host.Show(panel);
        Assert.True(host.Input.Focus(button));
        var point = editor.AccessibilityObject.GetChild(1)!;
        editor.GotFocus += (_, _) => button.Select();
        Assert.False(point.PerformAction(AccessibleActions.Focus));
        Assert.Same(button, host.FocusedControl);
        Assert.Equal(1, editor.SelectedPoint!.Value.Id);
        editor.SelectedPointChanged += (_, _) => editor.SelectedPoint = null;
        Assert.False(point.PerformAction(AccessibleActions.SetValue, "1,0.25"));
        Assert.Null(editor.SelectedPoint);
    }

    [Fact]
    public void CancellationObserverCanStartAnIndependentDrag()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor();
        host.Show(editor, 400, 240);
        host.Input.PointerDown(Center);
        bool armed = true;
        var next = new Point(110, 90);
        editor.Invalidated += (_, _) =>
        {
            if (!armed || editor.Capture) return;
            armed = false;
            host.Input.PointerDown(next);
        };
        var saved = editor.Curve;
        editor.Curve = saved.Move(1, 0, .8);
        Assert.True(editor.Capture);
        Assert.Same(saved, editor.Curve);
        host.Input.PointerUp(next);
        Assert.Equal(3, editor.Points.Count);
        Assert.InRange(editor.Points[1].X, .24, .27);
    }
}
