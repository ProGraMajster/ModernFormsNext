using System.Windows.Automation;

internal static class DropDownButtonScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id)) ?? throw new InvalidOperationException("Missing " + id);
        var page = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, "DropDownButton"))
            ?? throw new InvalidOperationException("Gallery has no DropDownButton page.");
        ((SelectionItemPattern)page.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        foreach (string id in new[] { "send.text", "send.icon" })
        {
            var button = Find(id);
            if (string.IsNullOrWhiteSpace(button.Current.Name) || button.Current.ControlType != ControlType.Button ||
                button.TryGetCurrentPattern(InvokePattern.Pattern, out _))
                throw new InvalidOperationException("Expected a named menu button without primary invocation.");
            var pattern = (ExpandCollapsePattern)button.GetCurrentPattern(ExpandCollapsePattern.Pattern);
            pattern.Expand();
            if (pattern.Current.ExpandCollapseState != ExpandCollapseState.Expanded)
                throw new InvalidOperationException("Gallery menu failed to expand.");
            pattern.Collapse();
            if (pattern.Current.ExpandCollapseState != ExpandCollapseState.Collapsed)
                throw new InvalidOperationException("Gallery menu failed to collapse.");
            ((InvokePattern)Find("send.theme").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        }
        if (Find("send.status").Current.Name != "Choose a channel")
            throw new InvalidOperationException("Expansion ran an action.");
        Console.WriteLine("Gallery expansion passed");
        return 0;
    }
}
