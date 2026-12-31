using System.Windows.Automation;

internal static class KnobScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        RangeValuePattern Pattern(string style)
        {
            var element = root.FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.AutomationIdProperty, "gallery.knob." + style));
            if (element?.Current.ControlType != ControlType.Slider) throw new InvalidOperationException("Missing rotary slider.");
            return (RangeValuePattern)element.GetCurrentPattern(RangeValuePattern.Pattern);
        }

        var arc = Pattern("Arc");
        var dial = Pattern("Dial");
        if (arc.Current.IsReadOnly || arc.Current.Minimum != 0 || arc.Current.Maximum != 120 ||
            arc.Current.SmallChange != .5 || arc.Current.LargeChange != 10 || arc.Current.Value != 0) return 2;
        arc.SetValue(61.25);
        if (arc.Current.Value != 61.25 || !dial.Current.IsReadOnly) return 3;
        try { dial.SetValue(15); return 4; }
        catch (InvalidOperationException) { }
        return dial.Current.Value == 0 ? 0 : 5;
    }
}
