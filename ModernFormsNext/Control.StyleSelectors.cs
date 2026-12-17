using System.ComponentModel;
using ModernFormsNext.Animations;
using ModernFormsNext.Layout;

namespace ModernFormsNext;

public partial class Control
{
    private static readonly int s_styleRulesProperty = PropertyStore.CreateKey();
    private static readonly int s_styleClassesProperty = PropertyStore.CreateKey();
    private bool hasStateSelectorValues;

    /// <summary>Gets or sets the code-first selector rules applied to this control.</summary>
    /// <remarks>
    /// Assign a shared rule set to each participating control on the UI thread. Matching declarations
    /// fill unset colors before style inheritance. Optional state rules fill the matching visual-state style.
    /// Explicit color values and the existing dynamic resource writes take priority over selectors.
    /// Use a per-instance style when overriding <see cref="Style"/> on a custom control.
    /// </remarks>
    /// <example>
    /// <code>
    /// var button = new Button();
    /// button.StyleRules = new StyleRuleSet(
    ///     new StyleRule(typeof(Button), "primary") { BackgroundColor = SkiaSharp.SKColors.Navy });
    /// button.SetStyleClass("primary", true);
    /// </code>
    /// </example>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public StyleRuleSet? StyleRules
    {
        get => (StyleRuleSet?)Properties.GetObject(s_styleRulesProperty);
        set
        {
            ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
            if (ReferenceEquals(StyleRules, value))
                return;

            if (value is null)
                Properties.RemoveObject(s_styleRulesProperty);
            else
                Properties.SetObject(s_styleRulesProperty, value);
            RefreshSelectorColors();
        }
    }

    /// <summary>Tests whether this control has the named style class.</summary>
    /// <param name="name">The ordinal, case-sensitive class name.</param>
    /// <returns>True when the class is present.</returns>
    public bool HasStyleClass(string name)
    {
        StyleRule.VerifyClassName(name, nameof(name));
        return StyleClasses?.Contains(name) == true;
    }

    /// <summary>Adds or removes a style class, rematching rules for this control on the UI thread.</summary>
    /// <param name="name">The nonempty, case-sensitive class name without whitespace.</param>
    /// <param name="present">True to add the class, false to remove it.</param>
    /// <returns>True when membership changed.</returns>
    public bool SetStyleClass(string name, bool present)
    {
        ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
        StyleRule.VerifyClassName(name, nameof(name));
        HashSet<string>? classes = StyleClasses;
        bool changed;
        if (present)
        {
            if (classes is null)
            {
                classes = new(StringComparer.Ordinal);
                Properties.SetObject(s_styleClassesProperty, classes);
            }
            changed = classes.Add(name);
        }
        else
        {
            changed = classes?.Remove(name) == true;
            if (changed && classes!.Count == 0)
                Properties.RemoveObject(s_styleClassesProperty);
        }

        if (changed && StyleRules is not null)
            RefreshSelectorColors();
        return changed;
    }

    private HashSet<string>? StyleClasses => (HashSet<string>?)Properties.GetObject(s_styleClassesProperty);

    private void RefreshSelectorColors()
    {
        var rules = StyleRules;
        var colors = rules?.ResolveColors(GetType(), StyleClasses) ?? default;
        ControlStyle style = Style;
        bool invalidate = style.SetSelectorColors(colors.BackgroundColor, colors.ForegroundColor);
        if (invalidate)
            MarkSelectorStyleDependentsDirty(style);

        if (rules?.HasStateRules == true || hasStateSelectorValues) {
            var hover = RefreshStateSelector(StyleHover, VisualState.Hover, IsHovering ? rules : null,
                style, GetSelectorConditions(VisualState.Hover));
            var focused = RefreshStateSelector(StyleFocused, VisualState.Focused, rules, style);
            var disabled = RefreshStateSelector(StyleDisabled, VisualState.Disabled, rules, style);
            // Creating the pressed style would opt an ordinary input surface into
            // activation visuals. Apply selectors to controls that already track press.
            var pressed = ShouldTrackActivationVisualState()
                ? RefreshStateSelector(StylePressed, VisualState.Pressed, rules, style, GetSelectorConditions(VisualState.Pressed)) : default;
            hasStateSelectorValues = rules?.HasStateRules == true;
            invalidate |= hover.Descendants || pressed.Descendants || focused.Descendants || disabled.Descendants;
            if ((currentVisualState == VisualState.Hover && hover.Style) ||
                (currentVisualState == VisualState.Pressed && (pressed.Style || hover.Style)) ||
                (currentVisualState == VisualState.Focused && focused.Style) ||
                (currentVisualState == VisualState.Disabled && disabled.Style)) {
                if (transitionStyle is not null)
                    RefreshVisualStateAfterThemeChange();
                invalidate = true;
            }
        }

        if (invalidate)
            Invalidate();
    }

    private (bool Style, bool Descendants) RefreshStateSelector(
        ControlStyle stateStyle, VisualState state, StyleRuleSet? rules, ControlStyle local,
        SelectorConditions conditions = SelectorConditions.None)
    {
        var colors = rules?.ResolveColors(GetType(), StyleClasses, state, conditions) ?? default;
        if (!stateStyle.SetSelectorColors(colors.BackgroundColor, colors.ForegroundColor, local))
            return default;

        return (true, MarkSelectorStyleDependentsDirty(stateStyle));
    }

    private SelectorConditions GetSelectorConditions(VisualState state)
    {
        if (!Enabled || (state == VisualState.Hover && !IsHovering) ||
            (state == VisualState.Pressed && !pointerPressed && !keyboardPressed))
            return SelectorConditions.None;

        var conditions = SelectorConditions.None;
        if (hasVisualFocus || Focused)
            conditions |= SelectorConditions.Focused;
        if (IsHovering)
            conditions |= SelectorConditions.Hover;
        if (pointerPressed || keyboardPressed)
            conditions |= SelectorConditions.Pressed;
        return conditions;
    }

    private bool RefreshInteractionStateSelectors(VisualState state)
    {
        if (StyleRules is not { RequiresInteractionRematch: true } rules)
            return false;

        // Pressed inherits the hover style. When the pointer leaves, clear the
        // selector values from that node while preserving its explicit colors.
        if (state is not (VisualState.Hover or VisualState.Pressed))
            return false;

        ControlStyle style = Style;
        var hover = RefreshStateSelector(StyleHover, VisualState.Hover, IsHovering ? rules : null,
            style, GetSelectorConditions(VisualState.Hover));
        if (state == VisualState.Hover)
            return hover.Style;
        var pressed = RefreshStateSelector(StylePressed, VisualState.Pressed, rules, style, GetSelectorConditions(state));
        return hover.Style || pressed.Style;
    }

    // A descendant can borrow a style through its existing style-parent chain.
    private bool MarkSelectorStyleDependentsDirty(ControlStyle style)
    {
        if (Properties.GetObject(s_controlsCollectionProperty) is not ControlCollection children)
            return false;

        bool changed = false;
        foreach (Control child in children.GetAllControls().ToArray())
        {
            if (!ReferenceEquals(child.Parent, this) || child.IsDisposed || child.Disposing)
                continue;

            if (child.Style.IncludesStyleNode(style) || child.CurrentStyle.IncludesStyleNode(style)) {
                child.MarkRenderContentDirty();
                changed = true;
            }
            changed |= child.MarkSelectorStyleDependentsDirty(style);
        }
        return changed;
    }
}
