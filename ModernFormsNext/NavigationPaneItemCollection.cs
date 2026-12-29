using System;
using System.Collections.ObjectModel;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Contains the ordered choices of one <see cref="NavigationPane"/>.</summary>
/// <remarks>
/// Edit on the UI thread. An item can occupy only one slot in one pane. Removing,
/// replacing or clearing an item releases its parent without disposing its image.
/// The first insertion into an empty pane selects the inserted item.
/// </remarks>
public class NavigationPaneItemCollection : Collection<NavigationPaneItem>
{
    private readonly NavigationPane owner;
    private int hovered_index = -1;

    internal NavigationPaneItemCollection (NavigationPane owner)
    {
        this.owner = owner;
    }

    /// <summary>Appends an unowned choice to the pane.</summary>
    /// <param name="item">The item to attach.</param>
    /// <returns>The supplied item.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    /// <exception cref="ArgumentException">The item already belongs to a pane.</exception>
    public new NavigationPaneItem Add (NavigationPaneItem item)
    {
        base.Add (item);
        return item;
    }

    /// <summary>Appends a new choice with an empty label.</summary>
    /// <param name="image">The caller-owned bitmap to display.</param>
    /// <returns>The newly created item.</returns>
    public NavigationPaneItem Add (SKBitmap image) => Add (new NavigationPaneItem (image));

    // The focus cue always follows selection, including explicit deselection.
    internal int FocusedIndex => SelectedIndex;
    internal int SelectedIndex { get; set; } = -1;

    internal int HoveredIndex {
        get => hovered_index;
        set {
            if (hovered_index != value) {
                hovered_index = value;
                owner.Invalidate ();
            }
        }
    }

    private static void ValidateItem (NavigationPaneItem item)
    {
        ArgumentNullException.ThrowIfNull (item);
        if (item.Parent is not null)
            throw new ArgumentException ("Remove the item from its pane before attaching it again.", nameof (item));
    }

    /// <summary>Attaches a choice and preserves the identities of shifted items.</summary>
    /// <param name="index">Insertion position from zero through the current count.</param>
    /// <param name="item">The new choice.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    /// <exception cref="ArgumentException">The item already belongs to a pane.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The insertion position is invalid.</exception>
    protected override void InsertItem (int index, NavigationPaneItem item)
    {
        ValidateItem (item);
        base.InsertItem (index, item);
        item.Parent = owner;

        if (hovered_index >= index)
            hovered_index++;
        if (Count == 1)
            SelectedIndex = 0;
        else if (SelectedIndex >= index)
            SelectedIndex++;

        owner.ItemsChanged (selectionChanged: Count == 1);
    }

    /// <summary>Detaches a choice. Removing the selection selects its predecessor, or the new first item if any.</summary>
    /// <param name="index">Zero-based position to remove.</param>
    /// <exception cref="ArgumentOutOfRangeException">The position is outside the collection.</exception>
    protected override void RemoveItem (int index)
    {
        var item = this[index];
        base.RemoveItem (index);
        item.Parent = null;

        if (hovered_index == index)
            hovered_index = -1;
        else if (hovered_index > index)
            hovered_index--;

        var selectionChanged = SelectedIndex == index;
        if (selectionChanged)
            SelectedIndex = Count == 0 ? -1 : Math.Max (index - 1, 0);
        else if (SelectedIndex > index)
            SelectedIndex--;

        owner.ItemsChanged (selectionChanged);
    }

    /// <summary>Replaces a choice, selecting the replacement if its slot was selected.</summary>
    /// <param name="index">Zero-based position to replace.</param>
    /// <param name="item">An unowned choice, or the current item for a no-op.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    /// <exception cref="ArgumentException">The item already occupies another slot or belongs to another pane.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The position is outside the collection.</exception>
    protected override void SetItem (int index, NavigationPaneItem item)
    {
        var previous = this[index];
        if (ReferenceEquals (previous, item))
            return;

        ValidateItem (item);
        base.SetItem (index, item);
        previous.Parent = null;
        item.Parent = owner;
        if (hovered_index == index)
            hovered_index = -1;

        owner.ItemsChanged (selectionChanged: SelectedIndex == index);
    }

    /// <summary>Detaches every choice and clears selection, focus cues and hover.</summary>
    protected override void ClearItems ()
    {
        if (Count == 0)
            return;

        var selectionChanged = SelectedIndex != -1;
        foreach (var item in this)
            item.Parent = null;

        base.ClearItems ();
        SelectedIndex = hovered_index = -1;
        owner.ItemsChanged (selectionChanged);
    }
}
