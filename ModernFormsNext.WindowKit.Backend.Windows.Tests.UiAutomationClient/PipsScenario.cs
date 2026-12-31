using System.Windows.Automation;

internal static class PipsScenario
{
    internal static int Run(string handle, int percent)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id)) ?? throw new InvalidOperationException(id);
        var pager = Find("pips");
        var children = pager.FindAll(TreeScope.Children, Condition.TrueCondition);
        if (children.Count != 5) throw new InvalidOperationException($"Unexpected child count {children.Count}");
        var page = children[3];
        var ordinal = page.GetCurrentPropertyValue(AutomationElement.PositionInSetProperty);
        var count = page.GetCurrentPropertyValue(AutomationElement.SizeOfSetProperty);
        if (page.Current.Name != "Page 5001 of 10000" || !Equals(ordinal, 5001) || !Equals(count, 10000) ||
            Math.Abs(page.Current.BoundingRectangle.Width - 44 * percent / 100d) > 1)
            throw new InvalidOperationException($"Unexpected page metadata or bounds: {page.Current.Name} {ordinal}/{count} {page.Current.BoundingRectangle}");
        ((InvokePattern)page.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        if (!SpinWait.SpinUntil(() => Find("result").Current.Name == "5000/1", TimeSpan.FromSeconds(4)))
            throw new InvalidOperationException("The requested page did not commit exactly once.");
        Console.WriteLine("PIPS-PASS");
        return 0;
    }
}
