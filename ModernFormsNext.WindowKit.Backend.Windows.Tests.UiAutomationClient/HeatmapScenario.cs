using System.Windows.Automation;

internal static class HeatmapScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        var calendar = root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, "gallery.heatmap"));
        if (calendar is null || calendar.Current.ControlType != ControlType.Calendar) return 1;
        var grid = (GridPattern)calendar.GetCurrentPattern(GridPattern.Pattern);
        if (grid.Current.RowCount != 7) return 2;
        var missing = grid.GetItem(0, 0);
        var zero = grid.GetItem(1, 0);
        if (!missing.Current.Name.EndsWith("No data", StringComparison.Ordinal)
            || !zero.Current.Name.EndsWith(" — 0", StringComparison.Ordinal)) return 3;
        if (!((SelectionItemPattern)zero.GetCurrentPattern(SelectionItemPattern.Pattern)).Current.IsSelected) return 4;
        var third = grid.GetItem(2, 0);
        if (third.Current.BoundingRectangle.IsEmpty || third.Current.IsOffscreen) return 5;
        ((InvokePattern)third.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        return ((SelectionItemPattern)third.GetCurrentPattern(SelectionItemPattern.Pattern)).Current.IsSelected ? 0 : 6;
    }
}
