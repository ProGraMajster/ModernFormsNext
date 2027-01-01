using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Renderers;

namespace ModernFormsNext;

/// <summary>Describes one committed change. Both immutable snapshots may be retained for undo.</summary>
public sealed class CurveChangedEventArgs : EventArgs
{
    internal CurveChangedEventArgs(CurveModel before, CurveModel after) => (Before, After) = (before, after);
    /// <summary>Gets the previous committed model.</summary>
    public CurveModel Before { get; }
    /// <summary>Gets the replacement model.</summary>
    public CurveModel After { get; }
}

/// <summary>Edits one numeric transfer curve on the UI thread.</summary>
/// <remarks>Left-click to insert or drag, right-click to remove. Page keys select, arrows edit,
/// Insert splits a segment and Escape discards the current preview. View changes never resample stored points.</remarks>
/// <example><code>var editor = new CurveEditor { Interpolation = CurveInterpolation.Smooth, SnapY = .05 };</code></example>
public sealed partial class CurveEditor : Control
{
    private CurveModel curve = new([new(1, 0, 0), new(2, 1, 1)]);
    private long? selected = 1;
    private long nextId = 3;
    private long version, histogramVersion;
    private bool showGrid = true, showAxes = true, showLabels;
    private double snapX, snapY, zoom = 1, panX, panY;
    private IReadOnlyList<double>? histogram;
    private readonly CurveDrawing drawing = new();
    private EditorPeer? peer;

    /// <summary>Creates a focusable identity curve over the unit square with locked ends.</summary>
    public CurveEditor()
    {
        TabStop = true;
        SetControlBehavior(ControlBehaviors.Hoverable | ControlBehaviors.Selectable);
    }

    /// <summary>Gets the theme-based style shared by new editors.</summary>
    public new static ControlStyle DefaultStyle { get; } = new(Control.DefaultStyle, s => s.BackgroundColor = Theme.BackgroundColor);
    /// <inheritdoc/>
    public override ControlStyle Style { get; } = new(DefaultStyle);
    /// <inheritdoc/>
    protected override Size DefaultSize => new(320, 200);

