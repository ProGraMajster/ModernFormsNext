# Data Binding

ModernFormsNext 1.3.0 includes the first framework-level port of WinForms-style data
binding. The API is code-first and lives in the `ModernFormsNext.DataBinding` namespace.

The current implementation is intended to make ordinary one-way and two-way property
binding possible without depending on Windows Forms controls, designers, or binary
formatter infrastructure.

For local filtering, sorting and live item changes, see [Live collection views](live-collection-view.md).

## Core Types

- `Binding` connects one bindable component property to one data source member.
- `ControlBindingsCollection` is exposed through `DataBindings` on bindable components.
- `BindingSource` wraps list-like data sources and provides current-item navigation,
  change notifications, sorting, filtering, and list mutation APIs where the source
  supports them.
- [`BindingNavigator`](binding-navigator.md) provides native navigation, position/count
  and configurable editing actions using ordinary framework controls and commands.
- `BindingContext`, `CurrencyManager`, and `PropertyManager` coordinate current item
  state for controls that share the same data source.

These types intentionally follow familiar WinForms names where practical, while keeping
the implementation inside the ModernFormsNext framework layer.

## Basic Example

```csharp
using System.ComponentModel;
using ModernFormsNext;
using ModernFormsNext.DataBinding;

public sealed class Person : INotifyPropertyChanged
{
    private string name = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name
    {
        get => name;
        set
        {
            if (name == value)
            {
                return;
            }

            name = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }
}

public sealed class MainForm : Form
{
    private readonly TextBox nameTextBox = new()
    {
        Width = 240
    };

    private readonly BindingSource people = new();

    public MainForm()
    {
        people.DataSource = new BindingList<Person>
        {
            new() { Name = "Ada" }
        };

        nameTextBox.DataBindings.Add(
            nameof(TextBox.Text),
            people,
            nameof(Person.Name),
            true,
            DataSourceUpdateMode.OnPropertyChanged);

        Controls.Add(nameTextBox);
    }
}
```

Use `DataSourceUpdateMode.OnPropertyChanged` when the data source should be updated as
the component property changes. The default `DataSourceUpdateMode.OnValidation` writes
through the [native validation lifecycle](validation.md): all public `Validating`
observers accept first, then bindings write, then `Validated` runs before focus commits.
The same pipeline serves `Control.Validate()` and `ValidateChildren()`. Use
`DataSourceUpdateMode.Never` for read-only bindings and call `Binding.WriteValue`
explicitly when an update is needed.

## Asynchronous source values

Use `AsyncBindingSource<T>` to present an explicitly requested asynchronous value through
the ordinary `Binding` API. Keep the adapter for as long as its controls are bound and
dispose it on the UI dispatcher as part of the owning form or view's cleanup.

```csharp
using ModernFormsNext;
using ModernFormsNext.DataBinding;

// status is a Label owned by this form. Keep this source as a field in a real view.
var source = new AsyncBindingSource<string>();
status.BindingContext ??= new BindingContext();
status.DataBindings.Add(nameof(Label.Text), source, nameof(source.Value),
    true, DataSourceUpdateMode.Never, string.Empty);

// Call from a UI event handler. A shared HttpClient is supplied by the application.
await source.LoadAsync(token => new ValueTask<string>(client.GetStringAsync(statusUri, token)));
```

`State` can be `Empty`, `Loading`, `Loaded` or `Error`. Bind it through a
`Binding.Format` handler to display progress, or observe `PropertyChanged` and
read `State`, `Value` and `Error` together. Starting a request clears the old
value and error. Returning null clears the value and publishes `Empty`. For a
non-nullable value type, use `State` to distinguish an empty source from a loaded
default value.

A new request supersedes the active one, and `Cancel()` immediately returns an
active source to `Empty`. The provider receives a cancellation token and should
finish cooperatively. A provider that finishes after cancellation cannot publish
its earlier value or error. Publication uses the owning UI dispatcher.
Provide a callback that starts on the UI thread and returns promptly. Wrap an
existing `Task<T>` in `ValueTask<T>` as shown above. Applications control request
throttling, and virtualized views cancel requests when recycling their source owners.

## Formatting and Conversion

Binding conversion is handled by ModernFormsNext, not by the obsolete binary formatter
path used by old Windows Forms internals.

Normal conversions prefer:

- `TypeConverter` implementations on the source or target type.
- `IConvertible` and culture-aware conversion.
- `IFormattable`, format strings, and `IFormatProvider`.
- `Binding.Format` and `Binding.Parse` event handlers for application-specific rules.

`System.Text.Json` is used only as a final fallback for object-to-string and
string-to-object cases where the normal .NET conversion pipeline does not provide a
converter. This keeps the binding path compatible with modern .NET trimming and avoids
binary serialization.

## Null Values

Use `Binding.NullValue` to choose what a null data-source value should display in the
bound component. Use `Binding.DataSourceNullValue` to choose the value written back to
the data source when the formatted component value represents null.

Bindings require an existing `BindingContext` and a created control. A context can be
assigned to a containing control before building its child tree; the normal creation
path activates preconfigured bindings when controls are shown. Already-created controls
also re-associate inherited contexts when reparented. This uses the same binding managers
and does not create a second currency model or an automatic context for an unbound tree.

When an empty source has no current value, `TextBox.Text` normalizes the resulting
null to empty text before updating its document, selection and accessibility state.
The editor remains renderable and resumes displaying values when the source is populated.

For nullable value types the default data-source null value is `null`. For non-nullable
types the default follows the WinForms-style `DBNull.Value` behavior.

## Current Limitations

- `BindingNavigator` uses ModernFormsNext controls and the canonical command system.
  Its source/command references are runtime-only; assign them after generated Designer
  initialization. Save commits the local source edit and does not implement persistence.
- The ModernFormsNext designer is separate from the data-binding runtime. WinForms-only designer
  serialization hooks remain out of scope for this binding layer.
- Data binding is framework code and should be used from the UI thread, like the rest of
  the ModernFormsNext control model.
- Windows is currently the best-supported runtime target for the framework as a whole.
  Keep platform-specific behavior behind backend APIs when adding new binding scenarios.
