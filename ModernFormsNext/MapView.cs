using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

/// <summary>A north-up, provider-neutral Web Mercator viewport. No location or network service is used by default.</summary>
/// <remarks>Access on the UI thread. Coordinates and input use logical client pixels.
/// The center is the midpoint of the control. Each zoom level doubles the 256-pixel world.
/// The source, marker icons and overlay resources remain application-owned.</remarks>
/// <example><code>
/// var map = new MapView { Provider = new SchematicMapProvider() };
/// map.Markers.Add(new MapMarker("dock", new MapPoint(0, 0), "Dock"));
/// map.FitToMarkers();
/// </code></example>
public sealed partial class MapView : Control
{
    private MapPoint center;
    private double zoom = 2;
    private double minimumZoom;
    private double maximumZoom = 22;
    private double latitudeLimit = MapPoint.LatitudeLimit;
    private MapStyle mapStyle;
    private IMapProvider? provider;
    private int providerVersion;
    private string? selectedId;

    /// <summary>Creates an empty, keyboard-selectable map centered at the origin.</summary>
    public MapView()
    {
        SetControlBehavior(ControlBehaviors.Selectable);
        TabStop = true;
        Markers = new MapMarkerCollection(this);
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(400, 300);

    /// <summary>Gets or sets the center, clamped to <see cref="PanLatitudeLimit"/>. Longitude wraps.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public MapPoint Center
    {
        get => center;
        set => MoveCamera(value, zoom);
    }

    /// <summary>Gets or sets the fractional zoom, clamped to the configured range. Defaults to 2.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite.</exception>
    [DefaultValue(2d)]
    public double Zoom
    {
        get => zoom;
        set => MoveCamera(center, ClampZoom(value));
    }

    /// <summary>Gets or sets the lower zoom bound, initially 0. Adjusts the current camera immediately.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside [0, MaximumZoom] or nonfinite.</exception>
    [DefaultValue(0d)]
    public double MinimumZoom
    {
        get => minimumZoom;
        set
        {
            Validate(value, 0, maximumZoom);
            minimumZoom = value;
            Zoom = zoom;
        }
    }

    /// <summary>Gets or sets the upper zoom bound, initially 22. Adjusts the current camera immediately.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside [MinimumZoom, 22] or nonfinite.</exception>
    [DefaultValue(22d)]
    public double MaximumZoom
    {
        get => maximumZoom;
        set
        {
            Validate(value, minimumZoom, 22);
            maximumZoom = value;
            Zoom = zoom;
        }
    }

    /// <summary>Gets or sets the largest absolute center latitude in degrees, initially the Mercator limit.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Negative, nonfinite or beyond the Mercator limit.</exception>
    [DefaultValue(MapPoint.LatitudeLimit)]
    public double PanLatitudeLimit
    {
        get => latitudeLimit;
        set
        {
            Validate(value, 0, MapPoint.LatitudeLimit);
            latitudeLimit = value;
            Center = center;
        }
    }

    /// <summary>Gets or sets the source palette. Changing it retires all tiles. Defaults to light.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Undefined palette.</exception>
    [DefaultValue(MapStyle.Light)]
    public MapStyle MapStyle
    {
        get => mapStyle;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (mapStyle == value) return;
            mapStyle = value;
            ReloadTiles();
        }
    }

    /// <summary>Gets or sets the borrowed tile source. Null clears imagery while keeping pins interactive.</summary>
    /// <exception cref="ArgumentException">Missing attribution.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IMapProvider? Provider
    {
        get => provider;
        set
        {
            if (IsDisposed || Disposing || ReferenceEquals(value, provider)) return;
            // A metadata getter can install a newer source, throw or dispose the view.
            // Publish only a complete pair of metadata values for the current assignment.
            int version = ++providerVersion;
            string credit = value?.Attribution ?? string.Empty;
            if (version != providerVersion || IsDisposed || Disposing) return;
            if (value != null) ArgumentException.ThrowIfNullOrWhiteSpace(credit);
            bool cache = value?.AllowMemoryCache == true;
            if (version != providerVersion || IsDisposed || Disposing) return;
            Attribution = credit;
            allowCache = cache;
            provider = value;
            ReloadTiles();
        }
    }

    /// <summary>Gets the displayed provider credit, empty without a source.</summary>
    public string Attribution { get; private set; } = string.Empty;

    /// <summary>Gets the live, ordered set of unique pins. Last drawn wins hit testing.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public MapMarkerCollection Markers { get; }

