# Attached properties

Use an `AttachedProperty<T>` when another subsystem owns typed metadata for a control. Keep the key in one static readonly field. Each instance has its own identity and a descriptive name. Metadata shares the control's existing property store and allocates no storage on controls that leave the key unset.

```csharp
public static class ValidationMetadata
{
    private static readonly AttachedProperty<string?> Message = new("ValidationMessage", defaultValue: null);

    public static string? GetMessage(Control control) => Message.GetValue(control);
    public static void SetMessage(Control control, string? message) => Message.SetValue(control, message);
    public static void ClearMessage(Control control) => Message.ClearValue(control);
}
```

`GetValue` supplies the key's default when the control has no local value. `TryGetLocalValue` distinguishes an unset value from an explicit assignment, including `null` or the default. `ClearValue` removes the local value. Metadata stays with the control when it is reparented.

The optional change callback receives previous and newly effective values after local storage changes. Equal values suppress the callback under `EqualityComparer<T>.Default`. Callbacks run synchronously on the owning UI thread. The stored change remains committed if a callback throws. A feature can invalidate layout or repaint in its callback when the metadata affects its behavior.

When a callback is registered, comparison runs before the pending change is committed. If the equality method replaces or removes the same local value, the pending operation raises `InvalidOperationException` and preserves the value committed by the reentrant operation.

Use immutable defaults when sharing a value across controls. The framework leaves ownership and disposal of supplied values with the application. Accessing a control's attached metadata follows the same thread affinity as other control properties.

This foundation covers local typed values. Inheritance, property-grid and Designer integration need separate feature contracts. See [#174](https://github.com/ProGraMajster/ModernFormsNext/issues/174) and the [property value precedence contract](../development/2.0.0/ARCHITECTURE-DECISIONS.md#s03-a-property-value-precedence).
