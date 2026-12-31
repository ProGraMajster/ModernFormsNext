using System.ComponentModel;
using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext;

public sealed partial class ColorPicker
{
    /// <summary>Gets or sets whether the picker allows Clear and null. Disabling replaces an unset source with the default. Defaults to <see langword="false"/>.</summary>
    [DefaultValue(false)]
    public bool AllowEmpty
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            if (!value && saved.Color is null) Value = DefaultColor;
            else if (!value && draft.Color is null)
            {
                if (CanEdit) Cancel();
                else Value = saved.Color;
            }
            RefreshSections();
        }
    }

    /// <summary>Gets or sets whether the picker accepts alpha edits. When locked, eight-digit input is rejected and presets retain alpha. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool AlphaEnabled { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker displays a leading #. Input accepts either spelling. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowHexPrefix { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows the saturation and brightness box. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowSpectrum { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows the hue selector. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowHue { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker uses a clockwise hue ring in place of the vertical strip. Defaults to <see langword="false"/>.</summary>
    [DefaultValue(false)]
    public bool UseHueRing { get; set { if (field == value) return; field = value; RefreshSections(); } }

    /// <summary>Gets or sets whether the picker places channel editors before the spectrum. Defaults to <see langword="false"/>.</summary>
    [DefaultValue(false)]
    public bool ChannelsFirst { get; set { if (field == value) return; field = value; RefreshSections(); } }

    /// <summary>Gets or sets whether the picker shows the RGB sliders. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowChannelSliders { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows the RGB byte fields. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowRgb { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows hue in degrees and saturation and brightness in percent. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowHsv { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows the alpha byte field when unlocked. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowAlphaInput { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows the alpha slider when unlocked. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowAlphaSlider { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows the RGB or ARGB editor. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowHex { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows the committed swatch. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowPrevious { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows the draft swatch. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowPreview { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows the default swatch. Defaults to <see langword="false"/>.</summary>
    [DefaultValue(false)]
    public bool ShowDefault { get; set { if (field == value) return; field = value; RefreshSections(); } }

    /// <summary>Gets or sets whether the picker offers the More or Less disclosure. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool ShowMore { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker shows numeric fields, sliders and presets. Defaults to <see langword="true"/>.</summary>
    [DefaultValue(true)]
    public bool Expanded { get; set { if (field == value) return; field = value; RefreshSections(); } } = true;

    /// <summary>Gets or sets whether the picker uses an owned popup trigger. Changing mode cancels an open popup. Defaults to <see langword="false"/>.</summary>
    [DefaultValue(false)]
    public bool Compact
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            if (!value) AbandonPopup();
            RefreshSections();
        }
    }

    /// <summary>Gets or sets the reset color, initially white. Independent of the current source.</summary>
    public SKColor DefaultColor { get; set { field = value; Sync(); } } = SKColors.White;

    /// <summary>Gets or sets the gap between sections in logical pixels, clamped to 0 through 16.</summary>
    [DefaultValue(6)]
    public int Spacing { get; set { field = Math.Clamp(value, 0, 16); PerformLayout(); } } = 6;

    /// <summary>Gets or sets optional preview content. Use an unparented control. Ownership transfers to the picker until removed.</summary>
    /// <exception cref="ArgumentException">Content is disposed, already attached or would form a cycle.</exception>
    [Browsable(false)]
    public Control? PreviewContent { get => previewContent; set => Replace(ref previewContent, ref previewVersion, value); }

    /// <summary>Gets or sets supplemental action content. Replaced content returns to its caller without disposal.</summary>
    /// <exception cref="ArgumentException">Content is disposed, already attached or would form a cycle.</exception>
    [Browsable(false)]
    public Control? ActionContent { get => actionContent; set => Replace(ref actionContent, ref actionVersion, value); }

    private Control? previewContent, actionContent;
    private readonly List<(Label Label, Button[] Buttons)> groups = [];
    internal bool Modal { get; set; }

    private int previewVersion, actionVersion;

    private void Replace(ref Control? slot, ref int generation, Control? next)
    {
        ObjectDisposedException.ThrowIf(!Alive, this);
        if (next == slot) { generation++; return; }
        if (next != null && (next.IsDisposed || next.Parent != null || next == this || next.Contains(this)))
            throw new ArgumentException("Supply a detached, live control.", nameof(next));
        int version = ++generation;
        var old = slot;
        slot = null;
        if (old?.Parent == body) body.Controls.Remove(old);
        // Remove callbacks may transfer the proposed content or assign a newer slot.
        if (!Alive || generation != version) return;
        if (next != null && !next.IsDisposed && !next.Disposing && next.Parent == null)
        {
            slot = next;
            try { body.Controls.Add(next); }
            catch (Exception failure)
            {
                if (generation == version && Alive && next.Parent == body)
                {
                    slot = null;
                    RunAll(failure, () => body.Controls.Remove(next));
                }
                throw;
            }
            finally
            {
                if (generation == version && (next.Parent != body || next.IsDisposed)) slot = null;
            }
        }
        if (Alive && generation == version) PerformLayout();
    }

    /// <summary>Adds a named row of preset buttons. Selecting a preset previews it until Apply.</summary>
    /// <param name="group">Nonblank group caption.</param>
    /// <param name="colors">One or more named colors copied in display order.</param>
    /// <exception cref="ArgumentException">The group or a name is blank or no colors were supplied.</exception>
    public void AddPresets(string group, params (string Name, SKColor Color)[] colors)
    {
        ObjectDisposedException.ThrowIf(!Alive, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(group);
        ArgumentNullException.ThrowIfNull(colors);
        if (colors.Length == 0 || colors.Any(item => string.IsNullOrWhiteSpace(item.Name)))
            throw new ArgumentException("Supply named colors.", nameof(colors));
        var caption = new Label { Text = group, AutoSize = false };
        var buttons = colors.Select(item =>
        {
            var button = new PickerButton { Preset = item.Color, Text = item.Name, AccessibleName = group + " " + item.Name };
            button.Style.Border.Bottom.Color = item.Color;
            button.Style.Border.Bottom.Width = 5;
            return button;
        }).ToArray();
        Control[] row = [caption, .. buttons];
        try
        {
            foreach (var child in row)
            {
                if (!Alive) break;
                body.Controls.Add(child);
                if (child.Parent != body || child.IsDisposed) break;
            }
        }
        catch (Exception failure)
        {
            RunAll(failure, Rollback);
            throw;
        }
        if (!Alive || row.Any(c => c.Parent != body || c.IsDisposed)) { Rollback(); return; }
        foreach (var button in buttons)
        {
            button.Click += PreviewPreset;
            WireInput(button);
        }
        groups.Add((caption, buttons));
        PerformLayout();

        void Rollback() => RunAll(row.Select(child => (Action)(() =>
        {
            RunAll(
                () => { if (!body.IsDisposed && child.Parent == body) body.Controls.Remove(child); },
                () => { if (!child.IsDisposed && child.Parent == null) child.Dispose(); });
        })).ToArray());
    }

    private void RefreshSections()
    {
        if (!ready || !Alive) return;
        Sync();
        if (Alive) PerformLayout();
    }

    /// <inheritdoc/>
    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (!ready) return;
        foreach (Control child in body.Controls)
            if (child != previewContent && child != actionContent) child.Font = Font;
        trigger.Font = Font;
        PerformLayout();
    }

    /// <inheritdoc/>
    protected internal override void OnThemeChanged(EventArgs e)
    {
        base.OnThemeChanged(e);
        PerformLayout();
    }

    /// <inheritdoc/>
    protected override void OnLayout(LayoutEventArgs e)
    {
        if (ready && Alive)
        {
            trigger.Visible = Compact;
            if (Alive && !viewport.IsDisposed) viewport.Visible = !Compact || popup != null;
            if (Alive && !body.IsDisposed) Arrange(popup?.Size ?? Size);
        }
        base.OnLayout(e);
    }

    private void Arrange(Size available)
    {
        int gap = Spacing;
        int font = Style.GetFontSize();
        int row = Math.Max(36, font * 2 + 8);
        int width = Math.Max(260, available.Width - 22 - 2 * gap);
        int y = gap;
        int order = 0;
        bool restore = false;
        body.SuspendLayout();
        try
        {
            void Place(Control child, bool show, int left, int top, int w, int h)
            {
                if (!Alive || child.IsDisposed || child.Parent != body) return;
                child.TabIndex = order++;
                if (!Alive || child.IsDisposed || child.Parent != body) return;
                if (!show && child.Focused) restore = true;
                child.Visible = show;
                if (show && Alive && !child.IsDisposed && child.Parent == body) child.Bounds = new(left, top, Math.Max(1, w), h);
            }

            void Row(params (Control Control, bool Show)[] items)
            {
                int count = items.Count(item => item.Show);
                int columns = Math.Min(count, Math.Max(1, width / Math.Max(88, font * 5)));
                int cell = (width + gap) / Math.Max(1, columns);
                int index = 0;
                foreach (var (control, show) in items)
                {
                    Place(control, show, gap + index * cell, y, cell - gap, row);
                    if (show && ++index == columns) { y += row + gap; index = 0; }
                }
                if (index > 0) y += row + gap;
            }

            more.Text = Expanded ? "Less" : "More";
            Row((previous, ShowPrevious), (current, ShowPreview), (fallback, ShowDefault), (more, ShowMore));
            if (previewContent != null) Row((previewContent, true));
            bool side = width >= Math.Max(570, font * 32) && (ShowSpectrum || ShowHue);
            int spectrumWidth = side ? width * 2 / 5 : width;
            int channelWidth = side ? width - spectrumWidth - gap : width;
            int start = y;
            void Spectrum()
            {
                int left = gap + (side && ChannelsFirst ? channelWidth + gap : 0);
                int height = side ? Math.Min(spectrumWidth, 300) : Math.Min(180, spectrumWidth);
                int hueWidth = UseHueRing ? Math.Min(height, spectrumWidth / (ShowSpectrum ? 2 : 1)) : row;
                int boxWidth = spectrumWidth - (ShowHue ? hueWidth + gap : 0);
                Place(box, ShowSpectrum, left, y, boxWidth, height);
                int hueLeft = left + (ShowSpectrum ? boxWidth + gap : (spectrumWidth - hueWidth) / 2);
                Place(hue, ShowHue && !UseHueRing, hueLeft, y, hueWidth, height);
                Place(ring, ShowHue && UseHueRing, hueLeft, y, hueWidth, height);
                if (ShowSpectrum || ShowHue) y += height + gap;
            }
            void Fields()
            {
                int left = gap + (side && !ChannelsFirst ? spectrumWidth + gap : 0);
                for (int i = 0; i < 8; i++)
                {
                    bool edit = i switch
                    {
                        < 3 => Expanded && ShowRgb,
                        < 6 => Expanded && ShowHsv,
                        6 => Expanded && AlphaEnabled && ShowAlphaInput,
                        _ => ShowHex
                    };
                    bool slide = Expanded && (i < 3 ? ShowChannelSliders : i == 6 && AlphaEnabled && ShowAlphaSlider);
                    int x = left + row;
                    int input = slide && edit ? Math.Min(channelWidth / 3, Math.Max(76, font * 4)) : channelWidth - row;
                    Place(labels[i], edit || slide, left, y, row, row);
                    Place(editors[i], edit, x, y, input, row);
                    if (i < 3 || i == 6)
                    {
                        if (edit) x += input + gap;
                        Place(tracks[i == 6 ? 3 : i], slide, x, y, left + channelWidth - x, row);
                    }
                    if (edit || slide) y += row + gap;
                }
            }
            if (ChannelsFirst) Fields(); else Spectrum();
            int end = y;
            if (side) y = start;
            if (ChannelsFirst) Spectrum(); else Fields();
            y = Math.Max(y, end);
            foreach (var group in groups)
            {
                Row((group.Label, Expanded));
                Row(group.Buttons.Select(button => ((Control)button, Expanded)).ToArray());
            }
            if (actionContent != null) Row((actionContent, true));
            Row((clear, AllowEmpty), (reset, !Modal), (apply, !Modal), (cancel, !Modal));
            if (Alive) body.Size = new(width + gap * 2, y);
        }
        finally { body.ResumeLayout(false); }
        if (Alive && restore) (more.CanSelect ? more : FirstTabStop())?.Select();
    }
}
