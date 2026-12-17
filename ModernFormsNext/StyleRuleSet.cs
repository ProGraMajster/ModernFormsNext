using ModernFormsNext.Animations;
using SkiaSharp;

namespace ModernFormsNext;

[Flags]
internal enum SelectorConditions
{
    None = 0,
    Focused = 1,
    Hover = 2,
    Pressed = 4
}

/// <summary>Declares persistent color values for a control type and a set of style classes.</summary>
/// <remarks>
/// A type matches assignable control types. Class names match ordinally and all required classes
/// must be present. With no type or classes the declaration matches any opted-in control.
/// </remarks>
public sealed class StyleRule
{
    private readonly string[] requiredClasses;

    /// <summary>Creates a rule for the supplied type and class names.</summary>
    /// <param name="controlType">A control type, or null to match any control type.</param>
    /// <param name="classes">The class names required by this rule.</param>
    /// <exception cref="ArgumentException">The type is invalid or a class name is empty or contains whitespace.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="classes"/> is null.</exception>
    public StyleRule(Type? controlType, params string[] classes)
    {
        if (controlType is not null && !typeof(Control).IsAssignableFrom(controlType))
            throw new ArgumentException("A style rule type must derive from Control.", nameof(controlType));
        ArgumentNullException.ThrowIfNull(classes);

        ControlType = controlType;
        requiredClasses = (string[])classes.Clone();
        foreach (string name in requiredClasses)
            VerifyClassName(name, nameof(classes));
        Classes = Array.AsReadOnly(requiredClasses);
    }

    /// <summary>Gets the optional type constraint.</summary>
    public Type? ControlType { get; }

    /// <summary>Gets the required style classes.</summary>
    public IReadOnlyList<string> Classes { get; }

    /// <summary>Gets the optional resolved visual state used to match this rule.</summary>
    /// <remarks>Matches the resolved Hover, Pressed, Focused, or Disabled state.</remarks>
    public VisualState? State { get; init; }
    internal SelectorConditions AdditionalConditions { get; init; }
    internal int ConditionCount => (State.HasValue ? 1 : 0) + System.Numerics.BitOperations.PopCount((uint)AdditionalConditions);

    /// <summary>Gets an optional background color declaration.</summary>
    public SKColor? BackgroundColor { get; init; }

    /// <summary>Gets an optional foreground color declaration.</summary>
    public SKColor? ForegroundColor { get; init; }

    internal bool Matches(Type actualType, HashSet<string>? classes)
    {
        if (ControlType is not null && !ControlType.IsAssignableFrom(actualType))
            return false;

        foreach (string name in requiredClasses)
            if (classes?.Contains(name) != true)
                return false;

        return true;
    }

    internal static void VerifyClassName(string name, string paramName)
    {
        if (string.IsNullOrEmpty(name) || name.Any(char.IsWhiteSpace))
            throw new ArgumentException("A style class name must be nonempty and contain no whitespace.", paramName);
    }
}

/// <summary>Holds shared, immutable style rules in declaration order.</summary>
/// <remarks>
/// Each supported value is resolved independently. A state constraint counts as one class.
/// Class and state specificity outrank the type constraint.
/// A later declaration wins when specificity is equal. Assign the rule set to controls
/// through <see cref="Control.StyleRules"/>.
/// </remarks>
public sealed class StyleRuleSet
{
    private readonly StyleRule[] priorityOrder;
    internal bool HasStateRules { get; }
    internal bool RequiresInteractionRematch { get; }

    /// <summary>Creates a rule set from the supplied declarations in source order.</summary>
    /// <param name="rules">The rules, ordered from first to last declaration.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rules"/> is null.</exception>
    /// <exception cref="ArgumentException">A declaration is null.</exception>
    public StyleRuleSet(params StyleRule[] rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (Array.Exists(rules, static rule => rule is null))
            throw new ArgumentException("Style rule declarations cannot be null.", nameof(rules));
        if (Array.Exists(rules, static rule => rule.State is not (null or VisualState.Hover or VisualState.Pressed or VisualState.Focused or VisualState.Disabled)))
            throw new ArgumentException("The state selector supports Hover, Pressed, Focused and Disabled.", nameof(rules));
        HasStateRules = Array.Exists(rules, static rule => rule.State.HasValue);
        RequiresInteractionRematch = Array.Exists(rules,
            static rule => rule.State == VisualState.Hover || rule.AdditionalConditions != SelectorConditions.None);

        // Stable ordering retains the reversed declaration list on equal specificity.
        priorityOrder = rules.Reverse()
            .OrderByDescending(static rule => rule.Classes.Count + rule.ConditionCount)
            .ThenByDescending(static rule => rule.ControlType is not null)
            .ToArray();
    }

    internal (SKColor? BackgroundColor, SKColor? ForegroundColor) ResolveColors(
        Type controlType, HashSet<string>? classes, VisualState? state = null,
        SelectorConditions conditions = SelectorConditions.None)
    {
        SKColor? background = null;
        SKColor? foreground = null;
        bool backgroundResolved = false;
        bool foregroundResolved = false;
        foreach (StyleRule rule in priorityOrder)
        {
            if ((rule.State is { } constraint && constraint != state) ||
                (conditions & rule.AdditionalConditions) != rule.AdditionalConditions || !rule.Matches(controlType, classes))
                continue;

            // A plain winning declaration is already present in the persistent style.
            bool setInThisNode = state is null || rule.State.HasValue;
            if (!backgroundResolved && rule.BackgroundColor is { } backdrop) {
                backgroundResolved = true;
                if (setInThisNode) background = backdrop;
            }
            if (!foregroundResolved && rule.ForegroundColor is { } text) {
                foregroundResolved = true;
                if (setInThisNode) foreground = text;
            }
            if (backgroundResolved && foregroundResolved)
                break;
        }

        return (background, foreground);
    }
}
