using System.ComponentModel;
using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Describes the current or most recently ended matrix exercise.</summary>
public enum PatternEntryState
{
    /// <summary>No exercise has started since construction or reset.</summary>
    Idle,
    /// <summary>At least one node has been chosen.</summary>
    Pending,
    /// <summary>The application received a completed entry, or no listener was registered.</summary>
    Completed,
    /// <summary>The entry was interrupted, cancelled or outside the length limits.</summary>
    Cancelled
}

/// <summary>Provides a detached, read-only copy of a deliberately completed exercise.</summary>
public sealed class PatternCompletedEventArgs : EventArgs
{
    internal PatternCompletedEventArgs(ReadOnlySpan<int> nodes) => Nodes = Array.AsReadOnly(nodes.ToArray());

    /// <summary>Gets the selected zero-based row-major indices in traversal order.</summary>
    /// <value>An immutable snapshot independent of subsequent input and layout changes.</value>
    public IReadOnlyList<int> Nodes { get; }
}

/// <summary>Accepts a matrix exercise by drag, keyboard or accessible actions on the UI thread.</summary>
/// <remarks>
/// The application owns the result and any alternative experience. This control provides no
/// authentication or storage. Concealment affects painting only. Give the control enough logical
/// space for comfortable touch targets, for example 48 units per cell.
/// </remarks>
/// <example><code>
/// var pad = form.Controls.Add(new PatternEntryPad { MinimumLength = 3 });
/// pad.PatternCompleted += (_, e) => form.Text = "Exercise finished";
/// </code></example>
public sealed partial class PatternEntryPad : Control
{
    private static readonly string[] NodeLabels = Enumerable.Range(1, 64)
        .Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    private const int Limit = 256;
    private readonly int[] trail = new int[Limit];
    private readonly List<Control> ancestors = [];
    private WindowBase? window;
    private int count, cursor, revision;
    private ulong visited;
    private int? pointer;
    private PointerDeviceKind kind;
    private PointF previous;
    private int rows = 3, columns = 3, minimum = 1, diameter = 14, stroke = 4;
    private bool repeats, crossings = true, concealed;
    private SKColor? dot, path;
    private IReadOnlyList<int>? allowed;
    private ulong mask = ulong.MaxValue;

    /// <summary>Creates a focusable 240 by 240 logical unit, three by three pad.</summary>
    public PatternEntryPad()
    {
        Size = new Size(240, 240);
        TabStop = true;
        SetControlBehavior(ControlBehaviors.Selectable);
        // The shortcut resolver runs before KeyDown. Own these gestures locally so
        // that an ancestor cannot also submit or dismiss the containing form.
        foreach (var key in new[] { Keys.Enter, Keys.Escape, Keys.BrowserBack, Keys.Back, Keys.F2 })
            InputBindings.Add(new KeyBinding(new DelegateCommand(() => HandleKey(key),
                () => Focused && (key != Keys.F2 || alternativeRequested != null)), new KeyGesture(key)));
    }

    /// <summary>Gets or sets the row count. Changing dimensions restores all nodes.</summary>
    /// <value>1 through 8, initially 3.</value>
    /// <exception cref="ArgumentOutOfRangeException">The count is outside the supported range.</exception>
    [DefaultValue(3)]
    public int Rows { get => rows; set => ResizeGrid(ref rows, value); }

    /// <summary>Gets or sets the column count. Changing dimensions restores all nodes.</summary>
    /// <value>1 through 8, initially 3.</value>
    /// <exception cref="ArgumentOutOfRangeException">The count is outside the supported range.</exception>
    [DefaultValue(3)]
    public int Columns { get => columns; set => ResizeGrid(ref columns, value); }

    /// <summary>Gets or sets a copied set of available zero-based row-major indices.</summary>
    /// <value>Null allows all nodes. An empty list allows none. Duplicate indices collapse.</value>
    /// <exception cref="ArgumentOutOfRangeException">An index is outside the current grid.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<int>? AllowedNodes
    {
        get => allowed;
        set
        {
            ulong bits = 0;
            if (value != null)
                foreach (int node in value)
                {
                    if ((uint)node >= rows * columns) throw new ArgumentOutOfRangeException(nameof(value));
                    bits |= 1UL << node;
                }
            mask = value == null ? ulong.MaxValue : bits;
            allowed = value == null ? null : Array.AsReadOnly(Enumerable.Range(0, rows * columns).Where(Available).ToArray());
            GridChanged();
        }
    }

