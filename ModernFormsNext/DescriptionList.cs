using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

/// <summary>Shows the labeled values of one record in a responsive, read-only grid.</summary>
/// <remarks>Use on the owning UI thread. The control owns its child collection. Set fields or
/// bind a source instead of manipulating children. Visual reflow preserves logical order.
/// Validation, formatting and factory failures leave the previous projection in place.
/// Do not rebind or move the list from child callbacks. A failure during child publication
/// clears the partial record and detaches its binding before propagating the error. Disposal
/// stops publication. A later <see cref="SetFields"/> or Bind can populate a surviving list.</remarks>
/// <example><code>
/// var details = new DescriptionList { Title = "Media" };
/// details.SetFields(new DescriptionField("duration", "Seconds", 72) { AllowCopy = true });
/// </code></example>
public sealed partial class DescriptionList : Panel
{
    private sealed record Projection(DescriptionField Field, INotifyPropertyChanged? Item);
    private sealed record Binding(IEnumerable<Projection> Fields, INotifyCollectionChanged? Collection);

    private sealed record Row(DescriptionField Field, string Text, Label Caption, Control Value, FieldButton? Copy, FieldButton? Action);

    // A Click listener may replace the source before Button dispatches its command.
    // Clear the outgoing command immediately, then install the new one after dispatch.
    private sealed class FieldButton(DescriptionList owner) : Button
    {
        private bool activating;
        private long? pressedBinding;
        private long bindingToken;
        private ICommand? pending;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            pressedBinding = bindingToken;
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            pressedBinding = null;
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Space or Keys.Enter) pressedBinding ??= bindingToken;
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            try { base.OnKeyUp(e); }
            finally { pressedBinding = null; }
        }

        internal void BindCommand(ICommand command, object? parameter)
        {
            bindingToken++;
            if (!activating && ReferenceEquals(Command, command) && ReferenceEquals(CommandParameter, parameter) && Enabled)
                return;
            Command = null;
            CommandParameter = parameter;
            Enabled = true;
            if (activating) pending = command;
            else Command = command;
        }

        protected override void OnClick(MouseEventArgs e)
        {
            if (pressedBinding != null && pressedBinding != bindingToken) return;
            if (owner.updating || owner.retired || owner.invalidSource || activating || Parent != owner) return;
            activating = true;
            try { base.OnClick(e); }
            finally
            {
                activating = false;
                var command = pending;
                pending = null;
                if (!IsDisposed && command != null) Command = command;
            }
        }
    }

    private Binding? binding;
    private Dictionary<INotifyPropertyChanged, string> observed = new(ReferenceEqualityComparer.Instance);
    private List<Row> rows = [];
    private bool updating, retired, invalidSource, interrupted;
    private CultureInfo? culture;
    private readonly Label heading = new() { Multiline = true, AccessibleControlType = AccessibleControlType.Header };

    /// <summary>Creates an empty list with automatic columns and measured label widths.</summary>
    public DescriptionList()
    {
        AccessibleControlType = AccessibleControlType.Group;
    }

    /// <summary>Gets or sets the formatting culture. Null uses the current culture at each refresh.</summary>
    /// <remarks>Setting a new culture reprojects the source before publishing the change.</remarks>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public CultureInfo? Culture
    {
        get => culture;
        set { if (!ReferenceEquals(culture, value)) Apply(binding, value); }
    }

    /// <summary>Replaces any binding with a snapshot of the supplied fields. Pass no fields to clear.</summary>
    /// <param name="fields">Ordered descriptors, including any hidden fields.</param>
    /// <exception cref="ArgumentNullException">The array is null.</exception>
    /// <exception cref="ArgumentException">A field or its identity, label, action caption or span is invalid.</exception>
    /// <exception cref="InvalidOperationException">A callback reenters projection or returns an invalid control.</exception>
    public void SetFields(params DescriptionField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        Apply(new(fields.Select(field => new Projection(field, null)).ToArray(), null), culture);
    }

    /// <summary>Binds ordered items using separate key, label and value selectors.</summary>
    /// <typeparam name="T">The source item type.</typeparam>
    /// <param name="items">Borrowed sequence, optionally observable.</param>
    /// <param name="key">Selects a unique stable key.</param>
    /// <param name="label">Selects the accessible label.</param>
    /// <param name="value">Selects the raw value, which may be null.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">A selector returns an invalid key or label.</exception>
    /// <exception cref="InvalidOperationException">A callback reenters projection.</exception>
    public void Bind<T>(IEnumerable<T> items, Func<T, string> key, Func<T, string> label, Func<T, object?> value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        Bind(items, item => new DescriptionField(key(item), label(item), value(item)));
    }

    /// <summary>Binds a repeatable sequence with per-field formatting, presentation and commands.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">Borrowed source. Collection and item notifications must occur on the UI thread.</param>
    /// <param name="selector">Projects each item to a descriptor. Keep this callback free of side effects.</param>
    /// <remarks>Collection and property notifications refresh the projection synchronously.
    /// Retain each notifying item’s unique key until removal. A rejected notification disables
    /// commands until the next successful refresh.</remarks>
    /// <exception cref="ArgumentNullException">The source or selector is null.</exception>
    /// <exception cref="ArgumentException">The projected descriptors fail <see cref="SetFields"/> validation.</exception>
    /// <exception cref="InvalidOperationException">Projection reenters or a factory violates ownership.</exception>
    public void Bind<T>(IEnumerable<T> items, Func<T, DescriptionField> selector)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(selector);
        Apply(new(items.Select(item => new Projection(selector(item), item as INotifyPropertyChanged)),
            items as INotifyCollectionChanged), culture);
    }

    /// <summary>Reevaluates selectors and formatting, for example after a nonobservable edit.</summary>
    /// <exception cref="ArgumentException">The current source contains invalid descriptors or unstable keys.</exception>
    /// <exception cref="InvalidOperationException">A callback reenters projection or returns an invalid control.</exception>
    public void RefreshFields() => Apply(binding, culture);

    /// <summary>Returns the current label and value controls in logical reading order.</summary>
    /// <returns>A snapshot of visible pairs. Controls are borrowed until replaced or disposed.</returns>
    public IReadOnlyList<(string Key, Label Label, Control Value)> GetFields()
        => rows.Select(row => (row.Field.Key, row.Caption, row.Value)).ToArray();

    /// <summary>Offers the current formatted value to the platform clipboard on the UI thread.</summary>
    /// <param name="key">Ordinal field key.</param>
    /// <returns>True when the write completed. False for missing, empty, hidden, disabled or restricted
    /// fields, invalid source state or a platform clipboard failure.</returns>
    /// <remarks>The value is captured before dispatch. A later rebind cannot cancel an accepted OS write.
    /// Completion never reads the current record or updates its controls.</remarks>
    /// <exception cref="ObjectDisposedException">The list has been disposed.</exception>
    /// <exception cref="InvalidOperationException">A callback attempts to copy during projection.</exception>
    public Task<bool> TryCopyAsync(string key)
    {
        Verify();
        var row = rows.Find(r => r.Field.Key == key);
        if (invalidSource || row?.Copy is not { Enabled: true, Visible: true, IsDisposed: false } copy || copy.Parent != this)
            return Task.FromResult(false);
        return WriteSnapshotAsync(row.Text);
    }

    private static async Task<bool> WriteSnapshotAsync(string snapshot)
    {
        try
        {
            await Clipboard.SetTextAsync(snapshot).ConfigureAwait(false);
            return true;
        }
        catch (Exception)
        {
            // Platform clipboard services can be unavailable or reject a write after activation.
            // No exception or stale UI continuation should escape a fire-and-forget button click.
            return false;
        }
    }

    private void Verify()
    {
        ObjectDisposedException.ThrowIf(retired || IsDisposed, this);
        GetFocusScope().VerifyAccess();
        if (updating || arranging)
        {
            interrupted = true;
            throw new InvalidOperationException("Cannot change description fields during projection.");
        }
    }

    private void CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Changed();
    private void PropertyChanged(object? sender, PropertyChangedEventArgs e) => Changed();

    private void Changed()
    {
        if (retired) return;
        try { RefreshFields(); }
        catch
        {
            invalidSource = true;
            foreach (var row in rows)
            {
                if (row.Copy != null) row.Copy.Enabled = false;
                if (row.Action != null) row.Action.Enabled = false;
            }
            throw;
        }
    }

    private void Subscribe(Binding? next, Dictionary<INotifyPropertyChanged, string> items)
    {
        if (!ReferenceEquals(binding?.Collection, next?.Collection))
        {
            if (binding?.Collection is { } old) old.CollectionChanged -= CollectionChanged;
            if (next?.Collection is { } source) source.CollectionChanged += CollectionChanged;
        }
        foreach (var item in observed.Keys)
            if (!items.ContainsKey(item)) item.PropertyChanged -= PropertyChanged;
        foreach (var item in items.Keys)
            if (!observed.ContainsKey(item)) item.PropertyChanged += PropertyChanged;
        observed = items;
        binding = next;
    }

    private void Apply(Binding? next, CultureInfo? format)
    {
        Verify();
        updating = true;
        interrupted = false;
        var owned = new HashSet<Control>(ReferenceEqualityComparer.Instance);
        try
        {
            var fields = next?.Fields.ToArray() ?? [];
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var items = new Dictionary<INotifyPropertyChanged, string>(ReferenceEqualityComparer.Instance);
            foreach (var projection in fields)
            {
                var field = projection.Field;
                if (field is null || string.IsNullOrWhiteSpace(field.Key) || !keys.Add(field.Key) ||
                    string.IsNullOrWhiteSpace(field.Label) || field.Span < 1 ||
                    (field.Action != null && string.IsNullOrWhiteSpace(field.ActionText)))
                    throw new ArgumentException("Expected unique keys, labels, positive spans and named actions.");

                // Capture subscriptions from the exact enumeration that produced the visuals.
                // A notifying object cannot silently exchange identities with a sibling.
                if (projection.Item is { } item &&
                    (!items.TryAdd(item, field.Key) || (ReferenceEquals(next, binding) &&
                        observed.TryGetValue(item, out string? key) && key != field.Key)))
                    throw new ArgumentException("A bound item must retain one stable key.");
            }
            var previous = rows.ToDictionary(r => r.Field.Key, StringComparer.Ordinal);
            var prepared = new List<Row>();
            var provider = format ?? CultureInfo.CurrentCulture;
            foreach (var projection in fields)
            {
                var field = projection.Field;
                if (field.Hidden) continue;
                previous.TryGetValue(field.Key, out var old);
                string? text = field.Value is null ? null : field.Formatter is { } formatter
                    ? formatter(field.Value, provider) : Convert.ToString(field.Value, provider);
                var caption = old?.Caption ?? Own(new Label { Multiline = true });
                var value = old != null && old.Field.ContentFactory == field.ContentFactory ? old.Value :
                    field.ContentFactory == null ? Own(new Label { Multiline = true }) : Own(field.ContentFactory());
                var copy = field.AllowCopy && !string.IsNullOrEmpty(text)
                    ? old?.Copy ?? Own(new FieldButton(this) { Text = "Copy" }) : null;
                var action = field.Action != null ? old?.Action ?? Own(new FieldButton(this)) : null;
                prepared.Add(new(field, string.IsNullOrEmpty(text) ? "—" : text, caption, value, copy, action));
            }
            ObjectDisposedException.ThrowIf(retired, this);
            if (interrupted) throw new InvalidOperationException("Projection was interrupted by a nested update.");
            var lifetime = new AccessibilityControlLifetime(this);
            try
            {
                Subscribe(next, items);
                culture = format;
                Publish(prepared, lifetime);
                if (!retired)
                {
                    CheckPublication(lifetime);
                    invalidSource = false;
                }
            }
            catch (Exception failure)
            {
                // No rollback through arbitrary setters. Once publication has called user
                // code, retire the partial record and every command before reporting failure.
                invalidSource = true;
                if (!retired) RetirePartialRecord(failure);
                throw;
            }
        }
        finally
        {
            try
            {
                foreach (var control in owned)
                    if (control.Parent == null && !control.IsDisposed) control.Dispose();
            }
            finally { updating = false; }
        }

        T Own<T>(T child) where T : Control
        {
            if (child == null || child.IsDisposed || child.Parent != null || child == heading || !owned.Add(child))
                throw new InvalidOperationException("A description factory must return a fresh, unparented control.");
            for (Control? ancestor = this; ancestor != null; ancestor = ancestor.Parent)
                if (child == ancestor)
                {
                    owned.Remove(child);
                    throw new InvalidOperationException("A description factory cannot return an ancestor.");
                }
            return child;
        }
    }

    private void CheckPublication(AccessibilityControlLifetime lifetime)
    {
        if (interrupted || !lifetime.IsCurrent)
            throw new InvalidOperationException("Description publication was interrupted by a callback.");
    }

    private void RetirePartialRecord(Exception original)
    {
        List<Exception> errors = [original];
        rows = [];
        SuspendLayout();
        try
        {
            try { Subscribe(null, new(ReferenceEqualityComparer.Instance)); }
            catch (Exception error) { errors.Add(error); }
            foreach (var child in Controls.ToArray())
            {
                if (child == heading || retired) continue;
                try { Controls.Remove(child); }
                catch (Exception error) { errors.Add(error); }
                try { if (child.Parent == null && !child.IsDisposed) child.Dispose(); }
                catch (Exception error) { errors.Add(error); }
            }
        }
        finally
        {
            try { ResumeLayout(!retired); }
            catch (Exception error) { errors.Add(error); }
        }
        if (errors.Count > 1) throw new AggregateException(errors);
    }

    private void Publish(List<Row> prepared, AccessibilityControlLifetime lifetime)
    {
        SuspendLayout();
        bool completed = false;
        try
        {
            var children = new List<Control>();
            if (Title.Length > 0) children.Add(heading);
            foreach (var row in prepared)
            {
                children.Add(row.Caption);
                children.Add(row.Value);
                if (row.Copy != null) children.Add(row.Copy);
                if (row.Action != null) children.Add(row.Action);
            }
            var retained = new HashSet<Control>(children, ReferenceEqualityComparer.Instance);
            rows = prepared;
            foreach (var child in Controls.ToArray())
            {
                if (retained.Contains(child)) continue;
                try { Controls.Remove(child); }
                finally { if (child != heading && child.Parent == null) child.Dispose(); }
                if (retired) return;
                CheckPublication(lifetime);
            }
            for (int i = 0; i < children.Count; i++)
            {
                var child = children[i];
                if (child.Parent == null) Controls.Add(child);
                if (retired) return;
                CheckPublication(lifetime);
                if (child.Parent != this || child.IsDisposed)
                    throw new InvalidOperationException("A generated field was removed during publication.");
                Controls.SetChildIndex(child, i);
                child.TabIndex = i;
                if (retired) return;
            }
            foreach (var row in rows)
            {
                var field = row.Field;
                row.Caption.Text = field.Label + (ShowColon ? ":" : "");
                row.Caption.AccessibleName = field.Label;
                row.Caption.Image = field.Icon;
                row.Value.Text = row.Text;
                if (retired) return;
                CheckPublication(lifetime);
                row.Value.AccessibleName = $"{field.Label}: {row.Text}";
                if (retired) return;
                CheckPublication(lifetime);
                if (row.Copy is { } copy)
                {
                    copy.AccessibleName = $"Copy {field.Label}";
                    var key = field.Key;
                    DelegateCommand? command = null;
                    command = new DelegateCommand(() =>
                    {
                        if (!updating && !invalidSource && !retired && copy.Parent == this && !copy.IsDisposed && copy.Command == command)
                            _ = TryCopyAsync(key);
                    });
                    copy.BindCommand(command, null);
                }
                if (row.Action is { } action)
                {
                    action.Text = field.ActionText;
                    action.AccessibleName = $"{field.ActionText} {field.Label}";
                    action.BindCommand(field.Action!, field.Value);
                }
                if (retired) return;
            }
            PerformLayout();
            completed = true;
        }
        finally { ResumeLayout(completed && !retired); }
        if (!retired) Invalidate();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !retired)
        {
            retired = true;
            Subscribe(null, new(ReferenceEqualityComparer.Instance));
            rows = [];
            if (heading.Parent == null) heading.Dispose();
        }
        base.Dispose(disposing);
    }
}
