using System.Drawing;
using ModernFormsNext;
if (args.Contains("--presentation-small", StringComparer.Ordinal)) { Environment.ExitCode = PresentationLifetimeScenario.Run(8); return; }
if (args.Contains("--presentation-large", StringComparer.Ordinal)) { Environment.ExitCode = PresentationLifetimeScenario.Run(800); return; }

if (args.Contains("--designer-groups", StringComparer.Ordinal)) { Environment.ExitCode = DesignerGroupScenario.Run(); return; }
if (args.Contains("--designer-guides", StringComparer.Ordinal)) { Environment.ExitCode = DesignerGroupScenario.RunGuides(); return; }
if (args.Contains("--designer-events", StringComparer.Ordinal)) { Environment.ExitCode = DesignerGroupScenario.RunEvents(); return; }

if (args.Contains("--tooltips", StringComparer.Ordinal)) { Environment.ExitCode = ToolTipScenario.Run(); return; }

if (args.Contains("--brush-morph", StringComparer.Ordinal)) { Environment.ExitCode = BrushMorphScenario.Run(); return; }
if (args.Contains("--brush-morph-immediate", StringComparer.Ordinal)) { Environment.ExitCode = BrushMorphScenario.Run(immediate: true); return; }
if (args.Contains("--visual-state-metrics", StringComparer.Ordinal)) { Environment.ExitCode = VisualStateMetricScenario.Run(); return; }
if (args.Contains("--visual-state-metrics-immediate", StringComparer.Ordinal)) { Environment.ExitCode = VisualStateMetricScenario.Run(immediate: true); return; }

if (args.Contains("--layout-policy", StringComparer.Ordinal)) { Environment.ExitCode = LayoutPolicyScenario.Run(); return; }

if (args.Contains("--layout-policy-immediate", StringComparer.Ordinal)) { Environment.ExitCode = LayoutPolicyScenario.Run(immediate: true); return; }

if (args.Contains("--shadow-typography", StringComparer.Ordinal)) { Environment.ExitCode = ShadowTypographyScenario.Run(); return; }
if (args.Contains("--vector-geometry", StringComparer.Ordinal)) { Environment.ExitCode = VectorGeometryScenario.Run(); return; }
if (args.Contains("--animation-recipe", StringComparer.Ordinal)) { Environment.ExitCode = AnimationRecipeScenario.Run(); return; }

if (args.Contains("--app-shell", StringComparer.Ordinal)) { Environment.ExitCode = AppShellScenario.Run(); return; }

if (args.Contains("--pages", StringComparer.Ordinal)) { Environment.ExitCode = PageNavigationScenario.Run(); return; }

if (args.Contains("--page-composition", StringComparer.Ordinal)) { Environment.ExitCode = PageCompositionScenario.Run(); return; }

if (args.Contains("--search-time", StringComparer.Ordinal)) { Environment.ExitCode = VirtualizationCertificationScenario.Run(searchTimeOnly: true); return; }

if (args.Contains("--virtualization-certification", StringComparer.Ordinal)) { Environment.ExitCode = VirtualizationCertificationScenario.Run(); return; }

if (args.Contains("--virtualization", StringComparer.Ordinal)) { Environment.ExitCode = VirtualizationScenario.Run(); return; }

if (args.Contains("--native-view", StringComparer.Ordinal)) { Environment.ExitCode = NativeViewScenario.Run(); return; }
if (args.Contains("--wgl-native-view", StringComparer.Ordinal)) { Environment.ExitCode = NativeViewScenario.Run(HardwareRenderingBackend.OpenGL); return; }
if (args.Contains("--wgl-rendering", StringComparer.Ordinal)) { Environment.ExitCode = WglScenario.Run(HardwareRenderingBackend.OpenGL, args.Contains("--require-hardware", StringComparer.Ordinal), args.Contains("--resize-qualification", StringComparer.Ordinal)); return; }

if (args.Contains("--angle-native-view", StringComparer.Ordinal)) { Environment.ExitCode = NativeViewScenario.Run(HardwareRenderingBackend.AngleD3D11); return; }
if (args.Contains("--angle-rendering", StringComparer.Ordinal)) { Environment.ExitCode = WglScenario.Run(HardwareRenderingBackend.AngleD3D11, args.Contains("--require-hardware", StringComparer.Ordinal), args.Contains("--resize-qualification", StringComparer.Ordinal)); return; }

if (args.Contains("--message-dialog", StringComparer.Ordinal))
{
    Environment.ExitCode = MessageDialogScenario.Run(args.Contains("--exit-before-show", StringComparer.Ordinal));
    return;
}

