using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public partial class StatusBar
{
    private StatusBarItemCollection? items;
    private StatusBarItem? more;
    private bool showOverflow = true;
    private (StatusBarItem Item, int Order)[]? ranked;
    private LayoutResult? cached;
    internal bool Retired { get; private set; }
    internal bool HasItems => items is { Count: > 0 };
    internal readonly record struct Slot(StatusBarItem Item, Rectangle Bounds);
    internal sealed record LayoutResult(Rectangle Area, double Dpi, bool Rtl, Slot[] Slots, int Included);

    /// <summary>Gets the live, ordered sections. Adding the first switches from Text to item rendering.</summary>
    /// <remarks>
    /// An empty collection restores the original Text rendering. Hidden entries still count.
    /// Use the UI thread. The bar disposes entries still attached at disposal. To serialize
    /// declarative entries use <see cref="ItemDefinitions"/>. Runtime callbacks are never saved.
    /// </remarks>
    /// <example><code>bar.Items.Add(new StatusBarItem("encoding") { Text = "UTF-8", Alignment = StatusBarAlignment.End });</code></example>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public StatusBarItemCollection Items => items ??= new(this);

    /// <summary>Gets or sets whether collapsed entries are available from a trailing menu button. Defaults to true.</summary>
    /// <remarks>When false, collapsed entries are hidden until space is available. Set on the UI thread.</remarks>
    [DefaultValue(true)]
    public bool ShowOverflow
    {
        get => showOverflow;
        set {
            if (value == showOverflow) return;
            showOverflow = value;
            if (HasItems) Changed(null, true);
        }
    }

    /// <summary>Gets or sets the tooltip and accessible name of the overflow button. Blank values restore "More status items".</summary>
    /// <remarks>Set on the UI thread. Changing this caption dismisses the current overflow menu.</remarks>
    [Localizable(true), DefaultValue("More status items")]
    public string OverflowText
    {
        get;
        set {
            value = string.IsNullOrWhiteSpace(value) ? "More status items" : value;
            if (field == value) return;
            field = value;
            if (more != null) more.ToolTipText = value;
            CloseOverflow();
        }
    } = "More status items";

    /// <summary>Gets or sets the previous overflow page caption. Blank values restore "Previous".</summary>
    /// <remarks>Set on the UI thread. Changing this caption dismisses the current overflow menu.</remarks>
    [Localizable(true), DefaultValue("Previous")]
    public string PreviousPageText
    {
        get;
        set {
            value = string.IsNullOrWhiteSpace(value) ? "Previous" : value;
            if (field == value) return;
            field = value;
            CloseOverflow();
        }
    } = "Previous";

    /// <summary>Gets or sets the next overflow page caption. Blank values restore "Next".</summary>
    /// <remarks>Set on the UI thread. Changing this caption dismisses the current overflow menu.</remarks>
    [Localizable(true), DefaultValue("Next")]
    public string NextPageText
    {
        get;
        set {
            value = string.IsNullOrWhiteSpace(value) ? "Next" : value;
            if (field == value) return;
            field = value;
            CloseOverflow();
        }
    } = "Next";

    internal void ResetLayoutCache()
    {
        CancelPress();
        ranked = null;
        cached = null;
    }

    internal void Changed(StatusBarItem? item, bool layout, AccessibleEvents change = AccessibleEvents.StateChange)
    {
        if (Retired) return;
        StatusBarFailures failures = default;
        if (layout) {
            ResetLayoutCache();
            try { ObservePreferences(); } catch (Exception error) { failures.Add(error); }
            if (focusedItem?.Owner != this) focusedItem = null;
            try { CloseOverflow(); } catch (Exception error) { failures.Add(error); }
            try { ClearHover(); } catch (Exception error) { failures.Add(error); }
        } else if (item != null) {
            try { UpdateOverflow(item); } catch (Exception error) { failures.Add(error); }
            if (hovered == item && change == AccessibleEvents.HelpChange) failures.Run(ClearHover);
        }
        int child = 0;
        var snapshot = cached;
        try {
            if (item != null && !layout && snapshot != null) {
                child = Array.FindIndex(snapshot.Slots, s => s.Item == item) + 1;
                if (child > 0) Invalidate(snapshot.Slots[child - 1].Bounds);
            } else Invalidate();
        } catch (Exception error) { failures.Add(error); }
        // Invalidation can reorder or detach this entry. Never announce its old index
        // as a change to a different child.
        if (!Retired && IsAccessibilityObjectCreated && (layout || (item?.Owner == this && ReferenceEquals(snapshot, cached)))) {
            try { NotifyAccessibilityClients(layout ? AccessibleEvents.Reorder : change, child); }
            catch (Exception error) { failures.Add(error); }
        }
        failures.ThrowIfAny();
    }

    private StatusBarItem More
    {
        get {
            if (more == null) {
                more = new StatusBarItem() { Text = "…", ToolTipText = OverflowText };
                more.Click += (_, _) => OpenOverflow();
                more.Attach(this);
            }
            return more;
        }
    }

    internal bool IsMore(StatusBarItem item) => item == more && more != null;

    // Rank once per structural change. A resize examines only the surviving prefix and
    // one rejected item, even when thousands of lower priority entries are collapsed.
    internal LayoutResult Arrange()
    {
        var area = PaddedClientRectangle;
        bool rtl = RightToLeft == RightToLeft.Yes;
        if (cached != null && cached.Area == area && cached.Dpi == DeviceDpi && cached.Rtl == rtl)
            return cached;
        ranked ??= Items.Select((item, index) => (Item: item, Order: index))
            .Where(x => x.Item.Visible).OrderByDescending(x => x.Item.Priority).ToArray();
        int room = area.Width;
        int Pixels(int logical) => Math.Max(1, LogicalToDeviceUnits(logical));
        var widths = new List<int>();
        foreach (var entry in ranked) {
            int minimum = Pixels(entry.Item.MinimumWidth);
            if (minimum > room) break;
            widths.Add(minimum);
            room -= minimum;
        }

        int button = 0;
        if (ShowOverflow && widths.Count < ranked.Length) {
            button = Math.Min(area.Width, Pixels(24));
            while (room < button) {
                room += widths[^1];
                widths.RemoveAt(widths.Count - 1);
            }
            room -= button;
        }

        var stretching = new List<(int Index, int Capacity)>();
        for (int i = 0; i < widths.Count; i++) {
            var item = ranked[i].Item;
            int preferred = Pixels(Math.Clamp(item.Width, item.MinimumWidth, item.MaximumWidth));
            int add = Math.Min(room, preferred - widths[i]);
            widths[i] += add;
            room -= add;
            if (item.Stretch) stretching.Add((i, Pixels(item.MaximumWidth) - widths[i]));
        }

        // Saturate small caps first. Integer remainders go to the later entries.
        int remaining = stretching.Count;
        foreach (var (index, capacity) in stretching.OrderBy(x => x.Capacity)) {
            int add = Math.Min(capacity, room / remaining--);
            widths[index] += add;
            room -= add;
        }

        var groups = new int[3];
        for (int i = 0; i < widths.Count; i++) groups[(int)ranked[i].Item.Alignment] += widths[i];
        int strip = area.Width - button;
        int end = strip - groups[2];
        int center = Math.Clamp((strip - groups[1]) / 2, groups[0], end - groups[1]);
        int[] offset = [0, center, end];
        var slots = new List<Slot>();
        void Place(StatusBarItem item, int x, int width)
        {
            if (width > 0 && area.Height > 0)
                slots.Add(new(item, new Rectangle(rtl ? area.Right - x - width : area.Left + x, area.Top, width, area.Height)));
        }
        foreach (int i in Enumerable.Range(0, widths.Count).OrderBy(i => ranked[i].Item.Alignment).ThenBy(i => ranked[i].Order)) {
            var item = ranked[i].Item;
            int group = (int)item.Alignment;
            Place(item, offset[group], widths[i]);
            offset[group] += widths[i];
        }
        if (button != 0) Place(More, strip, button);
        else if (more != null) {
            more.Attach(null);
            more.Dispose();
            more = null;
        }
        return cached = new(area, DeviceDpi, rtl, slots.ToArray(), widths.Count);
    }
}
