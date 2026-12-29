using System.ComponentModel;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Threading;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>A single focusable link with a command, application-controlled HTTPS navigation, or both.</summary>
/// <remarks>
/// Use on the owning UI thread. The entire button is one target, including its optional caller-owned
/// <see cref="Button.Image"/>. Use <see cref="LinkLabel"/> for independent text ranges.
/// Left click, touch, Space, Enter, accessibility Invoke and <see cref="Button.PerformClick"/>
/// share one action. An enabled link (visible when hosted, locally visible when detached)
/// checks availability and destination, raises Click, requests navigation, rechecks and executes
/// the command, then calls the opener. Cancellation skips both operations. A disabled source
/// cannot start a pending opener. Disabling the link during the final successful operation
/// still records the visit for the same action. DialogResult is ignored.
/// Synchronous application exceptions propagate. For <see cref="AsyncCommand"/> the opener and
/// visited update wait for successful completion on the UI dispatcher. Other commands signal
/// success by returning normally. Navigation failure cannot undo an executed command.
/// </remarks>
/// <example><code>
/// var link = new HyperlinkButton { Text = "Help", Destination = "https://example.org/help" };
/// link.NavigationOpener = uri => {
///     if (uri.AbsoluteUri != "https://example.org/help") return false;
///     Console.WriteLine(uri.AbsoluteUri);
///     return true;
/// };
/// </code></example>
public sealed class HyperlinkButton : Button
{
    private int revision;
    private bool activating;
    private Action<bool>? pending;

    /// <summary>Creates an unvisited link with no command, destination or opener.</summary>
    public HyperlinkButton()
    {
        StyleHover = new ControlStyle(Style);
    }

    /// <summary>Gets the borderless style inherited from <see cref="LinkLabel.DefaultStyle"/>.</summary>
    public override ControlStyle Style { get; } = new(LinkLabel.DefaultStyle);

    /// <summary>Gets the hover style based on this link's normal style.</summary>
    public override ControlStyle StyleHover { get; }

