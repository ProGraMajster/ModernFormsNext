using System.Windows.Automation;

internal static class DotMatrixScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle, System.Globalization.CultureInfo.InvariantCulture)));
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id))
            ?? throw new InvalidOperationException("Missing " + id);
        var reading = Find("matrix.reading");
        var value = (ValuePattern)reading.GetCurrentPattern(ValuePattern.Pattern);
        bool Passive(string text) => reading.Current.ControlType == ControlType.Text &&
            !reading.Current.IsKeyboardFocusable && !reading.Current.BoundingRectangle.IsEmpty &&
            reading.Current.Name == text && value.Current.IsReadOnly && value.Current.Value == text &&
            !reading.TryGetCurrentPattern(InvokePattern.Pattern, out _) &&
            !reading.TryGetCurrentPattern(TogglePattern.Pattern, out _);
        if (!Passive("-1.25 שלום 😀")) return 3;
        ((InvokePattern)Find("matrix.advance").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        return SpinWait.SpinUntil(() => Passive("+2,50 ع"), TimeSpan.FromSeconds(5)) ? 0 : 4;
    }
}
