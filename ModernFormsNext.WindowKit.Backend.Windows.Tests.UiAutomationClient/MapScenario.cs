using System.Windows.Automation;

internal static class MapScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id)) ?? throw new InvalidOperationException("Missing " + id);
        void Invoke(string id) => ((InvokePattern)Find(id).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        if (Find("place").Current.Name != "Dock") return 2;
        Invoke("Fit pins");
        if (!SpinWait.SpinUntil(() =>
        {
            var dock = Find("dock").Current.BoundingRectangle;
            var bay = Find("bay").Current.BoundingRectangle;
            var map = Find("route").Current.BoundingRectangle;
            return !dock.IsEmpty && !bay.IsEmpty && !map.IsEmpty && dock.Right < bay.Left
                && bay.Left - dock.Right > map.Width * .55;
        }, TimeSpan.FromSeconds(4))) return 3;
        if (Find("bay").Current.Name != "Bay") return 4;
        Invoke("bay");
        if (!SpinWait.SpinUntil(() => Find("place").Current.Name == "Bay", TimeSpan.FromSeconds(4))) return 5;
        Console.WriteLine("MAP:PASS");
        return 0;
    }
}
