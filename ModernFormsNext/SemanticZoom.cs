using System.Runtime.ExceptionServices;
using System.Collections;
using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Animations;
using ModernFormsNext.Virtualization;
using ModernFormsNext.WindowKit.Input;
using ModernFormsNext.WindowKit.Threading;

namespace ModernFormsNext;

/// <summary>Identifies the collection presented by a <see cref="SemanticZoom"/>.</summary>
public enum SemanticZoomView
{
    /// <summary>Individual records, the initial view.</summary>
    Detail,
    /// <summary>Groups or another application-defined index.</summary>
    Overview
}

/// <summary>Identifies a resolved occurrence by its current index and stable application key.</summary>
/// <typeparam name="TKey">The destination key type, compared by its default equality comparer.</typeparam>
/// <param name="Index">Zero-based destination index. Out-of-range indices reject the change.</param>
/// <param name="Key">Expected key at that index after asynchronous resolution.</param>
public readonly record struct SemanticZoomTarget<TKey>(int Index, TKey Key)
{
    /// <summary>Gets the optional borrowed source loaded asynchronously for an unbound destination.</summary>
    /// <remarks>Null uses the existing source. A non-null list can initialize only a null ItemsSource.
    /// It becomes the slot's source on the UI thread before key validation and remains available even
    /// if the requested key is absent. Return null from the resolver to leave the slot unbound.</remarks>
    public IList? InitialSource { get; init; }
}

/// <summary>Describes an impending semantic view change on the UI thread.</summary>
/// <param name="destination">The requested surface.</param>
public sealed class SemanticZoomChangingEventArgs(SemanticZoomView destination) : CancelEventArgs
{
    /// <summary>Gets the requested surface. Set <see cref="CancelEventArgs.Cancel"/> to keep the current one.</summary>
    public SemanticZoomView Destination { get; } = destination;
}

/// <summary>Coordinates two independently virtualized collections of records and groups.</summary>
/// <remarks>
/// Use on the owning UI thread. The control owns both views and the two navigation buttons.
/// Configure borrowed sources and templates on the views. Leave their parent, visibility, bounds
/// and opacity under host control. Direct visibility changes on an attached slot throw
/// <see cref="InvalidOperationException"/>. Only the active collection and the buttons participate in input
/// and accessibility. Ctrl+PageUp opens the overview. Ctrl+PageDown or invoking a group returns
/// to detail. The two views retain independent selections and scroll positions while hidden.
/// </remarks>
/// <example><code>
/// var zoom = new SemanticZoom { Dock = DockStyle.Fill };
/// zoom.Detail.ItemsSource = new[] { "Ada", "Ben" };
/// zoom.Overview.ItemsSource = new[] { 'A', 'B' };
/// zoom.SetMapping&lt;string, char&gt;(i =&gt; (string)zoom.Detail.ItemsSource[i]!,
///     i =&gt; (char)zoom.Overview.ItemsSource[i]!,
///     (name, _) =&gt; new(new SemanticZoomTarget&lt;char&gt;(name == "Ada" ? 0 : 1, name[0])),
///     (letter, _) =&gt; new(new SemanticZoomTarget&lt;string&gt;(letter == 'A' ? 0 : 1, letter == 'A' ? "Ada" : "Ben")));
/// </code></example>
[DefaultProperty(nameof(DefaultView)), DefaultEvent(nameof(ViewChanged))]
public sealed class SemanticZoom : Control
{
    private readonly Surface detail, overview;
    private readonly Button showDetail, showOverview;
    private readonly record struct Resolution(IList? InitialSource, Func<int?> ReadIndex);
    private Func<int, CancellationToken, ValueTask<Resolution>>? toOverview, toDetail;
    private CancellationTokenSource? pending;
    private AnimationHandle? animation;
    private int duration;
    private long revision, presentation;
    private bool closing;
    private SemanticZoomView initial;

    /// <summary>Creates empty detail and overview slots with immediate transitions.</summary>
    public SemanticZoom()
    {
        TabStop = false;
        detail = Controls.AddImplicitControl(new Surface(this) { AccessibleName = "Records" });
        overview = Controls.AddImplicitControl(new Surface(this) { AccessibleName = "Groups", Visible = false });
        showDetail = AddAction("Detail", SemanticZoomView.Detail, Keys.PageDown);
        showOverview = AddAction("Overview", SemanticZoomView.Overview, Keys.PageUp);
        overview.ItemInvoked += (_, _) => Request(SemanticZoomView.Detail);
    }

