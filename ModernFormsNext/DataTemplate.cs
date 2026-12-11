namespace ModernFormsNext;

/// <summary>Defines how a code-first collection view creates and reuses a single shape of item control.</summary>
/// <remarks>
/// A template is borrowed by the view, which owns the controls the template creates. One template may
/// be shared by multiple views. Its delegates run synchronously on the owning UI thread of each view.
/// </remarks>
public sealed class DataTemplate
{
    private readonly Func<Control> create;
    private readonly Action<Control, object?> prepare;
    private readonly Action<Control, object?>? clear;

    private DataTemplate(Func<Control> create, Action<Control, object?> prepare, Action<Control, object?>? clear)
        => (this.create, this.prepare, this.clear) = (create, prepare, clear);

    /// <summary>Creates a template that binds a typed item to each newly created or recycled control.</summary>
    /// <typeparam name="TItem">The source item type. Reference and nullable value types can receive null.</typeparam>
    /// <typeparam name="TControl">The type of control owned and recycled by the view.</typeparam>
    /// <param name="create">Creates a distinct, undisposed, unparented control without accessing an item.</param>
    /// <param name="prepare">Configures a detached control for the current captured item.</param>
    /// <param name="clear">Releases per-item state using the originally prepared item, after the view retires its data bindings.</param>
    /// <returns>A reusable runtime template for <see cref="CollectionView.DataTemplate"/>.</returns>
    /// <remarks>
    /// A source value incompatible with <typeparamref name="TItem"/> fails preparation. If the
    /// preparation delegate starts, the view also calls the cleanup delegate when retiring a partially
    /// prepared control. The view handles recycling and permanent disposal. Do not retain, dispose,
    /// or reparent the control in these callbacks. Data binding uses the existing explicit-source API.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> or <paramref name="prepare"/> is null.</exception>
    /// <example>
    /// <code>
    /// view.DataTemplate = DataTemplate.Create&lt;string, Label&gt;(
    ///     () => new Label(),
    ///     (label, text) => label.Text = text ?? string.Empty,
    ///     (label, _) => label.Text = string.Empty);
    /// </code>
    /// </example>
    public static DataTemplate Create<TItem, TControl>(
        Func<TControl> create, Action<TControl, TItem?> prepare, Action<TControl, TItem?>? clear = null)
        where TControl : Control
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(prepare);

        return new DataTemplate(create, (control, value) =>
        {
            if (!TryGetItem<TItem>(value, out var item))
                throw new InvalidOperationException($"The data template requires an item compatible with {typeof(TItem).FullName}.");

            prepare((TControl)control, item);
        }, clear is null ? null : (control, value) =>
        {
            // The canonical container retires every attempted binding. A type mismatch failed
            // before user preparation ran, so there is no template state to clear in that case.
            if (TryGetItem<TItem>(value, out var item))
                clear((TControl)control, item);
        });
    }

    internal Control CreateContainer() => create();
    internal void PrepareContainer(Control container, object? item) => prepare(container, item);
    internal void ClearContainer(Control container, object? item) => clear?.Invoke(container, item);

    private static bool TryGetItem<TItem>(object? value, out TItem? item)
    {
        if (value is TItem typed)
        {
            item = typed;
            return true;
        }

        item = default;
        return value is null && default(TItem) is null;
    }
}
