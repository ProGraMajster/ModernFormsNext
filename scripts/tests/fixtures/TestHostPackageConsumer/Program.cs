using System.Drawing;
using System.Runtime.InteropServices;
using ModernFormsNext;
using ModernFormsNext.Animations;
using ModernFormsNext.Testing;
using SkiaSharp;

int expectedRuntime = int.Parse(args[0], System.Globalization.CultureInfo.InvariantCulture);
Require(Environment.Version.Major == expectedRuntime, "The app is running on the requested CLR.");
Console.WriteLine($"Runtime={RuntimeInformation.FrameworkDescription}; NativeSkia={SkiaSharpVersion.Native}");

using var host = ModernFormsTestHost.Create();
var root = new Panel { BackColor = SKColors.Navy };
var button = root.Controls.Add(new Button { Text = "Save", Bounds = new(10, 10, 100, 32) });
var editor = root.Controls.Add(new TextBox { Bounds = new(10, 56, 110, 32) });
var window = host.Show(root, new TestViewport(240, 120, 1.25));
window.LayoutUntilStable();
int clicks = 0;
button.Click += (_, _) => clicks++;

var contact = new Point(40, 22);
window.Input.PointerDown(contact);
Require(button.Capture, "Mouse down took capture.");
window.Input.LoseCapture();
window.Input.PointerUp(contact);
Require(!button.Capture && clicks == 0, "Capture loss discarded the outstanding mouse press.");
window.Input.Touch(7, ControlSurfacePointerAction.Down, contact);
Require(button.Capture, "Simulated touch went through the hosted surface.");
window.Input.Touch(7, ControlSurfacePointerAction.Cancel, contact);
window.Input.Touch(7, ControlSurfacePointerAction.Up, contact);
Require(!button.Capture && clicks == 0, "Cancellation retired the identified contact.");
window.Input.Touch(7, ControlSurfacePointerAction.Down, contact);
window.Input.Touch(7, ControlSurfacePointerAction.Up, contact);
Require(clicks == 1 && ReferenceEquals(window.FocusedControl, button), "A fresh contact activated the button.");
window.Input.Tab();
Require(ReferenceEquals(window.FocusedControl, editor), "Normal Tab navigation focuses the editor.");
window.Input.TextInput("Zażółć 123");
Require(editor.Text == "Zażółć 123", "Committed text reached the focused editor.");

AnimationScheduler.Default.Start(button, "opacity", progress => button.Opacity = progress,
    new AnimationOptions { Duration = TimeSpan.FromSeconds(1), Easing = Easings.Linear });
host.Clock.Advance(TimeSpan.FromMilliseconds(500));
Require(button.Opacity == 0.5f, "The production scheduler advanced to the halfway frame.");
using var image = window.CaptureRenderedSnapshot();
Require(image.PixelWidth == 300 && image.PixelHeight == 150, "The frame uses scaled raster dimensions.");
Require(image.GetPixel(280, 140) == SKColors.Navy, "Background pixels were produced by the real renderer.");
Require(window.CaptureTree().Bounds.Size == new Size(240, 120), "Layout stayed in logical coordinates.");
Require(host.GetDiagnostics().DispatcherExceptions.Count == 0, "The dispatcher reported no unhandled work.");
window.Close();
Require(host.Windows.Count == 0 && window.IsClosed, "Closing retired the hosted tree.");
var fixtureButton = new Button();
var fixtureWindow = host.Show(fixtureButton, new TestViewport(400, 200));
int activations = 0;
fixtureButton.Click += (_, _) => activations++;
Require(fixtureWindow.Input.Focus(fixtureButton), "The dedicated button has focus.");
var trace = fixtureWindow.Input.Record(fixtureButton, r =>
{
    r.Advance(TimeSpan.FromTicks(11));
    r.Click(new Point(100, 50));
});
Require(!trace.IsRedacted && activations == 1, "The owned click was recorded.");
Require(fixtureWindow.Input.ReplayJson(trace, trace.ToJson()) == InputReplayResult.Completed &&
    activations == 2, "The packaged recorder repeated the routed click.");
fixtureWindow.Close();
var replacement = new Button();
replacement.Click += (_, _) => activations++;
var fresh = host.Show(replacement, new TestViewport(800, 400, 1.5));
Require(fresh.Input.Focus(replacement), "The replacement fixture has focus.");
byte[] pin = Convert.FromHexString("EFC2DBDBDE9572A94D3169ED4549B1CB11D5674F8B6A4DFCB86FC18C3243C418");
Require(fresh.Input.ReplayFixture(replacement, trace.ToJson(), pin) == InputReplayResult.Completed &&
    activations == 3 && host.Clock.CurrentTime.Ticks == TimeSpan.TicksPerSecond / 2 + 33,
    "The independent fixture reproduced the approved click at the exact tick.");
fresh.Close();
Console.WriteLine("TestHost package smoke passed. Input, focus, clock, layout, raster and cleanup.");

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