    /// <summary>Gets or sets whether a node can recur after another node.</summary>
    /// <value>False by default. Adjacent duplicates always coalesce.</value>
    [DefaultValue(false)]
    public bool AllowRepeats { get => repeats; set => Configure(ref repeats, value); }

    /// <summary>Gets or sets whether segments select available intermediate targets in travel order.</summary>
    /// <value>True by default. False selects only sampled or explicitly chosen targets.</value>
    [DefaultValue(true)]
    public bool IncludeSkippedNodes { get => crossings; set => Configure(ref crossings, value); }

    /// <summary>Gets or sets the fewest nodes required for deliberate completion.</summary>
    /// <value>1 through 256, initially 1. An unreachable minimum prevents completion.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 1 through 256.</exception>
    [DefaultValue(1)]
    public int MinimumLength { get => minimum; set => Configure(ref minimum, Checked(value, Limit)); }

    /// <summary>Gets or sets whether to hide the trail and selected dots while retaining keyboard focus.</summary>
    /// <value>False by default. Changes repaint immediately without resetting input.</value>
    [DefaultValue(false)]
    public bool ConcealTrace { get => concealed; set { concealed = value; Invalidate(); } }

    /// <summary>Gets or sets whether dots show one-based labels when at least eight logical font units fit.</summary>
    /// <value>False by default. Use larger dots to accommodate scaled text.</value>
    [DefaultValue(false)]
    public bool ShowNodeNumbers { get; set { field = value; Invalidate(); } }

    /// <summary>Gets or sets the dot diameter in logical units, clamped to fit when painted.</summary>
    /// <value>1 through 96, initially 14.</value>
    /// <exception cref="ArgumentOutOfRangeException">The diameter is outside the supported range.</exception>
    [DefaultValue(14)]
    public int DotDiameter { get => diameter; set { diameter = Checked(value, 96); Invalidate(); } }

    /// <summary>Gets or sets the connecting stroke width in logical units, clamped to fit when painted.</summary>
    /// <value>1 through 48, initially 4.</value>
    /// <exception cref="ArgumentOutOfRangeException">The width is outside the supported range.</exception>
    [DefaultValue(4)]
    public int PathWidth { get => stroke; set { stroke = Checked(value, 48); Invalidate(); } }

    /// <summary>Gets or sets the unselected dot color. Null follows the theme foreground.</summary>
    [DefaultValue(null)]
    public SKColor? DotColor { get => dot; set { dot = value; Invalidate(); } }

    /// <summary>Gets or sets the path and selected dot color. Null follows the theme accent.</summary>
    [DefaultValue(null)]
    public SKColor? PathColor { get => path; set { path = value; Invalidate(); } }

    /// <summary>Gets the input phase without exposing the pending or previous result.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public PatternEntryState State { get; private set; }

    /// <summary>Occurs synchronously after valid release, Enter or accessible completion, after clearing transient input.</summary>
    public event EventHandler<PatternCompletedEventArgs>? PatternCompleted;

    /// <summary>Occurs after cancelling input when F2 or the accessible alternative action is invoked.</summary>
    /// <remarks>Subscribe to offer an application-owned alternative to matrix input.</remarks>
    public event EventHandler? AlternativeRequested
    {
        add
        {
            bool hadAlternative = alternativeRequested != null;
            alternativeRequested += value;
            if (!hadAlternative && alternativeRequested != null) NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }
        remove
        {
            bool hadAlternative = alternativeRequested != null;
            alternativeRequested -= value;
            if (hadAlternative && alternativeRequested == null) NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
        }
    }

    private EventHandler? alternativeRequested;

    /// <summary>Clears input and restores idle state without raising a completion event.</summary>
    public void Reset() => End(PatternEntryState.Idle);

    private static int Checked(int value, int max) => value >= 1 && value <= max
        ? value : throw new ArgumentOutOfRangeException(nameof(value));

    private void ResizeGrid(ref int field, int value)
    {
        if (field == Checked(value, 8)) return;
        field = value;
        allowed = null;
        mask = ulong.MaxValue;
        GridChanged();
    }

    private void GridChanged()
    {
        cursor = First();
        Cancel();
        Invalidate();
        NotifyAccessibilityClients(Accessibility.AccessibleEvents.Reorder);
    }

    private void Configure<T>(ref T field, T value) where T : IEquatable<T>
    {
        if (field.Equals(value)) return;
        field = value;
        Cancel();
    }

