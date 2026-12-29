using System.Buffers;

namespace ModernFormsNext.Navigation;

/// <summary>Queries the authored <see cref="Control"/> tree on its owning UI thread.</summary>
/// <remarks>
/// Import <c>ModernFormsNext.Navigation</c>. Queries borrow controls without creating handles,
/// performing layout or changing focus. Implicit chrome, host roots and disposing or disposed
/// controls are boundaries. A detached control remains the root of its own subtree.
/// Sequences are lazy and reusable. Each enumeration reads the current tree. Finish enumeration
/// before editing it, including in predicates. Changing an active child list invalidates its
/// enumerator (an <see cref="InvalidOperationException"/> when advanced). Unvisited lists and
/// the next <see cref="Control.Parent"/> link are read live. There is no tree-wide snapshot.
/// </remarks>
/// <example>
/// <code>
/// var panel = new Panel();
/// var save = panel.Controls.Add(new Button { Text = "Save" });
/// var match = panel.FirstDescendant&lt;Button&gt;(button => button.Text == "Save");
/// var owner = save.ClosestAncestor&lt;Panel&gt;();
/// </code>
/// </example>
public static class ControlTreeExtensions
{
    /// <summary>Enumerates direct authored children in increasing collection index order.</summary>
    /// <param name="control">The parent to inspect.</param>
    /// <returns>A live sequence excluding the parent and implicit children.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The query runs off the owning UI thread or resumes an invalidated list.</exception>
    public static IEnumerable<Control> Children(this Control control) => control.Children<Control>();

    /// <summary>Enumerates matching direct children in increasing collection index order.</summary>
    /// <typeparam name="T">The control type to include, including derived controls.</typeparam>
    /// <param name="control">The parent to inspect.</param>
    /// <returns>A lazy sequence excluding the parent and implicit children.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The query runs off the owning UI thread or resumes an invalidated list.</exception>
    public static IEnumerable<T> Children<T>(this Control control) where T : Control
    {
        ArgumentNullException.ThrowIfNull(control);
        return Enumerate<T>(control, recursive: false, includeSelf: false);
    }

    /// <summary>Enumerates authored controls in depth-first pre-order.</summary>
    /// <param name="control">The subtree root.</param>
    /// <param name="includeSelf">Visit the root first. Defaults to false.</param>
    /// <returns>A lazy sequence in increasing sibling index order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The query runs off the owning UI thread or resumes an invalidated list.</exception>
    public static IEnumerable<Control> Descendants(this Control control, bool includeSelf = false)
        => control.Descendants<Control>(includeSelf);

    /// <summary>Enumerates matching authored controls in depth-first pre-order.</summary>
    /// <typeparam name="T">The control type to include, including derived controls.</typeparam>
    /// <param name="control">The subtree root. Nonmatching containers are still traversed.</param>
    /// <param name="includeSelf">Visit the root first if it matches. Defaults to false.</param>
    /// <returns>A lazy sequence in increasing sibling index order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The query runs off the owning UI thread or resumes an invalidated list.</exception>
    public static IEnumerable<T> Descendants<T>(this Control control, bool includeSelf = false) where T : Control
    {
        ArgumentNullException.ThrowIfNull(control);
        return Enumerate<T>(control, recursive: true, includeSelf);
    }

    /// <summary>Finds the first authored control in depth-first pre-order.</summary>
    /// <param name="control">The subtree root.</param>
    /// <param name="predicate">An optional filter. Null accepts any control.</param>
    /// <param name="includeSelf">Test the root first. Defaults to false.</param>
    /// <returns>The first accepted control, or null if none matches.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The query runs off the owning UI thread or resumes an invalidated list.</exception>
    public static Control? FirstDescendant(this Control control, Func<Control, bool>? predicate = null, bool includeSelf = false)
        => control.FirstDescendant<Control>(predicate, includeSelf);

    /// <summary>Finds the first matching authored control in depth-first pre-order.</summary>
    /// <typeparam name="T">The required type, including derived controls.</typeparam>
    /// <param name="control">The subtree root.</param>
    /// <param name="predicate">An optional filter called only for type matches. Null accepts every match.</param>
    /// <param name="includeSelf">Test the root first. Defaults to false.</param>
    /// <returns>The first accepted match, or null if none matches.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The query runs off the owning UI thread or resumes an invalidated list.</exception>
    public static T? FirstDescendant<T>(this Control control, Func<T, bool>? predicate = null, bool includeSelf = false) where T : Control
    {
        ArgumentNullException.ThrowIfNull(control);
        using var cursor = new Cursor(control, recursive: true, includeSelf);
        while (cursor.Next() is { } child)
            if (child is T match && (predicate is null || predicate(match)))
                return match;
        return null;
    }

    /// <summary>Enumerates authored parents, nearest first.</summary>
    /// <param name="control">The starting control, always excluded.</param>
    /// <returns>A live sequence ending before the first framework boundary.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The query runs off the owning UI thread.</exception>
    public static IEnumerable<Control> Ancestors(this Control control) => control.Ancestors<Control>();

