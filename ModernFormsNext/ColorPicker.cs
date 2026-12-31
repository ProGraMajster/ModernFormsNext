using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Edits an ARGB color inline or in a compact popup on the UI thread.</summary>
/// <remarks>
/// Set <see cref="Value"/> for an authoritative source update. Editors change only
/// <see cref="PreviewValue"/> until Apply or <see cref="Commit"/>. Escape cancels.
/// Reentrant edit commands are ignored during notifications. Source assignments always win.
/// </remarks>
/// <example>
/// <code>
/// var picker = form.Controls.Add(new ColorPicker { Value = SKColors.Teal });
/// picker.Committed += (_, _) => form.Text = picker.Value.ToString();
/// </code>
/// </example>
public sealed partial class ColorPicker : Panel
{
    // HSV coordinates are editing intent. Never derive them again from rounded bytes
    // after an HSV edit, especially when black or gray has hidden a coordinate.
    private readonly record struct Selection(SKColor? Color, float Hue, float Saturation, float Brightness)
    {
        public Selection WithColor(SKColor? color)
        {
            if (color is not SKColor c) return this with { Color = null };
            if (Color is SKColor old && old.WithAlpha(c.Alpha) == c) return this with { Color = c };
            ColorHelper.ToHsv(c, out float h, out float s, out float v);
            return new(c, s == 0 ? Hue : h, v == 0 ? Saturation : s, v);
        }
    }

    private Selection saved = new(SKColors.White, 0, 0, 1);
    private Selection draft;
    private Selection Draft => draft;
    private bool notifying, syncing, retiring;
    private int revision;
    private static readonly string[] Channels = ["Red", "Green", "Blue", "Hue", "Saturation", "Brightness", "Alpha", "Hex"];
    private readonly TextBox[] editors = new TextBox[8];
    private readonly Label[] labels = new Label[8];
    private readonly TrackBar[] tracks = new TrackBar[4];
    private readonly ColorBox box = new() { AccessibleName = "Saturation and brightness" };
    private readonly HueSlider hue = new() { AccessibleName = "Hue slider" };
    private readonly HueRing ring;
    private readonly Panel body = new();
    private readonly Panel viewport = new() { AutoScroll = true, Dock = DockStyle.Fill };
    private readonly PickerButton trigger = new() { Dock = DockStyle.Fill, AccessibleName = "Choose color" };
    private readonly PickerButton more = new(), apply = new(), cancel = new(), clear = new(), reset = new();
    private readonly Swatch previous, current, fallback;
    private bool ready;
    private bool Alive => !retiring && !Disposing && !IsDisposed;
    private bool CanEdit => Alive && !syncing && !notifying && !dismissing;
    private SKColor ColorForEdit => draft.Color ?? saved.Color ?? DefaultColor;

