using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Topten.RichTextKit;

namespace ModernFormsNext;

/// <summary>Specifies how a marquee travels after showing its leading edge.</summary>
public enum MarqueeMode
{
    /// <summary>Exit, leave the configured gap, and re-enter from the other side.</summary>
    Continuous,
    /// <summary>Reveal the opposite edge once, then reset after the end pause.</summary>
    Single,
    /// <summary>Reveal the opposite edge and return along the same path.</summary>
    Bounce
}

/// <summary>Defines one noninteractive visual in logical units for a <see cref="Marquee"/>.</summary>
/// <remarks>
/// The callback draws at the local origin on a borrowed, scaled and clipped canvas on the UI thread.
/// Do not retain the canvas, change control state while drawing or dispose resources still in use.
/// The application owns all captured resources. Set the marquee text to the equivalent accessible description.
/// </remarks>
public sealed class MarqueeContent
{
    /// <summary>Describes the bounds and drawing operation for arbitrary Skia content.</summary>
    /// <param name="size">Positive logical width and height.</param>
    /// <param name="draw">A synchronous drawing operation. Exceptions propagate through painting.</param>
    /// <exception cref="ArgumentOutOfRangeException">Either dimension is nonpositive.</exception>
    /// <exception cref="ArgumentNullException">The callback is null.</exception>
    public MarqueeContent(Size size, Action<SKCanvas> draw)
    {
        if (size.Width <= 0 || size.Height <= 0) throw new ArgumentOutOfRangeException(nameof(size));
        Size = size;
        Draw = draw ?? throw new ArgumentNullException(nameof(draw));
    }

    /// <summary>Gets the fixed logical size before display scaling.</summary>
    public Size Size { get; }
    internal Action<SKCanvas> Draw { get; }
}

/// <summary>Reveals overflowing text or artwork inside a stationary, focusable viewport.</summary>
/// <remarks>
/// Use on the UI thread. Playback starts on display and respects scheduler motion preferences.
/// Text, visual, geometry and path changes reset the journey without clearing an explicit pause or stop.
/// Frames change only the painted offset. Focus, hover and presses suspend motion. Use arrows or drag
/// to read at rest. The full <see cref="Control.Text"/> remains available to accessibility clients.
/// </remarks>
/// <example><code>
/// var status = form.Controls.Add(new Marquee { Width = 160, Text = "Package ready for collection" });
/// status.Mode = MarqueeMode.Bounce;
/// status.RepeatCount = 2;
/// </code></example>
[DefaultProperty(nameof(Text)), DefaultEvent(nameof(Completed))]
public sealed class Marquee : Control
{
    private const string AnimationKey = "Marquee.Travel";
    private AnimationScheduler? scheduler;
    private AnimationHandle? run;
    private MarqueeContent? content;
    private TextBlock? block;
    private Metrics? metrics;
    private double elapsed, offset, extent, viewport;
    private bool paused, stopped, hovering;
    private int? pointer;
    private int lastPoint;
    private int generation;

    /// <summary>Creates a horizontal, overflow-only marquee with a static text accessibility role.</summary>
    public Marquee()
    {
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleControlType = AccessibleControlType.Text;
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(200, 32);

    /// <summary>Gets or sets a borrowed visual. Null (default) paints the text instead.</summary>
    /// <remarks>Replacement releases the old reference without disposing caller resources. Runtime only.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public MarqueeContent? Content
    {
        get => content;
        set
        {
            if (ReferenceEquals(content, value)) return;
            content = value;
            ResetGeometry();
        }
    }

    /// <summary>Gets or sets the path. Continuous by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is undefined.</exception>
    [DefaultValue(MarqueeMode.Continuous)]
    public MarqueeMode Mode
    {
        get;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (field == value) return;
            field = value;
            ResetGeometry();
        }
    } = MarqueeMode.Continuous;

