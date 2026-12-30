using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

/// <summary>Displays a virtualized, application-supplied field comparison with optional explicit choices.</summary>
/// <remarks>
/// Use on the creating UI thread. The view owns its collection and recycled controls. It snapshots rows,
/// performs no object comparison or writes, and never interprets selection as approval. Use a separate
/// instance per dataset or submit an empty snapshot between records. The default size is 480 by 360
/// logical pixels. Review members throw <see cref="InvalidOperationException"/> on another thread and
/// <see cref="ObjectDisposedException"/> after disposal. The list shows one-line previews.
/// Press Enter or invoke Details for wrapped, scrollable text. Escape or Back returns without choosing.
/// Replacing rows, changing the filter or replacing captions closes the detail view.
/// The logical field exposes full text and actions even offscreen. Windows is primary and Android experimental.
/// </remarks>
/// <example><code>
/// var review = new RecordComparisonView { Dock = DockStyle.Fill };
/// review.SetRows([new("title", "Title", new RecordDisplayValue("Draft"),
///     new RecordDisplayValue("Edition"), RecordChangeKind.Modified, true)]);
/// </code></example>
[Category("Data"), Description("Reviews old and proposed field values with optional explicit decisions.")]
[DefaultProperty(nameof(ChangedOnly)), DefaultEvent(nameof(ChoicesChanged))]
public sealed partial class RecordComparisonView : Control
{
    private readonly int thread = Environment.CurrentManagedThreadId;
    private readonly ReviewList list;
    private RecordComparisonRow[] rows = [];
    private Dictionary<string, (int All, int Changed)> byKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RecordChoice> choices = new(StringComparer.Ordinal);
    private RecordComparisonLabels labels = new();
    private bool changedOnly;
    private long revision;

    /// <summary>Creates an empty review with English captions and all rows visible.</summary>
    public RecordComparisonView()
    {
        TabStop = false;
        SetControlBehavior(ControlBehaviors.Selectable, false);
        list = new ReviewList(this) { Dock = DockStyle.Fill };
        Controls.Add(list);
        UpdateMetrics();
    }

    /// <summary>Gets or sets whether to hide unchanged fields. Defaults to false.</summary>
    /// <remarks>Rebuilds the visible projection and resets navigation. Existing choices are preserved.</remarks>
    [DefaultValue(false), Category("Behavior")]
    public bool ChangedOnly
    {
        get { Verify(); return changedOnly; }
        set
        {
            Verify();
            if (value == changedOnly) return;
            changedOnly = value;
            Publish(false);
        }
    }

    /// <summary>Gets or sets visual and accessible translations. Changes refresh layout and rendering.</summary>
    /// <exception cref="ArgumentNullException">The caption set is null.</exception>
    /// <exception cref="ArgumentException">A caption is blank, or headings, actions or value markers coincide.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public RecordComparisonLabels Labels
    {
        get { Verify(); return labels; }
        set
        {
            Verify();
            ArgumentNullException.ThrowIfNull(value);
            if (new[] { value.Before, value.After, value.Missing, value.Null, value.Empty, value.Unchanged,
                value.Added, value.Modified, value.Removed, value.Keep, value.Use, value.Undecided,
                value.Details, value.Back, value.PreviousPage, value.NextPage, value.Literal }.Any(string.IsNullOrWhiteSpace)
                || value.Missing == value.Null || value.Missing == value.Empty || value.Null == value.Empty
                || value.Before == value.After || value.Keep == value.Use
                || value.Details == value.Keep || value.Details == value.Use)
                throw new ArgumentException("Supply distinct headings, actions and markers and nonblank captions.", nameof(value));
            if (labels == value) return;
            labels = value;
            CloseDetails(false);
            UpdateMetrics();
            RefreshReview();
        }
    }

    /// <summary>Replaces the review with an ordered snapshot, validating all keys before publication.</summary>
    /// <param name="source">Application-owned immutable rows. An empty sequence clears the review.</param>
    /// <remarks>Retains choices only for equal rows with the same ordinal key. Removal or any row change
    /// clears the old decision. A newer mutation during enumeration wins and cancels the outer update.</remarks>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">A row is null, a key or label is blank, a key repeats or a status is invalid.</exception>
    public void SetRows(IEnumerable<RecordComparisonRow> source)
    {
        Verify();
        ArgumentNullException.ThrowIfNull(source);
        long start = revision;
        var snapshot = source.ToArray();
        if (IsDisposed || Disposing || revision != start) return;
        var index = new Dictionary<string, (int All, int Changed)>(snapshot.Length, StringComparer.Ordinal);
        int changed = 0;
        for (int i = 0; i < snapshot.Length; i++)
        {
            var row = snapshot[i];
            if (row is null || string.IsNullOrWhiteSpace(row.Key) || string.IsNullOrWhiteSpace(row.Label)
                || !Enum.IsDefined(row.Kind) || !index.TryAdd(row.Key, (i, row.Kind == RecordChangeKind.Unchanged ? -1 : changed)))
                throw new ArgumentException("Expected unique ordinal keys, labels and valid field statuses.", nameof(source));
            if (row.Kind != RecordChangeKind.Unchanged) changed++;
        }
        int count = choices.Count;
        foreach (string key in choices.Keys)
            if (!index.TryGetValue(key, out var next) || rows[byKey[key].All] != snapshot[next.All]) choices.Remove(key);
        byKey = index;
        rows = snapshot;
        Publish(count != choices.Count);
    }