    private Button AddAction(string text, SemanticZoomView view, Keys key)
    {
        var button = Controls.AddImplicitControl(new NavigationButton { Text = text });
        button.Click += (_, _) => Request(view);
        InputBindings.Add(new KeyBinding(new DelegateCommand(() => Request(view)), new(key, KeyModifiers.Control)));
        return button;
    }

    /// <summary>Gets or sets the detail button caption and accessible name on the UI thread.</summary>
    /// <value>Nonblank button text. The default is <c>Detail</c>.</value>
    /// <exception cref="ArgumentNullException">The caption is null.</exception>
    /// <exception cref="ArgumentException">The caption is empty or contains only whitespace.</exception>
    [DefaultValue("Detail"), Localizable(true)]
    public string DetailButtonText
    {
        get => showDetail.Text;
        set
        {
            Verify(ActiveView);
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            showDetail.Text = value;
        }
    }

    /// <summary>Gets or sets the overview button caption and accessible name on the UI thread.</summary>
    /// <value>Nonblank button text. The default is <c>Overview</c>.</value>
    /// <exception cref="ArgumentNullException">The caption is null.</exception>
    /// <exception cref="ArgumentException">The caption is empty or contains only whitespace.</exception>
    [DefaultValue("Overview"), Localizable(true)]
    public string OverviewButtonText
    {
        get => showOverview.Text;
        set
        {
            Verify(ActiveView);
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            showOverview.Text = value;
        }
    }

    /// <summary>Gets the owned detail collection. Configure its source, row size and template in code.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CollectionView Detail => detail;

    /// <summary>Gets the owned group collection. Its source and template are independent of detail.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CollectionView Overview => overview;

    /// <summary>Gets the committed view, unchanged while a mapping is pending.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SemanticZoomView ActiveView { get; private set; }

    private Surface Active => ActiveView == SemanticZoomView.Detail ? detail : overview;

    /// <summary>Gets or sets the initial surface. Defaults to detail.</summary>
    /// <remarks>Configuration immediately resets presentation without mapping, selection, focus transfer or change events.
    /// A throwing cancellation observer does not prevent the reset. The first failure propagates
    /// after cleanup. For interactive navigation use <see cref="ChangeViewAsync"/>.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The view is undefined.</exception>
    [DefaultValue(SemanticZoomView.Detail)]
    public SemanticZoomView DefaultView
    {
        get => initial;
        set
        {
            Verify(value);
            initial = value;
            var completion = new Completion();
            long stamp = Retire(completion);
            if (stamp == revision && !IsDisposed && ActiveView != value)
                Present(value, -1, completion);
            else if (stamp == revision && !IsDisposed) StopFade(completion);
            completion.ThrowIfFailed();
        }
    }

