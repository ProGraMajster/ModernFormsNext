using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Text;
using ModernFormsNext.Animations;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Specifies the outline of each dot.</summary>
public enum DotMatrixShape
{
    /// <summary>Draw a filled circle.</summary>
    Circle,
    /// <summary>Draw a filled square.</summary>
    Square
}

/// <summary>Specifies how dot measurements become device pixels.</summary>
public enum DotMatrixScaling
{
    /// <summary>Follow display DPI.</summary>
    Logical,
    /// <summary>Follow DPI and the resolved font size relative to 14 logical units.</summary>
    Text,
    /// <summary>Use physical pixels independent of DPI.</summary>
    Device
}

/// <summary>Displays a single row of noninteractive, individually addressable dot cells.</summary>
/// <remarks>Use on the UI thread. The original <see cref="Control.Text"/> remains accessible.
/// Visual presentation takes the first 256 graphemes in logical order. A cluster longer than
/// 64 UTF-16 units terminates the preview with a question mark. Alignment is physical even
/// in right-to-left layouts. Text changes invalidate before the inherited text and accessibility events.</remarks>
/// <example><code>var reading = new DotMatrixDisplay { Text = "-3.5", FixedCells = 6 };</code></example>
public sealed class DotMatrixDisplay : Control
{
    private const int Limit = 256;
    private readonly DotMatrixFont font = new();
    private readonly Dictionary<string, string> cache = new(StringComparer.Ordinal);
    private string[] elements = [];
    private bool truncated;
    private DotMatrixResolution resolution = new();
    private IDotMatrixGlyphProvider? provider;
    private DotMatrixPalette? palette;
    private SKColor? onColor, offColor;
    private int fixedCells, diameter = 3, spacing = 1;
    private float scale = 1;
    private bool inactive = true, glow, highContrast;
    private DotMatrixShape shape;
    private DotMatrixScaling policy;
    private ContentAlignment alignment = ContentAlignment.MiddleLeft;
    private float[]? offsets;
    private float cachedPitch;
    private uint generation;
    private bool resolving;
    private MotionListener? listener;
    private ContrastListener? contrast;

    // Use the richer snapshot event where available. A legacy colors event alone does
    // not signal when a host loses detection and should restore the authored palette.
    private sealed class ContrastListener(DotMatrixDisplay display, IPlatformSettings settings)
    {
        private readonly WeakReference<DotMatrixDisplay> target = new(display);
        public IPlatformSettings Settings => settings;
        public PlatformColorValues? Colors { get; private set; }

        public void Attach()
        {
            if (settings is IPlatformAccessibilitySettings source) {
                Colors = source.GetAccessibilityPreferences().ColorValues;
                source.AccessibilityPreferencesChanged += PreferencesChanged;
            } else {
                Colors = settings.GetColorValues();
                settings.ColorValuesChanged += ColorsChanged;
            }
        }

        public void Detach()
        {
            if (settings is IPlatformAccessibilitySettings source)
                source.AccessibilityPreferencesChanged -= PreferencesChanged;
            else settings.ColorValuesChanged -= ColorsChanged;
        }

        private void PreferencesChanged(object? sender, PlatformAccessibilityPreferences e) => Update(e.ColorValues);

        private void ColorsChanged(object? sender, PlatformColorValues colors)
        {
            var dispatcher = WindowKit.Threading.Dispatcher.UIThread;
            if (dispatcher.CheckAccess()) Update(colors);
            else dispatcher.Post(() => Update(colors));
        }

        private void Update(PlatformColorValues? colors)
        {
            if (!target.TryGetTarget(out var owner) || owner.IsDisposed) { Detach(); return; }
            if (owner.contrast != this || Colors == colors) return;
            Colors = colors;
            owner.Invalidate();
        }
    }

    // A process scheduler must not keep a detached display alive. The policy may change
    // off-thread, so only the UI dispatcher touches the control and its cached pixels.
    private sealed class MotionListener(DotMatrixDisplay display, AnimationPolicy policy)
    {
        private readonly WeakReference<DotMatrixDisplay> target = new(display);

        public void Attach() => policy.Changed += Changed;
        public void Detach() => policy.Changed -= Changed;

        private void Changed(object? sender, EventArgs e)
        {
            var dispatcher = WindowKit.Threading.Dispatcher.UIThread;
            if (dispatcher.CheckAccess()) Refresh();
            else dispatcher.Post(Refresh);
        }

        private void Refresh()
        {
            if (!target.TryGetTarget(out var owner) || owner.IsDisposed) Detach();
            else if (owner.Glow) owner.Invalidate();
        }
    }

