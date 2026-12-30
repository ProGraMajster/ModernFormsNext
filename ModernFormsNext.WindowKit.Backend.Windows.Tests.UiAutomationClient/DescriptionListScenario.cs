using System.Windows.Automation;

internal static class DescriptionListScenario
{
    internal static int Run(string handle)
    {
        var root = AutomationElement.FromHandle(new IntPtr(long.Parse(handle)));
        var list = root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, "media.details"))
            ?? throw new InvalidOperationException("Missing media record.");
        AutomationElement[] Fields() => list.FindAll(TreeScope.Children, Condition.TrueCondition)
            .Cast<AutomationElement>().ToArray();
        var before = Fields();
        string[] expected = ["Media details", "Duration", "Duration: 72.5 s", "Update Duration",
            "Status", "Status: Ready", "Credit", "Credit: —", "Source"];
        if (list.Current.ControlType != ControlType.Group || before[0].Current.ControlType != ControlType.Header ||
            !before.Take(expected.Length).Select(item => item.Current.Name).SequenceEqual(expected) ||
            before.Count(item => item.Current.Name.StartsWith("Copy ", StringComparison.Ordinal)) != 1 ||
            !before.Any(item => item.Current.Name == "Copy Source"))
            throw new InvalidOperationException("Incorrect header, reading order, label/value association or copy policy.");
        var action = before[3];
        action.SetFocus();
        if (!action.Current.HasKeyboardFocus) throw new InvalidOperationException("Action did not receive focus.");
        ((InvokePattern)action.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        if (!SpinWait.SpinUntil(() => Fields().Any(item => item.Current.Name == "Duration: 73.5 s"), 5000))
            throw new InvalidOperationException("Missing field update.");
        var after = Fields();
        if (after.Any(item => item.Current.Name == "Credit") || !action.Current.HasKeyboardFocus ||
            !after[3].GetRuntimeId().SequenceEqual(action.GetRuntimeId()))
            throw new InvalidOperationException("Removal or action identity failed.");
        Console.WriteLine("DescriptionList PASS");
        return 0;
    }
}
