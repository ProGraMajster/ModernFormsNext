using ModernFormsNext;
using ModernFormsNext.Designer.Layout;
using ModernFormsNext.Designer.Localization;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using SkiaSharp;

namespace ModernFormsNext.Designer.Panels;

internal sealed class ToolboxPanel : DesignerPanelBase
{
    private const int SearchTop = 36;
    private const int SearchHeight = 25;
    private const int RowHeight = 26;

    private readonly DesignerCommandService commands;
    private readonly ModernFormsDesignerOptions options;
    private IReadOnlyList<DesignerToolboxItem> items;
    private readonly DesignerSession state;
    private readonly Button refreshButton;
    private readonly List<ToolboxRow> rows = [];
    private readonly TextBox searchBox;
    private readonly string searchPlaceholder;
    private int scrollOffset;

    public ToolboxPanel(
        DesignerSession state,
        DesignerCommandService commands,
        ModernFormsDesignerOptions options,
        string title = "Toolbox",
        string searchText = "Search Toolbox")
        : base(title)
    {
        this.commands = commands;
        this.state = state;
        this.options = options;
        searchPlaceholder = searchText;
        items = new DesignerToolboxService().GetItems(state.ProjectUserControls);
        state.ToolboxChanged += OnToolboxChanged;
        refreshButton = Controls.Add(new Button
        {
            Name = "RefreshToolbox",
            Text = DesignerText.Get("RefreshToolbox", options.Language), Left = 170, Top = SearchTop, Width = 76, Height = SearchHeight
        });
        ApplyPanelInputStyle(refreshButton);
        refreshButton.Click += (_, _) => state.RefreshToolbox();

        searchBox = Controls.Add(new TextBox
        {
            Left = 8,
            Top = SearchTop,
            Width = 240,
            Height = SearchHeight,
            Placeholder = searchText
        });
        ApplyPanelInputStyle(searchBox);

        searchBox.TextChanged += (_, _) =>
        {
            scrollOffset = 0;
            Invalidate();
        };

        searchBox.Visible = options.ShowToolboxSearch;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        var logicalPoint = DesignerDpiCoordinateConverter.DeviceToLogicalPoint(e.X, e.Y, Scaling);

        if (logicalPoint.Y < ListTop)
            return;

        var index = rows.FindIndex(row => logicalPoint.Y >= row.Top && logicalPoint.Y < row.Top + RowHeight);

        if (index < 0)
            return;

        var item = rows[index].Item;

        if (item is null)
            return;

        if (item.IsComponent)
            commands.AddComponentType(item.TypeName);
        else
            commands.AddControlType(item.TypeName);

        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);

