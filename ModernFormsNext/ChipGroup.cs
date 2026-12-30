using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.ExceptionServices;

namespace ModernFormsNext;

/// <summary>Describes an entry in a borrowed, optionally observable chip source.</summary>
/// <param name="Key">Nonblank ordinal identity, unique within one snapshot.</param>
/// <param name="Create">UI-thread factory returning a fresh unparented chip whose ownership transfers to the group.</param>
public sealed record ChipItem(string Key, Func<Chip> Create);

/// <summary>Coordinates selection, keyboard navigation and wrapping or scrolling of chips.</summary>
/// <remarks>Use on the UI thread. Add chips to Controls or set ItemsSource. With WrapContents
/// true, labels compact to the available width. False keeps preferred widths on a scrollable row.
/// The group manages size, margins and tab stops. Inherited AutoScroll defaults to true here.</remarks>
/// <example><code>
/// var filters = new ChipGroup { SelectionRequired = true };
/// filters.Controls.Add(new Chip { Key = "all", Text = "All", Kind = ChipKind.Choice });
/// </code></example>
public sealed class ChipGroup : FlowLayoutPanel
{
    private bool multiple, required, roving, changing, publishingSelection, replacing, retiring, arranging;
    private List<(Chip Chip, bool Value)>? pendingRepairs;
    internal bool Publishing { get; private set; }
    private int spacing = 6, generation;
    private string? anchor;
    private IReadOnlyList<ChipItem>? source;
    private IEnumerable<Chip> Chips => Controls.Cast<Chip>();

    /// <summary>Creates a wrapping, scrollable group with optional single selection.</summary>
    public ChipGroup() => AutoScroll = true;

    /// <summary>Gets or sets the gap on both axes in logical pixels. Defaults to six.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside 0 to 1024.</exception>
    [DefaultValue(6)]
    public int Spacing
    {
        get => spacing;
        set
        {
            if (value is < 0 or > 1024) throw new ArgumentOutOfRangeException(nameof(value));
            if (spacing != value) { spacing = value; PerformLayout(); }
        }
    }

    /// <summary>Gets or sets whether filters can coexist. Choices remain mutually exclusive.</summary>
    [DefaultValue(false)]
    public bool Multiple { get => multiple; set { if (multiple != value) { multiple = value; Reconcile(); } } }

    /// <summary>Gets or sets whether at least one eligible chip must remain checked, initially false.</summary>
    /// <remarks>Required repairs select the first locally enabled and visible choice or filter and
    /// cannot be canceled. Hiding or disabling the group or its ancestors preserves selection.</remarks>
    [DefaultValue(false)]
    public bool SelectionRequired { get => required; set { if (required != value) { required = value; Reconcile(); } } }

    /// <summary>Gets or sets whether only the active chip and its visible close target participate in Tab navigation.</summary>
    [DefaultValue(false)]
    public bool RovingFocus { get => roving; set { roving = value; UpdateTabs(); } }

    /// <summary>Gets a detached snapshot of checked keys in display order.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<string> SelectedKeys => Chips.Where(c => c.Checked).Select(c => c.Key).ToArray();

    /// <summary>Gets or sets the borrowed read-only source. Null retires the generated controls.</summary>
    /// <remarks>Collection changes refresh the snapshot on the UI thread. Handle
    /// <see cref="Chip.RemovalRequested"/> to edit the application's source. All generated
    /// chips are disposed on replacement, even for retained keys. Manual children must be detached first.
    /// A factory failure keeps the previous snapshot. Once attachment starts, a failing tree or layout
    /// observer leaves the group empty and unbound. Explicitly reassigned children stay with the new
    /// owner. Assign the source again to retry. Observers after publication see committed state.</remarks>
    /// <exception cref="ArgumentException">A key is blank or duplicated.</exception>
    /// <exception cref="InvalidOperationException">A manual child, recursive refresh, invalid factory or interrupted attachment prevents binding.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<ChipItem>? ItemsSource
    {
        get => source;
        set { if (!ReferenceEquals(source, value)) Replace(value); }
    }

    /// <summary>Rebuilds the current source after a nonobservable change, preserving surviving selections and focus by key.</summary>
    /// <remarks>Does nothing in manual mode. Uses the same validation as ItemsSource.</remarks>
    public void RefreshItems()
    {
        if (source is not null) Replace(source);
    }