    /// <summary>Gets or replaces the immutable committed snapshot. Retains selection by ID where possible.</summary>
    /// <exception cref="ArgumentNullException">The replacement is null.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CurveModel Curve
    {
        get => curve;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Commit(value, selected is long id && value.Index(id) >= 0 ? id : value.Points[0].Id);
        }
    }

    /// <summary>Gets committed points in input order. Replace <see cref="Curve"/> to change the collection.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<CurvePoint> Points => curve.Points;

    /// <summary>Gets or sets the selected knot by ID. Null clears selection. Coordinates are read from the model.</summary>
    /// <exception cref="ArgumentException">The ID is unknown.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CurvePoint? SelectedPoint
    {
        get => selected is long id ? Points[curve.Index(id)] : null;
        set
        {
            if (value is { } point && curve.Index(point.Id) < 0) throw new ArgumentException("Unknown point.", nameof(value));
            Commit(curve, value?.Id);
        }
    }

    /// <summary>Gets or sets the segment shape, initially linear.</summary>
    /// <exception cref="ArgumentException">The mode is undefined.</exception>
    [DefaultValue(CurveInterpolation.Linear)]
    public CurveInterpolation Interpolation
    {
        get => curve.Interpolation;
        set { if (value != Interpolation) Curve = curve.With(Points, value); }
    }

    /// <summary>Gets or sets optional normalized bin heights, copied on assignment. Null clears the overlay.</summary>
    /// <remarks>A newer assignment or disposal during enumeration supersedes the outer copy.</remarks>
    /// <exception cref="ArgumentException">Inconsistent count, more than 4096 bins or a value outside [0,1], including NaN.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<double>? Histogram
    {
        get => histogram;
        set
        {
            // Count, MoveNext, Current and Dispose can all call back into this setter.
            long stamp = ++histogramVersion;
            bool Current() => stamp == histogramVersion && !Disposing && !IsDisposed;
            if (!Current()) return;
            double[]? bins = null;
            if (value != null)
            {
                int count = value.Count;
                if (!Current()) return;
                if (count is < 0 or > 4096) throw new ArgumentException("Invalid bin count.", nameof(value));
                bins = new double[count];
                int i = 0;
                foreach (double bin in value)
                {
                    if (!Current()) return;
                    if (i == count || !(bin >= 0 && bin <= 1))
                        throw new ArgumentException("Expected normalized bins.", nameof(value));
                    bins[i++] = bin;
                }
                if (!Current()) return;
                if (i != count) throw new ArgumentException("Bin count changed during enumeration.", nameof(value));
            }
            histogram = bins == null ? null : Array.AsReadOnly(bins);
            Invalidate();
        }
    }

    /// <summary>Gets or sets grid visibility, initially true.</summary>
    [DefaultValue(true)]
    public bool ShowGrid { get => showGrid; set { showGrid = value; Invalidate(); } }
    /// <summary>Gets or sets the plot frame visibility, initially true.</summary>
    [DefaultValue(true)]
    public bool ShowAxes { get => showAxes; set { showAxes = value; Invalidate(); } }
    /// <summary>Gets or sets whether to label visible axis limits, initially false.</summary>
    [DefaultValue(false)]
    public bool ShowLabels
    {
        get => showLabels;
        set
        {
            if (value == showLabels || !CancelEdit()) return;
            version++;
            showLabels = value;
            Invalidate();
        }
    }

    /// <summary>Gets or sets the finite nonnegative X grid step in data units. Zero disables snapping.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Invalid step.</exception>
    [DefaultValue(0d)]
    public double SnapX { get => snapX; set => SetView(ref snapX, value, 0, double.MaxValue); }
    /// <summary>Gets or sets the finite nonnegative Y grid step in data units. Zero disables snapping.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Invalid step.</exception>
    [DefaultValue(0d)]
    public double SnapY { get => snapY; set => SetView(ref snapY, value, 0, double.MaxValue); }
    /// <summary>Gets or sets magnification from 1 (default) to 64, without modifying the data.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Invalid magnification.</exception>
    [DefaultValue(1d)]
    public double Zoom { get => zoom; set => SetView(ref zoom, value, 1, 64); }
    /// <summary>Gets or sets the fraction of available horizontal travel from minimum X, initially zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside [0,1] or NaN.</exception>
    [DefaultValue(0d)]
    public double PanX { get => panX; set => SetView(ref panX, value, 0, 1); }
    /// <summary>Gets or sets the fraction of available vertical travel from minimum Y, initially zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside [0,1] or NaN.</exception>
    [DefaultValue(0d)]
    public double PanY { get => panY; set => SetView(ref panY, value, 0, 1); }

    /// <summary>Samples the committed curve, including during a drag.</summary>
    /// <param name="x">Finite data input.</param>
    /// <returns>The bounded output.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Nonfinite input.</exception>
    public double Evaluate(double x) => curve.Evaluate(x);

    /// <summary>Raised synchronously once per distinct snapshot assignment or completed edit.
    /// State is committed before handlers run. Cancellation and selection alone are silent.</summary>
    public event EventHandler<CurveChangedEventArgs>? CurveChanged;

    /// <summary>Raised after a change of logical selection, following any curve change still current. Hiding, disabling or detaching retires pending notifications.</summary>
    public event EventHandler? SelectedPointChanged;

    private void SetView(ref double field, double value, double min, double max)
    {
        if (!(value >= min && value <= max)) throw new ArgumentOutOfRangeException(nameof(value));
        if (field == value || !CancelEdit()) return;
        version++;
        field = value;
        Invalidate();
    }

    private bool Active => !IsDisposed && !Disposing && Enabled && Visible && FindWindow()?.InputBindingsClosed != true;

    private bool Commit(CurveModel next, long? selection)
    {
        if (!CancelEdit()) return false;
        var before = curve;
        bool selectionChanged = selected != selection;
        if (before == next && !selectionChanged) return true;
        var lifetime = new AccessibilityControlLifetime(this);
        long stamp = ++version;
        curve = next;
        selected = selection;
        bool reorder = before.Points.Count != next.Points.Count;
        for (int i = 0; before != next && !reorder && i < next.Points.Count; i++)
            reorder = before.Points[i].Id != next.Points[i].Id;
        if (reorder) peer?.Reconcile(next);
        Invalidate();
        bool Current() => version == stamp && lifetime.IsCurrent;
        if (before != next && Current()) CurveChanged?.Invoke(this, new(before, next));
        if (selectionChanged && Current()) SelectedPointChanged?.Invoke(this, EventArgs.Empty);
        if (reorder && Current()) NotifyAccessibilityClients(AccessibleEvents.Reorder);
        if (selectionChanged && Current()) NotifyAccessibilityClients(AccessibleEvents.Selection);
        if (before != next && Current()) NotifyAccessibilityClients(AccessibleEvents.ValueChange);
        return Current();
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!IsDisposed && !Disposing) RenderManager.Render(this, e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (drag != null) Capture = false;
            drag = null;
            ObservePalette(false);
            drawing.Dispose();
        }
        base.Dispose(disposing);
    }
}
