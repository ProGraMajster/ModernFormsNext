using System.ComponentModel;
using System.Globalization;

namespace ModernFormsNext;

public sealed partial class CurveEditor
{
    /// <summary>Gets or replaces the bounds, endpoint policy and knots as an invariant Designer literal.</summary>
    /// <value>Semicolon-separated header (minX,maxX,minY,maxY,lock) and id,x,y rows. Interpolation is separate.</value>
    /// <exception cref="ArgumentNullException">The literal is null.</exception>
    /// <exception cref="FormatException">The syntax or size is invalid.</exception>
    /// <exception cref="ArgumentException">The parsed data violates model constraints.</exception>
    [DefaultValue("0,1,0,1,True;1,0,0;2,1,1")]
    public string CurveData
    {
        get
        {
            string header = FormattableString.Invariant($"{curve.MinX:R},{curve.MaxX:R},{curve.MinY:R},{curve.MaxY:R},{curve.LockEndpoints}");
            return header + ";" + string.Join(";", Points.Select(p => FormattableString.Invariant($"{p.Id},{p.X:R},{p.Y:R}")));
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Length > 400_000) throw new FormatException("Curve literal too long.");
            var rows = value.Split(';', 4098);
            if (rows.Length is < 3 or > 4097 || rows[0].Split(',') is not [var a, var b, var c, var d, var flag]
                || !bool.TryParse(flag, out bool locked)) throw new FormatException("Invalid curve header or point count.");
            var points = new CurvePoint[rows.Length - 1];
            for (int i = 1; i < rows.Length; i++)
            {
                if (rows[i].Split(',') is not [var key, var x, var y]
                    || !long.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id))
                    throw new FormatException("Invalid curve point.");
                points[i - 1] = new(id, Number(x), Number(y));
            }
            Curve = new(points, Number(a), Number(b), Number(c), Number(d), Interpolation, locked);
        }
    }

    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
}
