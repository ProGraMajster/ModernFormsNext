using System.Diagnostics.CodeAnalysis;
using ModernFormsNext.Layout;

namespace ModernFormsNext;

/// <summary>Defines a typed metadata value that a feature can associate with any control.</summary>
/// <typeparam name="T">The type of the associated value.</typeparam>
/// <remarks>
/// Keep one key instance per property, typically in a static readonly field. The key's identity
/// determines which value is read. Access a control's metadata on its owning UI thread.
/// Attached values are local to the control and have no implicit effect on layout, style or focus.
/// A feature can use the change callback to notify the subsystem that consumes the value.
/// </remarks>
/// <example>
/// <code>
/// private static readonly AttachedProperty&lt;int&gt; Row = new("Row", defaultValue: 0);
///
/// public static int GetRow(Control control) => Row.GetValue(control);
/// public static void SetRow(Control control, int row) => Row.SetValue(control, row);
/// </code>
/// </example>
public sealed class AttachedProperty<T>
{
    private readonly int key;
    private readonly Action<Control, T, T>? valueChanged;

    /// <summary>Creates a new, distinct metadata key.</summary>
    /// <param name="name">A descriptive name for diagnostics and documentation.</param>
    /// <param name="defaultValue">The shared value returned when a control has no local value.</param>
    /// <param name="valueChanged">Receives the control, previous effective value and new effective value after a change is committed.</param>
    /// <remarks>
    /// Use an immutable default when sharing it across controls. The callback runs synchronously on the
    /// thread making the change and can read the committed value. An exception from the callback leaves
    /// the change committed. The framework does not dispose supplied values.
    /// </remarks>
    /// <exception cref="ArgumentException">The name is null, empty or whitespace.</exception>
    /// <exception cref="InvalidOperationException">The process has no unused property keys.</exception>
    public AttachedProperty(string name, T defaultValue, Action<Control, T, T>? valueChanged = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        key = PropertyStore.CreateKey();
        Name = name;
        DefaultValue = defaultValue;
        this.valueChanged = valueChanged;
    }

    /// <summary>Gets the descriptive name of this key.</summary>
    public string Name { get; }

    /// <summary>Gets the value used by controls that have no local value for this key.</summary>
    public T DefaultValue { get; }

    /// <summary>Gets a control's local value or this key's default value.</summary>
    /// <param name="control">The control whose metadata to read.</param>
    /// <returns>The effective attached value for the control.</returns>
    public T GetValue(Control control) => TryGetLocalValue(control, out T? value) ? value : DefaultValue;

    /// <summary>Checks for a value explicitly assigned to this control.</summary>
    /// <param name="control">The control whose metadata to read.</param>
    /// <param name="value">The stored value when present. It can equal the default or be explicitly null.</param>
    /// <returns><see langword="true"/> when the control has a local value.</returns>
    public bool TryGetLocalValue(Control control, [MaybeNullWhen(false)] out T value)
    {
        ArgumentNullException.ThrowIfNull(control);
        object? stored = control.Properties.GetObject(key, out bool found);
        value = found ? (T)stored! : default;
        return found;
    }

    /// <summary>Assigns a local value to the control.</summary>
    /// <param name="control">The control whose metadata to change.</param>
    /// <param name="value">The value to store.</param>
    /// <remarks>
    /// The callback runs when the effective value differs according to <see cref="EqualityComparer{T}.Default"/>.
    /// Equality is evaluated before committing a change when a callback is registered.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The equality comparison changes the local value of this property.</exception>
    public void SetValue(Control control, T value)
    {
        ArgumentNullException.ThrowIfNull(control);

        // A single representation preserves arbitrary value types and explicit nulls under this key.
        var store = control.Properties;
        if (valueChanged is null)
        {
            store.SetObject(key, value);
            return;
        }

        object? stored = store.GetObject(key, out bool found);
        T previous = found ? (T)stored! : DefaultValue;
        bool notify = HasChanged(store, stored, found, previous, value);
        store.SetObject(key, value);
        if (notify)
            valueChanged(control, previous, value);
    }

    /// <summary>Removes the local value and restores this key's default for the control.</summary>
    /// <param name="control">The control whose metadata to clear.</param>
    /// <remarks>The callback runs when the effective value changes.</remarks>
    /// <exception cref="InvalidOperationException">The equality comparison changes the local value of this property.</exception>
    public void ClearValue(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        var store = control.Properties;
        object? stored = store.GetObject(key, out bool found);
        if (!found)
            return;

        T previous = (T)stored!;
        bool notify = valueChanged is not null && HasChanged(store, stored, found, previous, DefaultValue);
        store.RemoveObject(key);
        if (notify)
            valueChanged!(control, previous, DefaultValue);
    }

    private bool HasChanged(PropertyStore store, object? stored, bool found, T previous, T next)
    {
        bool changed = !EqualityComparer<T>.Default.Equals(previous, next);

        // Equality may execute application code. Preserve a replacement it committed and
        // prevent the outer mutation from publishing a transition based on the old slot.
        object? current = store.GetObject(key, out bool currentFound);
        if (currentFound != found || !ReferenceEquals(current, stored))
            throw new InvalidOperationException($"Equality comparison changed the local value of attached property '{Name}'.");

        return changed;
    }
}