    /// <summary>Sets or clears an explicit choice for a currently visible, editable field.</summary>
    /// <param name="key">Ordinal field identifier.</param>
    /// <param name="choice">Keep, Use, or null to clear the decision.</param>
    /// <returns>True when this call changed the choice. Missing, filtered, read-only or unchanged requests return false.</returns>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The choice is undefined.</exception>
    public bool TryChoose(string key, RecordChoice? choice)
    {
        Verify();
        ArgumentNullException.ThrowIfNull(key);
        if (choice.HasValue && !Enum.IsDefined(choice.Value)) throw new ArgumentOutOfRangeException(nameof(choice));
        if (!byKey.TryGetValue(key, out var position)) return false;
        var row = rows[position.All];
        if (!row.AllowChoice || !Included(row) || Choice(row) == choice)
            return false;
        if (choice.HasValue) choices[key] = choice.Value;
        else choices.Remove(key);
        long version = ++revision;
        RefreshReview(changedOnly ? position.Changed : position.All);
        if (Current(version)) ChoicesChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Returns a detached snapshot of explicit decisions by ordinal key.</summary>
    /// <param name="includeFiltered">True includes earlier decisions now hidden by the filter. Defaults to false.</param>
    /// <returns>Only explicit Keep or Use choices. Undecided fields are absent.</returns>
    public IReadOnlyDictionary<string, RecordChoice> GetChoices(bool includeFiltered = false)
    {
        Verify();
        return choices.Where(pair => includeFiltered || !changedOnly || byKey[pair.Key].Changed >= 0)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }

    /// <summary>Occurs synchronously after a decision changes or replacement drops decisions.</summary>
    /// <remarks>Filtering alone does not raise this event. A newer update or disposal during refresh
    /// suppresses an obsolete notification. Read the current snapshot in the handler.</remarks>
    [Category("Behavior"), Description("Raised after the set of explicit field decisions changes.")]
    public event EventHandler? ChoicesChanged;

    private void Verify()
    {
        ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
        if (thread != Environment.CurrentManagedThreadId)
            throw new InvalidOperationException("Access the review on its creating UI thread.");
    }

    private bool Current(long version) => !IsDisposed && !Disposing && revision == version;
    private bool Included(RecordComparisonRow row) => !changedOnly || row.Kind != RecordChangeKind.Unchanged;
    private RecordChoice? Choice(RecordComparisonRow row) => choices.TryGetValue(row.Key, out var value) ? value : null;

    private void Publish(bool dropped)
    {
        long version = ++revision;
        var previous = details;
        list.ItemsSource = Array.AsReadOnly(changedOnly ? rows.Where(Included).ToArray() : rows);
        if (!IsDisposed && !Disposing && ReferenceEquals(previous, details)) CloseDetails(false);
        if (dropped && Current(version)) ChoicesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshReview(int index = -1)
    {
        if (IsDisposed || Disposing) return;
        // Invalidation observers can synchronously reset the generator or dispose this view.
        long version = revision;
        var range = list.RealizedRange;
        for (int i = range.StartIndex; i < range.EndIndex; i++)
        {
            list.GetItemContainer(i)?.Invalidate();
            if (!Current(version)) return;
        }
        if (index < 0) list.NotifyAccessibilityClients(AccessibleEvents.NameChange);
        else if (list.AccessibilityObject.GetChild(index) is { } peer)
        {
            list.NotifyLogicalPeer(peer, AccessibleEvents.NameChange);
            for (int i = 0; Current(version) && i < 2; i++)
                if (peer.GetChild(i) is { } button) list.NotifyLogicalPeer(button, AccessibleEvents.StateChange);
        }
    }

    private string Describe(RecordComparisonRow row)
        => $"{row.Label}, {labels.Status(row.Kind)}. {labels.Before}: {labels.Display(row.Before)}. " +
           $"{labels.After}: {labels.Display(row.After)}" + (row.AllowChoice ? $". {labels.Decision(Choice(row))}" : "");
}
