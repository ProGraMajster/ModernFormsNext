using System.Windows.Automation;

internal static class DecorationScenario
{
    internal static int Run(string handle, int dpi)
    {
        var root = AutomationElement.FromHandle(new nint(long.Parse(handle)));
        AutomationElementCollection Find(string id) => root.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id));
        if (Find("alias.help").Count != 1 || Find("alias.marker").Count != 0)
            throw new InvalidOperationException("Unexpected number of exposed decorations.");
        var help = Find("alias.help")[0];
        var field = Find("alias")[0];
        var bounds = help.Current.BoundingRectangle;
        var owner = field.Current.BoundingRectangle;
        double scale = dpi / 96d;
        if (help.Current.Name != "Show alias help" || help.Current.IsOffscreen ||
            Math.Abs(bounds.Width - 44 * scale) > 1 || Math.Abs(bounds.Height - 40 * scale) > 1 ||
            Math.Abs(owner.Right - bounds.Right - 24 * scale) > 1)
            throw new InvalidOperationException($"Unexpected help geometry at {dpi} DPI: {owner}, {bounds}.");
        var invoke = (InvokePattern)help.GetCurrentPattern(InvokePattern.Pattern);
        foreach (string expected in new[] { "Hide alias help", "Show alias help" })
        {
            invoke.Invoke();
            if (!SpinWait.SpinUntil(() => help.Current.Name == expected, TimeSpan.FromSeconds(5)))
                throw new InvalidOperationException("Invoke did not toggle the information panel.");
        }
        Console.WriteLine($"Gallery decorations passed at {dpi} DPI");
        return 0;
    }
}