    /// <summary>Gets or sets the incoming fade duration in milliseconds, from 0 (default) to 2000.</summary>
    /// <remarks>The shared animation policy completes transitions immediately under reduced motion.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The duration is outside the supported range.</exception>
    [DefaultValue(0)]
    public int TransitionDuration
    {
        get => duration;
        set
        {
            Verify(ActiveView);
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 2000);
            duration = value;
        }
    }

    /// <summary>Raised before key lookup. Cancel to prevent resolution and presentation.</summary>
    public event EventHandler<SemanticZoomChangingEventArgs>? ViewChanging;

    /// <summary>Raised after selection, visibility and focus transfer for a successful current request.</summary>
    /// <remarks>An exception in this event leaves the new surface committed and faults the task.</remarks>
    public event EventHandler? ViewChanged;

    /// <summary>Installs both directions of the application index and retires pending lookups.</summary>
    /// <typeparam name="TItemKey">Stable record key type.</typeparam>
    /// <typeparam name="TGroupKey">Stable group key type.</typeparam>
    /// <param name="itemKey">Reads one detail key by index on the UI thread.</param>
    /// <param name="groupKey">Reads one overview key by index on the UI thread.</param>
    /// <param name="groupForItem">Resolves a record key to a group. Return null for a filtered or missing group.</param>
    /// <param name="itemForGroup">Resolves a group to a record. Return null for a collapsed or empty group.</param>
    /// <remarks>Resolvers may await index readiness. They start on the UI thread and receive the request token.
    /// Keep the indexed sources stable until completion. A replacement or collection notification retires
    /// the request. For a changed filter without a notification call <see cref="InvalidateMapping"/>.
    /// Key readers should be synchronous, side-effect-free indexed lookups. No collection scan is performed.</remarks>
    /// <exception cref="ArgumentNullException">A callback is null.</exception>
    public void SetMapping<TItemKey, TGroupKey>(Func<int, TItemKey> itemKey, Func<int, TGroupKey> groupKey,
        Func<TItemKey, CancellationToken, ValueTask<SemanticZoomTarget<TGroupKey>?>> groupForItem,
        Func<TGroupKey, CancellationToken, ValueTask<SemanticZoomTarget<TItemKey>?>> itemForGroup)
    {
        Verify(ActiveView);
        ArgumentNullException.ThrowIfNull(itemKey);
        ArgumentNullException.ThrowIfNull(groupKey);
        ArgumentNullException.ThrowIfNull(groupForItem);
        ArgumentNullException.ThrowIfNull(itemForGroup);
        toOverview = (index, token) => Resolve(index, itemKey, groupKey, groupForItem, overview, token);
        toDetail = (index, token) => Resolve(index, groupKey, itemKey, itemForGroup, detail, token);
        Retire();
    }

    private static async ValueTask<Resolution> Resolve<TFrom, TTo>(int index, Func<int, TFrom> from,
        Func<int, TTo> to, Func<TFrom, CancellationToken, ValueTask<SemanticZoomTarget<TTo>?>> map,
        CollectionView destination, CancellationToken token)
    {
        var key = from(index);
        token.ThrowIfCancellationRequested();
        var lookup = map(key, token);
        var result = lookup.IsCompletedSuccessfully ? lookup.Result :
            await lookup.AsTask().WaitAsync(token).ConfigureAwait(false);
        // Defer source reads to the dispatcher, after lifetime and generation validation.
        return new(result?.InitialSource, () => result is { } target && (uint)target.Index < (uint)destination.ItemCount &&
            EqualityComparer<TFrom>.Default.Equals(key, from(index)) && !token.IsCancellationRequested &&
            EqualityComparer<TTo>.Default.Equals(target.Key, to(target.Index)) ? target.Index : null);
    }

    /// <summary>Cancels pending resolution after a grouping or filter change without changing either selection.</summary>
    public void InvalidateMapping()
    {
        Verify(ActiveView);
        Retire();
    }

    // Complete independent obligations after the commit point. Cancellation and scroll
    // infrastructure can wrap a callback repeatedly. Preserve its original stack and identity.
    private sealed class Completion
    {
        private ExceptionDispatchInfo? failure;
        internal void Run(Action action)
        {
            try { action(); }
            catch (Exception error)
            {
                while (error is AggregateException { InnerExceptions.Count: > 0 } aggregate)
                    error = aggregate.InnerExceptions[0];
                failure ??= ExceptionDispatchInfo.Capture(error);
            }
        }

        internal bool Failed => failure is not null;
        internal void ThrowIfFailed() => failure?.Throw();
    }

    private long Retire(Completion? completion = null)
    {
        long stamp = ++revision;
        var previous = Interlocked.Exchange(ref pending, null);
        if (previous is null) return stamp;
        var result = completion ?? new Completion();
        result.Run(() =>
        {
            // A background failure can finish and dispose its linked source concurrently.
            try { previous.Cancel(); }
            catch (ObjectDisposedException) { }
        });
        if (completion is null && result.Failed)
        {
            if (revision == stamp && !IsDisposed) StopFade(result);
            result.ThrowIfFailed();
        }
        return stamp;
    }

    private void Verify(SemanticZoomView view)
    {
        ObjectDisposedException.ThrowIf(IsDisposed || Disposing || closing, this);
        GetFocusScope().VerifyAccess();
        if (!Enum.IsDefined(view)) throw new ArgumentOutOfRangeException(nameof(view));
    }

    /// <summary>Requests a mapped switch on the UI thread. A newer request supersedes even a pending opposite switch.</summary>
    /// <param name="destination">The desired surface.</param>
    /// <param name="cancellationToken">Optional cancellation before the presentation commit.</param>
    /// <returns>True for a committed change. False for cancellation, stale results, missing targets, an
    /// unavailable surface or an already active view. Callback failures fault the task.</returns>
    /// <remarks>Uses the selection, or the first record if none is selected. Without mapping, restores the
    /// destination selection or first row. The target must be realized in the viewport before publication.
    /// A selection or focus callback can supersede subsequent notifications. Input-triggered faults are
    /// reported to the UI dispatcher. No pinch gesture is required.
    /// Before commitment a failed reveal restores the hidden offset if the same source and presentation
    /// are still current. After commitment the host finishes independent capture, visibility, selection,
    /// layout and focus work even if an observer throws. The first callback failure faults the task.
    /// A newer presentation stops old notifications, even when it returns to the same surface.
    /// <see cref="ViewChanged"/> is skipped if an earlier publication step failed.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The requested view is undefined.</exception>
    public async Task<bool> ChangeViewAsync(SemanticZoomView destination, CancellationToken cancellationToken = default)
    {
        Verify(destination);
        long stamp = Retire();
        if (stamp != revision || destination == ActiveView || !Available || cancellationToken.IsCancellationRequested)
            return false;
        var source = Active;
        var target = destination == SemanticZoomView.Detail ? detail : overview;
        var map = destination == SemanticZoomView.Detail ? toDetail : toOverview;
        var lifetime = new AccessibilityControlLifetime(this);
        var focus = GetFocusScope();
        long focusVersion = focus.Version;
        long sourceVersion = source.ItemsGeneration, targetVersion = target.ItemsGeneration;
        int selected = source.SelectedIndex;
        using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        pending = request;
        var token = request.Token;
        bool committed = false;
        bool Current() => !token.IsCancellationRequested && revision == stamp && lifetime.IsCurrent && Available &&
            source.ItemsGeneration == sourceVersion && target.ItemsGeneration == targetVersion &&
            source.SelectedIndex == selected && source.Visible && !target.Visible;

        bool Finish(Resolution resolution)
        {
            if (!Current()) return false;
            if (resolution.InitialSource is { } loaded)
            {
                if (target.ItemsSource is not null || !target.InitializeSource(loaded)) return false;
                targetVersion = target.ItemsGeneration;
                if (!Current()) return false;
            }
            if (resolution.ReadIndex() is not int index || !Current() || (uint)index >= (uint)target.ItemCount ||
                !target.VirtualizationEnabled) return false;
            var completion = new Completion();
            int x = target.HorizontalScrollProperties.Value, y = target.VerticalScrollProperties.Value;
            long priorPresentation = presentation;
            completion.Run(() => target.ScrollToItem(index));
            if (completion.Failed || !Current() || target.GetItemContainer(index) is not { DesiredVisibility: true, Enabled: true } row ||
                !target.TryGetCurrentItemIndex(row, out int bound) || bound != index ||
                !target.LogicalScrollViewport.IntersectsWith(row.Bounds))
            {
                // A failing reveal may already have moved one or both scrollbars. Never
                // replay old offsets into a replaced source or a newer presentation.
                bool Restore() => lifetime.IsCurrent && !target.IsDisposed && target.Parent == this &&
                    target.ItemsGeneration == targetVersion && presentation == priorPresentation && !target.Visible;
                if (Restore()) completion.Run(() => target.HorizontalScrollProperties.Value = x);
                if (Restore()) completion.Run(() => target.VerticalScrollProperties.Value = y);
                if (Restore()) completion.Run(target.PerformLayout);
                completion.ThrowIfFailed();
                return false;
            }
            pending = null;
            committed = true;
            Present(destination, index, completion);
            bool StillCurrent() => revision == stamp && lifetime.IsCurrent && Available && Active == target &&
                target.SelectedIndex == index && target.ItemsGeneration == targetVersion;
            if (StillCurrent() && !completion.Failed && duration > 0 && !AnimationScheduler.Default.Policy.ShouldCompleteImmediately)
                completion.Run(() => animation = target.Animate("SemanticZoom", TimeSpan.FromMilliseconds(duration),
                    progress => target.Opacity = 0.65f + 0.35f * progress));
            if (StillCurrent() && (focus.Version == focusVersion || focus.Owner is null) &&
                row.Visible && target.GetItemContainer(index) == row && target.LogicalScrollViewport.IntersectsWith(row.Bounds))
                completion.Run(() => row.Select());
            if (StillCurrent() && !completion.Failed) completion.Run(() => ViewChanged?.Invoke(this, EventArgs.Empty));
            completion.ThrowIfFailed();
            return true;
        }

        try
        {
            var args = new SemanticZoomChangingEventArgs(destination);
            ViewChanging?.Invoke(this, args);
            if (args.Cancel || !Current()) return false;
            if (map is null) return Finish(new(null, () => Math.Max(0, target.SelectedIndex)));
            if (source.ItemCount == 0) return false;
            var dispatcher = Dispatcher.UIThread;
            var resolution = map(Math.Max(0, selected), token);
            if (resolution.IsCompletedSuccessfully) return Finish(resolution.Result);
            var resolved = await resolution.ConfigureAwait(false);
            if (token.IsCancellationRequested) return false;
            return await dispatcher.InvokeAsync(() => Finish(resolved), DispatcherPriority.Normal, token);
        }
        catch (OperationCanceledException) when (!committed && token.IsCancellationRequested) { return false; }
        finally { Interlocked.CompareExchange(ref pending, null, request); }
    }

    private bool Available => !closing && !IsDisposed && !Disposing && Enabled && Visible &&
        detail is { IsDisposed: false, Enabled: true } && overview is { IsDisposed: false, Enabled: true } &&
        detail.Parent == this && overview.Parent == this;

    private void Present(SemanticZoomView destination, int index, Completion completion)
    {
        var previous = Active;
        var next = destination == SemanticZoomView.Detail ? detail : overview;
        long generation = next.ItemsGeneration;
        bool changed = index >= 0 && next.CommitSelection(index);
        long current = ++presentation;
        ActiveView = destination;
        previous.CommitVisible(false);
        next.CommitVisible(true);

        // Reference equality cannot distinguish a nested A -> B -> A -> B round trip.
        // Stop obsolete callbacks, including any remaining visibility notifications.
        void Step(Action action)
        {
            if (presentation == current && !closing && !IsDisposed && !previous.IsDisposed && !next.IsDisposed)
                completion.Run(action);
        }
        if (previous.Capture)
        {
            FindWindow()?.RejectPendingPointerReleases();
            Step(previous.CancelCapturedPointerInteractionsInSubtree);
        }
        Step(() => StopFade(completion));
        Step(() => previous.PublishVisible(false, Step));
        Step(() => next.PublishVisible(true, Step));
        Step(PerformLayout);
        if (changed && next.ItemsGeneration == generation && next.SelectedIndex == index)
        {
            Step(next.PublishSelection);
            // A throwing selection observer may prevent the normal row invalidation.
            if (completion.Failed)
            {
                foreach (var row in next.Controls.ToArray()) Step(row.Invalidate);
                Step(next.PublishSelectionState);
            }
        }
        Step(Invalidate);
        Step(() => NotifyAccessibilityClients(AccessibleEvents.Reorder));
    }

    private void StopFade(Completion completion)
    {
        long current = presentation;
        var previous = animation;
        animation = null;
        if (previous is not null) completion.Run(previous.Cancel);
        if (current == presentation && !detail.IsDisposed) completion.Run(() => detail.Opacity = 1);
        if (current == presentation && !overview.IsDisposed) completion.Run(() => overview.Opacity = 1);
    }

    private async void Request(SemanticZoomView destination)
    {
        if (!Available) return;
        var dispatcher = Dispatcher.UIThread;
        try { await ChangeViewAsync(destination); }
        catch (Exception error) { dispatcher.Post(System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw); }
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(320, 240);

    /// <inheritdoc/>
    protected override void OnLayout(LayoutEventArgs e)
    {
        if (showOverview is not null && !IsDisposed)
        {
            var area = LogicalPaddedClientRectangle;
            int height = Math.Min(area.Height, Math.Max(44, showOverview.GetPreferredSize(area.Size).Height));
            int half = area.Width / 2;
            showDetail.SetBounds(area.X, area.Y, half, height);
            showOverview.SetBounds(area.X + half, area.Y, area.Width - half, height);
            detail.Bounds = overview.Bounds = new(area.X, area.Y + height, area.Width, area.Height - height);
        }
        base.OnLayout(e);
    }

    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new ZoomPeer(this);

    private bool Exposed
    {
        get
        {
            if (closing || IsDisposed || Disposing || !Visible) return false;
            for (Control? current = this; current is not null; current = current.Parent)
            {
                var peer = current.AccessibilityObject;
                if (peer.View == AccessibilityView.Hidden || peer.IsSensitive ||
                    (peer.State & AccessibleStates.Protected) != 0) return false;
            }
            return true;
        }
    }

    private sealed class NavigationButton : Button
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new ButtonPeer(this);

        private sealed class ButtonPeer(NavigationButton button) : ControlAccessibleObject(button)
        {
            public override AccessibleActions SupportedActions =>
                Owner?.Parent is SemanticZoom { Exposed: true } ? base.SupportedActions : AccessibleActions.None;
        }
    }

    private sealed class ZoomPeer(SemanticZoom owner) : ControlAccessibleObject(owner)
    {
        protected override IEnumerable<AccessibleObject> GetAccessibilityChildren()
        {
            if (Owner is not SemanticZoom { Exposed: true } current) yield break;
            yield return current.showDetail.AccessibilityObject;
            yield return current.showOverview.AccessibilityObject;
            yield return current.Active.AccessibilityObject;
        }
    }

    private sealed class Surface(SemanticZoom owner) : CollectionView
    {
        protected override void SetVisibleCore(bool value)
        {
            // This slot is always present in the real tree. Only the paired commit may reveal it.
            if (Parent is null) base.SetVisibleCore(value);
            else if (value != DesiredVisibility)
                throw new InvalidOperationException("Change the active view through SemanticZoom.");
        }

        internal void PublishSelectionState() => NotifyAccessibilityClients(AccessibleEvents.Selection);
        internal void CommitVisible(bool visible) => SetState(States.Visible, visible);
        internal void PublishVisible(bool visible, Action<Action> step) => PublishSurfaceVisibility(visible, step);
        internal override bool ExposesLogicalItems => owner.Active == this && owner.Exposed;

        internal override bool InvokeAccessibilityItem(int index)
        {
            long version = ItemsGeneration;
            // The generic invocation guard reports false if an activation hides its owner.
            // A synchronous group activation intentionally does so on a successful switch.
            return base.InvokeAccessibilityItem(index) ||
                (this == owner.overview && owner.ActiveView == SemanticZoomView.Detail &&
                 owner.Available && version == ItemsGeneration && SelectedIndex == index);
        }

        private IList? initializing;

        internal bool InitializeSource(IList source)
        {
            initializing = source;
            try
            {
                ItemsSource = source;
                return initializing is null && ReferenceEquals(ItemsSource, source);
            }
            finally { initializing = null; }
        }

        protected override void OnItemsChanged(ItemIndexChange change)
        {
            // Consume exactly one reset for the request's first binding. Subsequent mutations
            // (including those in accessibility observers) invalidate the mapping normally.
            if (initializing is not null && ReferenceEquals(initializing, ItemsSource)) initializing = null;
            else owner.Retire();
            base.OnItemsChanged(change);
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            if (owner.pending is not null) owner.Retire();
            base.OnSelectedIndexChanged(e);
        }
    }

    private void RetirePresentation(Action finish)
    {
        var completion = new Completion();
        long current = ++presentation;
        Retire(completion);
        if (overview is not null && presentation == current) StopFade(completion);
        completion.Run(finish);
        completion.ThrowIfFailed();
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e) => RetirePresentation(() => base.OnParentChanged(e));

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e) => RetirePresentation(() => base.OnVisibleChanged(e));

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e) => RetirePresentation(() => base.OnEnabledChanged(e));

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (!disposing || IsDisposed) { base.Dispose(disposing); return; }
        if (closing) return;
        closing = true;
        RetirePresentation(() => base.Dispose(true));
    }
}
