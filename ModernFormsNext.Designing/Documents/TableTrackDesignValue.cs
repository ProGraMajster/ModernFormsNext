using System.Globalization;

namespace ModernFormsNext.Designing;

// Keep the ordered collection in a single scalar document value. This lets the
// existing property transaction restore both ends atomically, even for disjoint ranges.
internal readonly record struct TableTrackDesignValue(string Mode, float Size, float Minimum, float? Maximum)
{
    internal const string Format = "Use Mode,size,min,max for each track, separated by semicolons. Use * for no maximum.";

    public override string ToString() => FormattableString.Invariant(
        $"{Mode},{Size:R},{Minimum:R},{Maximum?.ToString("R", CultureInfo.InvariantCulture) ?? "*"}");

    internal static bool TryRead(string? text, out List<TableTrackDesignValue> tracks)
    {
        tracks = [];
        if (string.IsNullOrWhiteSpace(text)) return false;
        foreach (string entry in text.Split(';'))
        {
            string[] fields = entry.Split(',', StringSplitOptions.TrimEntries);
            float max = 0;
            if (fields.Length != 4 || fields[0] is not ("Absolute" or "AutoSize" or "Percent")
                || !Number(fields[1], out float size) || !Number(fields[2], out float min)
                || (fields[3] != "*" && (!Number(fields[3], out max) || max < min)))
                return false;
            tracks.Add(new(fields[0], size, min, fields[3] == "*" ? null : max));
        }
        return true;

        static bool Number(string value, out float result)
            => float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                && float.IsFinite(result) && result >= 0;
    }
}
