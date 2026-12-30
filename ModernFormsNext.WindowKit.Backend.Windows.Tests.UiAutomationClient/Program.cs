using System.Text.Json;
using System.Windows.Automation;

if (args.Length == 2 && args[0] == "--presentation") return PresentationLifetimeScenario.Run(args[1]);

if (args.Length == 2 && args[0] == "--grid-calendar") return GridCalendarScenario.Run(args[1]);

if (args.Length == 2 && args[0] == "--text") return TextScenario.Run(args[1]);

if (args.Length == 3 && args[0] == "--live-collection")
{
    var window = AutomationElement.FromHandle(new IntPtr(long.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture)));
    AutomationElement FindOrderControl(string id) => window.FindFirst(TreeScope.Descendants,
        new PropertyCondition(AutomationElement.AutomationIdProperty, "orders." + id)) ?? throw new InvalidOperationException(id);
    void CheckOrders(string state, int priority)
    {
        string actual = FindOrderControl("state").Current.Name;
        var selection = (SelectionPattern)FindOrderControl("list").GetCurrentPattern(SelectionPattern.Pattern);
        string name = selection.Current.GetSelection().Single().Current.Name;
        if (actual != args[2] + "/" + state || name != $"Order 1 • priority {priority}")
            throw new InvalidOperationException($"Unexpected selection {actual}, {name}");
    }
    void InvokeOrder(string id) => ((InvokePattern)FindOrderControl(id).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    CheckOrders("0/0/12", 1);
    InvokeOrder("sort");
    CheckOrders("11/11/12", 1);
    InvokeOrder("raise");
    CheckOrders("0/0/12", 21);
    InvokeOrder("batch");
    CheckOrders("0/0/12", 41);
    InvokeOrder("filter");
    CheckOrders("0/0/6", 41);
    InvokeOrder("clear");
    CheckOrders("0/0/6", 41);
    InvokeOrder("filter");
    CheckOrders("0/0/12", 41);
    Console.WriteLine("Live collection verified at DPI " + args[2]);
    return 0;
}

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
