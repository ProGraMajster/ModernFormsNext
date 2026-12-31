using ModernFormsNext.Animations;
using Xunit;
using static ModernFormsNext.Animations.EasingDirection;

namespace ModernFormsNext.Tests;

public sealed class EasingCurveTests
{
    [Fact]
    public void DenseSamplesMatchIndependentDefinitionsAndReflections()
    {
        Check(EasingCurve.Sine, t => 1 - Math.Cos(Math.PI * t / 2));
        Check(EasingCurve.Circular, t => 1 - Math.Sqrt(1 - t * t));
        foreach (double p in new[] { 1, 1.25, 4, 5, 16 })
        {
            Check(d => EasingCurve.Power(d, p), t => Math.Exp(p * Math.Log(t)));
            Check(d => EasingCurve.Exponential(d, p), t => (Math.Exp(p * t) - 1) / (Math.Exp(p) - 1));
        }
        Check(d => EasingCurve.Exponential(d, double.Epsilon), t => t);
        Check(d => EasingCurve.Exponential(d, 0), t => t);
        Check(d => EasingCurve.Back(d, 0), t => Math.Pow(t, 3));
        Check(d => EasingCurve.Back(d, 4), t => 5 * Math.Pow(t, 3) - 4 * t * t, false);
        Check(d => EasingCurve.Elastic(d, 0, 8), t => Math.Pow(t, 3));
        Check(d => EasingCurve.Elastic(d, 1, 0), t => Math.Pow(t, 3));
        Check(d => EasingCurve.Elastic(d, 1, 8),
            t => Math.Pow(t, 3) - Math.Pow(t, 2) * Math.Sin(16 * Math.PI * t), false);
        Check(d => EasingCurve.Bounce(d, 0), t => 1 - Math.Pow(1 - t, 2));
        for (int count = 1; count <= 8; count++)
        {
            Check(d => EasingCurve.Bounce(d, count), t => 1 - BounceOut(1 - t, count), false, true);
            var curve = EasingCurve.Bounce(Out, count);
            for (int i = 0; i < count; i++)
            {
                float join = 0.5f + i / (2f * count);
                Assert.InRange(curve.Sample(float.BitDecrement(join)), 0.999995f, 1f);
                Assert.InRange(curve.Sample(float.BitIncrement(join)), 0.999995f, 1f);
            }
        }
    }

    private static double BounceOut(double t, int count)
    {
        if (t <= 0.5) return Math.Pow(2 * t, 2);
        for (int i = 1; i <= count; i++)
        {
            double end = 0.5 + i / (2d * count);
            if (t > end) continue;
            double centered = (t - end) * 4 * count + 1;
            return 1 - (1 - centered * centered) * Math.Pow(0.5, i);
        }
        throw new InvalidOperationException();
    }

    private static void Check(Func<EasingDirection, EasingCurve> create, Func<double, double> oracle,
        bool monotone = true, bool bounded = false)
    {
        foreach (var direction in Enum.GetValues<EasingDirection>())
        {
            var curve = create(direction);
            var restored = EasingCurve.Parse(curve.Identifier);
            Assert.Equal(0f, curve.Sample(0));
            Assert.Equal(1f, curve.Sample(1));
            float previous = 0;
            for (int i = 1; i <= 4096; i++)
            {
                double t = i / 4096d;
                double expected = direction switch
                {
                    In => oracle(t),
                    Out => 1 - oracle(1 - t),
                    _ => t <= 0.5 ? oracle(2 * t) * 0.5 : 1 - oracle(2 - 2 * t) * 0.5
                };
                float actual = curve.Sample((float)t);
                Assert.InRange(Math.Abs(expected - actual), 0, 1e-7);
                Assert.Equal(actual, restored.Sample((float)t));
                if (monotone) Assert.True(actual >= previous);
                if (monotone || bounded) Assert.InRange(actual, 0, 1);
                previous = actual;
            }
            if (direction == InOut)
            {
                Assert.Equal(0.5f, curve.Sample(0.5f));
                Assert.InRange(curve.Sample(float.BitDecrement(0.5f)), 0.4998f, 0.5002f);
                Assert.InRange(curve.Sample(float.BitIncrement(0.5f)), 0.4997f, 0.5003f);
            }
        }
    }

