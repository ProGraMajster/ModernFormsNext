using System.Globalization;
using System.Text.RegularExpressions;
using ModernFormsNext;
using ModernFormsNext.Animations;
using SkiaSharp;

internal static partial class CssColorRules
{
    [GeneratedRegex(@"\A(?:[a-zA-Z_][a-zA-Z0-9_-]*|\*)?(?:\.[a-zA-Z_][a-zA-Z0-9_-]*)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex TypeAndClassSelector();

    internal static StyleRuleSet Compile(string source, IReadOnlyDictionary<string, Type> types)
    {
        var rules = new List<StyleRule>();
        ReadOnlySpan<char> remaining = source.AsSpan().TrimStart();
        while (!remaining.IsEmpty)
        {
            int open = remaining.IndexOf('{');
            int close = remaining.IndexOf('}');
            if (open <= 0 || close <= open)
                throw new FormatException("Expected a selector followed by a declaration block.");

            var selector = remaining[..open].Trim();
            VisualState? state = null;
            var additional = SelectorConditions.None;
            int pseudo = selector.IndexOf(':');
            if (pseudo >= 0) {
                (state, additional) = ParseStates(selector[(pseudo + 1)..]);
                selector = selector[..pseudo];
            }
            if (selector.IsEmpty || !TypeAndClassSelector().IsMatch(selector))
                throw new FormatException($"Unsupported selector '{selector.ToString()}'.");

            string[] parts = selector.ToString().Split('.');
            Type? controlType = null;
            if (parts[0] is not ("" or "*") && !types.TryGetValue(parts[0], out controlType))
                throw new FormatException($"Unknown control type '{parts[0]}'.");

            SKColor? background = null;
            SKColor? foreground = null;
            var declarations = remaining[(open + 1)..close];
            foreach (Range range in declarations.Split(';'))
            {
                var declaration = declarations[range].Trim();
                if (declaration.IsEmpty)
                    continue;

                int colon = declaration.IndexOf(':');
                if (colon < 1)
                    throw new FormatException("Expected a property name followed by a color value.");

                var property = declaration[..colon].Trim();
                var color = ParseColor(declaration[(colon + 1)..].Trim());
                if (property.Equals("background-color", StringComparison.OrdinalIgnoreCase))
                    background = color;
                else if (property.Equals("color", StringComparison.OrdinalIgnoreCase))
                    foreground = color;
                else
                    throw new FormatException($"Unsupported property '{property.ToString()}'.");
            }

            rules.Add(new StyleRule(controlType, parts[1..]) { State = state, AdditionalConditions = additional, BackgroundColor = background, ForegroundColor = foreground });
            remaining = remaining[(close + 1)..].TrimStart();
        }

        return new StyleRuleSet(rules.ToArray());
    }

    private static (VisualState State, SelectorConditions Additional) ParseStates(ReadOnlySpan<char> value)
    {
        if (value.SequenceEqual("disabled"))
            return (VisualState.Disabled, SelectorConditions.None);

        var states = SelectorConditions.None;
        foreach (Range range in value.Split(':')) {
            var next = value[range] switch {
                "focus" => SelectorConditions.Focused,
                "hover" => SelectorConditions.Hover,
                "pressed" => SelectorConditions.Pressed,
                _ => throw new FormatException($"Unsupported state selector '{value.ToString()}'.")
            };
            if ((states & next) != 0)
                throw new FormatException($"Repeated state selector '{value.ToString()}'.");
            states |= next;
        }
        if ((states & SelectorConditions.Pressed) != 0)
            return (VisualState.Pressed, states & ~SelectorConditions.Pressed);
        if ((states & SelectorConditions.Hover) != 0)
            return (VisualState.Hover, states & ~SelectorConditions.Hover);
        return (VisualState.Focused, SelectorConditions.None);
    }

    private static SKColor ParseColor(ReadOnlySpan<char> value)
    {
        if (value.Length != 7 || value[0] != '#' ||
            !uint.TryParse(value[1..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint channels))
            throw new FormatException("Expected a six-digit RGB color such as #102030.");

        return new SKColor((byte)(channels >> 16), (byte)(channels >> 8), (byte)channels);
    }
}
