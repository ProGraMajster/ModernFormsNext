using System.ComponentModel;
using System.Globalization;

namespace ModernFormsNext;

/// <summary>Edits two optional local times and confirms the pair atomically.</summary>
/// <remarks>Use on the UI thread. Bind to Value and ValueChanged. The owned time spinners
/// hold drafts only. F6 switches endpoints, Enter applies and Escape cancels. No clock
/// arithmetic uses a calendar or time zone. Dispose the picker with its owning form.</remarks>
/// <example><code>
/// var hours = new TimeRangePicker { Value = new(new TimeOnly(22, 0), new TimeOnly(6, 0)) };
/// hours.ValueChanged += (_, _) =&gt; Console.WriteLine(hours.Value);
/// </code></example>
[DefaultEvent(nameof(ValueChanged)), DefaultProperty(nameof(Start))]
public sealed partial class TimeRangePicker : Control
{
    private TimeRange committed, pending;
    private TimeRangeRules rules = new();
    private InvalidTimeRangePolicy invalidPolicy;
    private long revision;
    private bool retiring;
    private string? rejection;

    /// <summary>Creates an empty inline editor with culture-specific short times and minute steps.</summary>
    public TimeRangePicker()
    {
        TabStop = false;
        inline = Controls.AddImplicitControl(new EditorView(this));
        open = Controls.AddImplicitControl(new Button { Visible = false });
        open.Click += (_, _) => OpenPopup();
        RefreshDraft();
    }

    /// <summary>Gets or sets the entire committed pair. The default clears both ends.</summary>
    /// <remarks>Even a same-value assignment resets the draft. A successful assignment closes the popup.</remarks>
    /// <exception cref="ArgumentException">The pair violates the current rules. No state changes.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TimeRange Value
    {
        get { Verify(); return committed; }
        set
        {
            Verify();
            if (rules.Evaluate(value, out _) is { } error) throw new ArgumentException(error, nameof(value));
            Finish(value, null);
        }
    }

    /// <summary>Gets or replaces the committed start. Null removes it when allowed.</summary>
    /// <exception cref="ArgumentException">The resulting pair is invalid. Use Value for simultaneous changes.</exception>
    [DefaultValue(null)]
    public TimeOnly? Start { get => Value.Start; set => Value = Value with { Start = value }; }

    /// <summary>Gets or replaces the committed end. Null removes it when allowed.</summary>
    /// <exception cref="ArgumentException">The resulting pair is invalid. Use Value for simultaneous changes.</exception>
    [DefaultValue(null)]
    public TimeOnly? End { get => Value.End; set => Value = Value with { End = value }; }

    /// <summary>Gets the current pair being edited, which may be invalid until confirmed.</summary>
    [Browsable(false)]
    public TimeRange PendingValue { get { Verify(); return pending; } }

    /// <summary>Gets the current validation message or the last reverted error, otherwise null.</summary>
    [Browsable(false)]
    public string? ValidationError { get { Verify(); return rejection ?? rules.Evaluate(pending, out _); } }

    /// <summary>Gets or replaces all constraints together, then revalidates the draft.</summary>
    /// <exception cref="ArgumentNullException">The policy is null.</exception>
    /// <exception cref="ArgumentException">Bounds or equality are invalid or would invalidate Value.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TimeRangeRules Rules
    {
        get => rules;
        set
        {
            Verify();
            ArgumentNullException.ThrowIfNull(value);
            value.Check();
            if (value.Evaluate(committed, out _) is { } error) throw new ArgumentException(error, nameof(value));
            rules = value;
            Edit(pending);
        }
    }

    /// <summary>Gets or sets the failed confirmation behavior. Defaults to keeping the draft.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is undefined.</exception>
    [DefaultValue(InvalidTimeRangePolicy.KeepEditing)]
    public InvalidTimeRangePolicy InvalidPolicy
    {
        get => invalidPolicy;
        set
        {
            Verify();
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            invalidPolicy = value;
        }
    }

