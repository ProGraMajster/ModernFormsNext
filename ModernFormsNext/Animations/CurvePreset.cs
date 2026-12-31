using System.Globalization;

namespace ModernFormsNext.AnimationRecipes;

// Shared source with the neutral Designer. Never resolve a type or evaluate a function here.
internal enum CurveKind { Sine, Circular, Power, Exponential, Back, Elastic, Bounce }

internal readonly record struct CurvePreset(CurveKind Kind, string Direction, double Parameter = 0, int Count = 0)
{
    internal bool Valid => (Direction is "In" or "Out" or "InOut") && Kind switch
    {
        CurveKind.Sine or CurveKind.Circular => Parameter == 0 && Count == 0,
        CurveKind.Power => Parameter is >= 1 and <= 16 && Count == 0,
        CurveKind.Exponential => Parameter is >= 0 and <= 16 && Count == 0,
        CurveKind.Back => Parameter is >= 0 and <= 4 && Count == 0,
        CurveKind.Elastic => Parameter is >= 0 and <= 1 && Count is >= 0 and <= 8,
        CurveKind.Bounce => Parameter == 0 && Count is >= 0 and <= 8,
        _ => false
    };

    public override string ToString()
    {
        string prefix = $"{Kind}:{Direction}";
        return Kind switch
        {
            CurveKind.Sine or CurveKind.Circular => prefix,
            CurveKind.Bounce => FormattableString.Invariant($"{prefix}:{Count}"),
            CurveKind.Elastic => FormattableString.Invariant($"{prefix}:{Parameter:R}:{Count}"),
            _ => FormattableString.Invariant($"{prefix}:{Parameter:R}")
        };
    }

    internal static bool TryRead(string? text, out CurvePreset preset)
    {
        preset = default;
        if (text is null or { Length: > 64 } || !text.Contains(':'))
            return false;

        string[] parts = text.Split(':');
        if (parts.Length is < 2 or > 4 || !Enum.TryParse(parts[0], out CurveKind kind))
            return false;

        double parameter = 0;
        int count = 0;
        if (parts.Length >= 3 && kind != CurveKind.Bounce &&
            !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out parameter))
            return false;
        if ((kind == CurveKind.Bounce || parts.Length == 4) &&
            !int.TryParse(parts[^1], NumberStyles.None, CultureInfo.InvariantCulture, out count))
            return false;

        // Require the canonical spelling, including arity. Reject numeric enums, whitespace,
        // alternate number spellings, trailing nulls and any unconsumed characters.
        preset = new(kind, parts[1], parameter, count);
        return preset.Valid && preset.ToString() == text;
    }
}
