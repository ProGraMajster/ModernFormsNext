using System.Collections.ObjectModel;
using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

/// <summary>UI-thread pin collection keyed by ordinal ID. Duplicate keys are rejected.
/// Removing or replacing a pin retires its accessible action, even if the ID is reused.</summary>
public sealed class MapMarkerCollection : KeyedCollection<string, MapMarker>
{
    private readonly MapView owner;
    internal MapMarkerCollection(MapView owner) : base(StringComparer.Ordinal) => this.owner = owner;

    /// <inheritdoc/>
    protected override string GetKeyForItem(MapMarker item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Id;
    }

    /// <inheritdoc/>
    protected override void InsertItem(int index, MapMarker item)
    {
        base.InsertItem(index, item);
        owner.MarkersChanged();
    }

    /// <inheritdoc/>
    protected override void SetItem(int index, MapMarker item)
    {
        var old = this[index];
        base.SetItem(index, item);
        owner.MarkersChanged(old);
    }

    /// <inheritdoc/>
    protected override void RemoveItem(int index)
    {
        var old = this[index];
        base.RemoveItem(index);
        owner.MarkersChanged(old);
    }

    /// <inheritdoc/>
    protected override void ClearItems()
    {
        base.ClearItems();
        owner.MarkersChanged();
    }
}

public sealed partial class MapView
{
    internal event Action<MapView, int>? ContactRetired;
    private int? pointer;
    private WindowBase? mousePressWindow;
    private Point last;
    private MapMarker? pressed;
    private bool moved;
    private readonly List<Control> ancestors = [];
    private WindowBase? observedWindow;
    private int inputVersion;
    internal readonly Dictionary<MapMarker, AccessibleObject> MarkerPeers = [];

    internal void MarkersChanged(MapMarker? removed = null)
    {
        frameVersion++;
        ResetGesture();
        if (removed != null) MarkerPeers.Remove(removed);
        if (Markers.Count == 0) MarkerPeers.Clear();
        if (selectedId != null && !Markers.Contains(selectedId)) SelectedMarkerId = null;
        Invalidate();
        NotifyAccessibilityClients(AccessibleEvents.Reorder);
    }

    internal Rectangle PinBounds(MapMarker marker)
    {
        // Both the framework input route and PointToScreen consume device pixels.
        var point = ToClient(marker.Position);
        int x = (int)Math.Round(point.X * Scaling), y = (int)Math.Round(point.Y * Scaling);
        int r = LogicalToDeviceUnits(16);
        return Rectangle.Intersect(new(x - r, y - r, r * 2, r * 2), new(0, 0, ScaledWidth, MapBottom));
    }

    private MapMarker? Hit(Point p)
    {
        if (selectedId != null && PinBounds(Markers[selectedId]).Contains(p)) return Markers[selectedId];
        for (int i = Markers.Count - 1; i >= 0; i--)
            if (PinBounds(Markers[i]).Contains(p)) return Markers[i];
        return null;
    }

    internal bool Mounted => !IsDisposed && !Disposing && Visible &&
        (FindWindow() is { Visible: true, InputBindingsClosed: false }
            || ancestors.LastOrDefault() is IControlSurfaceAccessibilitySink and Control { IsFocusRootAvailable: true });
    private bool Interactive => Mounted && Enabled;

    private void ResetGesture()
    {
        int? retiring = pointer;
        pointer = null;
        pressed = null;
        inputVersion++;
        if (retiring is not { } id) return;
        mousePressWindow?.RetireLeftPointerPress();
        mousePressWindow = null;
        ContactRetired?.Invoke(this, id);
        Capture = false;
        ClearPointerVisualPressed(id);
    }

