using System.Windows.Automation;

internal static class TimelineScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        var ruler = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "timeline.seek"))
            ?? throw new InvalidOperationException("No timeline slider.");
        if (ruler.Current.ControlType != ControlType.Slider || !ruler.Current.HasKeyboardFocus) return 3;
        var range = (RangeValuePattern)ruler.GetCurrentPattern(RangeValuePattern.Pattern);
        if (range.Current.IsReadOnly || range.Current.Minimum != 0 || range.Current.Maximum != 1200000000
            || range.Current.Value != 100000000) return 4;
        range.SetValue(123456789);
        if (range.Current.Value != 123456789) return 5;
        AutomationElement Part(string name) => ruler.FindFirst(TreeScope.Children,
            new PropertyCondition(AutomationElement.NameProperty, name)) ?? throw new InvalidOperationException("Missing " + name);
        var start = (RangeValuePattern)Part("Trim start").GetCurrentPattern(RangeValuePattern.Pattern);
        var end = (RangeValuePattern)Part("Trim end").GetCurrentPattern(RangeValuePattern.Pattern);
        if (start.Current.Value != 100000000 || end.Current.Value != 800000000) return 6;
        start.SetValue(120000000);
        end.SetValue(780000000);
        if (start.Current.Value != 120000000 || end.Current.Value != 780000000 || range.Current.Value != 123456789) return 7;
        void Invoke(string name) => ((InvokePattern)Part(name).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Invoke("Next marker");
        if (range.Current.Value != 150000000) return 8;
        Invoke("Next marker");
        if (range.Current.Value != 450000000) return 9;
        Invoke("Previous marker");
        if (range.Current.Value != 150000000) return 10;
        Console.WriteLine("Timeline RangeValue PASS");
        return 0;
    }
}
