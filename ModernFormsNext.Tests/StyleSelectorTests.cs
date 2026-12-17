using System.Drawing;
using ModernFormsNext.Animations;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

[Collection(InputBindingCollectionTests.Name)]
public sealed class StyleSelectorTests
{
    private static readonly ResourceProperty<Control, SKColor> Background = new(
        nameof(Control.BackColor), static control => control.BackColor, static (control, value) => control.BackColor = value);

    [Fact]
    public void SpecificityAndDeclarationOrderResolveEachColorIndependently()
    {
        using var button = new Button
        {
            StyleRules = new StyleRuleSet(
                new StyleRule(typeof(Button), "priority") { BackgroundColor = SKColors.Orange },
                new StyleRule(null, "priority", "compact") { BackgroundColor = SKColors.Purple },
                new StyleRule(typeof(Button), "priority") { BackgroundColor = SKColors.Navy },
                new StyleRule(null, "priority") { BackgroundColor = SKColors.Lime, ForegroundColor = SKColors.Gold },
                new StyleRule(typeof(Label), "priority", "compact") { BackgroundColor = SKColors.Red })
        };

        Assert.True(button.SetStyleClass("priority", true));
        Assert.False(button.SetStyleClass("priority", true));
        Assert.False(button.HasStyleClass("Priority"));
        Assert.Equal(SKColors.Navy, button.BackColor);
        Assert.Equal(SKColors.Gold, button.ForeColor);

        Assert.True(button.SetStyleClass("compact", true));
        Assert.Equal(SKColors.Purple, button.BackColor);
        Assert.Equal(SKColors.Gold, button.ForeColor);
        Assert.True(button.SetStyleClass("compact", false));
        Assert.Equal(SKColors.Navy, button.BackColor);
    }

    [Fact]
    public void SelectorsFillUnsetStyleValuesAfterLocalWritesAndBeforeInheritance()
    {
        using var button = new Button { StyleRules = ColorRuleSet(SKColors.Navy) };
        button.Style.ParentStyle = new ControlStyle(null) { BackgroundColor = SKColors.Purple };
        button.SetStyleClass("primary", true);

        Assert.Null(button.Style.BackgroundColor);
        Assert.Equal(SKColors.Navy, button.BackColor);
        button.BackColor = SKColors.Black;
        Assert.Equal(SKColors.Black, button.BackColor);
        button.Style.BackgroundColor = null;
        Assert.Equal(SKColors.Navy, button.BackColor);

        button.SetStyleClass("primary", false);
        Assert.Equal(SKColors.Purple, button.BackColor);
        button.Style.ParentStyle!.BackgroundColor = null;
        Assert.Equal(Theme.ControlMidColor, button.BackColor);
        button.SetStyleClass("primary", true);
        button.StyleRules = null;
        Assert.Equal(Theme.ControlMidColor, button.BackColor);
    }

    [Fact]
    public void DynamicResourceKeepsLocalSetterAndCapturedFallbackBehavior()
    {
        using var parent = new Panel();
        using var other = new Panel();
        var button = parent.Controls.Add(new Button { StyleRules = ColorRuleSet(SKColors.Navy) });
        button.SetStyleClass("primary", true);
        var key = new object();
        parent.Resources[key] = SKColors.Orange;
        other.Resources[key] = SKColors.Purple;

        button.SetResourceReference(Background, key);
        Assert.Equal(SKColors.Orange, button.BackColor);
        button.BackColor = SKColors.Black;
        Assert.Equal(SKColors.Black, button.BackColor);
        parent.Resources[key] = SKColors.Gold;
        Assert.Equal(SKColors.Gold, button.BackColor);

        other.Controls.Add(button);
        Assert.Equal(SKColors.Purple, button.BackColor);
        button.SetStyleClass("primary", false);
        Assert.True(button.ClearResourceReference(nameof(Control.BackColor)));
        Assert.Equal(SKColors.Navy, button.Style.BackgroundColor);
        Assert.Equal(SKColors.Navy, button.BackColor);
    }

