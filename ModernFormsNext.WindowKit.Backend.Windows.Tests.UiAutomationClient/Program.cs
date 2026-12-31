using System.Text.Json;
using System.Windows.Automation;

if (args.Length == 2 && args[0] == "--marquee")
{
    var gallery = AutomationElement.FromHandle(new IntPtr(long.Parse(args[1])));
    AutomationElement FindStatusPart(string id) => gallery.FindFirst(TreeScope.Descendants,
        new PropertyCondition(AutomationElement.AutomationIdProperty, "marquee." + id))
        ?? throw new InvalidOperationException("Missing Gallery element " + id);
    var status = FindStatusPart("status");
    const string expected = "Platform 4 • Regional train to Gdańsk departs at 10:45";
    if (status.Current.ControlType != ControlType.Text || status.Current.Name != expected) return 10;
    int[] identity = status.GetRuntimeId();
    var stationary = FindStatusPart("reading");
    ((InvokePattern)FindStatusPart("read").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    if (!SpinWait.SpinUntil(() => stationary.Current.Name == expected, TimeSpan.FromSeconds(5))) return 11;
    ((InvokePattern)FindStatusPart("reverse").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    ((InvokePattern)FindStatusPart("play").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    if (status.Current.Name != expected || !identity.SequenceEqual(FindStatusPart("status").GetRuntimeId())) return 12;
    Console.WriteLine("MARQUEE:PASS");
    return 0;
}

if (args.Length == 2 && args[0] == "--presentation") return PresentationLifetimeScenario.Run(args[1]);

if (args.Length == 2 && args[0] == "--grid-calendar") return GridCalendarScenario.Run(args[1]);

if (args.Length == 2 && args[0] == "--text") return TextScenario.Run(args[1]);

if (args.Length == 2 && args[0] == "--scroll") return ScrollScenario.Run(args[1]);

if (args.Length != 1 || !long.TryParse(args[0], out long rawHandle) || rawHandle == 0)
    return 2;

AutomationElement root = AutomationElement.FromHandle(new IntPtr(rawHandle));
AutomationElement? button = root.FindFirst(
    TreeScope.Descendants,
    new PropertyCondition(AutomationElement.AutomationIdProperty, "uia.integration.invoke"));

if (button is null)
{
    Console.Error.WriteLine($"Root: name='{root.Current.Name}', frameworkId='{root.Current.FrameworkId}', controlType={root.Current.ControlType.Id}");
    AutomationElement? candidate = TreeWalker.RawViewWalker.GetFirstChild(root);
    while (candidate is not null)
    {
        Console.Error.WriteLine(
            $"Child: name='{candidate.Current.Name}', automationId='{candidate.Current.AutomationId}', controlType={candidate.Current.ControlType.Id}");
        candidate = TreeWalker.RawViewWalker.GetNextSibling(candidate);
    }

    return 3;
}

string rootNameBeforeInvoke = root.Current.Name;
AutomationElement? disabledButton = root.FindFirst(
    TreeScope.Descendants,
    new PropertyCondition(AutomationElement.AutomationIdProperty, "uia.integration.disabled-command"));
if (disabledButton is null)
    return 5;
string buttonName = button.Current.Name;
string automationId = button.Current.AutomationId;
int rootControlType = root.Current.ControlType.Id;
int buttonControlType = button.Current.ControlType.Id;
object pattern = button.GetCurrentPattern(InvokePattern.Pattern);
if (pattern is not InvokePattern invokePattern)
    return 4;

using var nameChanged = new ManualResetEventSlim();
AutomationPropertyChangedEventHandler onNameChanged = (_, e) =>
{
    if (e.Property == AutomationElement.NameProperty && Equals(e.NewValue, "ModernFormsNext UIA action invoked"))
        nameChanged.Set();
};
Automation.AddAutomationPropertyChangedEventHandler(root, TreeScope.Element, onNameChanged, AutomationElement.NameProperty);
bool nameEventReceived;
try
{
    invokePattern.Invoke();
    nameEventReceived = nameChanged.Wait(TimeSpan.FromSeconds(5));
}
finally { Automation.RemoveAutomationPropertyChangedEventHandler(root, onNameChanged); }
button.SetFocus();

var result = new
{
    RootNameBeforeInvoke = rootNameBeforeInvoke,
    RootNameAfterInvoke = root.Current.Name,
    ButtonName = buttonName,
    AutomationId = automationId,
    RootControlType = rootControlType,
    ButtonControlType = buttonControlType,
    DisabledCommandIsEnabled = disabledButton.Current.IsEnabled,
    HasKeyboardFocus = button.Current.HasKeyboardFocus,
    NameEventReceived = nameEventReceived
};

Console.WriteLine(JsonSerializer.Serialize(result));
return 0;