    /// <summary>Gets or sets both spinner increments in whole seconds, default 60. Does not quantize values.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The step is outside 1 through 86400.</exception>
    [DefaultValue(60)]
    public int StepSeconds
    {
        get => inline.Start.StepSeconds;
        set { Verify(); inline.Start.StepSeconds = value; RefreshDraft(); }
    }

    /// <summary>Gets or sets both time formats. Null uses the culture's short time. Hidden ticks are preserved.</summary>
    /// <exception cref="FormatException">The format is invalid for TimeOnly.</exception>
    [DefaultValue(null)]
    public string? Format
    {
        get => inline.Start.Format;
        set { Verify(); inline.Start.Format = value; RefreshDraft(); }
    }

    /// <summary>Gets or sets the culture name. Null follows the current culture, empty means invariant.</summary>
    /// <exception cref="CultureNotFoundException">The culture is unknown.</exception>
    [DefaultValue(null)]
    public string? CultureName
    {
        get => inline.Start.CultureName;
        set { Verify(); inline.Start.CultureName = value; RefreshDraft(); }
    }

    /// <summary>Occurs once per effective committed change, after state, feedback and popup cleanup.</summary>
    /// <remarks>Reentrant replacement supersedes the older notification for remaining subscribers.</remarks>
    public event EventHandler? ValueChanged;

    /// <summary>Stages a complete preset for review without publishing it.</summary>
    /// <param name="preset">Local readings. An invalid pair is shown with feedback.</param>
    public void ApplyPreset(TimeRange preset) { Verify(); Edit(preset); }

    /// <summary>Stages an empty pair. Confirm to clear the binding.</summary>
    public void Clear() => ApplyPreset(default);

    /// <summary>Exchanges the pending endpoints, including missing ones, and revalidates.</summary>
    public void Swap() => ApplyPreset(new(PendingValue.End, pending.Start));

    /// <summary>Validates both pending times and applies the invalid policy on failure.</summary>
    /// <returns>True for a valid confirmation, including an unchanged pair.</returns>
    public bool Confirm()
    {
        Verify();
        if (rules.Evaluate(pending, out _) is { } error)
        {
            if (InvalidPolicy == InvalidTimeRangePolicy.Revert) Finish(committed, error);
            return false;
        }
        Finish(pending, null);
        return true;
    }

    /// <summary>Discards both pending endpoints and closes the popup without publishing a change.</summary>
    public void Cancel() { Verify(); Finish(committed, null); }

    private void Verify()
    {
        ObjectDisposedException.ThrowIf(retiring || IsDisposed || Disposing, this);
        GetFocusScope().VerifyAccess();
    }

    private void Edit(TimeRange pair)
    {
        rejection = null;
        pending = pair;
        TrackOwner(popup?.ParentForm ?? (pending != committed ? FindForm() : null));
        RefreshDraft();
    }

    private void Finish(TimeRange pair, string? error)
    {
        bool changed = committed != pair;
        long ticket = changed ? ++revision : revision;
        committed = pending = pair;
        rejection = error;
        List<Exception>? failures = null;
        void Attempt(Action step)
        {
            try { step(); }
            catch (Exception failure) { (failures ??= []).Add(failure); }
        }
        // Closure, projection and notification are independent after the atomic
        // assignment. A failing close observer must not strand the old feedback
        // or prevent a binding from observing the new committed pair.
        Attempt(ClosePopup);
        if (!retiring && ticket == revision)
            Attempt(() => RefreshDraft(resetUnchecked: pending == committed));
        if (changed && !retiring && ticket == revision && ValueChanged is { } handlers)
        {
            foreach (EventHandler handler in handlers.GetInvocationList())
            {
                // A handler can publish a replacement or dispose the picker.
                if (retiring || ticket != revision) break;
                Attempt(() => handler(this, EventArgs.Empty));
            }
        }
        if (failures is { Count: 1 }) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failures[0]).Throw();
        if (failures is not null) throw new AggregateException(failures);
    }
}
