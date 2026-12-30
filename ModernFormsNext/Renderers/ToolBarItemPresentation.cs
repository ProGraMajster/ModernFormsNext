using System;
using System.Drawing;

namespace ModernFormsNext.Renderers;

// Both surfaces use the logical bar's typography and the rendering host's device scale.
internal static class ToolBarItemPresentation
{
    private static (int Leading, int Trailing) Insets(MenuBase host, MenuItem item)
    {
        var padding = host.LogicalToDeviceUnits(item.Padding);
        int leading = Math.Max(padding.Left, host.LogicalToDeviceUnits(8));
        int trailing = Math.Max(padding.Right, host.LogicalToDeviceUnits(8));
        if (item.Image != null || host is MenuDropDown) leading += host.LogicalToDeviceUnits(24);
        // Reserve the arrow before the first projection has populated More.
        if (item.HasItems || (host is ToolBar bar && bar.IsMore(item))) trailing += host.LogicalToDeviceUnits(16);
        return (leading, trailing);
    }

    internal static Size Measure(MenuBase host, MenuItem item)
    {
        var style = (host as ToolBar ?? item.Toolbar!).CurrentStyle;
        var text = TextMeasurer.CreateTextBlock(item.Text, style.GetFont(), host.LogicalToDeviceUnits(style.GetFontSize()),
            new Size(int.MaxValue, int.MaxValue), maxLines: 1, fontStyle: style.GetFontStyle(),
            lineHeight: style.GetLineHeight(), letterSpacing: style.GetLetterSpacing() * host.Scaling);
        var (leading, trailing) = Insets(host, item);
        return new Size((int)Math.Ceiling(text.MeasuredWidth) + leading + trailing,
            Math.Max(host.LogicalToDeviceUnits(28), (int)Math.Ceiling(text.MeasuredHeight) +
                host.LogicalToDeviceUnits(Math.Max(8, item.Padding.Vertical))));
    }

    internal static void Draw(MenuBase host, MenuItem item, PaintEventArgs e)
    {
        var bar = host as ToolBar ?? item.Toolbar!;
        var style = bar.CurrentStyle;
        var rect = item.Bounds;
        if (rect.Width <= 0 || rect.Height <= 0) return;
        bool rtl = bar.RightToLeft == RightToLeft.Yes;
        bool focus = bar.KeyboardItem == item;
        var color = item.Enabled ? Theme.ForegroundColor : Theme.ForegroundDisabledColor;
        e.Canvas.FillRectangle(rect, focus || item.Hovered || item.IsDropDownOpened || item.Checked
            ? Theme.ControlHighlightLowColor : host is ToolBar ? Theme.BackgroundColor : Theme.ControlLowColor);
        if (focus || item.Checked)
            e.Canvas.DrawRectangle(Rectangle.Inflate(rect, -1, -1), color, e.LogicalToDeviceUnits(1));
        var (leading, trailing) = Insets(host, item);
        int size = e.LogicalToDeviceUnits(style.GetFontSize());
        if (bar.IsMore(item) && rect.Width < Measure(host, item).Width) {
            e.Canvas.DrawText("…", style.GetFont(), size, rect, color, ContentAlignment.MiddleCenter);
            return;
        }
        int icon = e.LogicalToDeviceUnits(20);
        int inset = e.LogicalToDeviceUnits(6);
        var image = new Rectangle(rtl ? rect.Right - inset - icon : rect.Left + inset,
            rect.Top + (rect.Height - icon) / 2, icon, icon);
        if (item.Image != null) e.Canvas.DrawBitmap(item.Image, image, !item.Enabled);
        else if (host is MenuDropDown && item.Checked)
            e.Canvas.DrawText("✓", style.GetFont(), icon, image, color, ContentAlignment.MiddleCenter);

        var caption = new Rectangle(rect.Left + (rtl ? trailing : leading), rect.Top,
            Math.Max(0, rect.Width - leading - trailing), rect.Height);
        e.Canvas.DrawTextCore(item.Text, style.GetFont(), size, caption, color,
            rtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft, maxLines: 1, ellipsis: true,
            fontStyle: style.GetFontStyle(), lineHeight: style.GetLineHeight(),
            letterSpacing: style.GetLetterSpacing() * host.Scaling);
        if (item.HasItems) {
            int arrow = e.LogicalToDeviceUnits(16);
            var area = new Rectangle(rtl ? rect.Left + inset : rect.Right - inset - arrow,
                rect.Top + (rect.Height - arrow) / 2, arrow, arrow);
            ControlPaint.DrawArrowGlyph(e, area, color, host is ToolBar ? ArrowDirection.Down :
                rtl ? ArrowDirection.Left : ArrowDirection.Right);
        }
    }
}
