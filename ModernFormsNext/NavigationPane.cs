using System;
using System.Drawing;
using ModernFormsNext.Renderers;

namespace ModernFormsNext;

/// <summary>Displays a vertical list of choices with a single optional selection.</summary>
/// <remarks>Change items and selection on the UI thread. The host manages the associated content.</remarks>
/// <example>
/// <code>
/// var pane = new NavigationPane();
/// pane.SelectedItemChanged += (_, _) => form.Text = pane.SelectedItem?.Text ?? "Home";
/// pane.Items.Add(new NavigationPaneItem(icon, "Reports"));
/// pane.Items.RemoveAt(0); // The form title returns to Home.
/// </code>
/// </example>
public class NavigationPane : Control
{
    private Rectangle layout_bounds;
    private int layout_dpi;

    /// <summary>Creates an empty, left-docked pane with no selection.</summary>
    public NavigationPane ()
    {
        Items = new NavigationPaneItemCollection (this);
        Dock = DockStyle.Left;
    }

    /// <summary>Gets the default size of 49 by 600 logical pixels.</summary>
    protected override Size DefaultSize => new Size (49, 600);

    /// <inheritdoc/>
    public new static ControlStyle DefaultStyle = new ControlStyle (Control.DefaultStyle,
        (style) => {
            style.BackgroundColor = Theme.ControlMidColor;
            style.Border.Right.Width = 1;
            style.Border.Right.Color = Theme.BorderLowColor;
        });

    private int GetItemIndexAtLocation (Point location)
    {
        // Input can arrive after an edit but before the next paint.
        LayoutItems ();

        for (var i = 0; i < Items.Count; i++)
            if (Items[i].Bounds.Contains (location))
                return i;

        return -1;
    }

    /// <summary>Gets the choices displayed by this pane.</summary>
    /// <value>A live collection, initially empty. Its first insertion selects the new item.</value>
    public NavigationPaneItemCollection Items { get; }

    private void LayoutItems ()
    {
        var bounds = ClientRectangle;
        var dpi = DeviceDpi;
        if (layout_bounds == bounds && layout_dpi == dpi)
            return;

        StackLayoutEngine.VerticalExpand.Layout (bounds, Items);
        layout_bounds = bounds;
        layout_dpi = dpi;
    }

    internal void ItemsChanged (bool selectionChanged)
    {
        // Force fresh bounds even when an edit preserves count and client size.
        layout_dpi = -1;
        RefreshSelection (selectionChanged);
    }

    private void RefreshSelection (bool selectionChanged)
    {
        // Handlers can edit the collection again. Never restore an index after notification.
        if (selectionChanged)
            OnSelectedItemChanged (EventArgs.Empty);

        Invalidate ();
    }

    /// <inheritdoc/>
    protected override void OnClick (MouseEventArgs e)
    {
        base.OnClick (e);

        var index = GetItemIndexAtLocation (e.Location);
        if (index >= 0 && Items[index].Enabled)
            SelectedIndex = index;
    }

    /// <inheritdoc/>
    protected override void OnMouseLeave (EventArgs e)
    {
        base.OnMouseLeave (e);
        Items.HoveredIndex = -1;
    }

    /// <inheritdoc/>
    protected override void OnMouseMove (MouseEventArgs e)
    {
        base.OnMouseMove (e);
        Items.HoveredIndex = GetItemIndexAtLocation (e.Location);
    }

    /// <inheritdoc/>
    protected override void OnPaint (PaintEventArgs e)
    {
        base.OnPaint (e);
        LayoutItems ();
        RenderManager.Render (this, e);
    }

    /// <summary>Raises <see cref="SelectedItemChanged"/> after updating selection and before requesting repaint.</summary>
    /// <param name="e">The event data.</param>
    /// <remarks>Call the base implementation to notify subscribers. They may make further edits synchronously.</remarks>
    protected virtual void OnSelectedItemChanged (EventArgs e) => SelectedItemChanged?.Invoke (this, e);

    /// <summary>Occurs once per change of selected item identity, including transitions to or from no selection.</summary>
    /// <remarks>
    /// Pointer clicks, assignments and collection edits notify synchronously on the UI thread.
    /// Ownership and indexes are current during notification. Moving the same choice to another
    /// index by editing earlier items does not raise this event.
    /// </remarks>
    public event EventHandler? SelectedItemChanged;

    /// <inheritdoc/>
    public override ControlStyle Style { get; } = new ControlStyle (DefaultStyle);

    /// <summary>Gets or sets the zero-based index of the selected choice.</summary>
    /// <value>A valid item index, or -1 for no selection (the default).</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is below -1 or at least the item count.</exception>
    /// <remarks>Selection also positions the focus cue without transferring keyboard focus.</remarks>
    public int SelectedIndex {
        get => Items.SelectedIndex;
        set {
            if (value < -1 || value >= Items.Count)
                throw new ArgumentOutOfRangeException (nameof (value));

            if (Items.SelectedIndex != value) {
                Items.SelectedIndex = value;
                RefreshSelection (selectionChanged: true);
            }
        }
    }

    /// <summary>Gets or sets the selected choice by reference.</summary>
    /// <value>An item owned by this pane, or null to clear selection. Initially null.</value>
    /// <exception cref="ArgumentException">The non-null item does not belong to this pane.</exception>
    /// <remarks>
    /// Replacing the selected item selects its replacement. Removing it selects the previous
    /// item, or the new first item if available. An empty pane has no selection.
    /// </remarks>
    public NavigationPaneItem? SelectedItem {
        get => SelectedIndex >= 0 ? Items[SelectedIndex] : null;
        set {
            if (value is null) {
                SelectedIndex = -1;
                return;
            }

            for (var i = 0; i < Items.Count; i++) {
                if (ReferenceEquals (Items[i], value)) {
                    SelectedIndex = i;
                    return;
                }
            }

            throw new ArgumentException ("Item is not part of this pane.", nameof (value));
        }
    }
}