    [Fact]
    public void SmallDisplacementsAndOvershootSurvive()
    {
        const float t = 1e-20f;
        Assert.InRange(EasingCurve.Sine(In).Sample(t), 1.23e-40f, 1.24e-40f);
        Assert.InRange(EasingCurve.Circular(In).Sample(t), 4.99e-41f, 5.01e-41f);
        Assert.InRange(EasingCurve.Circular(Out).Sample(t), 1.41e-10f, 1.42e-10f);
        Assert.Equal(4 * t, EasingCurve.Power(Out, 4).Sample(t));
        Assert.Equal(t, EasingCurve.Exponential(Out, 1e-16).Sample(t));
        Assert.True(EasingCurve.Exponential(In, 16).Sample(t) > 0);
        Assert.True(EasingCurve.Back(Out, 4).Sample(0.5f) > 1);
        Assert.True(EasingCurve.Elastic(In, 1, 8).Sample(1f / 32) < 0);
    }

    [Fact]
    public void InvalidDataFailsBeforeScheduling()
    {
        foreach (double x in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity, -1, 17 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Power(In, x));
            Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Exponential(In, x));
            Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Back(In, x));
            Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Elastic(In, x, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Sine(In).Sample((float)x));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Power(In, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Back(In, 4.01));
        Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Elastic(In, 1.01, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Elastic(In, 1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Bounce(Out, 9));
        Assert.Throws<ArgumentOutOfRangeException>(() => EasingCurve.Sine((EasingDirection)3));
        foreach (var text in new[] { "0:In", "Sine:In:0", "Power:Out:NaN", "Bounce:In:1.0",
            "Circular:Out ", "Back:In:-1", "Elastic:In:0.3:9", "Power:In:4\0", "Foo()" })
            Assert.Throws<ArgumentException>(() => EasingCurve.Parse(text));
    }

    // Frozen from 54b2aaf. Keep platform libm calls in the reference for MathF.Pow
    // variants because its last bit can vary between operating systems.
    [Theory]
    [InlineData(nameof(Easings.Linear), "B8488384F7747117CD72B04DA13C84F6FFF763DDB8D409DAD65C7E50F401B654")]
    [InlineData(nameof(Easings.EaseIn), "95FFD7BB73756BA27F576CE16582A2904453B659BB53FC6EB46D950191FED021")]
    [InlineData(nameof(Easings.EaseOut), "89E0850B964B984975DD0CC880A9687630CC05CF43A63A1BCDC833E07E2804E9")]
    [InlineData(nameof(Easings.CubicIn), "32B321DBBC110DD363AA586C75451A4B759EE767ADBBC2482843983E7BD52441")]
    [InlineData(nameof(Easings.BounceOut), "B63AF2DC5845EE520FEB5000B8B2E50FABEFCB2DAEFF1EFF11963199BDC00A05")]
    [InlineData(nameof(Easings.EaseInOut), null)]
    [InlineData(nameof(Easings.EaseOutCubic), null)]
    [InlineData(nameof(Easings.CubicOut), null)]
    [InlineData(nameof(Easings.CubicInOut), null)]
    [InlineData(nameof(Easings.EaseInOutCubic), null)]
    public void LegacyBitsAndValidationAreStable(string name, string? digest)
    {
        var sample = typeof(Easings).GetMethod(name)!.CreateDelegate<Func<float, float>>();
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        for (int i = 0; i <= 4096; i++)
        {
            float t = i / 4096f;
            float actual = sample(t);
            writer.Write(actual);
            if (digest != null) continue;
            float expected = name switch
            {
                "EaseInOut" => t < 0.5f ? 2f * t * t : 1f - MathF.Pow(-2f * t + 2f, 2f) / 2f,
                "CubicOut" or "EaseOutCubic" => 1f - MathF.Pow(1f - t, 3f),
                _ => t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3f) / 2f
            };
            Assert.Equal(BitConverter.SingleToInt32Bits(expected), BitConverter.SingleToInt32Bits(actual));
        }
        if (digest != null)
            Assert.Equal(digest, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes.ToArray())));
        foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -float.Epsilon, float.BitIncrement(1) })
            Assert.Throws<ArgumentOutOfRangeException>("value", () => sample(invalid));
    }
}
