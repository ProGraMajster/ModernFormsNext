namespace ModernFormsNext;

/// <summary>Determines the shape between successive control points.</summary>
public enum CurveInterpolation
{
    /// <summary>Join points with straight segments.</summary>
    Linear,
    /// <summary>Use monotone cubic segments with horizontal tangents at knots.</summary>
    Smooth
}

/// <summary>An immutable knot. Value equality includes both coordinates and the logical ID.</summary>
/// <param name="Id">Positive identity, independent of sorted index.</param>
/// <param name="X">Input in data units.</param>
/// <param name="Y">Output in data units.</param>
public readonly record struct CurvePoint(long Id, double X, double Y);

/// <summary>Immutable, thread-safe numeric transfer function. Edits return new snapshots.</summary>
/// <remarks>The domain and range are closed. Outside the knots the nearest output is held.
/// Locked ends must span the domain and cannot move horizontally or be removed.</remarks>
/// <example><code>var curve = new CurveModel([new(1, 0, 1), new(2, 1, 0)]);</code></example>
public sealed class CurveModel
{
    /// <summary>Copies and sorts a bounded set of points by ascending X.</summary>
    /// <param name="points">Two to 4096 finite, in-bounds points with unique positive IDs and unique X.</param>
    /// <param name="minX">Lower input bound.</param>
    /// <param name="maxX">Upper input bound.</param>
    /// <param name="minY">Lower output bound.</param>
    /// <param name="maxY">Upper output bound.</param>
    /// <param name="interpolation">Segment shape, linear by default.</param>
    /// <param name="lockEndpoints">Whether the first and last X must stay at the domain limits.</param>
    /// <exception cref="ArgumentNullException">The sequence is null.</exception>
    /// <exception cref="ArgumentException">Invalid points, nonfinite or unordered limits, invalid mode or missing locked ends.</exception>
    public CurveModel(IEnumerable<CurvePoint> points, double minX = 0, double maxX = 1,
        double minY = 0, double maxY = 1, CurveInterpolation interpolation = CurveInterpolation.Linear,
        bool lockEndpoints = true)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (!double.IsFinite(minX) || !double.IsFinite(maxX) || minX >= maxX ||
            !double.IsFinite(minY) || !double.IsFinite(maxY) || minY >= maxY || !Enum.IsDefined(interpolation))
            throw new ArgumentException("Expected finite increasing limits and a known interpolation mode.");

