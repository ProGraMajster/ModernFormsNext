using System.Numerics;

namespace ModernFormsNext;

// Use a common 10^-28 lattice only when state changes. A decimal subtraction can
// overflow across zero, or discard the entire span if the endpoints are first
// converted to doubles. Keep the renderer independent of this arithmetic.
internal readonly record struct KnobRange(decimal Minimum, decimal Maximum)
{
    private static readonly BigInteger Limit = (BigInteger.One << 96) - 1;

    private static BigInteger Units(decimal number)
    {
        Span<int> bits = stackalloc int[4];
        decimal.GetBits(number, bits);
        var significand = ((BigInteger)(uint)bits[2] << 64) | ((BigInteger)(uint)bits[1] << 32) | (uint)bits[0];
        return (bits[3] < 0 ? -significand : significand) * BigInteger.Pow(10, 28 - number.Scale);
    }

    private static decimal Nearest(BigInteger units)
    {
        var magnitude = BigInteger.Abs(units);
        BigInteger divisor = 1;
        for (byte scale = 28; ; scale--)
        {
            var digits = BigInteger.DivRem(magnitude, divisor, out var remainder);
            if (remainder * 2 >= divisor) digits++;
            if (digits <= Limit)
                return new decimal((int)(uint)(digits & uint.MaxValue), (int)(uint)((digits >> 32) & uint.MaxValue),
                    (int)(uint)(digits >> 64), units.Sign < 0, scale);
            divisor *= 10;
        }
    }

    internal double Position(decimal value)
    {
        if (Minimum == Maximum) return 0;
        var start = Units(Minimum);
        return (double)(Units(value) - start) / (double)(Units(Maximum) - start);
    }

    internal decimal At(double fraction, decimal step)
    {
        if (fraction <= 0) return Minimum;
        if (fraction >= 1) return Maximum;
        var start = Units(Minimum);
        var span = Units(Maximum) - start;
        var offset = (span * Units((decimal)fraction) + Units(.5m)) / Units(1m);
        return Resolve(start, span, offset, step);
    }

    internal decimal Change(decimal value, decimal delta, decimal step)
    {
        var start = Units(Minimum);
        var span = Units(Maximum) - start;
        var offset = Units(value) - start;
        // A partial last interval has its own predecessor. Subtracting a full
        // step and then snapping could otherwise skip the last regular stop.
        if (step > 0 && delta == -step && offset == span && span % Units(step) != 0)
            return Nearest(Units(Maximum) - span % Units(step));
        return Resolve(start, span, offset + Units(delta), step);
    }

    private decimal Resolve(BigInteger start, BigInteger span, BigInteger offset, decimal step)
    {
        if (offset <= 0) return Minimum;
        if (offset >= span) return Maximum;
        if (step > 0)
        {
            var interval = Units(step);
            var lower = offset - offset % interval;
            var upper = BigInteger.Min(lower + interval, span);
            offset = offset - lower < upper - offset ? lower : upper;
        }
        return Nearest(start + offset);
    }

    internal float[] Ticks(decimal frequency)
    {
        if (Minimum == Maximum) return [0];
        var span = Units(Maximum) - Units(Minimum);
        var interval = Units(frequency);
        var count = (span - 1) / interval;
        var samples = (int)BigInteger.Min(count, 126);
        var ticks = new float[samples + 2];
        for (int i = 1; i <= samples; i++)
            ticks[i] = (float)((double)(count * i / samples * interval) / (double)span);
        ticks[^1] = 1;
        return ticks;
    }
}