    /// <summary>Gets or sets the travel axis. Horizontal uses one line, vertical wraps to the viewport width.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is undefined.</exception>
    [DefaultValue(Orientation.Horizontal)]
    public Orientation Orientation
    {
        get;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (field == value) return;
            field = value;
            ResetGeometry();
        }
    } = Orientation.Horizontal;

    /// <summary>Gets or sets whether to invert logical travel. Horizontal travel follows RightToLeft by default.</summary>
    [DefaultValue(false)]
    public bool Reverse
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            ResetGeometry();
        }
    }

    /// <summary>Gets or sets whether fitting content should also move. False by default.</summary>
    [DefaultValue(false)]
    public bool AlwaysScroll
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            ResetGeometry();
        }
    }

    /// <summary>Gets or sets the positive speed in logical pixels per second. Defaults to 48.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonpositive.</exception>
    [DefaultValue(48)]
    public int Speed
    {
        get;
        set
        {
            if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (field == value) return;
            field = value;
            ResetGeometry();
        }
    } = 48;

    /// <summary>Gets or sets the milliseconds per traversal, excluding pauses. Zero selects Speed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    [DefaultValue(0)]
    public int Duration
    {
        get;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (field == value) return;
            field = value;
            ResetGeometry();
        }
    }

    /// <summary>Gets or sets the blank distance in logical pixels between continuous passes. Defaults to 24.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    [DefaultValue(24)]
    public int Gap
    {
        get;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (field == value) return;
            field = value;
            ResetGeometry();
        }
    } = 24;

    /// <summary>Gets or sets the initial hold per cycle in milliseconds. Defaults to zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    [DefaultValue(0)]
    public int LeadPause
    {
        get;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (field == value) return;
            field = value;
            ResetGeometry();
        }
    }

    /// <summary>Gets or sets the hold at the opposite edge in milliseconds. Defaults to zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    [DefaultValue(0)]
    public int EndPause
    {
        get;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (field == value) return;
            field = value;
            ResetGeometry();
        }
    }

    /// <summary>Gets or sets the cycle limit. Zero repeats indefinitely. Single always runs once.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    [DefaultValue(0)]
    public int RepeatCount
    {
        get;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            if (field == value) return;
            field = value;
            ResetGeometry();
        }
    }

    /// <summary>Occurs once after a finite run stops, resets and requests repaint, on the UI thread.</summary>
    /// <remarks>Stop and interruption do not raise this event. Handlers may play again or dispose the control.</remarks>
    public event EventHandler? Completed;

    /// <summary>Restarts at the logical beginning, clearing explicit pause and stop.</summary>
    public void Play()
    {
        paused = stopped = false;
        ResetGeometry();
    }

    /// <summary>Freezes the current frame until Resume or Play, independently of automatic suspension.</summary>
    public void Pause()
    {
        paused = true;
        Unsubscribe();
    }

    /// <summary>Clears explicit pause. A stopped or completed control requires Play.</summary>
    public void Resume()
    {
        paused = false;
        Synchronize();
    }

    /// <summary>Stops without completion and restores the logical leading edge.</summary>
    public void Stop()
    {
        stopped = true;
        paused = false;
        Unsubscribe();
        elapsed = offset = 0;
        if (!IsDisposed && !Disposing) Invalidate();
    }

    private bool Horizontal => Orientation == Orientation.Horizontal;
    private bool Flipped => Reverse ^ (Horizontal && RightToLeft == RightToLeft.Yes);
    private double Overflow => Math.Max(0, extent - viewport);
    private WindowBase? observedWindow;
    private bool hostManaged;

    // ControlAdapter.Visible describes tree membership even before Show and after Hide.
    // Standalone surfaces have no WindowBase, but do have a live input/focus root.
    private bool Available
    {
        get
        {
            if (IsDisposed || Disposing || !Visible || !Enabled) return false;
            Control root = this;
            while (true)
            {
                if (root.Site?.DesignMode == true || root.Disposing || root.IsDisposed) return false;
                if (root.Parent is not { } parent) break;
                root = parent;
            }
            if (!root.IsCommandRoutingRoot || !root.IsFocusRootAvailable) return false;
            if (root is not ControlAdapter adapter) return true;
            var window = adapter.ParentForm;
            return window.shown && window.Visible && window.Site?.DesignMode != true &&
                (!hostManaged || window.PlatformHandle.Handle != IntPtr.Zero);
        }
    }

    private void Observe(WindowBase? window)
    {
        if (window == observedWindow) return;
        if (observedWindow is { } previous)
        {
            previous.Shown -= PresentationChanged;
            previous.VisibleChanged -= PresentationChanged;
            previous.Activated -= PresentationChanged;
            previous.Deactivated -= PresentationChanged;
        }
        observedWindow = window;
        hostManaged = window?.window.TryGetFeature(typeof(IWindowHostPolicy)) is IWindowHostPolicy { IsHostManaged: true };
        if (window is null) return;
        window.Shown += PresentationChanged;
        window.VisibleChanged += PresentationChanged;
        window.Activated += PresentationChanged;
        window.Deactivated += PresentationChanged;
    }

    private void PresentationChanged(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, observedWindow)) Synchronize();
    }

    private void CancelRun()
    {
        generation++;
        var previous = run;
        run = null;
        previous?.Cancel();
    }

    private void Unsubscribe()
    {
        CancelRun();
        if (scheduler is not null) scheduler.Policy.Changed -= PolicyChanged;
        scheduler = null;
    }

    private void Disconnect()
    {
        Unsubscribe();
        hovering = false;
        pointer = null;
    }

    // Owner cancellation precedes parent callbacks. Retire the policy listener even if
    // an ancestor throws before forwarding visibility, or an HWND closes without disposal.
    internal override void CancelOwnedControlAnimations()
    {
        Observe(null);
        Disconnect();
        base.CancelOwnedControlAnimations();
    }

    internal override void OnPresentationContentMetricsChanged() => ResetGeometry();

    private void PolicyChanged(object? sender, EventArgs e)
    {
        var current = scheduler;
        if (current is null || sender != current.Policy) return;
        current.RunFrameworkContinuation(() =>
        {
            if (scheduler != current) return;
            CancelRun();
            if (current.Policy.ShouldCompleteImmediately)
            {
                elapsed = offset = 0;
                Invalidate();
            }
            Synchronize();
        }, error => throw error);
    }

    private void ResetGeometry()
    {
        CancelRun();
        metrics = null;
        block = null;
        elapsed = offset = 0;
        if (IsDisposed || Disposing) return;
        Invalidate();
        Synchronize();
    }

    private readonly record struct Metrics(Rectangle Area, float Scale, SKTypeface Font, int Pixels,
        FontStyle Style, double LineHeight, double Spacing, SKColor Color, string Culture, string UiCulture);

    private void Measure()
    {
        var style = CurrentStyle;
        var next = new Metrics(PaddedClientRectangle, ScaleFactor.Width, style.GetFont(),
            LogicalToDeviceUnits(style.GetFontSize()), style.GetFontStyle(), style.GetLineHeight(),
            TextMeasurer.GetDeviceLetterSpacing(this), Enabled ? style.GetForegroundColor() : Theme.ForegroundDisabledColor,
            CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name);
        if (metrics == next) return;
        // Changing foreground for focus or disability must not rewind a reading position.
        if (metrics is not { } old || (old with { Color = next.Color }) != next)
        {
            CancelRun();
            elapsed = offset = 0;
        }
        extent = 0;
        block = null;
        var area = next.Area;
        viewport = Horizontal ? area.Width : area.Height;
        if (area.Width > 0 && area.Height > 0)
        {
            if (Content is { } visual)
                extent = (Horizontal ? visual.Size.Width : visual.Size.Height) * (double)next.Scale;
            else if (!string.IsNullOrWhiteSpace(Text))
            {
                block = TextMeasurer.CreateTextBlock(Text, next.Font, next.Pixels,
                    new Size(Horizontal ? int.MaxValue : area.Width, int.MaxValue),
                    color: next.Color, maxLines: Horizontal ? 1 : null, fontStyle: next.Style,
                    lineHeight: next.LineHeight, letterSpacing: next.Spacing);
                extent = Math.Ceiling(Horizontal ? block.MeasuredWidth : block.MeasuredHeight);
            }
        }
        metrics = next;
    }

    private void Synchronize(bool measured = false)
    {
        var window = FindWindow();
        Observe(!IsDisposed && !Disposing && window is { InputBindingsClosed: false, IsBackendClosed: false }
            ? window : null);
        if (!Available)
        {
            Disconnect();
            return;
        }
        if (!measured) Measure();
        if (paused || stopped || extent <= 0 || (!AlwaysScroll && Overflow == 0))
        {
            Unsubscribe();
            return;
        }
        if (scheduler is null)
        {
            scheduler = AnimationSchedulerOverride ?? AnimationScheduler.Default;
            scheduler.Policy.Changed += PolicyChanged;
        }
        if (hovering || pointer.HasValue || Focused || scheduler.Policy.ShouldCompleteImmediately)
        {
            CancelRun();
            return;
        }
        if (run is { State: AnimationState.Running or AnimationState.Created or AnimationState.Paused }) return;

        int token = ++generation;
        double start = elapsed;
        double scale = scheduler.Policy.EffectiveDurationScale;
        // A long scheduler window keeps one registration across repeats. Use elapsed ticks,
        // never float progress, to preserve precision and skip missed cycles in constant time.
        var interval = TimeSpan.FromDays(365);
        if (scale * interval.Ticks is < 1 or >= long.MaxValue) return;
        var handle = scheduler.StartFrames(this, AnimationKey, frame =>
        {
            if (token != generation || scheduler is null || scheduler.Policy.ShouldCompleteImmediately) return;
            if (!Available) { Disconnect(); return; }
            elapsed = start + frame.Elapsed.TotalMilliseconds / scale;
            Advance();
            if (token == generation && frame.Progress >= 1)
            {
                CancelRun();
                Synchronize();
            }
        }, new AnimationOptions { Duration = interval });
        if (token == generation) run = handle;
        else handle.Cancel();
    }

    private void Advance()
    {
        double scale = ScaleFactor.Width;
        double edge = extent - viewport;
        bool loop = Mode == MarqueeMode.Continuous;
        double gap = Gap * scale;
        // One visual exits fully before its origin wraps. No cloned targets or child layout.
        double distance = loop ? extent + viewport + gap : Math.Abs(edge);
        if (distance == 0) distance = extent;
        double travel = Duration > 0 ? Duration : 1000 * distance / (Speed * scale);
        double cycle = LeadPause + travel * (Mode == MarqueeMode.Bounce ? 2 : 1) + EndPause;
        int limit = Mode == MarqueeMode.Single ? 1 : RepeatCount;
        if (limit > 0 && elapsed >= cycle * limit)
        {
            Stop();
            // Invalidation itself can synchronously restart, replace or dispose the owner.
            if (stopped && !IsDisposed && !Disposing) Completed?.Invoke(this, EventArgs.Empty);
            return;
        }

        double time = Math.Max(0, elapsed % cycle - LeadPause);
        double pauseAt = loop ? travel * Overflow / distance : travel;
        if (time > pauseAt) time = Math.Max(pauseAt, time - EndPause);
        double progress = time / travel;
        if (progress > 1) progress = 2 - progress;
        double next = progress * distance;
        if (loop && next >= extent) next -= distance;
        if (!loop && edge < 0) next = -next;
        if (offset == next) return;
        offset = next;
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        Measure();
        Synchronize(measured: true);
        var area = PaddedClientRectangle;
        if (extent <= 0) return;
        float along = (float)(Flipped ? viewport - extent + offset : -offset);
        var canvas = e.Canvas;
        int save = canvas.Save();
        try
        {
            canvas.ClipRect(area.ToSKRect());
            canvas.Translate(area.X + (Horizontal ? along : 0), area.Y + (Horizontal ? 0 : along));
            if (Content is { } visual)
            {
                canvas.Scale(ScaleFactor.Width);
                canvas.ClipRect(SKRect.Create(visual.Size.Width, visual.Size.Height));
                visual.Draw(canvas);
            }
            else if (block is { } text)
            {
                float top = Horizontal ? Math.Max(0, (area.Height - text.MeasuredHeight) / 2) : 0;
                text.Paint(canvas, new SKPoint(0, top));
            }
        }
        finally { canvas.RestoreToCount(save); }
    }

    // Manual navigation enters a persistent reading state. Resume starts at the selected edge
    // position on the outward leg, even if the visual was in the gap when touched.
    private void Reveal(double position)
    {
        if (Overflow <= 0) return;
        Pause();
        offset = Math.Clamp(position, 0, Overflow);
        double distance = Mode == MarqueeMode.Continuous ? extent + viewport + Gap * ScaleFactor.Width : Overflow;
        elapsed = LeadPause + offset * (Duration > 0 ? Duration / distance : 1000 / (Speed * ScaleFactor.Width));
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || !Available || !Focused || e.Control || e.Alt) return;
        if (Overflow <= 0 && e.KeyCode != Keys.Space) return;
        double step = Math.Max(1, viewport * 0.75) * (Flipped ? -1 : 1);
        if (e.KeyCode == Keys.Home) Reveal(0);
        else if (e.KeyCode == Keys.End) Reveal(Overflow);
        else if (e.KeyCode == (Horizontal ? Keys.Right : Keys.Down)) Reveal(offset + step);
        else if (e.KeyCode == (Horizontal ? Keys.Left : Keys.Up)) Reveal(offset - step);
        else if (e.KeyCode == Keys.Space) { if (paused) Resume(); else Pause(); }
        else return;
        e.Handled = true;
    }

    // Decline a second capture before the surface records it. Otherwise the shared
    // router defers MouseUp while another pointer still owns this target.
    internal override bool AcceptsPointerDown => pointer is null && Available;

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        pointer = e.PointerId;
        lastPoint = Horizontal ? e.X : e.Y;
        CancelRun();
        base.OnMouseDown(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (pointer == e.PointerId)
        {
            int point = Horizontal ? e.X : e.Y;
            double delta = (double)point - lastPoint;
            lastPoint = point;
            if (delta != 0) Reveal(offset + (Flipped ? 1 : -1) * delta);
        }
        base.OnMouseMove(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (pointer == e.PointerId) pointer = null;
        Synchronize();
        base.OnMouseUp(e);
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (pointerId is null || pointer == pointerId) pointer = null;
        try { base.CancelPointerInteraction(pointerId); }
        finally { Synchronize(); }
    }

    /// <inheritdoc/>
    protected override void OnMouseEnter(MouseEventArgs e)
    {
        hovering = e.PointerKind == PointerDeviceKind.Mouse;
        Synchronize();
        base.OnMouseEnter(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseLeave(EventArgs e)
    {
        hovering = false;
        Synchronize();
        base.OnMouseLeave(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Observe(null);
            Disconnect();
            content = null;
            block = null;
            metrics = null;
        }
        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    protected override ControlCollection CreateControlsInstance() => new LeafCollection(this);

    private sealed class LeafCollection(Marquee owner) : ControlCollection(owner)
    {
        public override void Insert(int index, Control item) =>
            throw new InvalidOperationException("Use Marquee.Content for noninteractive artwork.");
    }

    /// <inheritdoc/>
    protected override void OnGotFocus(EventArgs e)
    {
        try { base.OnGotFocus(e); }
        finally { Synchronize(); }
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        try { base.OnLostFocus(e); }
        finally { Synchronize(); }
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        try { base.OnVisibleChanged(e); }
        finally { Synchronize(); }
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        try { base.OnEnabledChanged(e); }
        finally { Synchronize(); }
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        try { base.OnParentChanged(e); }
        finally { Synchronize(); }
    }

    /// <inheritdoc/>
    protected override void OnTextChanged(EventArgs e)
    {
        try { base.OnTextChanged(e); }
        finally { ResetGeometry(); }
    }

    /// <inheritdoc/>
    protected override void OnFontChanged(EventArgs e)
    {
        try { base.OnFontChanged(e); }
        finally { ResetGeometry(); }
    }

    /// <inheritdoc/>
    protected internal override void OnThemeChanged(EventArgs e)
    {
        try { base.OnThemeChanged(e); }
        finally { ResetGeometry(); }
    }

    /// <inheritdoc/>
    protected override void OnPaddingChanged(EventArgs e)
    {
        try { base.OnPaddingChanged(e); }
        finally { ResetGeometry(); }
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(EventArgs e)
    {
        try { base.OnSizeChanged(e); }
        finally { ResetGeometry(); }
    }

    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e)
    {
        try { base.OnRightToLeftChanged(e); }
        finally { ResetGeometry(); }
    }

    /// <inheritdoc/>
    protected override void OnDpiChanged(EventArgs e)
    {
        metrics = null;
        block = null;
        try { base.OnDpiChanged(e); }
        finally { Synchronize(); }
    }
}