    private bool Available(int node) => node >= 0 && node < rows * columns && (mask & (1UL << node)) != 0;
    private int First() => mask == 0 ? -1 : System.Numerics.BitOperations.TrailingZeroCount(mask);
    private bool Ready => !IsDisposed && !Disposing && Enabled && Visible && Focused && Cell >= 4 &&
        FindWindow()?.InputBindingsClosed != true;
    private float Cell => Math.Min((float)Width / columns, (float)Height / rows);
    private PointF Center(int node) => new((node % columns + .5f) * Width / columns, (node / columns + .5f) * Height / rows);

    private void Begin(int node)
    {
        revision++;
        State = PatternEntryState.Pending;
        window = FindWindow();
        if (window != null)
        {
            window.Deactivated += Interrupted;
            window.DpiChanged += Interrupted;
            window.Closed += Interrupted;
        }
        // Detaching an ancestor need not change our immediate Parent or visibility.
        for (var parent = Parent; parent != null; parent = parent.Parent)
        {
            ancestors.Add(parent);
            parent.ParentChanged += Interrupted;
            parent.SizeChanged += Interrupted;
        }
        Append(node);
    }

    private void Interrupted(object? sender, EventArgs e) => Cancel();

    private void Cancel()
    {
        if (count != 0) End(PatternEntryState.Cancelled);
    }

    private void End(PatternEntryState state)
    {
        revision++;
        State = state;
        Array.Clear(trail, 0, count);
        count = 0;
        visited = 0;
        cursor = First();
        previous = default;
        bool release = pointer.HasValue;
        pointer = null;
        if (window != null)
        {
            window.Deactivated -= Interrupted;
            window.DpiChanged -= Interrupted;
            window.Closed -= Interrupted;
            window = null;
        }
        foreach (var parent in ancestors)
        {
            parent.ParentChanged -= Interrupted;
            parent.SizeChanged -= Interrupted;
        }
        ancestors.Clear();
        if (release && Capture) Capture = false;
        if (!IsDisposed && !Disposing) Invalidate();
    }

    private void Complete()
    {
        if (count == 0) return;
        if (!Ready || count < minimum) { Cancel(); return; }
        var args = new PatternCompletedEventArgs(trail.AsSpan(0, count));
        int next = revision + 1;
        End(PatternEntryState.Completed);
        if (revision == next && Ready) PatternCompleted?.Invoke(this, args);
    }

    private void Append(int node)
    {
        ulong bit = 1UL << node;
        if ((!repeats && (visited & bit) != 0) || (count > 0 && trail[count - 1] == node)) return;
        if (count == Limit) { Cancel(); return; }
        trail[count++] = node;
        visited |= bit;
    }

    private int Hit(PointF location)
    {
        if (Cell < 4 || location.X < 0 || location.Y < 0 || location.X >= Width || location.Y >= Height) return -1;
        int node = (int)(location.Y * rows / Height) * columns + (int)(location.X * columns / Width);
        var center = Center(node);
        float dx = location.X - center.X, dy = location.Y - center.Y;
        return Available(node) && dx * dx + dy * dy <= Cell * Cell / 9 ? node : -1;
    }

    private void Traverse(PointF start, PointF end)
    {
        if (!crossings)
        {
            int target = Hit(end);
            if (target >= 0) Append(target);
            return;
        }

        // Project each available center onto the finite segment. Disjoint hit discs
        // allow traversal in increasing projection order even for a coalesced move.
        float dx = end.X - start.X, dy = end.Y - start.Y;
        float lengthSquared = dx * dx + dy * dy;
        if (lengthSquared == 0) return;
        Span<float> distances = stackalloc float[64];
        Span<int> nodes = stackalloc int[64];
        int hits = 0;
        for (int i = 0; i < rows * columns; i++)
        {
            if (!Available(i)) continue;
            var p = Center(i);
            float x = p.X - start.X, y = p.Y - start.Y;
            float t = Math.Clamp((x * dx + y * dy) / lengthSquared, 0, 1);
            x -= t * dx;
            y -= t * dy;
            if (x * x + y * y > Cell * Cell / 9) continue;
            distances[hits] = t;
            nodes[hits++] = i;
        }
        distances[..hits].Sort(nodes[..hits]);
        for (int i = 0; i < hits && count != 0; i++) Append(nodes[i]);
    }
}