    /// <summary>Gets or sets the selected ID. Null closes the callout. Removing its key clears selection.</summary>
    /// <exception cref="ArgumentException">The ID is absent.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? SelectedMarkerId
    {
        get => selectedId;
        set
        {
            if (value != null && !Markers.Contains(value)) throw new ArgumentException("Unknown marker.", nameof(value));
            if (value == selectedId) return;
            selectedId = value;
            Invalidate();
            NotifyAccessibilityClients(AccessibleEvents.Selection);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Raised after selection changes and invalidation, including removal and clearing.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Records an overlay composited after tiles and before pins. Draw synchronously in device pixels using the supplied scale.
    /// Do not retain the canvas. Changes to the camera, source or pin collection discard the recording. Call Invalidate when overlay data changes.</summary>
    public event EventHandler<PaintEventArgs>? PaintOverlay;

    private static void Validate(double value, double min, double max)
    {
        if (!double.IsFinite(value) || value < min || value > max)
            throw new ArgumentOutOfRangeException(nameof(value));
    }

    private double ClampZoom(double value)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        return Math.Clamp(value, minimumZoom, maximumZoom);
    }

    private double WorldSize => 256 * Math.Pow(2, zoom);

    private void MoveCamera(MapPoint target, double level)
    {
        target = new(Math.Clamp(target.Latitude, -latitudeLimit, latitudeLimit), target.Longitude);
        if (center == target && zoom == level) return;
        center = target;
        zoom = level;
        RetireTiles(clear: !allowCache);
        Invalidate();
        NotifyAccessibilityClients(AccessibleEvents.LocationChange);
    }

    /// <summary>Projects the nearest wrapped copy of a position.</summary>
    /// <param name="position">Position to project.</param>
    /// <returns>Logical client pixels, possibly outside the control.</returns>
    public PointF ToClient(MapPoint position)
    {
        double dx = position.X - center.X;
        dx -= Math.Floor(dx + .5);
        return new((float)(Width * .5 + dx * WorldSize), (float)(Height * .5 + (position.Y - center.Y) * WorldSize));
    }

    /// <summary>Converts logical pixels to a wrapped position, clamping beyond the poles.</summary>
    /// <param name="point">Logical client point.</param>
    /// <returns>The geographic position.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A component is nonfinite.</exception>
    public MapPoint FromClient(PointF point)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y)) throw new ArgumentOutOfRangeException(nameof(point));
        return MapPoint.FromWorld(center.X + (point.X - Width * .5) / WorldSize,
            center.Y + (point.Y - Height * .5) / WorldSize);
    }

    /// <summary>Changes zoom while preserving the position under the anchor where pan limits permit.</summary>
    /// <param name="level">Finite absolute zoom, clamped to the range.</param>
    /// <param name="anchor">Finite logical client point.</param>
    /// <exception cref="ArgumentOutOfRangeException">Nonfinite input.</exception>
    public void ZoomAt(double level, PointF anchor)
    {
        level = ClampZoom(level);
        var position = FromClient(anchor);
        if (level == zoom) return;
        double size = 256 * Math.Pow(2, level);
        MoveCamera(MapPoint.FromWorld(position.X - (anchor.X - Width * .5) / size,
            position.Y - (anchor.Y - Height * .5) / size), level);
    }

    /// <summary>Moves the center east and south by logical pixels, wrapping horizontally.</summary>
    /// <param name="dx">Finite horizontal offset.</param>
    /// <param name="dy">Finite vertical offset.</param>
    /// <exception cref="ArgumentOutOfRangeException">Nonfinite offset.</exception>
    public void PanBy(double dx, double dy)
    {
        if (!double.IsFinite(dx) || !double.IsFinite(dy)) throw new ArgumentOutOfRangeException(nameof(dx));
        Center = MapPoint.FromWorld(center.X + dx % WorldSize / WorldSize, center.Y + dy / WorldSize);
    }

    /// <summary>Fits marker centers using <see cref="FitBounds"/>.</summary>
    /// <param name="padding">Nonnegative logical inset.</param>
    /// <returns>False for no pins or insufficient space.</returns>
    public bool FitToMarkers(int padding = 24) => FitBounds(Markers.Select(marker => marker.Position), padding);

    /// <summary>Fits the shortest longitude arc and projected latitude span within camera limits.
    /// Coincident points use maximum zoom. Symmetric padding also reserves provider credit space.</summary>
    /// <param name="points">Finite sequence of geographic points.</param>
    /// <param name="padding">Logical pixels per edge.</param>
    /// <returns>False without changing the camera for empty input or insufficient space. Limits can prevent a complete fit.</returns>
    /// <exception cref="ArgumentNullException">Null sequence.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Negative padding.</exception>
    public bool FitBounds(IEnumerable<MapPoint> points, int padding = 24)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentOutOfRangeException.ThrowIfNegative(padding);
        double width = Width - 2d * padding, height = Height - 2d * (padding + (double)CreditHeight);
        if (width <= 0 || height <= 0) return false;
        var sorted = points.OrderBy(p => p.X).ToArray();
        if (sorted.Length == 0) return false;

        // Remove the largest empty gap on the circle, including the gap across ±180.
        double first = sorted[0].X, span = sorted[^1].X - first;
        for (int i = 1; i < sorted.Length; i++)
        {
            double candidate = 1 - (sorted[i].X - sorted[i - 1].X);
            if (candidate < span) (first, span) = (sorted[i].X, candidate);
        }
        double top = sorted.Min(p => p.Y), bottom = sorted.Max(p => p.Y);
        var target = MapPoint.FromWorld(first + span / 2, (top + bottom) / 2);
        double size = Math.Min(width / span, height / (bottom - top));
        MoveCamera(target, Math.Clamp(Math.Log2(size / 256), minimumZoom, maximumZoom));
        return true;
    }
}