    /// <summary>Creates an empty, nonselectable display with no animation clock.</summary>
    public DotMatrixDisplay()
    {
        SetControlBehavior(ControlBehaviors.Selectable, false);
        SetControlBehavior(ControlBehaviors.InvalidateOnTextChanged, false);
        TabStop = false;
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(220, 40);

    /// <summary>Gets or sets the number of reserved cells. Zero follows content.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The count is outside 0 through 256.</exception>
    [DefaultValue(0)]
    public int FixedCells {
        get => fixedCells;
        set {
            if (value is < 0 or > Limit) throw new ArgumentOutOfRangeException(nameof(value));
            if (value == fixedCells) return;
            fixedCells = value;
            ReadElements();
            Invalidate();
        }
    }

    /// <summary>Gets or sets the grid for each cell. Defaults to five by seven.</summary>
    /// <exception cref="ArgumentNullException">The grid is null.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DotMatrixResolution Resolution {
        get => resolution;
        set {
            ArgumentNullException.ThrowIfNull(value);
            if (resolution == value) return;
            generation++;
            resolution = value;
            offsets = null;
            cache.Clear();
            Invalidate();
        }
    }

    /// <summary>Gets or sets a borrowed provider. Null restores the built-in font and clears cached masks.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IDotMatrixGlyphProvider? GlyphProvider {
        get => provider;
        set {
            if (ReferenceEquals(provider, value)) return;
            generation++;
            provider = value;
            cache.Clear();
            Invalidate();
        }
    }

    /// <summary>Gets or sets the optional palette. Null follows the current style.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DotMatrixPalette? Palette { get => palette; set => Change(ref palette, value); }

    /// <summary>Gets or sets the active color override. Null uses the palette or foreground.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SKColor? OnColor { get => onColor; set => Change(ref onColor, value); }

    /// <summary>Gets or sets the inactive color override. Null uses the palette or translucent foreground.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SKColor? OffColor { get => offColor; set => Change(ref offColor, value); }

    /// <summary>Gets or sets whether to paint inactive dots. Defaults to true.</summary>
    [DefaultValue(true)]
    public bool ShowInactiveDots { get => inactive; set => Change(ref inactive, value); }

    /// <summary>Gets or sets whether active dots have a static halo when effects are permitted.</summary>
    [DefaultValue(false)]
    public bool Glow {
        get => glow;
        set {
            if (!value) {
                listener?.Detach();
                listener = null;
            }
            Change(ref glow, value);
        }
    }

    /// <summary>Gets or sets a local request to suppress halos, inactive dots and color overrides.</summary>
    /// <remarks>Defaults to false. System high contrast takes precedence and uses the platform
    /// foreground and background when supplied, without changing this property.</remarks>
    [DefaultValue(false)]
    public bool HighContrast { get => highContrast; set => Change(ref highContrast, value); }

    /// <summary>Gets or sets the unscaled diameter or side length. Defaults to three.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside 1 through 64.</exception>
    [DefaultValue(3)]
    public int DotDiameter {
        get => diameter;
        set {
            if (value is < 1 or > 64) throw new ArgumentOutOfRangeException(nameof(value));
            Change(ref diameter, value);
        }
    }

    /// <summary>Gets or sets the unscaled gap between dots. Defaults to one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside 0 through 64.</exception>
    [DefaultValue(1)]
    public int DotSpacing {
        get => spacing;
        set {
            if (value is < 0 or > 64) throw new ArgumentOutOfRangeException(nameof(value));
            Change(ref spacing, value);
        }
    }

    /// <summary>Gets or sets the multiplier applied after the scaling policy. Defaults to one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Nonfinite or outside 0.25 through 8.</exception>
    [DefaultValue(1f)]
    public float DotScale {
        get => scale;
        set {
            if (!float.IsFinite(value) || value is < .25f or > 8) throw new ArgumentOutOfRangeException(nameof(value));
            Change(ref scale, value);
        }
    }

    /// <summary>Gets or sets the dot outline. Defaults to circles.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Undefined shape.</exception>
    [DefaultValue(DotMatrixShape.Circle)]
    public DotMatrixShape DotShape { get => shape; set => ChangeEnum(ref shape, value); }

    /// <summary>Gets or sets the sizing policy. Defaults to logical units.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Undefined policy.</exception>
    [DefaultValue(DotMatrixScaling.Logical)]
    public DotMatrixScaling ScalePolicy { get => policy; set => ChangeEnum(ref policy, value); }

    /// <summary>Gets or sets physical alignment of the grid and of shorter text within reserved cells.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Undefined alignment.</exception>
    [DefaultValue(ContentAlignment.MiddleLeft)]
    public ContentAlignment TextAlign { get => alignment; set => ChangeEnum(ref alignment, value); }

    /// <summary>Gets the unclipped grid in local device pixels, excluding halos and discarded cells.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public RectangleF MatrixBounds => Measure().Bounds;

    /// <summary>Gets whether the padded client area or the cell or grapheme limits truncate the display.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsClipped => truncated || (CellCount != 0 && !((RectangleF)PaddedClientRectangle).Contains(MatrixBounds));

    private int CellCount => fixedCells == 0 ? elements.Length : fixedCells;
    private int Horizontal => alignment switch {
        ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => 2,
        ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => 1,
        _ => 0
    };
    private int Start => (CellCount - elements.Length) * Horizontal / 2;

    private void ChangeEnum<T>(ref T field, T value) where T : struct, Enum
    {
        if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
        Change(ref field, value);
    }

    private void Change<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        generation++;
        field = value;
        Invalidate();
    }

    private void ReadElements()
    {
        generation++;
        var remaining = Text.AsSpan();
        var next = new List<string>();
        while (!remaining.IsEmpty && next.Count < (fixedCells == 0 ? Limit : fixedCells)) {
            // Bound segmentation even for a single adversarial run of combining marks.
            int length = StringInfo.GetNextTextElementLength(remaining[..Math.Min(66, remaining.Length)]);
            if (length > 64) {
                next.Add("?");
                break;
            }
            var element = remaining[..length];
            next.Add(Rune.DecodeFromUtf16(element, out _, out _) == System.Buffers.OperationStatus.Done ? element.ToString() : "?");
            remaining = remaining[length..];
        }
        truncated = !remaining.IsEmpty;
        elements = next.ToArray();
    }

    /// <inheritdoc/>
    protected override void OnTextChanged(EventArgs e)
    {
        var old = elements;
        ReadElements();
        if (old.Length != elements.Length || glow) {
            Invalidate();
        } else {
            int first = 0, last = old.Length - 1;
            while (first <= last && old[first] == elements[first]) first++;
            while (last >= first && old[last] == elements[last]) last--;
            if (first <= last) {
                var m = Measure();
                // Round outwards, including the antialiased fringe at fractional scales.
                int left = (int)MathF.Floor(m.Bounds.Left + (Start + first) * m.Stride) - 1;
                int right = (int)MathF.Ceiling(m.Bounds.Left + (Start + last + 1) * m.Stride) + 1;
                var dirty = Rectangle.Intersect(PaddedClientRectangle,
                    Rectangle.FromLTRB(left, (int)MathF.Floor(m.Bounds.Top) - 1, right, (int)MathF.Ceiling(m.Bounds.Bottom) + 1));
                if (dirty.Width > 0 && dirty.Height > 0) Invalidate(dirty);
            }
        }
        base.OnTextChanged(e);
    }

    private readonly record struct Metrics(RectangleF Bounds, float Pitch, float Diameter, float Stride);

    private Metrics Measure()
    {
        if (CellCount == 0) return default;
        var area = PaddedClientRectangle;
        double factor = policy == DotMatrixScaling.Device ? 1 : Scaling;
        if (policy == DotMatrixScaling.Text) factor *= CurrentStyle.GetFontSize() / 14d;
        // Even the widest legal matrix stays below 18 million pixels at maximum scale.
        float unit = double.IsFinite(factor) ? (float)Math.Clamp(factor * scale, .125, 32) : 1;
        float pitch = unit * (diameter + spacing);
        float stride = (resolution.Columns + 1) * pitch;
        float width = CellCount * stride - pitch - spacing * unit;
        float height = resolution.Rows * pitch - spacing * unit;
        int vertical = alignment switch {
            ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => 2,
            ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight => 1,
            _ => 0
        };
        return new(new(area.Left + (area.Width - width) * Horizontal / 2,
            area.Top + (area.Height - height) * vertical / 2, width, height), pitch, diameter * unit, stride);
    }

    private string? Mask(string element)
    {
        if (cache.TryGetValue(element, out var mask)) return mask;
        if (provider is { } current) {
            // Application callbacks can even switch away and back to the same provider.
            // Validate before reading grid fields or publishing either a result or a fallback.
            uint started = generation, content = RenderContentRevision;
            long parentVersion = AccessibilityTreeVersion;
            resolving = true;
            try { mask = current.GetGlyph(element, resolution); }
            catch (Exception error) when (error is not OutOfMemoryException) { mask = null; }
            finally { resolving = false; }
            if (IsDisposed || Disposing) return null;
            if (started != generation || content != RenderContentRevision || parentVersion != AccessibilityTreeVersion) {
                Invalidate();
                return null;
            }
        }
        if (mask is null || mask.Length != resolution.Columns * resolution.Rows ||
            mask.AsSpan().ContainsAnyExcept('0', '1'))
            mask = font.GetGlyph(element, resolution);
        if (cache.Count == 128) cache.Clear();
        cache.Add(element, mask);
        return mask;
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        if (IsDisposed || Disposing || resolving) return;
        // Detached Designer previews can run on a different thread from the Windows
        // settings owner. They paint authored values and never acquire live services.
        bool mounted = FindWindow() is not null && Site?.DesignMode != true;
        var settings = mounted ? WindowKit.AvaloniaGlobals.GetService<IPlatformSettings>() : null;
        if (!ReferenceEquals(contrast?.Settings, settings)) {
            contrast?.Detach();
            contrast = null;
            if (settings is not null) {
                var next = new ContrastListener(this, settings);
                next.Attach();
                contrast = next;
            }
        }
        var m = Measure();
        var area = PaddedClientRectangle;
        if (area.Width > 0 && area.Height > 0 && (CellCount != 0 || contrast?.Colors?.ContrastPreference == ColorContrastPreference.High)) {
            using var restore = new SKAutoCanvasRestore(e.Canvas);
            e.Canvas.ClipRect(new SKRect(area.Left, area.Top, area.Right, area.Bottom));
            using var paint = new SKPaint { IsAntialias = true };
            if (!Draw(e.Canvas, paint, m, mounted)) return;
        }
        base.OnPaint(e);
    }

    private bool Draw(SKCanvas canvas, SKPaint paint, Metrics m, bool mounted)
    {
        if (offsets is null || cachedPitch != m.Pitch) {
            cachedPitch = m.Pitch;
            offsets = new float[Math.Max(resolution.Rows, resolution.Columns)];
            for (int i = 0; i < offsets.Length; i++) offsets[i] = i * m.Pitch;
        }
        var colors = contrast?.Colors;
        bool systemContrast = colors?.ContrastPreference == ColorContrastPreference.High;
        bool strong = highContrast || systemContrast;
        var foreground = CurrentStyle.GetForegroundColor();
        if (systemContrast && colors?.ForegroundColor is { } fore)
            foreground = new SKColor(fore.R, fore.G, fore.B, fore.A);
        if (systemContrast && colors?.BackgroundColor is { } back)
            canvas.DrawColor(new SKColor(back.R, back.G, back.B, back.A));
        var active = strong ? foreground : onColor ?? palette?.On ?? foreground;
        var dim = offColor ?? palette?.Off ?? foreground.WithAlpha(42);
        if (glow && mounted && listener is null) {
            listener = new(this, AnimationScheduler.Default.Policy);
            listener.Attach();
        }
        bool halo = glow && Enabled && !strong && (!mounted || !AnimationScheduler.Default.Policy.ShouldCompleteImmediately);
        var clip = canvas.LocalClipBounds;
        int start = Start;
        for (int cell = 0; cell < CellCount; cell++) {
            float left = m.Bounds.Left + cell * m.Stride;
            if (left + m.Stride + m.Diameter < clip.Left || left - m.Diameter > clip.Right) continue;
            int index = cell - start;
            string? mask = null;
            if (index >= 0 && index < elements.Length) {
                mask = Mask(elements[index]);
                if (mask is null) return false;
            }
            for (int row = 0; row < resolution.Rows; row++)
                for (int col = 0; col < resolution.Columns; col++) {
                    bool lit = mask?[row * resolution.Columns + col] == '1';
                    if (!lit && (!inactive || strong)) continue;
                    float x = left + offsets[col], y = m.Bounds.Top + offsets[row];
                    float radius = m.Diameter / 2;
                    if (lit && halo) {
                        paint.Color = active.WithAlpha((byte)(active.Alpha / 5));
                        canvas.DrawCircle(x + radius, y + radius, m.Diameter, paint);
                    }
                    paint.Color = lit ? active : dim;
                    if (shape == DotMatrixShape.Circle)
                        canvas.DrawCircle(x + radius, y + radius, radius, paint);
                    else canvas.DrawRect(x, y, m.Diameter, m.Diameter, paint);
                }
        }
        return true;
    }

    private void Disconnect()
    {
        contrast?.Detach();
        contrast = null;
        listener?.Detach();
        listener = null;
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        Disconnect();
        base.OnParentChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing) {
            // A callback may dispose a still-mounted child. Keep the parent from
            // allocating another backing bitmap for it on the next composition.
            if (resolving && !IsDisposed && !Disposing && Visible) Visible = false;
            Disconnect();
            cache.Clear();
            provider = null;
            elements = [];
            offsets = null;
        }
        base.Dispose(disposing);
    }
}