    /// <summary>Enumerates matching authored parents, nearest first.</summary>
    /// <typeparam name="T">The required type, including derived controls.</typeparam>
    /// <param name="control">The starting control, always excluded.</param>
    /// <returns>A live sequence ending before the first framework boundary.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The query runs off the owning UI thread.</exception>
    public static IEnumerable<T> Ancestors<T>(this Control control) where T : Control
    {
        ArgumentNullException.ThrowIfNull(control);
        return Walk(control);

        static IEnumerable<T> Walk(Control current)
        {
            while (ParentOf(current) is { } parent)
            {
                if (parent is T match)
                    yield return match;
                current = parent;
            }
        }
    }

    /// <summary>Finds the nearest accepted authored parent.</summary>
    /// <param name="control">The starting control, always excluded.</param>
    /// <param name="predicate">An optional filter. Null accepts any parent.</param>
    /// <returns>The nearest accepted ancestor, or null if none matches.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The query runs off the owning UI thread.</exception>
    public static Control? ClosestAncestor(this Control control, Func<Control, bool>? predicate = null)
        => control.ClosestAncestor<Control>(predicate);

    /// <summary>Finds the nearest matching authored parent.</summary>
    /// <typeparam name="T">The required type, including derived controls.</typeparam>
    /// <param name="control">The starting control, always excluded.</param>
    /// <param name="predicate">An optional filter called only for type matches. Null accepts every match.</param>
    /// <returns>The nearest accepted match, or null if none matches.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The query runs off the owning UI thread.</exception>
    public static T? ClosestAncestor<T>(this Control control, Func<T, bool>? predicate = null) where T : Control
    {
        ArgumentNullException.ThrowIfNull(control);
        while (ParentOf(control) is { } parent)
        {
            if (parent is T match && (predicate is null || predicate(match)))
                return match;
            control = parent;
        }
        return null;
    }

    // The window adapter and the synthetic Skia surface root terminate command routing.
    // The latter parents an ordinary authored control without setting its implicit flag.
    private static bool Available(Control control)
    {
        control.VerifyTreeAccess();
        return !control.IsDisposed && !control.Disposing && !control.ImplicitControl && !control.IsCommandRoutingRoot;
    }

    private static Control? ParentOf(Control control)
        => Available(control) && control.Parent is { } parent && Available(parent) ? parent : null;

    private static IEnumerable<T> Enumerate<T>(Control root, bool recursive, bool includeSelf) where T : Control
    {
        using var cursor = new Cursor(root, recursive, includeSelf);
        while (cursor.Next() is { } child)
        {
            if (child is T match)
                yield return match;
        }
    }

    // Only branching paths need storage. Single-child chains and flat lists use the
    // inline frame, and first-match queries do not allocate an iterator object.
    private struct Cursor : IDisposable
    {
        private readonly Control root;
        private readonly bool recursive;
        private Control? pending;
        private bool visitSelf;
        private Frame frame;
        private Frame[]? suspended;
        private int depth;

        public Cursor(Control root, bool recursive, bool includeSelf)
        {
            this.root = root;
            this.recursive = recursive;
            pending = root;
            visitSelf = includeSelf;
        }

        public Control? Next()
        {
            if (!Available(root)) return null;
            if (visitSelf)
            {
                visitSelf = false;
                return root;
            }

            if (pending is { } owner && Available(owner) && owner.HasChildren)
            {
                if (frame.Owner is not null)
                {
                    // Probe a copy to validate the list and keep a continuation only when
                    // another sibling exists. The saved enumerator validates again on return.
                    var probe = frame.Children;
                    if (probe.MoveNext()) SuspendLevel();
                }
                frame = new Frame(owner);
            }
            pending = null;

            while (frame.Owner is { } parent)
            {
                if (Available(parent) && frame.Children.MoveNext())
                {
                    var child = frame.Children.Current;
                    if (!Available(child) || !ReferenceEquals(child.Parent, parent)) continue;
                    if (recursive) pending = child;
                    return child;
                }
                if (depth == 0) break;
                frame = suspended![--depth];
                suspended[depth] = default;
            }
            return null;
        }

        private void SuspendLevel()
        {
            if (suspended is null)
                suspended = ArrayPool<Frame>.Shared.Rent(4);
            else if (depth == suspended.Length)
            {
                var larger = ArrayPool<Frame>.Shared.Rent(depth * 2);
                suspended.CopyTo(larger, 0);
                ArrayPool<Frame>.Shared.Return(suspended, clearArray: true);
                suspended = larger;
            }
            suspended[depth++] = frame;
        }

        public void Dispose()
        {
            // Early matches, predicate exceptions and abandoned foreach loops all get here.
            // The pool must never keep the controls and their owners alive.
            if (suspended is null) return;
            ArrayPool<Frame>.Shared.Return(suspended, clearArray: true);
            suspended = null;
        }
    }

    private struct Frame(Control owner)
    {
        public readonly Control Owner = owner;
        public List<Control>.Enumerator Children = owner.Controls.GetAuthoredEnumerator();
    }
}