    /// <summary>Creates an expanded white picker with alpha editing enabled.</summary>
    public ColorPicker()
    {
        draft = saved;
        ring = new HueRing(this);
        previous = new Swatch(this, "Previous");
        current = new Swatch(this, "Preview");
        fallback = new Swatch(this, "Default");
        SuspendLayout();
        Controls.Add(trigger);
        Controls.Add(viewport);
        viewport.Controls.Add(body);
        trigger.Click += (_, _) => OpenPopup();
        body.ControlRemoved += (_, e) =>
        {
            e.Value.KeyDown -= EditorKey;
            e.Value.GotFocus -= RevealEditor;
            if (e.Value is PickerButton button) button.Click -= PreviewPreset;
            if (previewContent == e.Value) previewContent = null;
            if (actionContent == e.Value) actionContent = null;
        };
        body.SuspendLayout();
        foreach (Control child in new Control[] { previous, current, fallback, more, box, hue, ring })
            body.Controls.Add(child);
        more.Click += (_, _) => Expanded = !Expanded;
        box.ColorChanged += (_, _) => EditHsv(draft.Hue, box.Saturation, box.Value);
        hue.HueChanged += (_, _) => EditHsv(hue.Hue, draft.Saturation, draft.Brightness);
        for (int i = 0; i < Channels.Length; i++)
        {
            int index = i;
            string name = Channels[i];
            labels[i] = body.Controls.Add(new Label { Text = "RGBHSVA#"[i].ToString(), AutoSize = false });
            editors[i] = body.Controls.Add(new TextBox { Name = "Color" + name, AccessibleName = name, AutoSize = false });
            editors[i].LostFocus += (_, _) => AcceptEditor(index);
            if (i is 3 or 4 or 5 or 7) continue;
            var slider = tracks[i == 6 ? 3 : i] = body.Controls.Add(new TrackBar
            {
                AccessibleName = name + " slider", AutoSize = false, Maximum = 255, TickFrequency = 16, LargeChange = 8
            });
            slider.ValueChanged += (_, _) =>
            {
                if (CanEdit && slider.Visible && slider.Enabled) EditByte(index, (byte)slider.Value);
            };
        }
        AddButton(clear, "Clear", Clear);
        AddButton(reset, "Reset", Reset);
        AddButton(apply, "Apply", Commit);
        AddButton(cancel, "Cancel", Cancel);
        foreach (Control child in body.Controls) WireInput(child);
        body.ResumeLayout(false);
        ready = true;
        Sync();
        ResumeLayout(true);
    }

    // A collapsing editor may hand focus to a button during Enter processing.
    // A release from that editor must never activate its newly focused successor.
    private sealed class PickerButton : Button
    {
        internal SKColor? Preset { get; init; }
        private Keys pressed;
        protected override void OnKeyDown(KeyEventArgs e)
        {
            pressed = e.KeyCode;
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            bool matched = pressed == e.KeyCode;
            pressed = Keys.None;
            if (matched || e.KeyCode is not (Keys.Enter or Keys.Space)) base.OnKeyUp(e);
            else e.Handled = true;
        }

        protected override void OnLostFocus(EventArgs e)
        {
            pressed = Keys.None;
            base.OnLostFocus(e);
        }
    }

    private void WireInput(Control child)
    {
        child.KeyDown += EditorKey;
        child.GotFocus += RevealEditor;
    }

    private void RevealEditor(object? sender, EventArgs e)
    {
        if (Alive && sender is Control child && child.Parent == body && child.Visible)
            viewport.ScrollControlIntoView(child);
    }

    private void PreviewPreset(object? sender, EventArgs e)
    {
        if (sender is PickerButton { Preset: SKColor color } button && button.Parent == body)
            Preview(color);
    }

    private void AddButton(Button button, string text, Action action)
    {
        button.Text = text;
        button.Click += (_, _) => action();
        body.Controls.Add(button);
    }

    /// <inheritdoc/>
    protected override Size DefaultSize => new(720, 480);

    /// <summary>Gets or sets the committed color. Assigning it silently replaces pending edits, even for the same value.</summary>
    /// <value>White initially. Null denotes inheritance only when <see cref="AllowEmpty"/> is enabled.</value>
    /// <exception cref="ArgumentNullException">Null was assigned while empty selection is disabled.</exception>
    /// <exception cref="InvalidOperationException">Conflicting child observers replace the source
    /// for eight consecutive refreshes. The latest source is retained. Remove the conflicting
    /// observer and assign the source again to refresh all editors.</exception>
    [Browsable(false)]
    public SKColor? Value
    {
        get => saved.Color;
        set
        {
            if (!AllowEmpty && value is null) throw new ArgumentNullException(nameof(value));
            if (!Alive) return;
            // A binding echo during a refresh already has the requested committed and
            // draft state. Outside a refresh even an equal assignment discards partial text.
            if (syncing && saved.Color == value && draft == saved) return;
            revision++;
            saved = draft = saved.WithColor(value);
            Sync();
        }
    }