    internal bool Activate(MapMarker marker, AccessibleObject? peer = null)
    {
        int version = inputVersion;
        if (!Interactive || !Markers.Contains(marker)) return false;
        if (PinBounds(marker).IsEmpty) Center = marker.Position;
        if (peer?.View == AccessibilityView.Hidden || version != inputVersion || !Interactive || !Markers.Contains(marker))
            return false;
        SelectedMarkerId = marker.Id;
        return version == inputVersion && Interactive && Markers.Contains(marker) && selectedId == marker.Id;
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Interactive || e.Handled || e.Alt || e.Control) return;
        switch (e.KeyCode)
        {
            case Keys.Left: PanBy(-48, 0); break;
            case Keys.Right: PanBy(48, 0); break;
            case Keys.Up: PanBy(0, -48); break;
            case Keys.Down: PanBy(0, 48); break;
            case Keys.Add: case Keys.Oemplus: Zoom++; break;
            case Keys.Subtract: case Keys.OemMinus: Zoom--; break;
            case Keys.Home: FitToMarkers(); break;
            case Keys.Escape: SelectedMarkerId = null; break;
            case Keys.PageDown: case Keys.PageUp: case Keys.Enter: case Keys.Space:
                if (Markers.Count == 0) return;
                int index = selectedId == null ? -1 : Markers.IndexOf(Markers[selectedId]);
                if (e.KeyCode == Keys.PageUp) index = (Math.Max(index, 0) + Markers.Count - 1) % Markers.Count;
                else if (index < 0 || e.KeyCode == Keys.PageDown) index = (index + 1) % Markers.Count;
                Activate(Markers[index]);
                break;
            default: return;
        }
        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Interactive || e.Handled || e.Delta.Y == 0) return;
        double previous = zoom;
        ZoomAt(previous + Math.Sign(e.Delta.Y), new((float)(e.X / Scaling), (float)(e.Y / Scaling)));
        e.Handled = zoom != previous;
    }

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (pointer != null) return;
        int version = ++inputVersion;
        pointer = e.PointerId;
        // Retain the originating window through detachment, independently of Rebind.
        mousePressWindow = e.PointerKind == PointerDeviceKind.Mouse && e.Button == MouseButtons.Left
            ? FindWindow() : null;
        try { base.OnMouseDown(e); }
        catch
        {
            if (version == inputVersion) ResetGesture();
            throw;
        }
        if (version != inputVersion || !Interactive || e.Handled || e.Button != MouseButtons.Left)
        {
            if (version == inputVersion) ResetGesture();
            return;
        }
        last = e.Location;
        moved = false;
        pressed = Hit(last);
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        int version = inputVersion;
        try { base.OnMouseMove(e); }
        catch
        {
            if (version == inputVersion) ResetGesture();
            throw;
        }
        if (version != inputVersion || !Interactive || pointer != e.PointerId || !Capture || e.Handled) return;
        if (!moved && Math.Abs(last.X - e.X) < 4 * Scaling && Math.Abs(last.Y - e.Y) < 4 * Scaling) return;
        moved = true;
        var previous = last;
        last = e.Location;
        PanBy((previous.X - e.X) / Scaling, (previous.Y - e.Y) / Scaling);
    }

    /// <inheritdoc/>
    protected override void OnClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && (pointer != e.PointerId || moved)) return;
        int version = inputVersion;
        try { base.OnClick(e); }
        catch
        {
            if (version == inputVersion) ResetGesture();
            throw;
        }
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (pointer != null && (pointer != e.PointerId || e.Button != MouseButtons.Left))
        {
            Capture = true;
            return;
        }
        bool tap = pointer == e.PointerId && !moved && e.Button == MouseButtons.Left;
        var marker = pressed;
        mousePressWindow = null;
        pointer = null;
        pressed = null;
        int version = ++inputVersion;
        var lifetime = new AccessibilityControlLifetime(this);
        base.OnMouseUp(e);
        if (!tap || version != inputVersion || !Interactive || e.Handled || !lifetime.IsCurrent || Hit(e.Location) != marker) return;
        if (marker != null) Activate(marker);
        else SelectedMarkerId = null;
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (pointer != null && pointerId != null && pointerId != pointer) return;
        ResetGesture();
        base.CancelPointerInteraction(pointerId);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        ResetGesture();
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(EventArgs e)
    {
        ResetGesture();
        RetireTiles(clear: !allowCache);
        base.OnSizeChanged(e);
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        Rebind(this, e);
        base.OnParentChanged(e);
    }

    // Removing a containing panel leaves this control's direct Parent unchanged.
    private void Rebind(object? sender, EventArgs e)
    {
        Unsubscribe();
        ResetGesture();
        RetireTiles(clear: true);
        MarkerPeers.Clear();
        if (IsDisposed || Disposing) return;
        for (var ancestor = Parent; ancestor != null; ancestor = ancestor.Parent)
        {
            ancestors.Add(ancestor);
            ancestor.ParentChanged += Rebind;
        }
        observedWindow = FindWindow();
        if (observedWindow == null) return;
        observedWindow.VisibleChanged += WindowChanged;
        observedWindow.Closed += WindowChanged;
    }

    private void WindowChanged(object? sender, EventArgs e)
    {
        ResetGesture();
        if (!Mounted)
        {
            RetireTiles(clear: true);
            MarkerPeers.Clear();
        }
        else Invalidate();
    }

    private void Unsubscribe()
    {
        foreach (var ancestor in ancestors) ancestor.ParentChanged -= Rebind;
        ancestors.Clear();
        if (observedWindow == null) return;
        observedWindow.VisibleChanged -= WindowChanged;
        observedWindow.Closed -= WindowChanged;
        observedWindow = null;
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        ResetGesture();
        if (!Visible)
        {
            RetireTiles(clear: true);
            MarkerPeers.Clear();
        }
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Unsubscribe();
            ResetGesture();
            RetireTiles(clear: true);
            MarkerPeers.Clear();
            provider = null;
            PaintOverlay = null;
            SelectionChanged = null;
        }
        base.Dispose(disposing);
    }
}
