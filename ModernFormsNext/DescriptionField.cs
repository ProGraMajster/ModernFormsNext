using System.Globalization;
using System.Windows.Input;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Describes one immutable field of a read-only <see cref="DescriptionList"/>.</summary>
/// <param name="Key">Nonblank ordinal identity, unique even among hidden fields.</param>
/// <param name="Label">Nonblank human-readable name, without the optional colon.</param>
/// <param name="Value">Raw command parameter and formatting input. Null represents a missing value.</param>
/// <remarks>Construct a new descriptor to change a field. Validation occurs on projection into a list.</remarks>
public sealed record DescriptionField(string Key, string Label, object? Value)
{
    /// <summary>Gets the requested positive column count, clamped to the available columns. Defaults to one.</summary>
    public int Span { get; init; } = 1;

    /// <summary>Gets whether to start a separate row spanning every column. Overrides a valid span.</summary>
    public bool FullWidth { get; init; }

    /// <summary>Gets whether to omit the field from formatting, layout, input and accessibility.</summary>
    public bool Hidden { get; init; }

    /// <summary>Gets whether to offer a copy button for a nonempty formatted value. Defaults to false.</summary>
    public bool AllowCopy { get; init; }

    /// <summary>Gets the optional action invoked with the raw value. Null omits the action.</summary>
    public ICommand? Action { get; init; }

    /// <summary>Gets the action button caption. Defaults to Open.</summary>
    public string ActionText { get; init; } = "Open";

    /// <summary>Gets the optional borrowed label bitmap. Keep it alive until the field is removed.</summary>
    public SKBitmap? Icon { get; init; }

    /// <summary>Gets the optional formatter for non-null values. Null or empty output displays the missing marker.</summary>
    public Func<object, CultureInfo, string?>? Formatter { get; init; }

    /// <summary>Gets an optional UI-thread factory for a new, unparented value control owned by the list.</summary>
    /// <remarks>The list sets Text, accessible name and bounds. The same key and equal delegate retain
    /// the control on updates. Capture presentation settings only, never the bound record.</remarks>
    public Func<Control>? ContentFactory { get; init; }
}
