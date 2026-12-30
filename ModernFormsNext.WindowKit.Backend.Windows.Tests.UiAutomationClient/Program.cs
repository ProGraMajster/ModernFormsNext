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

AutomationElement Indicator(string id) => root.FindFirst(TreeScope.Descendants,
    new PropertyCondition(AutomationElement.AutomationIdProperty, id))
    ?? throw new InvalidOperationException("Missing indicator: " + id);
var battery = Indicator("uia.telemetry.power");
var signal = Indicator("uia.telemetry.link");
var power = (RangeValuePattern)battery.GetCurrentPattern(RangeValuePattern.Pattern);
var description = (ValuePattern)battery.GetCurrentPattern(ValuePattern.Pattern);
if (battery.Current.Name != "Peripheral battery" || battery.Current.ControlType != ControlType.ProgressBar
    || battery.Current.IsKeyboardFocusable || battery.TryGetCurrentPattern(InvokePattern.Pattern, out _)
    || !power.Current.IsReadOnly || power.Current.Value != 12 || power.Current.Minimum != 0 || power.Current.Maximum != 100
    || !description.Current.IsReadOnly || !description.Current.Value.Contains("low battery")
    || description.Current.Value.Contains("charging") || signal.Current.Name != "Signal"
    || signal.TryGetCurrentPattern(RangeValuePattern.Pattern, out _)
    || ((ValuePattern)signal.GetCurrentPattern(ValuePattern.Pattern)).Current.Value != "Unknown")
    throw new InvalidOperationException("Unexpected initial telemetry semantics.");

static bool Denied(Action action)
{
    try { action(); return false; }
    catch (Exception error) when (error is InvalidOperationException or ElementNotAvailableException
        or System.Runtime.InteropServices.COMException) { return true; }
}
if (!Denied(() => description.SetValue("30")) || !Denied(() => power.SetValue(30)) || power.Current.Value != 12)
    throw new InvalidOperationException("A telemetry write was accepted.");

using var chargingChanged = new ManualResetEventSlim();
AutomationPropertyChangedEventHandler onCharging = (_, e) =>
{
    if (e.Property == ValuePattern.ValueProperty && e.NewValue is string text && text.Contains("charging"))
        chargingChanged.Set();
};
Automation.AddAutomationPropertyChangedEventHandler(battery, TreeScope.Element, onCharging, ValuePattern.ValueProperty);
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
    if (!chargingChanged.Wait(TimeSpan.FromSeconds(5)) || !description.Current.Value.Contains("charging")
        || ((RangeValuePattern)signal.GetCurrentPattern(RangeValuePattern.Pattern)).Current.Value != 0)
        throw new InvalidOperationException("Missing charging change or zero range.");
    nameEventReceived = nameChanged.Wait(TimeSpan.FromSeconds(5));
}
finally
{
    Automation.RemoveAutomationPropertyChangedEventHandler(root, onNameChanged);
    Automation.RemoveAutomationPropertyChangedEventHandler(battery, onCharging);
}
var connection = (InvokePattern)Indicator("uia.telemetry.toggle").GetCurrentPattern(InvokePattern.Pattern);
connection.Invoke();
if (description.Current.Value != "Disconnected")
    throw new InvalidOperationException("The retained description did not report disconnection.");
if (battery.TryGetCurrentPattern(RangeValuePattern.Pattern, out _))
    throw new InvalidOperationException("A disconnected indicator still offered RangeValuePattern.");
// RangeValuePattern.Current.Value asks the element for a property with schema defaults.
// Suppress that fallback to distinguish the absent reading from a real zero.
if (!ReferenceEquals(battery.GetCurrentPropertyValue(RangeValuePattern.ValueProperty, true), AutomationElement.NotSupported))
    throw new InvalidOperationException("The provider returned a numeric property while disconnected.");
if (!Equals(signal.GetCurrentPropertyValue(RangeValuePattern.ValueProperty, true), 0d))
    throw new InvalidOperationException("A real zero was missing from the raw signal range.");
if (!Denied(() => power.SetValue(40)))
    throw new InvalidOperationException("The retained range allowed a write while disconnected.");
connection.Invoke();
if (((RangeValuePattern)battery.GetCurrentPattern(RangeValuePattern.Pattern)).Current.Value != 83 || power.Current.Value != 83
    || description.Current.Value.Contains("charging") || description.Current.Value.Contains("low battery"))
    throw new InvalidOperationException("The restored range or flags were stale.");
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
