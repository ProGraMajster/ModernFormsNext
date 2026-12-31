using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public sealed partial class TimeRangePicker
{
    private readonly EditorView inline;
    private readonly Button open;
    private string startPrompt = "Start", endPrompt = "End", separator = "–";
    private bool popupMode;
    private int refreshing;
    private long presentationVersion;

    private bool IsCurrent(long version) => !retiring && version == presentationVersion;

    /// <summary>Gets or sets the visible and accessible start prompt, default Start.</summary>
    [DefaultValue("Start")]
    public string StartPrompt { get => startPrompt; set => SetLabel(ref startPrompt, value); }

    /// <summary>Gets or sets the visible and accessible end prompt, default End.</summary>
    [DefaultValue("End")]
    public string EndPrompt { get => endPrompt; set => SetLabel(ref endPrompt, value); }

    /// <summary>Gets or sets the separator, default en dash. Stacked fields use the second prompt line.</summary>
    [DefaultValue("–")]
    public string Separator { get => separator; set => SetLabel(ref separator, value); }

    private void SetLabel(ref string field, string value)
    {
        Verify();
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        field = value;
        RefreshDraft();
    }

    /// <summary>Shows an opener instead of inline fields. Switching modes cancels pending edits.</summary>
    [DefaultValue(false)]
    public bool PopupMode
    {
        get => popupMode;
        set
        {
            Verify();
            if (popupMode == value) return;
            popupMode = value;
            Cancel();
            if (retiring || popupMode != value) return;
            inline.Visible = !value;
            if (retiring || popupMode != value) return;
            open.Visible = value;
            PerformLayout();
        }
    }

    /// <summary>Requests focus for a spinner, opening the popup if needed.</summary>
    /// <param name="end">True selects the end, false selects the start.</param>
    /// <returns>Whether the requested editor acquired focus.</returns>
    public bool FocusEndpoint(bool end = false)
    {
        Verify();
        if (PopupMode && popup is null && !OpenPopup()) return false;
        var view = popup?.View ?? inline;
        return (end ? view.End : view.Start).FocusEditor();
    }

    private void RefreshDraft(bool resetUnchecked = false, bool recover = true)
    {
        if (retiring || FindWindow() is { IsBackendClosed: true } or { InputBindingsClosed: true }) return;
        // Every child property can run application code synchronously. Nested edits
        // synchronize immediately and invalidate the older writer, even when the
        // committed pair is unchanged (for example, after a rules change).
        long version = ++presentationVersion;
        refreshing++;
        try
        {
            string? error = rules.Evaluate(pending, out bool nextDay);
            string status = rejection ?? error ?? (nextDay ? "Next day" : pending == default ? "No times" :
                pending.Start is null || pending.End is null ? "Open end" : "Same day");
            inline.Sync(pending, status, version);
            if (!IsCurrent(version)) return;
            if (resetUnchecked)
            {
                inline.Start.Editor.ResetUncheckedReading();
                if (!IsCurrent(version)) return;
                inline.End.Editor.ResetUncheckedReading();
                if (!IsCurrent(version)) return;
            }
            popup?.View.Sync(pending, status, version);
            if (!IsCurrent(version) || !PopupMode) return;
            var culture = CultureName is null ? CultureInfo.CurrentCulture : CultureInfo.GetCultureInfo(CultureName);
            string Display(TimeOnly? time, string prompt) => time?.ToString(Format ?? "t", culture) ?? prompt;
            open.Text = $"{Display(pending.Start, StartPrompt)} {Separator} {Display(pending.End, EndPrompt)} · {status}";
            if (!IsCurrent(version)) return;
            string state = pending == committed ? "Committed" : "Pending";
            open.AccessibleName = $"{StartPrompt}, {EndPrompt}: {state} {open.Text}";
        }
        catch (Exception original) when (recover && IsCurrent(version))
        {
            // A setter can commit before its observer throws. Finish projecting
            // that state once, without replaying a failed edit or publishing again.
            try { RefreshDraft(resetUnchecked, recover: false); }
            catch (Exception cleanup) { throw new AggregateException(original, cleanup); }
            throw;
        }
        finally { refreshing--; }
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(480, 156);

    /// <inheritdoc/>
    protected override void OnLayout(LayoutEventArgs e)
    {
        if (open is not null && !retiring)
        {
            var rect = LogicalPaddedClientRectangle;
            if (PopupMode) open.Bounds = rect;
            else inline.Bounds = rect;
        }
        base.OnLayout(e);
    }

    /// <inheritdoc/>
    protected override AccessibleObject CreateAccessibilityInstance() => new RangePeer(this);

    private sealed class RangePeer(TimeRangePicker owner) : ControlAccessibleObject(owner)
    {
        protected override IEnumerable<AccessibleObject> GetAccessibilityChildren()
        {
            if (Owner is TimeRangePicker { retiring: false } picker)
                yield return picker.PopupMode ? picker.open.AccessibilityObject : picker.inline.AccessibilityObject;
            foreach (var child in base.GetAccessibilityChildren()) yield return child;
        }
    }

    private sealed class EditorView : Control
    {
        private readonly TimeRangePicker owner;
        private readonly Label first, second, divider, feedback;
        private readonly Button[] actions;
        internal readonly TimePicker Start, End;

        internal EditorView(TimeRangePicker owner)
        {
            this.owner = owner;
            TabStop = false;
            first = Controls.Add(new Label());
            Start = Controls.Add(new TimePicker());
            divider = Controls.Add(new Label());
            second = Controls.Add(new Label());
            End = Controls.Add(new TimePicker());
            feedback = Controls.Add(new Label());
            actions = [ActionButton("Clear", owner.Clear), ActionButton("Swap", owner.Swap),
                ActionButton("Apply", () => owner.Confirm()), ActionButton("Cancel", owner.Cancel)];
            Start.TimeChanged += Changed;
            End.TimeChanged += Changed;
            Start.Editor.KeyDown += Key;
            End.Editor.KeyDown += Key;
        }

        private bool Current => !owner.retiring && !IsDisposed &&
            ReferenceEquals(this, owner.PopupMode ? owner.popup?.View : owner.inline);

        private Button ActionButton(string text, Action action)
        {
            var button = Controls.Add(new Button { Text = text });
            button.Click += (_, _) => { if (Current) action(); };
            button.KeyDown += Key;
            return button;
        }

        private void Key(object? sender, KeyEventArgs e)
        {
            if (!Current || e.Handled) return;
            if (e.KeyCode == Keys.Escape) { e.Handled = true; owner.Cancel(); }
            else if (e.KeyCode == Keys.F6) { e.Handled = true; owner.FocusEndpoint(sender == Start.Editor); }
            else if (e.KeyCode == Keys.Enter && sender is DateTimePicker) { e.Handled = true; owner.Confirm(); }
        }

        private void Changed(object? sender, EventArgs e)
        {
            if (Current && owner.refreshing == 0) owner.Edit(new(Start.Time, End.Time));
        }

        internal void Sync(TimeRange pair, string status, long version)
        {
            bool Live() => owner.IsCurrent(version) && !IsDisposed;
            bool Configure(TimePicker field, string prompt, TimeOnly? time)
            {
                field.CultureName = owner.CultureName;
                if (!Live()) return false;
                field.Format = owner.Format;
                if (!Live()) return false;
                field.StepSeconds = owner.StepSeconds;
                field.AccessibleName = prompt;
                if (!Live()) return false;
                field.Editor.AccessibleName = prompt;
                if (!Live()) return false;
                if (field.Time != time) field.Time = time;
                return Live();
            }
            if (!Configure(Start, owner.StartPrompt, pair.Start) ||
                !Configure(End, owner.EndPrompt, pair.End)) return;
            first.Text = owner.StartPrompt;
            if (!Live()) return;
            second.Text = owner.EndPrompt;
            if (!Live()) return;
            divider.Text = owner.Separator;
            if (!Live()) return;
            feedback.AccessibleName = status;
            if (Live()) feedback.Text = status;
        }

        /// <inheritdoc/>
        protected override void OnLayout(LayoutEventArgs e)
        {
            if (actions is not null)
            {
                int width = Math.Max(0, LogicalPaddedClientRectangle.Width);
                int height = Math.Max(0, LogicalPaddedClientRectangle.Height);
                bool stacked = width < 400;
                int rows = stacked ? 2 : 1;
                int units = rows * 3 + 3;
                int unit = height / units;
                int split = Math.Max(0, (width - 32) / 2);
                int field = stacked ? width : split;
                int x = stacked ? 0 : width - field;
                int y = stacked ? 3 * unit : 0;
                first.Bounds = new(0, 0, field, unit);
                Start.Bounds = new(0, unit, field, 2 * unit);
                divider.Bounds = stacked ? new(0, y, Math.Min(32, width), unit) : new(split, unit, 32, 2 * unit);
                second.Bounds = new(stacked ? 32 : x, y, Math.Max(0, field - (stacked ? 32 : 0)), unit);
                End.Bounds = new(x, y + unit, field, 2 * unit);
                feedback.Bounds = new(0, rows * 3 * unit, width, unit);
                int top = (rows * 3 + 1) * unit;
                for (int i = 0; i < actions.Length; i++)
                    actions[i].Bounds = new(i * width / 4, top, (i + 1) * width / 4 - i * width / 4, height - top);
            }
            base.OnLayout(e);
        }
    }
}