        var data = points.Take(4097).OrderBy(p => p.X).ToArray();
        var ids = new HashSet<long>();
        if (data.Length is < 2 or > 4096 || lockEndpoints && (data[0].X != minX || data[^1].X != maxX))
            throw new ArgumentException("Expected 2–4096 points spanning any locked endpoints.", nameof(points));
        for (int i = 0; i < data.Length; i++)
        {
            var p = data[i];
            if (p.Id <= 0 || !ids.Add(p.Id) || !(p.X >= minX && p.X <= maxX && p.Y >= minY && p.Y <= maxY)
                || i > 0 && p.X == data[i - 1].X)
                throw new ArgumentException("Invalid point or duplicate ID or X.", nameof(points));
        }
        Points = Array.AsReadOnly(data);
        MinX = minX;
        MaxX = maxX;
        MinY = minY;
        MaxY = maxY;
        Interpolation = interpolation;
        LockEndpoints = lockEndpoints;
    }

    // A constrained move preserves ordering and identity. Copy only the point buffer,
    // avoiding another sort and validation set on every pointer sample.
    private CurveModel(CurveModel source, int index, CurvePoint replacement)
    {
        var data = source.Points.ToArray();
        data[index] = replacement;
        Points = Array.AsReadOnly(data);
        MinX = source.MinX;
        MaxX = source.MaxX;
        MinY = source.MinY;
        MaxY = source.MaxY;
        Interpolation = source.Interpolation;
        LockEndpoints = source.LockEndpoints;
    }

    /// <summary>Gets the owned read-only knots in increasing input order.</summary>
    public IReadOnlyList<CurvePoint> Points { get; }
    /// <summary>Gets the inclusive input minimum.</summary>
    public double MinX { get; }
    /// <summary>Gets the inclusive input maximum.</summary>
    public double MaxX { get; }
    /// <summary>Gets the inclusive output minimum.</summary>
    public double MinY { get; }
    /// <summary>Gets the inclusive output maximum.</summary>
    public double MaxY { get; }
    /// <summary>Gets the segment shape.</summary>
    public CurveInterpolation Interpolation { get; }
    /// <summary>Gets whether the outer X coordinates are fixed.</summary>
    public bool LockEndpoints { get; }

    // Halve only when the span overflows. Scaling ordinary, closely spaced values
    // first would erase subnormal differences.
    internal static double Fraction(double x, double a, double b) =>
        double.IsInfinity(b - a) ? (x / 2 - a / 2) / (b / 2 - a / 2) : (x - a) / (b - a);

    internal static double Blend(double a, double b, double t)
    {
        if (t <= 0) return a;
        if (t >= 1) return b;
        double value = double.IsInfinity(b - a) ? a * (1 - t) + b * t : a + (b - a) * t;
        return Math.Clamp(value, Math.Min(a, b), Math.Max(a, b));
    }

    /// <summary>Samples the curve, holding its nearest end beyond either outer knot.</summary>
    /// <param name="x">Finite input in data units.</param>
    /// <returns>The bounded interpolated output, exact at knots.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The input is nonfinite.</exception>
    public double Evaluate(double x)
    {
        if (!double.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(x));
        int low = 0, high = Points.Count - 1;
        if (x <= Points[low].X) return Points[low].Y;
        if (x >= Points[high].X) return Points[high].Y;
        while (high - low > 1)
        {
            int mid = (high + low) / 2;
            if (Points[mid].X <= x) low = mid;
            else high = mid;
        }
        var a = Points[low];
        var b = Points[high];
        double t = Fraction(x, a.X, b.X);
        if (Interpolation == CurveInterpolation.Smooth) t = t * t * (3 - 2 * t);
        return Blend(a.Y, b.Y, t);
    }

    internal int Index(long id)
    {
        for (int i = 0; i < Points.Count; i++)
            if (Points[i].Id == id) return i;
        return -1;
    }

    internal CurveModel With(IEnumerable<CurvePoint> points, CurveInterpolation? mode = null) =>
        new(points, MinX, MaxX, MinY, MaxY, mode ?? Interpolation, LockEndpoints);

    /// <summary>Inserts a knot in X order without changing existing identities.</summary>
    /// <param name="point">A new in-bounds knot.</param>
    /// <returns>A new snapshot.</returns>
    /// <exception cref="ArgumentException">The point violates constructor constraints or capacity.</exception>
    public CurveModel Add(CurvePoint point) => With(Points.Append(point));

    /// <summary>Moves a knot, clamping both axes and stopping one representable X before each neighbor.</summary>
    /// <param name="id">Existing knot ID.</param>
    /// <param name="x">Requested finite input.</param>
    /// <param name="y">Requested finite output.</param>
    /// <returns>The resulting snapshot, or this instance for no change.</returns>
    /// <exception cref="ArgumentException">Unknown ID or nonfinite coordinate.</exception>
    public CurveModel Move(long id, double x, double y)
    {
        int i = Index(id);
        if (i < 0 || !double.IsFinite(x) || !double.IsFinite(y)) throw new ArgumentException("Invalid point move.");
        var next = Constrain(i, x, y);
        if (next == Points[i]) return this;
        return new CurveModel(this, i, next);
    }

    internal CurvePoint Constrain(int i, double x, double y)
    {
        double left = i == 0 ? MinX : Math.BitIncrement(Points[i - 1].X);
        double right = i == Points.Count - 1 ? MaxX : Math.BitDecrement(Points[i + 1].X);
        x = LockEndpoints && (i == 0 || i == Points.Count - 1) ? Points[i].X : Math.Clamp(x, left, right);
        return new CurvePoint(Points[i].Id, x, Math.Clamp(y, MinY, MaxY));
    }

    /// <summary>Deletes an unlocked point if at least two points would remain.</summary>
    /// <param name="id">Logical ID to remove.</param>
    /// <returns>This snapshot for a missing or protected point, otherwise a new snapshot.</returns>
    public CurveModel Remove(long id)
    {
        int i = Index(id);
        return i < 0 || Points.Count == 2 || LockEndpoints && (i == 0 || i == Points.Count - 1)
            ? this : With(Points.Where(p => p.Id != id));
    }
}
