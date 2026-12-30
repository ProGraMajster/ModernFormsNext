using System.Text.Json;
using System.Windows.Automation;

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
var card = root.FindFirst(TreeScope.Descendants,
    new PropertyCondition(AutomationElement.AutomationIdProperty, "uia.card"));
if (card is null || card.Current.ControlType != ControlType.Button || card.Current.Name != "Card action")
    return 6;
var footer = card.FindFirst(TreeScope.Descendants,
    new PropertyCondition(AutomationElement.AutomationIdProperty, "uia.card.footer"));
if (footer is null || footer.Current.ControlType != ControlType.Button)
    return 7;
((InvokePattern)card.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
((InvokePattern)footer.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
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
