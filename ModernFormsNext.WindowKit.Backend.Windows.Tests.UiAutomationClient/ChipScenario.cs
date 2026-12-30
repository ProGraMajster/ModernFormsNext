using System.Windows.Automation;

internal static class ChipScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle, System.Globalization.CultureInfo.InvariantCulture)));
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id)) ?? throw new InvalidOperationException(id);
        var body = Find("chip.body");
        var close = body.FindFirst(TreeScope.Children,
            new PropertyCondition(AutomationElement.NameProperty, "Remove Assigned to me"));
        if (close is null || close.Current.ControlType != ControlType.Button || body.Current.ControlType != ControlType.Button ||
            close.Current.BoundingRectangle.IsEmpty || close.Current.BoundingRectangle.Width >= body.Current.BoundingRectangle.Width)
            throw new InvalidOperationException("Separate remove button was unavailable.");
        var counts = Find("chip.counts");
        void Expect(string expected)
        {
            if (!SpinWait.SpinUntil(() => counts.Current.Name == expected, TimeSpan.FromSeconds(3)))
                throw new InvalidOperationException($"Expected {expected}, observed {counts.Current.Name}.");
        }
        Expect("actions=2 closes=2");
        ((InvokePattern)close.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Expect("actions=2 closes=3");
        ((InvokePattern)body.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Expect("actions=3 closes=3");
        Console.WriteLine("CHIP_UIA_OK");
        return 0;
    }
}