        var contentHeight = rows.Count * RowHeight;
        var viewportHeight = Math.Max(1, Height - ListTop);
        var maxOffset = Math.Max(0, contentHeight - viewportHeight);
        var delta = e.Delta.Y == 0 ? 0 : -Math.Sign(e.Delta.Y) * (RowHeight * 3);
        scrollOffset = Math.Clamp(scrollOffset + delta, 0, maxOffset);
        Invalidate();
    }

    protected override void OnPaintContent(PaintEventArgs e)
    {
        searchBox.Visible = options.ShowToolboxSearch;
        if (searchBox.Visible)
            searchBox.SetBounds(8, SearchTop, Math.Max(1, Width - 100), SearchHeight);
        refreshButton.SetBounds(Math.Max(8, Width - 84), SearchTop, 76, SearchHeight);
        rows.Clear();

        var filter = GetFilterText();
        var y = ListTop - scrollOffset;
        var groupedItems = items
            .Where(item => MatchesFilter(item, filter))
            .GroupBy(item => item.Category)
            .OrderBy(group => GetCategoryRank(group.Key))
            .ThenBy(group => group.Key, StringComparer.Ordinal);

        foreach (var group in groupedItems)
        {
            rows.Add(new ToolboxRow(null, y));
            DrawRowText(e, group.Key, 18, y, DesignerColors.Text);
            y += RowHeight;

            foreach (var item in group)
            {
                rows.Add(new ToolboxRow(item, y));

                if (IsRowVisible(y))
                {
                    e.Canvas.DrawText(
                        GetGlyph(item),
                        Theme.UIFont,
                        e.LogicalToDeviceUnits(Theme.FontSize),
                        new System.Drawing.Rectangle(e.LogicalToDeviceUnits(24), e.LogicalToDeviceUnits(y), e.LogicalToDeviceUnits(22), e.LogicalToDeviceUnits(RowHeight)),
                        item.IsComponent ? DesignerColors.MutedText : DesignerColors.Text,
                        ContentAlignment.MiddleCenter);
                }

                DrawRowText(e, item.DisplayName, 50, y, item.IsComponent ? DesignerColors.MutedText : DesignerColors.Text);
                y += RowHeight;
            }
        }

        DrawScrollHint(e);
    }

    private string GetFilterText()
    {
        var text = searchBox.Text?.Trim() ?? string.Empty;
        return !options.ShowToolboxSearch || text.Equals(searchPlaceholder, StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : text;
    }

    private static bool MatchesFilter(DesignerToolboxItem item, string filter)
        => string.IsNullOrWhiteSpace(filter)
        || item.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase)
        || item.TypeName.Contains(filter, StringComparison.OrdinalIgnoreCase)
        || item.Category.Contains(filter, StringComparison.OrdinalIgnoreCase);

    private static int GetCategoryRank(string category)
        => category switch
        {
            "Common" => 0,
            "Containers" => 1,
            "Components" => 2,
            _ => 10
        };

    private void DrawRowText(PaintEventArgs e, string text, int x, int y, SKColor color)
    {
        if (!IsRowVisible(y))
            return;

        e.Canvas.DrawText(
            text,
            Theme.UIFont,
            e.LogicalToDeviceUnits(Theme.FontSize),
            new System.Drawing.Rectangle(e.LogicalToDeviceUnits(x), e.LogicalToDeviceUnits(y), e.LogicalToDeviceUnits(Math.Max(1, Width - x - 8)), e.LogicalToDeviceUnits(RowHeight)),
            color,
            ContentAlignment.MiddleLeft,
            maxLines: 1,
            ellipsis: true);
    }

    private bool IsRowVisible(int y)
        => y + RowHeight >= ListTop && y <= Height;

    private void DrawScrollHint(PaintEventArgs e)
    {
        var contentHeight = rows.Count * RowHeight;
        var viewportHeight = Math.Max(1, Height - ListTop);

        if (contentHeight <= viewportHeight)
            return;

        var trackTop = ListTop;
        var trackHeight = Math.Max(1, Height - ListTop - 4);
        var thumbHeight = Math.Max(24, trackHeight * viewportHeight / contentHeight);
        var maxOffset = Math.Max(1, contentHeight - viewportHeight);
        var thumbTop = trackTop + ((trackHeight - thumbHeight) * scrollOffset / maxOffset);
        e.Canvas.FillRectangle(Math.Max(0, Width - 5), thumbTop, 3, thumbHeight, DesignerColors.MutedText);
    }

    private static string GetGlyph(DesignerToolboxItem item)
        => item.TypeName switch
        {
            "Panel" => "[]",
            "Button" or "RepeatButton" => "ab",
            "Label" => "A",
            "TextBox" => "[]",
            "RichTextBox" => "rt",
            "CheckBox" => "x",
            "CheckedListBox" => "x#",
            "RadioButton" => "o",
            "ComboBox" => "v",
            "ListBox" => "#",
            "TreeView" => "+",
            "TabControl" => "T",
            "ToolTip" => "?",
            _ => item.IsComponent ? "*" : "+"
        };

    private int ListTop => SearchTop + SearchHeight + 11;

    private void OnToolboxChanged(object? sender, EventArgs e)
    {
        items = new DesignerToolboxService().GetItems(state.ProjectUserControls);
        scrollOffset = 0;
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) state.ToolboxChanged -= OnToolboxChanged;
        base.Dispose(disposing);
    }

    private sealed record ToolboxRow(DesignerToolboxItem? Item, int Top);
}
