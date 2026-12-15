using ModernFormsNext.Animations;
using ModernFormsNext.Drawing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class PropertyValuePrecedenceTests
{
    private static readonly ResourceProperty<Control, SKColor> Background = new(
        nameof(Control.BackColor), static control => control.BackColor, static (control, value) => control.BackColor = value);

    [Fact]
    public void NormalColorFacadeWritesOneStyleSlotAndClearingRevealsItsStyleParent()
    {
        using var owner = new Panel();
        using var control = new Button();
        owner.Style.BackgroundColor = SKColors.Orange;
        owner.Controls.Add(control);
        var parentStyle = new ControlStyle(null) { BackgroundColor = SKColors.Purple };
        control.Style.ParentStyle = parentStyle;

        Assert.Equal(SKColors.Purple, control.BackColor);
        control.BackColor = SKColors.Blue;

        Assert.Equal(SKColors.Blue, control.Style.BackgroundColor);
        Assert.Equal(SKColors.Blue, control.BackColor);
        control.Style.BackgroundColor = null;

        Assert.Equal(SKColors.Purple, control.BackColor);
        parentStyle.BackgroundColor = null;
        Assert.Equal(Theme.ControlMidColor, control.BackColor);
    }

    [Fact]
    public void DynamicResourceReappliesTheClrSetterThroughScopeChangesAndClearRestoresCapturedValue()
    {
        using var parent = new Panel();
        using var nextParent = new Panel();
        using var control = new Button { BackColor = SKColors.Black };
        var key = new object();
        parent.Resources[key] = SKColors.Orange;
        nextParent.Resources[key] = SKColors.Purple;
        parent.Controls.Add(control);
        control.SetResourceReference(Background, key);
        Assert.Equal(SKColors.Orange, control.BackColor);

        control.Resources[key] = SKColors.Green;
        Assert.Equal(SKColors.Green, control.Style.BackgroundColor);
        control.BackColor = SKColors.Blue;
        Assert.Equal(SKColors.Blue, control.BackColor);
        control.Resources[key] = SKColors.Red;
        Assert.Equal(SKColors.Red, control.BackColor);

        control.Resources.Remove(key);
        nextParent.Controls.Add(control);
        Assert.Equal(SKColors.Purple, control.BackColor);
        Assert.True(control.ClearResourceReference(nameof(Control.BackColor)));
        Assert.Equal(SKColors.Black, control.BackColor);
        nextParent.Resources[key] = SKColors.Yellow;
        Assert.Equal(SKColors.Black, control.BackColor);
    }

    [Fact]
    public void SelectedStateAndTransitionResolvePresentationWhileExplicitBrushTakesPriority()
    {
        using var harness = new AnimationSchedulerTestHarness();
        using var control = new Button { AnimationSchedulerOverride = harness.Scheduler, BackColor = SKColors.Red };
        control.Style.BackgroundBrush = new SolidColorBrush(SKColors.Red);
        control.StyleFocused.BackgroundColor = SKColors.Blue;
        control.StyleFocused.BackgroundBrush = new SolidColorBrush(SKColors.Blue);
        var explicitBrush = new SolidColorBrush(SKColors.Green);
        control.BackgroundBrush = explicitBrush;
        control.StyleTransitions.Add(VisualState.Normal, VisualState.Focused,
            new VisualStateTransition { Duration = TimeSpan.FromMilliseconds(100), Easing = Easings.Linear });

        control.SetVisualFocus(true);
        harness.AdvanceAndTick(TimeSpan.FromMilliseconds(50));

        Assert.Equal(VisualState.Focused, control.VisualState);
        Assert.Equal(new SKColor(128, 0, 128), control.CurrentStyle.GetBackgroundColor());
        Assert.Equal(SKColors.Red, control.BackColor);
        Assert.Same(explicitBrush, control.EffectiveBackgroundBrush);

        control.BackgroundBrush = null;
        Assert.Equal(new SKColor(128, 0, 128), Assert.IsType<SolidColorBrush>(control.EffectiveBackgroundBrush).Color);
        harness.AdvanceAndTick(TimeSpan.FromMilliseconds(50));
        Assert.Same(control.StyleFocused, control.CurrentStyle);
        Assert.Equal(SKColors.Blue, Assert.IsType<SolidColorBrush>(control.EffectiveBackgroundBrush).Color);
    }

    [Fact]
    public void StateMetricsHaveTheirOwnFallbackAndDoNotWritePersistentPadding()
    {
        using var control = new Button { Padding = new Padding(3), Opacity = 0.6f, TranslationX = 7f };
        control.Style.Padding = new Padding(5);
        control.StyleFocused.Padding = new Padding(8);
        control.StyleFocused.Opacity = 0.5f;
        control.StyleFocused.TranslationX = 2f;

        Assert.Equal(new Padding(5), control.PresentationPadding);
        control.SetVisualFocus(true);

        Assert.Equal(new Padding(3), control.Padding);
        Assert.Equal(new Padding(8), control.PresentationPadding);
        Assert.Equal(0.3f, control.EffectiveOpacity, 4);
        Assert.Equal(9f, control.EffectiveTranslationX);

        control.StyleFocused.Padding = null;
        Assert.Equal(new Padding(5), control.PresentationPadding);
        control.Style.Padding = null;
        Assert.Equal(new Padding(3), control.PresentationPadding);
    }

    [Fact]
    public void TypefaceAtNearerStyleMasksInheritedTextEffectsButSizeResolvesSeparately()
    {
        var parent = new ControlStyle(null) { TextFont = new Font("sans-serif", 18, FontStyle.Underline) };
        var child = new ControlStyle(parent) { Font = Theme.UIFont };
        Assert.Same(Theme.UIFont, child.GetFont());
        Assert.Equal(FontStyle.Regular, child.GetFontStyle() & FontStyle.Underline);
        Assert.Equal(18, child.GetFontSize());

        child.TextFont = new Font("sans-serif", 14, FontStyle.Bold | FontStyle.Strikeout);
        child.FontSize = 21;
        Assert.Equal(FontStyle.Bold | FontStyle.Strikeout, child.GetFontStyle());
        Assert.Equal(21, child.GetFontSize());
        child.FontSize = null;
        Assert.Equal(14, child.GetFontSize());
    }
}
