using System.Diagnostics;
using System.Text.Json;
using ModernFormsNext;
using ModernFormsNext.Animations;
using SkiaSharp;

var types = new Dictionary<string, Type>(StringComparer.Ordinal)
{
    ["Button"] = typeof(Button),
    ["Label"] = typeof(Label)
};
const string source = """
    * { color: #ffd700; }
    Button.primary { background-color: #ff8000; }
    Button.primary { background-color: #000080; }
    .primary.compact { background-color: #800080; }
    Label.primary.compact { background-color: #ff0000; }
    """;
using var button = new Button { StyleRules = CssColorRules.Compile(source, types) };
button.SetStyleClass("primary", true);
Require(button.BackColor == SKColors.Navy && button.ForeColor == SKColors.Gold, "Rule order or independent color resolution changed.");
button.SetStyleClass("compact", true);
Require(button.BackColor == SKColors.Purple, "Higher class specificity did not win.");
button.BackColor = SKColors.Black;
button.SetStyleClass("compact", false);
Require(button.BackColor == SKColors.Black, "Class membership overtook a local value.");
button.Style.BackgroundColor = null;
Require(button.BackColor == SKColors.Navy, "Clearing a local value did not reveal the selector.");
button.StyleDisabled.BackgroundColor = SKColors.Orange;
button.Enabled = false;
button.SetStyleClass("compact", true);
Require(button.VisualState == VisualState.Disabled && button.CurrentStyle.GetBackgroundColor() == SKColors.Orange,
    "A class update replaced the active disabled style.");
button.Enabled = true;
Require(button.VisualState == VisualState.Normal && button.CurrentStyle.GetBackgroundColor() == SKColors.Purple,
    "Returning to the normal state did not reveal the current selector value.");

using var disabled = new Button
{
    StyleRules = CssColorRules.Compile(
        "Button.primary { background-color: #000080; } Button.primary:disabled { background-color: #ff8000; }", types)
};
disabled.SetStyleClass("primary", true);
disabled.Enabled = false;
Require(disabled.CurrentStyle.GetBackgroundColor() == new SKColor(255, 128, 0), "The resolved disabled state did not match.");
disabled.BackColor = SKColors.Black;
Require(disabled.CurrentStyle.GetBackgroundColor() == SKColors.Black, "The state selector overtook a local color.");

var compound = CssColorRules.Compile(
    "Button:pressed { color: #000080; } Button:focus:pressed { color: #800080; }", types);
using var matched = new Button { StyleRules = compound };
matched.SetKeyboardVisualPressed(true);
Require(matched.CurrentStyle.GetForegroundColor() == SKColors.Navy, "Pressed selector did not match.");
matched.SetVisualFocus(true);
Require(matched.CurrentStyle.GetForegroundColor() == SKColors.Purple, "Compound declaration did not rematch the active state.");

foreach (string unsupported in new[]
{
    "Button:hover:hover { color: #102030; }",
    "Button:disabled:pressed { color: #102030; }",
    "Button:unknown { color: #102030; }",
    "Panel Button { color: #102030; }",
    "Unknown { color: #102030; }",
    "Button { opacity: #102030; }",
    "Button { color: #abc; }",
    "Button { color: #102030;",
    "Button { color: #102030; } trailing",
})
{
    try { CssColorRules.Compile(unsupported, types); }
    catch (FormatException) { continue; }
    throw new InvalidOperationException($"Unexpectedly accepted '{unsupported}'.");
}

const int batches = 64;
const int iterations = 200;
string sheet = string.Join('\n', Enumerable.Repeat(source, batches));
for (int i = 0; i < 10; i++)
    GC.KeepAlive(CssColorRules.Compile(sheet, types));

long before = GC.GetAllocatedBytesForCurrentThread();
long started = Stopwatch.GetTimestamp();
for (int i = 0; i < iterations; i++)
    GC.KeepAlive(CssColorRules.Compile(sheet, types));
TimeSpan elapsed = Stopwatch.GetElapsedTime(started);
long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
Console.WriteLine(JsonSerializer.Serialize(new
{
    validated = true,
    ruleCount = 5 * batches,
    iterations,
    millisecondsPerSheet = elapsed.TotalMilliseconds / iterations,
    managedBytesPerSheet = allocated / iterations
}));

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
