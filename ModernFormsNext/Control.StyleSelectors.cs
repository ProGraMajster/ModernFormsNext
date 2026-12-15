using System.ComponentModel;
using ModernFormsNext.Layout;

namespace ModernFormsNext;

public partial class Control
{
    private static readonly int s_styleRulesProperty = PropertyStore.CreateKey();
    private static readonly int s_styleClassesProperty = PropertyStore.CreateKey();

    /// <summary>Gets or sets the code-first selector rules applied to this control.</summary>
    /// <remarks>
    /// Assign a shared rule set to each participating control on the UI thread. Matching declarations
    /// fill unset persistent color values on the instance <see cref="Style"/> before style inheritance.
    /// The control's theme defaults, resources and visual-state styles use their existing paths.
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
        var colors = StyleRules?.ResolveColors(GetType(), StyleClasses) ?? default;
        ControlStyle style = Style;
        if (!style.SetSelectorColors(colors.BackgroundColor, colors.ForegroundColor))
            return;

        // A child can borrow this style through its existing style-parent chain. Keep its
        // cached pixels in sync without rematching it or invalidating unrelated siblings.
        MarkSelectorStyleDependentsDirty(style);
        Invalidate();
    }

    private void MarkSelectorStyleDependentsDirty(ControlStyle style)
    {
        if (Properties.GetObject(s_controlsCollectionProperty) is not ControlCollection children)
            return;

        foreach (Control child in children.GetAllControls().ToArray())
        {
            if (!ReferenceEquals(child.Parent, this) || child.IsDisposed || child.Disposing)
                continue;

            if (child.Style.IncludesStyleNode(style) || child.CurrentStyle.IncludesStyleNode(style))
                child.MarkRenderContentDirty();
            child.MarkSelectorStyleDependentsDirty(style);
        }
    }
}