    /// <summary>Gets or sets the absolute HTTPS address, without credentials, or null for command only.</summary>
    /// <remarks>Empty, malformed and unsupported addresses reject the entire action. Text is
    /// never parsed as an address. Changing the destination clears visited state. Runtime only.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Destination
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            pending = null;
            revision++;
            LinkVisited = false;
        }
    }

    /// <summary>Gets or sets the application's synchronous opener. Return true only on success.</summary>
    /// <remarks>Null (default) blocks any configured destination. Validate trusted hosts and paths
    /// before opening. The framework never starts a process. Return false for expected failures.
    /// Exceptions propagate on the UI thread. Changing the delegate cancels pending navigation.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<Uri, bool>? NavigationOpener
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) return;
            field = value;
            pending = null;
            revision++;
        }
    }

    /// <summary>Occurs after Click and before either operation for a validated destination.</summary>
    /// <remarks>Set <see cref="CancelEventArgs.Cancel"/> to veto this activation, including the command.</remarks>
    [Browsable(false)]
    public event EventHandler<HyperlinkNavigatingEventArgs>? Navigating;

    /// <summary>Gets or sets the underline policy. SystemDefault and unknown values always underline. Changes repaint.</summary>
    [DefaultValue(LinkBehavior.SystemDefault)]
    public LinkBehavior LinkBehavior
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Invalidate();
        }
    }

    /// <summary>Gets or sets the visited color. Empty selects the default purple. Changes repaint.</summary>
    public SKColor VisitedLinkColor
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Invalidate();
        }
    }

    /// <summary>Gets or sets the focus rectangle inset in logical pixels, initially one.</summary>
    /// <remarks>The inset is clamped at paint time to keep the cue visible. Changes only repaint.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The inset is negative.</exception>
    [DefaultValue(1)]
    public int FocusInset
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            if (field == value) return;
            field = value;
            Invalidate();
        }
    } = 1;

    /// <summary>Gets or sets visited presentation and accessible Traversed state. Initially false.</summary>
    /// <remarks>Failures preserve an earlier visit. Reset when reusing the link for another command.</remarks>
    [DefaultValue(false)]
    public bool LinkVisited
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Invalidate();
            NotifyAccessibilityClients(AccessibleEvents.StateChange);
        }
    }

    /// <summary>Routes left clicks through the guarded action. Other buttons retain control click handling.</summary>
    /// <param name="e">The originating mouse or synthesized activation event.</param>
    protected override void OnClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) Activate(e);
        else if (!IsDisposed && Enabled) RaiseControlClick(e);
    }

    private bool IsLinkVisible => Parent is null ? DesiredVisibility : Visible;

    internal bool Activate(MouseEventArgs? click = null)
    {
        if (activating || IsDisposed || Disposing || !Enabled || !IsLinkVisible) return false;
        Uri? uri = null;
        if (Destination is { } address)
        {
            if (NavigationOpener is null || !Uri.IsWellFormedUriString(address, UriKind.Absolute)
                || !Uri.TryCreate(address, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps
                || uri.Host.Length == 0 || uri.UserInfo.Length != 0) return false;
        }
        else if (Command is null) return false;

        // Both paths include every ancestor's assignment stamp, even across remove/reinsert.
        // Never re-resolve an old activation against a new window or a replaced binding.
        var source = new AccessibilityControlLifetime(this);
        var control = CommandTarget;
        var target = control is null ? null : new AccessibilityControlLifetime(control);
        var binding = BoundCommand;
        int? version = binding?.Version;
        int action = ++revision;
        pending = null;
        bool SameAction() => action == revision && source.IsCurrent && target?.IsCurrent != false
            && ReferenceEquals(CommandTarget, control) && BoundCommand?.Version == version
            && IsLinkVisible;
        bool Current() => SameAction() && Enabled;

        bool Finish()
        {
            // Availability gates the next side effect. A one-shot command or opener may
            // disable its source as a consequence of successfully completing the last one.
            if (uri is not null && (!Current() || !NavigationOpener!(uri))) return false;
            if (!SameAction()) return false;
            LinkVisited = true;
            return true;
        }

        activating = true;
        try
        {
            if (!Current() || (binding is not null && (!binding.CanExecute() || !Current()))) return false;
            RaiseControlClick(click ?? new MouseEventArgs(MouseButtons.Left, 1, 0, 0, System.Drawing.Point.Empty));
            if (!Current()) return false;
            if (uri is not null)
            {
                var args = new HyperlinkNavigatingEventArgs(uri);
                Navigating?.Invoke(this, args);
                if (args.Cancel || !Current()) return false;
            }

            if (Command is null) return Finish();
            if (!binding!.TryExecute(Command is AsyncCommand ? SameAction : Current, out var task)) return false;
            if (task is null) return Finish();
            if (task.IsCompleted) return task.IsCompletedSuccessfully && Finish();
            if (!SameAction()) return false;

            pending = succeeded =>
            {
                if (action != revision) return;
                pending = null;
                if (!succeeded || activating) return;
                activating = true;
                try { Finish(); }
                finally { activating = false; }
            };
            ObserveCompletion(task, new WeakReference<Action<bool>>(pending), Dispatcher.UIThread);
            return true;
        }
        finally { activating = false; }
    }

    // A long-running application command must not keep a detached control and its window alive.
    // AsyncCommand posts its enabled refresh before completion and owns fault reporting.
    private static void ObserveCompletion(Task task, WeakReference<Action<bool>> callback, Dispatcher dispatcher)
    {
        task.ConfigureAwait(false).GetAwaiter().UnsafeOnCompleted(() =>
        {
            if (callback.TryGetTarget(out var complete))
                dispatcher.Post(() => complete(task.IsCompletedSuccessfully));
        });
    }

    internal override void RenderFocusOverlay(PaintEventArgs e)
    {
        if (!Selected || !ShowFocusCues) return;
        int limit = Math.Max(0, Math.Min(ClientRectangle.Width, ClientRectangle.Height) / 4);
        e.Canvas.DrawFocusRectangle(ClientRectangle, Math.Min(limit, LogicalToDeviceUnits(Math.Min(FocusInset, limit))));
    }

    /// <summary>Releases navigation callbacks and detaches command subscriptions.</summary>
    /// <param name="disposing">True for explicit disposal. Application commands and images remain caller-owned.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            pending = null;
            NavigationOpener = null;
            Navigating = null;
        }
        base.Dispose(disposing);
    }
}

/// <summary>Provides a validated destination for a cancelable hyperlink request.</summary>
public sealed class HyperlinkNavigatingEventArgs : CancelEventArgs
{
    internal HyperlinkNavigatingEventArgs(Uri destination) => Destination = destination;

    /// <summary>Gets the absolute HTTPS URI that will be passed unchanged to the opener unless canceled.</summary>
    public Uri Destination { get; }
}