    /// <summary>Gets the current draft, including explicit transparent black or an unset value.</summary>
    [Browsable(false)]
    public SKColor? PreviewValue => draft.Color;

    /// <summary>Occurs once per effective draft color change, including cancellation that restores a different color.</summary>
    public event EventHandler? PreviewChanged;
    /// <summary>Occurs after a changed draft becomes the committed value. Source assignments are silent.</summary>
    public event EventHandler? Committed;

    /// <summary>Previews an application preset without committing. Locked alpha comes from the current selection or default.</summary>
    /// <param name="color">The preset in unpremultiplied ARGB.</param>
    public void Preview(SKColor color)
    {
        if (CanEdit) Change(draft.WithColor(AlphaEnabled ? color : color.WithAlpha(ColorForEdit.Alpha)));
    }

    /// <summary>Previews an unset value when allowed. Does nothing otherwise.</summary>
    public void Clear()
    {
        if (CanEdit && AllowEmpty) Change(draft.WithColor(null));
    }

    /// <summary>Previews the default swatch, respecting the alpha policy.</summary>
    public void Reset() => Preview(DefaultColor);

    /// <summary>Accepts the active editor, saves the preview and dismisses an open popup.</summary>
    /// <remarks>Invalid or incomplete text is restored without changing the draft.
    /// After saving, a refresh error does not roll back the value. Notification and popup
    /// cleanup are attempted independently. Multiple failures produce an AggregateException.</remarks>
    public void Commit()
    {
        if (!CanEdit) return;
        int version = revision;
        int active = Array.FindIndex(editors, editor => editor.Focused);
        if (active >= 0) AcceptEditor(active);
        if (!CanEdit || version != revision) return;
        bool changed = saved.Color != draft.Color;
        saved = draft;
        // Saving is the point of commitment. A child observer failure cannot undo it
        // or leave the popup alive. A replacement source suppresses the old event.
        RunAll(Sync, () => { if (changed && version == revision) Notify(Committed); }, Dismiss);
    }

    /// <summary>Discards text and draft changes, restores retained HSV coordinates and dismisses a popup.</summary>
    public void Cancel()
    {
        if (!CanEdit) return;
        RunAll(() => Change(saved), Dismiss);
    }

    private void Notify(EventHandler? handlers)
    {
        if (handlers is null || !Alive) return;
        int version = revision;
        notifying = true;
        try
        {
            foreach (EventHandler handler in handlers.GetInvocationList())
            {
                if (!Alive || revision != version) break;
                handler(this, EventArgs.Empty);
            }
        }
        finally { notifying = false; }
    }

    private void Change(Selection next)
    {
        bool changed = draft.Color != next.Color;
        draft = next;
        int version = revision;
        Sync();
        if (changed && version == revision) Notify(PreviewChanged);
    }

    private void EditByte(int index, byte number)
    {
        var c = ColorForEdit;
        Preview(index switch
        {
            0 => new(number, c.Green, c.Blue, c.Alpha),
            1 => new(c.Red, number, c.Blue, c.Alpha),
            2 => new(c.Red, c.Green, number, c.Alpha),
            _ => c.WithAlpha(number)
        });
    }

    private void EditHsv(float h, float s, float v)
    {
        if (!CanEdit) return;
        h = ColorHelper.NormalizeHue(h);
        Change(new(ColorHelper.FromHsv(h, s, v, ColorForEdit.Alpha), h, s, v));
    }

    private void EditorKey(object? sender, KeyEventArgs e)
    {
        if (!CanEdit || e.Handled) return;
        if (e.KeyCode == Keys.Escape)
        {
            e.Handled = true;
            Cancel();
        }
        else if (e.KeyCode == Keys.Enter && sender is TextBox editor)
        {
            e.Handled = true;
            if (AcceptEditor(Array.IndexOf(editors, editor)) && !Modal) Commit();
        }
    }

