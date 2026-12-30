namespace ModernFormsNext.Designing;

// Shared by validation, generated initialization and detached previews. Keep the persisted
// dictionary ordinal and accept only the two framework types, never a project type suffix.
internal static class DesignTelemetryProperties
{
    private const string Low = "LowThreshold", Medium = "MediumThreshold";

    internal static bool IsIndicator(DesignControlNode node) =>
        DesignPageContainers.IsType(node.TypeName, "BatteryIndicator") ||
        DesignPageContainers.IsType(node.TypeName, "SignalIndicator");

    internal static string? GetError(DesignControlNode node)
    {
        if (!IsIndicator(node)) return null;
        if (!double.IsFinite(Read(node, "Value", 0))) return "Value must be a finite number.";
        foreach (string name in new[] { "SegmentCount", "StrokeWidth", "Spacing" })
        {
            int minimum = name == "Spacing" ? 0 : 1;
            if (node.Properties.TryGetValue(name, out var metric)
                && (metric is not { Kind: DesignPropertyValueKind.Int32, Value: int value }
                    || value < minimum || value > 32))
                return $"{name} must be an integer from {minimum} to 32.";
        }
        // An unresolved inherited patch can omit a value supplied by its declaring type.
        bool patch = node.IsInherited && node.InheritanceState is null;
        double low = Read(node, Low, patch ? 0 : 20);
        double medium = Read(node, Medium, patch ? 100 : 50);
        return low >= 0 && low <= medium && medium <= 100 ? null
            : "Thresholds require 0 <= LowThreshold <= MediumThreshold <= 100. Change the other limit first.";
    }

    private static double Read(DesignControlNode node, string key, double fallback)
        => Read(node.Properties, key, fallback);

    internal static double DeclaringMedium(DesignControlNode node)
        => node.InheritanceState is { } state ? Read(state.Properties, Medium, 50) : 50;

    private static double Read(IReadOnlyDictionary<string, DesignPropertyValue> properties, string key, double fallback)
        => !properties.TryGetValue(key, out var value) ? fallback : value switch
        {
            { Kind: DesignPropertyValueKind.Double, Value: double number } => number,
            { Kind: DesignPropertyValueKind.Int32, Value: int number } => number,
            _ => double.NaN
        };

    internal static IEnumerable<KeyValuePair<string, DesignPropertyValue>> InitializationOrder(
        DesignControlNode node, double currentMedium = 50)
    {
        if (!IsIndicator(node) || !node.Properties.ContainsKey(Medium)
            || Read(node, Low, 0) <= currentMedium)
            return node.Properties;

        // Low first is safe unless it exceeds the current upper limit. In that case
        // the validated new upper limit also exceeds the current low, so apply it first.
        // Exchange just these two slots without moving unrelated assignments.
        return node.Properties.Select(pair => pair.Key switch
        {
            Low => new KeyValuePair<string, DesignPropertyValue>(Medium, node.Properties[Medium]),
            Medium => new KeyValuePair<string, DesignPropertyValue>(Low, node.Properties[Low]),
            _ => pair
        });
    }
}