    private void SourceChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!retiring && ReferenceEquals(sender, source)) RefreshItems();
    }

    private void Replace(IReadOnlyList<ChipItem>? next)
    {
        GetFocusScope().VerifyAccess();
        ObjectDisposedException.ThrowIf(retiring || IsDisposed, this);
        if (replacing || (source is null && Controls.Count != 0))
            throw new InvalidOperationException("Finish refreshing and detach manual chips before binding.");
        replacing = true;
        var prepared = new List<Chip>();
        var old = Chips.ToArray();
        try
        {
            var items = next?.ToArray() ?? [];
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in items)
                if (string.IsNullOrWhiteSpace(item?.Key) || !keys.Add(item.Key))
                    throw new ArgumentException("Each entry needs a unique nonblank key.", nameof(next));

            var states = old.ToDictionary(c => c.Key, c => c.Checked, StringComparer.Ordinal);
            int index = Array.FindIndex(old, c => c.HasChipFocus);
            var focus = index < 0 ? null : old[index];
            bool trailing = focus?.CloseFocused == true;
            var unique = new HashSet<Chip>();
            foreach (var item in items)
            {
                var chip = item.Create();
                if (chip is null || chip.Parent is not null || chip.IsDisposed || !unique.Add(chip))
                    throw new InvalidOperationException("A chip factory must return a fresh chip.");
                prepared.Add(chip);
                chip.Key = item.Key;
                if (states.TryGetValue(item.Key, out bool value)) chip.CommitChecked(value);
            }

            ObjectDisposedException.ThrowIf(retiring || IsDisposed, this);
            if (prepared.Any(c => c.IsDisposed || c.Parent is not null))
                throw new InvalidOperationException("A later factory changed ownership of an earlier result.");

            // From here on callbacks can see the new source and intermediate parent
            // assignments. Rolling those assignments back would steal reparented chips
            // and replay arbitrary observers. Retire a failed publication instead.
            Publishing = true;
            if (!ReferenceEquals(source, next))
            {
                if (source is INotifyCollectionChanged previous) previous.CollectionChanged -= SourceChanged;
                source = next;
                if (source is INotifyCollectionChanged current) current.CollectionChanged += SourceChanged;
            }
            Publish(old, prepared, items);
            Publishing = false;
            replacing = false;
            Reconcile();
            if (focus is not null && !retiring)
            {
                var target = Chips.FirstOrDefault(c => c.Navigable && c.Key == focus.Key) ?? Neighbor(index);
                target?.FocusPart(trailing && target.Key == focus.Key);
            }
        }
        catch (Exception error) when (replacing)
        {
            // Preserve the triggering exception even when an independent cleanup
            // callback also fails. Group disposal may already have released children.
            void Attempt(Action cleanup)
            {
                try { cleanup(); }
                catch (Exception secondary) { error.Data[secondary] = "ChipGroup refresh cleanup"; }
            }

            if (Publishing)
            {
                var abandoned = source;
                source = null;
                if (abandoned is INotifyCollectionChanged observable)
                    Attempt(() => observable.CollectionChanged -= SourceChanged);
                if (!IsDisposed)
                {
                    var collection = (ChipCollection)Controls;
                    foreach (var child in Chips.ToArray()) Attempt(() => collection.Detach(child));
                }
                foreach (var child in old)
                    if (child.Parent is null && !child.IsDisposed) Attempt(child.Dispose);
            }
            foreach (var child in prepared)
                if (child.Parent is null && !child.IsDisposed) Attempt(child.Dispose);
            throw;
        }
        finally { Publishing = replacing = false; }
    }

    private void Publish(Chip[] old, List<Chip> prepared, ChipItem[] items)
    {
        var collection = (ChipCollection)Controls;
        SuspendLayout();
        try
        {
            foreach (var chip in old)
                if (chip.Parent == this) collection.Detach(chip);
            for (int index = 0; index < prepared.Count; index++)
            {
                ObjectDisposedException.ThrowIf(retiring || IsDisposed, this);
                var chip = prepared[index];
                if (chip.IsDisposed || chip.Parent is not null || chip.Key != items[index].Key)
                    throw new InvalidOperationException("A callback changed a pending chip.");
                collection.Attach(chip);
                if (chip.IsDisposed || chip.Parent != this)
                    throw new InvalidOperationException("A callback retired the newly attached chip.");
            }
        }
        catch
        {
            ResumeLayout(false);
            throw;
        }
        ResumeLayout(true);
        foreach (var chip in old)
            if (chip.Parent is null && !chip.IsDisposed) chip.Dispose();

        // Layout, visibility and disposal can all execute application code.
        ObjectDisposedException.ThrowIf(retiring || IsDisposed, this);
        if (!Chips.SequenceEqual(prepared) || prepared.Any(c => c.IsDisposed || c.Parent != this))
            throw new InvalidOperationException("A callback retired part of the chip snapshot.");
    }

    private Chip? Neighbor(int index) => Chips.Skip(index).FirstOrDefault(c => c.Navigable)
        ?? Chips.Take(index).LastOrDefault(c => c.Navigable);

    /// <inheritdoc/>
    protected override ControlCollection CreateControlsInstance() => new ChipCollection(this);

    private sealed class ChipCollection(ChipGroup group) : ControlCollection(group)
    {
        internal void Attach(Chip chip) => base.Insert(Count, chip);
        internal void Detach(Chip chip) => base.Remove(chip);

        private void CheckManual()
        {
            if (group.replacing || group.source is not null)
                throw new InvalidOperationException("Change the bound source instead of its controls.");
        }

        public override void Insert(int index, Control value)
        {
            CheckManual();
            if (value is not Chip chip || chip.IsDisposed || group.Chips.Any(c => c.Key == chip.Key))
                throw new ArgumentException("Use a live chip with a unique key.", nameof(value));
            base.Insert(index, chip);
        }

        public override bool Remove(Control value)
        {
            // A parent-change callback may move a published child to a new owner.
            // Its newer ownership wins. Replace validates the snapshot afterwards.
            if (group.Publishing && value.Parent == group) return base.Remove(value);
            CheckManual();
            int index = IndexOf(value);
            bool restore = index >= 0 && value is Chip { HasChipFocus: true };
            bool result = base.Remove(value);
            if (restore && !group.retiring) group.Neighbor(index)?.FocusPart(false);
            return result;
        }

        internal override void SetChildIndexInternal(Control child, int newIndex)
        {
            CheckManual();
            base.SetChildIndexInternal(child, newIndex);
            group.Reconcile();
        }
    }

    internal void RemoveManual(Chip chip)
    {
        if (source is null && !replacing && chip.Parent == this) Controls.Remove(chip);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        // Local Enabled assignments under a disabled ancestor may not raise
        // effective child notifications, including when all children stay disabled.
        Reconcile();
    }

    /// <inheritdoc/>
    protected override void OnControlAdded(EventArgs<Control> e)
    {
        Reconcile();
        base.OnControlAdded(e);
    }

    /// <inheritdoc/>
    protected override void OnControlRemoved(EventArgs<Control> e)
    {
        Reconcile();
        base.OnControlRemoved(e);
    }

    internal bool Change(Chip chip, bool value)
    {
        if (changing || publishingSelection || replacing || retiring || !chip.Eligible) return false;
        var others = Chips.Where(c => c != chip && c.Checked && c.Eligible).ToArray();
        if (!value && required && others.Length == 0) return false;
        var clear = others.Where(c => value && (!multiple || (chip.Kind == ChipKind.Choice && c.Kind == ChipKind.Choice))).ToArray();
        changing = true;
        try
        {
            int version = generation;
            if (!chip.ApproveChange() || generation != version) return false;
            foreach (var previous in clear)
                if (!previous.ApproveChange() || generation != version) return false;
            var changes = new List<(Chip Chip, bool Value)>(clear.Length + 1);
            foreach (var previous in clear) changes.Add((previous, false));
            changes.Add((chip, value));
            CommitSelection(changes, updateTabs: false);
            return true;
        }
        finally { changing = false; }
    }

    private void CommitSelection(List<(Chip Chip, bool Value)> changes, bool updateTabs)
    {
        foreach (var (chip, value) in changes) chip.CommitChecked(value);
        // A callback may remove the new selection. Repair its replacement
        // immediately but queue its notifications to avoid recursive publication.
        if (publishingSelection)
        {
            (pendingRepairs ??= []).AddRange(changes);
            return;
        }

        publishingSelection = true;
        ExceptionDispatchInfo? failure = null;
        try
        {
            while (true)
            {
                try
                {
                    if (updateTabs) UpdateTabs();
                    PublishSelection(changes);
                }
                catch (Exception error) { failure ??= ExceptionDispatchInfo.Capture(error); }
                if (pendingRepairs is null || retiring) break;
                changes = pendingRepairs;
                pendingRepairs = null;
                updateTabs = true;
            }
            failure?.Throw();
        }
        finally
        {
            pendingRepairs = null;
            publishingSelection = false;
        }
    }

    private void PublishSelection(List<(Chip Chip, bool Value)> changes)
    {
        // A callback may detach an entry or trigger a newer required repair.
        // Finish marking the surviving controls dirty even if an observer throws.
        bool Current(Chip chip, bool value) => chip.Parent == this && !chip.IsDisposed && chip.Checked == value;
        ExceptionDispatchInfo? failure = null;
        foreach (var (chip, value) in changes)
        {
            if (!Current(chip, value)) continue;
            try { chip.Invalidate(); }
            catch (Exception error) { failure ??= ExceptionDispatchInfo.Capture(error); }
        }
        failure?.Throw();
        foreach (var (chip, value) in changes)
            if (Current(chip, value)) chip.NotifyChecked();
    }

    internal void Reconcile()
    {
        generation++;
        if (replacing || retiring || IsDisposed) return;
        var chips = Chips.ToArray();
        bool any = false, choice = false;
        var changed = new List<(Chip Chip, bool Value)>();
        foreach (var chip in chips.Where(c => c.Checked))
        {
            if (!chip.Eligible || (!multiple && any) || (choice && chip.Kind == ChipKind.Choice))
            {
                changed.Add((chip, false));
                continue;
            }
            any = true;
            choice |= chip.Kind == ChipKind.Choice;
        }
        if (required && !any && chips.FirstOrDefault(c => c.Eligible) is { } first)
            changed.Add((first, true));

        CommitSelection(changed, updateTabs: true);
    }

    internal void UpdateTabs()
    {
        if (replacing || retiring || arranging) return;
        var chips = Chips.ToArray();
        var entry = chips.FirstOrDefault(c => c.Navigable && c.HasChipFocus)
            ?? chips.FirstOrDefault(c => c.Navigable && c.Key == anchor)
            ?? chips.FirstOrDefault(c => c.Navigable);
        foreach (var chip in chips) chip.SetTabEntry(!roving || chip == entry);
    }

    internal void Entered(Chip chip)
    {
        anchor = chip.Key;
        UpdateTabs();
        if (AutoScroll && chip.Parent == this) ScrollControlIntoView(chip);
    }

    internal bool Navigate(Chip chip, Keys key)
    {
        var eligible = Chips.Where(c => c.Navigable).ToArray();
        int index = Array.IndexOf(eligible, chip);
        if (index < 0) return false;
        int direction = RightToLeft == RightToLeft.Yes ? -1 : 1;
        int next = key switch
        {
            Keys.Home => 0,
            Keys.End => eligible.Length - 1,
            Keys.Right => index + direction,
            Keys.Left => index - direction,
            Keys.Down => index + 1,
            Keys.Up => index - 1,
            _ => int.MinValue
        };
        if (next == int.MinValue) return false;
        eligible[(next + eligible.Length) % eligible.Length].FocusPart(false);
        return true;
    }

    /// <inheritdoc/>
    protected override void OnLayout(LayoutEventArgs e)
    {
        if (arranging || retiring) return;
        arranging = true;
        try
        {
            int width = WrapContents ? Math.Max(1, ClientSize.Width - Padding.Horizontal - spacing) : 0;
            var margin = new Padding(spacing / 2, spacing / 2, spacing - spacing / 2, spacing - spacing / 2);
            foreach (var chip in Chips.ToArray())
            {
                if (chip.IsDisposed || chip.Parent != this || !chip.DesiredVisibility) continue;
                chip.Margin = margin;
                if (chip.Parent == this && !chip.IsDisposed) chip.Size = chip.GetPreferredSize(new(width, 0));
            }
            base.OnLayout(e);
        }
        finally { arranging = false; }
        if (roving) UpdateTabs();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !retiring)
        {
            retiring = true;
            if (source is INotifyCollectionChanged observable) observable.CollectionChanged -= SourceChanged;
            source = null;
        }
        base.Dispose(disposing);
    }
}
