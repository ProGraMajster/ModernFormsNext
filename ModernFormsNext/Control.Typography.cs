using System.ComponentModel;
using ModernFormsNext.Layout;
using SkiaSharp;

namespace ModernFormsNext;

public partial class Control
{
    private (double LineHeight, double LetterSpacing) lastThemeTextMetrics = (Theme.LineHeight, Theme.LetterSpacing);

    private void RefreshTypographyAfterThemeChange()
    {
        var current = (Theme.LineHeight, Theme.LetterSpacing);
        if (lastThemeTextMetrics == current) return;
        lastThemeTextMetrics = current;
        // Color-only theme changes retain the existing repaint-only path. A global typography
        // metric change additionally retires measurement caches and remeasures auto-sized text.
        OnPresentationContentMetricsChanged();
        if (IsDisposed || Disposing) return;
        LayoutTransaction.DoLayoutIf(AutoSize, Parent, this, PropertyNames.PreferredSize);
    }
    /// <summary>Gets or sets a local line-height multiplier for shared text measurement and painting.</summary>
    /// <remarks>
    /// Null uses the current style and theme; 1 uses the font's natural line height. Positive
    /// values through 16 must remain positive after conversion to Single. A change
    /// invalidates text layout, repaints and requests parent measurement when AutoSize is enabled.
    /// Set on the UI thread. RichTextBox, MarkdownEditor and custom text renderers retain their
    /// document-specific styling. This does not raise FontChanged because the font is unchanged.
    /// </remarks>
    /// <example><code>label.LineHeight = 1.4f;</code></example>
    [DefaultValue(null), Category("Appearance")]
    public double? LineHeight
    {
        get => Style.LineHeight;
        set
        {
            if (Style.LineHeight == value) return;
            Style.LineHeight = value;
            NotifyTypographyMetricsChanged();
        }
    }

    /// <summary>Gets or sets local additional character spacing in logical pixels.</summary>
    /// <remarks>
    /// Null uses the current style and theme. Zero preserves natural glyph advances; finite
    /// values from -1024 through 1024 are allowed. The shared shaping engine preserves ligatures, combining
    /// characters and bidirectional text. A change has the same layout and thread requirements
    /// as <see cref="LineHeight"/>. Character spacing is scaled once for the control's DPI.
    /// </remarks>
    /// <example><code>button.LetterSpacing = 0.5f;</code></example>
    [DefaultValue(null), Category("Appearance")]
    public double? LetterSpacing
    {
        get => Style.LetterSpacing;
        set
        {
            if (Style.LetterSpacing == value) return;
            Style.LetterSpacing = value;
            NotifyTypographyMetricsChanged();
        }
    }

    /// <summary>Gets or sets the underline color for already decorated text.</summary>
    /// <value>Null inherits from the parent style, ultimately using the run foreground.</value>
    /// <remarks>Set on the UI thread. Repaints without changing layout, font flags or selection.
    /// Disabled and high-contrast controls use native decoration paint. Applies to matching
    /// runs in shared text, rich editors and document text.</remarks>
    /// <example><code>
    /// label.Font = new Font("Segoe UI", 18, FontStyle.Underline);
    /// label.UnderlineColor = SKColors.Red;
    /// label.UnderlineThickness = 2;
    /// </code></example>
    [DefaultValue(null), Category("Appearance")]
    public SKColor? UnderlineColor
    {
        get => Style.UnderlineColor;
        set
        {
            if (Style.UnderlineColor == value) return;
            Style.UnderlineColor = value;
            InvalidateTextDecorations();
        }
    }

    /// <summary>Gets or sets the underline thickness in logical pixels for already decorated text.</summary>
    /// <value>Null inherits from the parent style, ultimately using the shaped font’s natural thickness. A non-null value must be finite, positive as a Single and at most 64.</value>
    /// <exception cref="ArgumentOutOfRangeException">The thickness is outside the supported range.</exception>
    /// <remarks>Set on the UI thread. Repaints without changing layout, font flags or selection.
    /// Disabled and high-contrast controls use native decoration paint. Applies to matching
    /// runs in shared text, rich editors and document text.</remarks>
    [DefaultValue(null), Category("Appearance")]
    public double? UnderlineThickness
    {
        get => Style.UnderlineThickness;
        set
        {
            if (Style.UnderlineThickness == value) return;
            Style.UnderlineThickness = value;
            InvalidateTextDecorations();
        }
    }

    /// <summary>Gets or sets the strikethrough color for already decorated text.</summary>
    /// <value>Null inherits from the parent style, ultimately using the run foreground.</value>
    /// <remarks>Set on the UI thread. Repaints without changing layout, font flags or selection.
    /// Disabled and high-contrast controls use native decoration paint. Applies to matching
    /// runs in shared text, rich editors and document text.</remarks>
    [DefaultValue(null), Category("Appearance")]
    public SKColor? StrikethroughColor
    {
        get => Style.StrikethroughColor;
        set
        {
            if (Style.StrikethroughColor == value) return;
            Style.StrikethroughColor = value;
            InvalidateTextDecorations();
        }
    }

    /// <summary>Gets or sets the strikethrough thickness in logical pixels for already decorated text.</summary>
    /// <value>Null inherits from the parent style, ultimately using the shaped font’s natural thickness. A non-null value must be finite, positive as a Single and at most 64.</value>
    /// <exception cref="ArgumentOutOfRangeException">The thickness is outside the supported range.</exception>
    /// <remarks>Set on the UI thread. Repaints without changing layout, font flags or selection.
    /// Disabled and high-contrast controls use native decoration paint. Applies to matching
    /// runs in shared text, rich editors and document text.</remarks>
    [DefaultValue(null), Category("Appearance")]
    public double? StrikethroughThickness
    {
        get => Style.StrikethroughThickness;
        set
        {
            if (Style.StrikethroughThickness == value) return;
            Style.StrikethroughThickness = value;
            InvalidateTextDecorations();
        }
    }

    internal virtual void InvalidateTextDecorations() => Invalidate();

    private void NotifyTypographyMetricsChanged()
    {
        OnPresentationContentMetricsChanged();
        if (IsDisposed || Disposing) return;
        LayoutTransaction.DoLayoutIf(AutoSize, Parent, this, PropertyNames.PreferredSize);
        Invalidate();
    }
}