    [Fact]
    public void StateTransitionReadsExistingColorEndpoints()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var button = new Button
        {
            AnimationSchedulerOverride = harness.Scheduler,
            StyleRules = ColorRuleSet(SKColors.Red)
        };
        button.SetStyleClass("primary", true);
        button.StyleFocused.BackgroundColor = SKColors.Blue;
        button.StyleTransitions.Add(VisualState.Normal, VisualState.Focused,
            new VisualStateTransition { Duration = TimeSpan.FromMilliseconds(100), Easing = Easings.Linear });

        button.SetVisualFocus(true);
        harness.AdvanceAndTick(TimeSpan.FromMilliseconds(50));
        Assert.Equal(new SKColor(128, 0, 128), button.CurrentStyle.GetBackgroundColor());
        Assert.Equal(SKColors.Red, button.BackColor);
        harness.AdvanceAndTick(TimeSpan.FromMilliseconds(50));
        Assert.Same(button.StyleFocused, button.CurrentStyle);
        Assert.Equal(SKColors.Blue, button.CurrentStyle.GetBackgroundColor());
    }

    [Fact]
    public void FocusedAndDisabledSelectorsShareSpecificityAndPreserveLocalColors()
    {
        using var button = new Button
        {
            StyleRules = new StyleRuleSet(
                new StyleRule(typeof(Button), "primary") { BackgroundColor = SKColors.Navy },
                new StyleRule(typeof(Button), "primary") { State = VisualState.Focused, BackgroundColor = SKColors.Orange },
                new StyleRule(typeof(Button), "primary") { State = VisualState.Focused, BackgroundColor = SKColors.Red },
                new StyleRule(typeof(Button)) { State = VisualState.Disabled, ForegroundColor = SKColors.Gold },
                new StyleRule(null, "primary", "compact", "emphasis") { BackgroundColor = SKColors.Purple })
        };
        button.SetStyleClass("primary", true);
        button.SetVisualFocus(true);
        Assert.Equal(SKColors.Red, button.CurrentStyle.GetBackgroundColor());
        button.SetStyleClass("compact", true);
        button.SetStyleClass("emphasis", true);
        Assert.Equal(SKColors.Purple, button.CurrentStyle.GetBackgroundColor());

        button.SetStyleClass("emphasis", false);
        button.BackColor = SKColors.Black;
        Assert.Equal(SKColors.Black, button.CurrentStyle.GetBackgroundColor());
        button.StyleFocused.BackgroundColor = SKColors.Orange;
        Assert.Equal(SKColors.Orange, button.CurrentStyle.GetBackgroundColor());
        button.Enabled = false;
        Assert.Equal(SKColors.Gold, button.CurrentStyle.GetForegroundColor());
        button.StyleRules = null;
        Assert.NotEqual(SKColors.Gold, button.CurrentStyle.GetForegroundColor());
    }

    [Fact]
    public void HoverAndPressedSelectorsUseExistingInheritanceAndCompoundSpecificity()
    {
        using var button = new PointerButton {
            StyleRules = new StyleRuleSet(
                new StyleRule(typeof(Button)) { State = VisualState.Hover, ForegroundColor = SKColors.Gold },
                new StyleRule(typeof(Button)) { State = VisualState.Pressed, BackgroundColor = SKColors.Navy },
                new StyleRule(typeof(Button)) { State = VisualState.Pressed, AdditionalConditions = SelectorConditions.Focused, BackgroundColor = SKColors.Orange },
                new StyleRule(typeof(Button)) { State = VisualState.Pressed, AdditionalConditions = SelectorConditions.Focused | SelectorConditions.Hover, BackgroundColor = SKColors.Purple })
        };

        button.SimulatePointerEnter();
        Assert.Equal(VisualState.Hover, button.VisualState);
        Assert.Equal(SKColors.Gold, button.CurrentStyle.GetForegroundColor());
        button.SetKeyboardVisualPressed(true);
        Assert.Equal(SKColors.Navy, button.CurrentStyle.GetBackgroundColor());
        Assert.Equal(SKColors.Gold, button.CurrentStyle.GetForegroundColor());

        button.SetVisualFocus(true);
        Assert.Equal(VisualState.Pressed, button.VisualState);
        Assert.Equal(SKColors.Purple, button.CurrentStyle.GetBackgroundColor());
        button.SimulatePointerLeave();
        Assert.Equal(SKColors.Orange, button.CurrentStyle.GetBackgroundColor());
        button.SetVisualFocus(false);
        Assert.Equal(SKColors.Navy, button.CurrentStyle.GetBackgroundColor());
    }

    [Fact]
    public void HoverSelectorStopsApplyingWhenPointerLeavesWhilePressed()
    {
        using var button = new PointerButton();
        var originalPressedColor = button.StylePressed.GetForegroundColor();
        button.StyleRules = new StyleRuleSet(
            new StyleRule(typeof(Button)) { State = VisualState.Hover, ForegroundColor = SKColors.Gold });

        button.SimulatePointerEnter();
        Assert.Equal(SKColors.Gold, button.CurrentStyle.GetForegroundColor());
        button.SetKeyboardVisualPressed(true);
        Assert.Equal(SKColors.Gold, button.CurrentStyle.GetForegroundColor());

        button.SimulatePointerLeave();
        Assert.Equal(VisualState.Pressed, button.VisualState);
        Assert.Equal(originalPressedColor, button.CurrentStyle.GetForegroundColor());
        button.StyleHover.ForegroundColor = SKColors.Purple;
        Assert.Equal(SKColors.Purple, button.CurrentStyle.GetForegroundColor());

        button.StyleHover.ForegroundColor = null;
        button.SimulatePointerEnter();
        Assert.Equal(SKColors.Gold, button.CurrentStyle.GetForegroundColor());
    }

    [Fact]
    public void CompoundRematchSettlesAnExistingPressedTransition()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var button = new Button {
            AnimationSchedulerOverride = harness.Scheduler,
            StyleRules = new StyleRuleSet(
                new StyleRule(typeof(Button)) { BackgroundColor = SKColors.Red },
                new StyleRule(typeof(Button)) { State = VisualState.Pressed, BackgroundColor = SKColors.Blue },
                new StyleRule(typeof(Button)) { State = VisualState.Pressed, AdditionalConditions = SelectorConditions.Focused, BackgroundColor = SKColors.Navy })
        };
        button.StyleTransitions.Add(VisualState.Normal, VisualState.Pressed,
            new VisualStateTransition { Duration = TimeSpan.FromMilliseconds(100), Easing = Easings.Linear });

        button.SetKeyboardVisualPressed(true);
        harness.AdvanceAndTick(TimeSpan.FromMilliseconds(50));
        Assert.Equal(new SKColor(128, 0, 128), button.CurrentStyle.GetBackgroundColor());
        button.SetVisualFocus(true);
        Assert.Equal(SKColors.Navy, button.CurrentStyle.GetBackgroundColor());
        harness.AdvanceAndTick(TimeSpan.FromMilliseconds(100));
        Assert.Same(button.StylePressed, button.CurrentStyle);
        Assert.Equal(SKColors.Navy, button.CurrentStyle.GetBackgroundColor());

        using var panel = new Panel { StyleRules = button.StyleRules };
        panel.SetKeyboardVisualPressed(true);
        Assert.Equal(VisualState.Normal, panel.VisualState);
    }

    [Fact]
    public void InactiveStateRuleChangeDoesNotInvalidateTheNormalStyle()
    {
        using var root = new VisibleRoot { Size = new Size(80, 40) };
        var button = root.Controls.Add(new Button
        {
            StyleRules = new StyleRuleSet(
                new StyleRule(typeof(Button), "priority") { State = VisualState.Disabled, BackgroundColor = SKColors.Navy })
        });
        root.CreateControl();
        uint revision = button.RenderContentRevision;
        button.SetStyleClass("priority", true);
        Assert.Equal(revision, button.RenderContentRevision);

        button.Enabled = false;
        Assert.Equal(SKColors.Navy, button.CurrentStyle.GetBackgroundColor());
        Assert.NotEqual(revision, button.RenderContentRevision);
    }

    [Fact]
    public void StateSelectorChangeRetiresAnActiveTransitionTarget()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var button = new Button
        {
            AnimationSchedulerOverride = harness.Scheduler,
            StyleRules = new StyleRuleSet(
                new StyleRule(typeof(Button)) { BackgroundColor = SKColors.Red },
                new StyleRule(typeof(Button), "primary") { State = VisualState.Focused, BackgroundColor = SKColors.Blue })
        };
        button.SetStyleClass("primary", true);
        button.StyleTransitions.Add(VisualState.Normal, VisualState.Focused,
            new VisualStateTransition { Duration = TimeSpan.FromMilliseconds(100), Easing = Easings.Linear });

        button.SetVisualFocus(true);
        harness.AdvanceAndTick(TimeSpan.FromMilliseconds(50));
        Assert.Equal(new SKColor(128, 0, 128), button.CurrentStyle.GetBackgroundColor());
        button.SetStyleClass("primary", false);
        harness.AdvanceAndTick(TimeSpan.FromMilliseconds(100));
        Assert.Same(button.StyleFocused, button.CurrentStyle);
        Assert.Equal(SKColors.Red, button.CurrentStyle.GetBackgroundColor());
    }

    [Fact]
    public void ClassChangeRepaintsSelectedControlAndKeepsSiblingCache()
    {
        var rules = ColorRuleSet(SKColors.Navy);
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var first = root.Controls.Add(new Control { StyleRules = rules, Bounds = new Rectangle(4, 4, 12, 12) });
        var sibling = root.Controls.Add(new Control { StyleRules = rules, Bounds = new Rectangle(26, 4, 12, 12) });
        root.CreateControl();
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);
        root.PaintChildren(args);
        SKColor siblingColor = bitmap.GetPixel(29, 8);
        var siblingRevision = sibling.CachedPixelRevision;

        Assert.True(first.SetStyleClass("primary", true));
        Assert.True(first.NeedsPaint);
        Assert.False(sibling.NeedsPaint);
        root.PaintChildren(args);

        Assert.Equal(SKColors.Navy, bitmap.GetPixel(8, 8));
        Assert.Equal(siblingColor, bitmap.GetPixel(29, 8));
        Assert.Equal(siblingRevision, sibling.CachedPixelRevision);
    }

    [Fact]
    public void SelectorChangeRepaintsCachedChildWithInheritedStyle()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var parent = root.Controls.Add(new Control { StyleRules = ColorRuleSet(SKColors.Navy), Size = root.Size });
        var child = parent.Controls.Add(new Control { Bounds = new Rectangle(4, 4, 12, 12) });
        child.Style.ParentStyle = parent.Style;
        root.CreateControl();
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);
        root.PaintChildren(args);
        Assert.NotEqual(SKColors.Navy, bitmap.GetPixel(8, 8));

        parent.SetStyleClass("primary", true);
        root.PaintChildren(args);

        Assert.Equal(SKColors.Navy, child.BackColor);
        Assert.Equal(SKColors.Navy, bitmap.GetPixel(8, 8));
    }

    private static StyleRuleSet ColorRuleSet(SKColor background) =>
        new(new StyleRule(typeof(Control), "primary") { BackgroundColor = background });

    private sealed class PointerButton : Button
    {
        internal void SimulatePointerEnter() => OnMouseEnter(new MouseEventArgs(MouseButtons.None, 0, 0, 0, Point.Empty));
        internal void SimulatePointerLeave() => OnMouseLeave(EventArgs.Empty);
    }

    private sealed class VisibleRoot : Control
    {
        public override bool Visible { get => true; set { } }
    }
}
