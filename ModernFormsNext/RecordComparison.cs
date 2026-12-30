namespace ModernFormsNext;

/// <summary>Describes an application-classified field change, independent of the displayed strings.</summary>
public enum RecordChangeKind
{
    /// <summary>Hidden by the changed-only filter.</summary>
    Unchanged,
    /// <summary>The application reports a new field.</summary>
    Added,
    /// <summary>The application reports a modification.</summary>
    Modified,
    /// <summary>The application reports a removal.</summary>
    Removed
}

/// <summary>Records an explicit review decision without applying it to data.</summary>
public enum RecordChoice
{
    /// <summary>Retain the previous value.</summary>
    Keep,
    /// <summary>Use the proposed value.</summary>
    Use
}

/// <summary>A present field. An absent nullable <see cref="RecordDisplayValue"/> represents a missing field.</summary>
/// <param name="Text">Application-formatted text. Null means present null, and an empty string means present empty.</param>
public readonly record struct RecordDisplayValue(string? Text);

/// <summary>Describes one immutable field in a single record review.</summary>
/// <param name="Key">Nonblank, ordinal case-sensitive identifier unique within the review.</param>
/// <param name="Label">Nonblank localized field name.</param>
/// <param name="Before">Old display value, or null for a missing field.</param>
/// <param name="After">Proposed display value, or null for a missing field.</param>
/// <param name="Kind">Explicit status, never inferred from display values.</param>
/// <param name="AllowChoice">True to offer Keep and Use. Defaults to read-only.</param>
/// <remarks>Validated when passed to <see cref="RecordComparisonView.SetRows"/>.</remarks>
public sealed record RecordComparisonRow(string Key, string Label, RecordDisplayValue? Before,
    RecordDisplayValue? After, RecordChangeKind Kind, bool AllowChoice = false);

/// <summary>Localized captions used by both the visual and accessible review.</summary>
/// <param name="Before">Previous value heading.</param>
/// <param name="After">Proposal heading.</param>
/// <param name="Missing">Absent field marker.</param>
/// <param name="Null">Present null marker.</param>
/// <param name="Empty">Empty string marker.</param>
/// <param name="Unchanged">Unchanged status.</param>
/// <param name="Added">Added status.</param>
/// <param name="Modified">Modified status.</param>
/// <param name="Removed">Removed status.</param>
/// <param name="Keep">Keep action.</param>
/// <param name="Use">Use action.</param>
/// <param name="Undecided">No explicit choice yet.</param>
/// <param name="Details">Opens the full field and both values.</param>
/// <param name="Back">Returns to the field list.</param>
/// <param name="PreviousPage">Accessible name of the page-up button.</param>
/// <param name="NextPage">Accessible name of the page-down button.</param>
/// <param name="Literal">Identifies literal text followed by its UTF-16 length in brackets.</param>
/// <remarks>Supply distinct nonblank translations. Defaults are English.</remarks>
public sealed record RecordComparisonLabels(string Before = "Before", string After = "After",
    string Missing = "(missing)", string Null = "(null)", string Empty = "(empty)",
    string Unchanged = "Unchanged", string Added = "Added", string Modified = "Modified",
    string Removed = "Removed", string Keep = "Keep", string Use = "Use", string Undecided = "Undecided",
    string Details = "Details", string Back = "Back", string PreviousPage = "Previous page",
    string NextPage = "Next page", string Literal = "Text")
{
    internal string Display(RecordDisplayValue? value) => value switch
    {
        null => Missing,
        { Text: null } => Null,
        { Text: "" } => Empty,
        { } present when string.IsNullOrWhiteSpace(present.Text) || present.Text == Missing ||
            present.Text == Null || present.Text == Empty => FullValue(present),
        { } present => present.Text
    };

    internal string FullValue(RecordDisplayValue? value)
        => value switch
        {
            null => Missing,
            { Text: null } => Null,
            { Text: "" } => Empty,
            { Text: { } text } => $"{Literal} [{text.Length}]\n{text}"
        };

    internal string Status(RecordChangeKind kind) => kind switch
    {
        RecordChangeKind.Added => Added,
        RecordChangeKind.Modified => Modified,
        RecordChangeKind.Removed => Removed,
        _ => Unchanged
    };

    internal string Decision(RecordChoice? choice) => choice switch
    {
        RecordChoice.Keep => Keep,
        RecordChoice.Use => Use,
        _ => Undecided
    };
}