if (args.Contains("--validation", StringComparer.Ordinal))
{
    Environment.ExitCode = ValidationScenario.Run();
    return;
}

if (args.Contains("--focus", StringComparer.Ordinal))
{
    Environment.ExitCode = FocusScenario.Run();
    return;
}

if (args.Contains("--form-activate", StringComparer.Ordinal))
{
    Environment.ExitCode = FormActivateScenario.Run();
    return;
}

if (args.Contains("--dpi-changed", StringComparer.Ordinal))
{
    Environment.ExitCode = DpiChangedScenario.Run();
    return;
}

if (args.Contains("--window-state", StringComparer.Ordinal))
{
    Environment.ExitCode = WindowStateScenario.Run();
    return;
}

if (args.Contains("--window-geometry", StringComparer.Ordinal))
{
    Environment.ExitCode = WindowGeometryScenario.Run();
    return;
}

if (args.Contains("--form-load", StringComparer.Ordinal))
{
    Environment.ExitCode = FormLoadScenario.Run();
    return;
}

if (args.Contains("--combo-disposal", StringComparer.Ordinal))
{
    Environment.ExitCode = ComboDisposalScenario.Run();
    return;
}

if (args.Contains("--scroll-layout", StringComparer.Ordinal))
{
    Environment.ExitCode = ScrollLayoutScenario.Run();
    return;
}

if (Array.IndexOf(args, "--high-dpi-physical") is int physicalIndex && physicalIndex >= 0)
{
    Environment.ExitCode = HighDpiScenario.RunPhysical(args[physicalIndex + 1]);
    return;
}

if (args.Contains("--high-dpi", StringComparer.Ordinal))
{
    Environment.ExitCode = HighDpiScenario.Run();
    return;
}

if (args.Contains("--performance", StringComparer.Ordinal))
{
    Environment.ExitCode = PerformanceScenario.Run();
    return;
}

if (args.Contains("--grid-calendar", StringComparer.Ordinal))
{
    GridCalendarScenario.Run();
    return;
}

if (args.Contains("--text", StringComparer.Ordinal))
{
    TextScenario.Run();
    return;
}

if (args.Contains("--scroll", StringComparer.Ordinal))
{
    ScrollScenario.Run();
    return;
}

if (args.Contains("--lifecycle", StringComparer.Ordinal))
{
    Environment.ExitCode = LifecycleScenario.Run();
    return;
}

using var form = new Form
{
    ClientSize = new Size(480, 240),
    Text = "ModernFormsNext UIA integration window"
};

var button = new Button
{
    AccessibleAutomationId = "uia.integration.invoke",
    AccessibleName = "Invoke integration action",
    Bounds = new Rectangle(24, 24, 220, 48),
    Text = "Invoke"
};

var battery = form.Controls.Add(new BatteryIndicator {
    AccessibleAutomationId = "uia.telemetry.power", AccessibleName = "Peripheral battery",
    Bounds = new Rectangle(24, 154, 160, 40), Value = 12
});
var signal = form.Controls.Add(new SignalIndicator {
    AccessibleAutomationId = "uia.telemetry.link", State = TelemetryState.Unknown,
    Bounds = new Rectangle(210, 154, 160, 40)
});

var connection = form.Controls.Add(new Button {
    AccessibleAutomationId = "uia.telemetry.toggle", Text = "Connection",
    Bounds = new Rectangle(24, 202, 160, 32)
});
connection.Click += (_, _) =>
{
    if (battery.State == TelemetryState.Available)
    {
        battery.State = TelemetryState.Disconnected;
        battery.Value = 83;
        battery.Charging = false;
    }
    else battery.State = TelemetryState.Available;
};

bool clicked = false;
button.Click += (_, _) => clicked = true;
button.CommandParameter = "uia-command";
button.Command = new DelegateCommand(parameter =>
{
    // The real cross-process UIA client must reach Click before the parameterized command.
    if (!clicked || !Equals(parameter, "uia-command"))
        throw new InvalidOperationException("UIA did not use the normal Button command path.");
    battery.Charging = true;
    signal.State = TelemetryState.Available;
    form.Text = "ModernFormsNext UIA action invoked";
    Console.WriteLine("INVOKED");
});

form.Controls.Add(button);
form.Controls.Add(new Button {
    AccessibleAutomationId = "uia.integration.disabled-command",
    Text = "Unavailable command",
    Bounds = new Rectangle(24, 90, 220, 48),
    Command = new DelegateCommand(() => throw new InvalidOperationException("Unavailable command invoked."), () => false)
});
form.Shown += (_, _) =>
{
    Console.WriteLine($"HWND:{form.PlatformHandle.Handle.ToInt64()}");
};

Application.Run(form);