    private bool AcceptEditor(int index)
    {
        if (!CanEdit || index < 0 || !editors[index].Visible || !editors[index].Enabled) return false;
        int version = revision;
        string text = editors[index].Text.Trim();
        if (text == Format(index))
        {
            if (editors[index].Text != text) editors[index].Text = text;
            return version == revision;
        }
        if (index == 7)
        {
            if (text.StartsWith('#')) text = text[1..];
            if ((text.Length == 6 || AlphaEnabled && text.Length == 8) &&
                text.All(char.IsAsciiHexDigit) && uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint argb))
            {
                Preview(new SKColor((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb,
                    text.Length == 6 ? ColorForEdit.Alpha : (byte)(argb >> 24)));
                return version == revision;
            }
        }
        else if (index is >= 3 and <= 5)
        {
            if (float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float n) &&
                n >= 0 && n <= (index == 3 ? 360 : 100))
            {
                EditHsv(index == 3 ? n : draft.Hue, index == 4 ? n / 100 : draft.Saturation,
                    index == 5 ? n / 100 : draft.Brightness);
                return version == revision;
            }
        }
        else if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out byte b))
        {
            EditByte(index, b);
            return version == revision;
        }
        editors[index].Text = Format(index);
        return false;
    }

    private string Format(int i)
    {
        if (draft.Color is not SKColor c) return "";
        var culture = CultureInfo.InvariantCulture;
        return i switch
        {
            0 => c.Red.ToString(culture), 1 => c.Green.ToString(culture), 2 => c.Blue.ToString(culture),
            3 => draft.Hue.ToString("0.###", culture),
            4 => (draft.Saturation * 100).ToString("0.###", culture),
            5 => (draft.Brightness * 100).ToString("0.###", culture),
            6 => c.Alpha.ToString(culture),
            _ => Hex(c)
        };
    }

    private string Hex(SKColor c) => ColorHelper.ToHex(c, AlphaEnabled)[(ShowHexPrefix ? 0 : 1)..];

    private void Sync()
    {
        if (!ready || !Alive || syncing) return;
        syncing = true;
        try
        {
            // Each child write can synchronously replace the source. Stop the stale pass
            // immediately. A binding that oscillates forever must release the UI thread.
            for (int pass = 0; pass < 8 && Alive; pass++)
            {
                int version = revision;
                SyncChildren(version);
                if (!Alive || version == revision) return;
            }
            if (Alive) throw new InvalidOperationException("ColorPicker source did not settle after eight refreshes.");
        }
        finally { syncing = false; }
    }

    private void SyncChildren(int version)
    {
        bool Current(Control child) => Alive && revision == version && !child.IsDisposed &&
            !child.Disposing && child.Parent == body;
        if (!Current(box)) return;
        box.SetColorComponents(draft.Hue, draft.Saturation, draft.Brightness);
        if (!Current(hue)) return;
        hue.SetHueSilently(draft.Hue);
        if (!Current(ring)) return;
        ring.Invalidate();
        if (!Current(previous)) return;
        previous.Display(saved.Color);
        if (!Current(current)) return;
        current.Display(draft.Color);
        if (!Current(fallback)) return;
        fallback.Display(DefaultColor);
        if (!Alive || revision != version || trigger.IsDisposed || trigger.Parent != this) return;
        trigger.Text = saved.Color is SKColor value ? Hex(value) : "Unset";
        for (int i = 0; i < editors.Length; i++)
        {
            if (!Current(editors[i])) return;
            string formatted = Format(i);
            if (editors[i].Text != formatted) editors[i].Text = formatted;
        }
        var c = ColorForEdit;
        for (int i = 0; i < tracks.Length; i++)
        {
            if (!Current(tracks[i])) return;
            tracks[i].Value = i switch { 0 => c.Red, 1 => c.Green, 2 => c.Blue, _ => c.Alpha };
        }
    }
}
