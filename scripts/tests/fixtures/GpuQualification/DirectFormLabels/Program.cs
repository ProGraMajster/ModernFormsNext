using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModernFormsNext;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.WindowKit.Backend;
using SkiaSharp;
using IOPath = System.IO.Path;
using UiTimer = ModernFormsNext.Timer;

namespace ModernFormsNext.DirectLabelsQualification;

internal static class Program
{
    private const string DirectSwitch = "ModernFormsNext.Experimental.DirectFormLabels";
    private const int CropWidth = 320, CropHeight = 172;
    private static readonly Rectangle original = new(18, 18, 124, 44);
    private static readonly Rectangle relocated = new(163, 78, 129, 42);
    private static readonly SKColor canvasColor = new(31, 39, 51);
    private static readonly SKColor movingColor = new(63, 91, 157);
    private static readonly SKColor clippedColor = new(78, 114, 81);
    private static readonly SKColor panelColor = new(146, 207, 183);
    private static readonly Phase[] phases = [
        new("legacy-original", false, false), new("direct-original", true, false),
        new("direct-relocated", true, true), new("legacy-relocated", false, true)
    ];

    [STAThread]
    public static int Main(string[] args)
    {
        bool mixed = args.LastOrDefault() == "--mixed";
        if (mixed)
            args = args[..^1];
        if (args is not [var variant, "--output", var directory, "--source-commit", var commit] ||
            variant is not ("wgl" or "angle") || commit.Length != 40 || !commit.All(Uri.IsHexDigit)) {
            Console.Error.WriteLine("Usage: DirectFormLabelsQualification wgl|angle --output <new directory> --source-commit <40-digit SHA> [--mixed]");
            return 2;
        }

        string output = IOPath.GetFullPath(directory);
        if (Directory.Exists(output) || File.Exists(output)) {
            Console.Error.WriteLine("The output directory already exists.");
            return 2;
        }

        Directory.CreateDirectory(output);
        var assembly = typeof(Form).Assembly;
        var assemblyInfo = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        string assemblyHash = HashAssembly(assembly);
        string fixtureHash = HashAssembly(typeof(Program).Assembly);
        var startedUtc = DateTimeOffset.UtcNow;

        var requested = variant == "wgl" ? HardwareRenderingBackend.OpenGL : HardwareRenderingBackend.AngleD3D11;
        string expectedRenderer = variant == "wgl" ? "Skia Ganesh (OpenGL)" : "Skia Ganesh (ANGLE/D3D11)";
        var receipts = new List<Receipt>(phases.Length);
        var crops = new List<byte[]>(phases.Length);
        RenderingDiagnostics? diagnostics = null;
        Exception? failure = null;
        bool passed = false;
        AppContext.TryGetSwitch(DirectSwitch, out bool originalSwitch);

        try {
            Require(assemblyInfo?.EndsWith("+" + commit, StringComparison.OrdinalIgnoreCase) == true,
                "The framework assembly source revision does not match --source-commit.");
            Require(typeof(Control).GetField("ExperimentalDirectFormLabelsSwitch", BindingFlags.NonPublic | BindingFlags.Static)
                ?.GetRawConstantValue() as string == DirectSwitch, "The referenced framework does not contain the D candidate switch.");
            Application.ConfigureRendering(new RenderingOptions {
                Mode = RenderingMode.Hardware,
                HardwareBackend = requested,
                FallbackPolicy = RenderingFallbackPolicy.Disabled
            });
            FrameworkBootstrap.EnsureInitialized();

            using var profiler = PerformanceProfiler.Start(new PerformanceProfilerOptions { FrameCapacity = 128 });
            using var form = new Form {
                Text = $"ModernFormsNext direct labels qualification ({variant})",
                UseSystemDecorations = true,
                StartPosition = FormStartPosition.Manual,
                Location = new(90, 90),
                ClientSize = new(360, 208)
            };
            form.Style.BackgroundColor = canvasColor;
            var moving = form.Controls.Add(MakeLabel(original, "Original text", movingColor));
            var overlap = form.Controls.Add(MakeLabel(new(100, 33, 82, 28), "Overlap", new(129, 73, 52)));
            form.Controls.Add(MakeLabel(new(-12, 116, 72, 32), "Clipped", clippedColor));
            if (mixed) {
                var panel = form.Controls.Add(new Panel { Bounds = new(206, 132, 93, 30), BackColor = panelColor });
                panel.Style.Border.Radius = 0;
                panel.Style.Border.Width = 0;
            }
            var client = moving.Parent ?? throw new InvalidOperationException("The stock Form client is missing.");
            Require(ReferenceEquals(overlap.Parent, client), "Labels do not share the stock Form client.");

            using var timer = new UiTimer { Interval = 90 };
            var clock = new Stopwatch();
            long previousSequence = 0;
            bool waitingForFrame = false;
            nint hwnd = 0;
            form.Shown += (_, _) => {
                hwnd = form.PlatformHandle.Handle;
                clock.Start();
                timer.Start();
            };
            timer.Tick += (_, _) => {
                try {
                    if (clock.Elapsed > TimeSpan.FromSeconds(15)) {
                        diagnostics = form.RenderingDiagnostics;
                        throw new TimeoutException($"No qualifying frame for {phases[receipts.Count].Name} within the run budget.");
                    }

                    var phase = phases[receipts.Count];
                    if (!waitingForFrame) {
                        Require(hwnd != 0 && NativeScreen.GetDpiForWindow(hwnd) == 96 && form.Scaling == 1d,
                            "The fixture requires an existing 96 DPI Windows desktop for the D admission gate.");
                        Require(client.ScaledWidth >= CropWidth && client.ScaledHeight >= CropHeight,
                            "The stock Form client does not contain the fixed capture crop.");
                        NativeScreen.KeepAboveOtherWindows(hwnd);
                        previousSequence = profiler.Capture().Frames.LastOrDefault().Sequence;
                        AppContext.SetSwitch(DirectSwitch, phase.Direct);
                        moving.Bounds = phase.Relocated ? relocated : original;
                        moving.Text = phase.Relocated ? "Relocated text" : "Original text";
                        // Force the raster comparison to perform real work, even after a warm frame.
                        foreach (Control label in form.Controls) label.Invalidate();
                        client.Invalidate();
                        form.Invalidate();
                        waitingForFrame = true;
                        return;
                    }

                    var recent = profiler.Capture().Frames.Where(frame => frame.Sequence > previousSequence &&
                        frame.RenderInfo.Boundary == PerformanceFrameBoundary.NativePaint).ToArray();
                    if (recent.Length == 0)
                        return;
                    diagnostics = form.RenderingDiagnostics;
                    Require(recent.All(frame => IsExactFrame(frame, requested, expectedRenderer)) &&
                        diagnostics.Value.RequestedMode == RenderingMode.Hardware &&
                        diagnostics.Value.ActiveMode == RenderingMode.Hardware &&
                        diagnostics.Value.ActiveHardwareBackend == requested &&
                        diagnostics.Value.FallbackPolicy == RenderingFallbackPolicy.Disabled &&
                        diagnostics.Value.FailureReason == RenderingFailureReason.None,
                        $"The {phase.Name} frame did not use the requested native hardware renderer.");
                    var observed = recent.FirstOrDefault(frame => MatchesRoute(frame.Work, phase.Direct, mixed));
                    Require(observed.Sequence > previousSequence,
                        $"The {phase.Name} frame did not execute the expected direct or raster route.");
                    if (receipts.Count != 0) {
                        Require(observed.SourceId == receipts[0].SourceId &&
                            observed.RenderInfo.BackingGeneration == receipts[0].BackingGeneration,
                            "The native source or backing generation changed between comparison phases.");
                    }

                    byte[] pixels = NativeScreen.CopyBgr(hwnd, client.PointToScreen(Point.Empty), CropWidth, CropHeight);
                    var marks = InspectPixels(pixels, phase, mixed, out int inkPixels);
                    string fileName = phase.Name + ".bgr";
                    File.WriteAllBytes(IOPath.Combine(output, fileName), pixels);
                    crops.Add(pixels);
                    receipts.Add(new(phase.Name, phase.Direct, phase.Relocated, observed.SourceId, observed.Sequence,
                        observed.RenderInfo.BackingGeneration, observed.RenderInfo.PixelFormat, observed.RenderInfo.Renderer,
                        observed.RenderInfo.Boundary, observed.RenderInfo.Scale,
                        observed.Work.ControlsVisited, observed.Work.ControlsRepainted,
                        observed.Work.ControlsComposited, observed.Work.ControlCacheHits, inkPixels,
                        marks, Convert.ToHexString(SHA256.HashData(pixels)), fileName));

                    waitingForFrame = false;
                    if (receipts.Count == phases.Length) {
                        Require(crops[0].AsSpan().SequenceEqual(crops[1]), "Direct and legacy original crops differ.");
                        Require(crops[2].AsSpan().SequenceEqual(crops[3]), "Direct and legacy relocated crops differ.");
                        Require(!crops[0].AsSpan().SequenceEqual(crops[2]), "The relocation did not change the composed desktop crop.");
                        passed = true;
                        timer.Stop();
                        form.Close();
                    }
                } catch (Exception error) {
                    failure = error;
                    timer.Stop();
                    form.Close();
                }
            };
            AppContext.SetSwitch(DirectSwitch, false);
            Application.Run(form);
        } catch (Exception error) {
            failure = error;
        } finally {
            AppContext.SetSwitch(DirectSwitch, originalSwitch);
        }

        passed &= failure is null && receipts.Count == phases.Length;
        var json = new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
        File.WriteAllText(IOPath.Combine(output, "qualification.json"), JsonSerializer.Serialize(new {
            Pass = passed, Variant = variant, Mixed = mixed, ExpectedRenderer = expectedRenderer, SourceCommit = commit, FrameworkAssembly = assemblyInfo, FrameworkAssemblySha256 = assemblyHash,
            FixtureAssemblySha256 = fixtureHash, StartedUtc = startedUtc,
            OperatingSystem = Environment.OSVersion.VersionString, Runtime = Environment.Version.ToString(),
            ProcessArchitecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),
            CropWidth, CropHeight, Format = "BGR24, top-down, tightly packed",
            Method = "DwmFlush and a GDI copy of the composed desktop client crop",
            Diagnostics = diagnostics, Receipts = receipts, Failure = failure?.ToString() ??
                (passed ? null : "The window closed before all comparison phases completed.")
        }, json));
        Console.WriteLine($"{variant}: {(passed ? "PASS" : "FAIL")} ({receipts.Count}/{phases.Length} phases)");
        if (failure is not null) Console.Error.WriteLine(failure.Message);
        return passed ? 0 : 1;
    }

    private static string HashAssembly(Assembly assembly)
    {
        using var file = File.OpenRead(assembly.Location);
        return Convert.ToHexString(SHA256.HashData(file));
    }

    private static Label MakeLabel(Rectangle bounds, string text, SKColor background)
        => new() { Bounds = bounds, Text = text, ForeColor = SKColors.White, BackColor = background };

    private static bool IsExactFrame(PerformanceFrameMetrics frame, HardwareRenderingBackend requested, string expectedRenderer)
        => frame.Completed && frame.RenderInfo.Boundary == PerformanceFrameBoundary.NativePaint &&
            !frame.RenderInfo.IsOffscreen && frame.RenderInfo.ActiveMode == RenderingMode.Hardware &&
            frame.RenderInfo.Acceleration == PerformanceAcceleration.Hardware &&
            frame.RenderInfo.RequestedHardwareBackend == requested && frame.RenderInfo.ActiveHardwareBackend == requested &&
            frame.RenderInfo.FallbackPolicy == RenderingFallbackPolicy.Disabled &&
            frame.RenderInfo.Renderer == expectedRenderer && frame.RenderInfo.Scale == 1d;

    private static bool MatchesRoute(PerformanceWorkMetrics work, bool direct, bool mixed)
    {
        if (!direct)
            return work.ControlsRepainted >= (mixed ? 5 : 4) &&
                work.ControlsComposited >= (mixed ? 5 : 4);

        return work.ControlsRepainted == (mixed ? 3 : 0) && work.ControlCacheHits == 0 &&
            work.ControlsComposited >= (mixed ? 4 : 3);
    }

    private static MarkerColors InspectPixels(byte[] pixels, Phase phase, bool mixed, out int inkPixels)
    {
        SKColor old = ReadPixel(pixels, original.Left + 4, original.Top + 4);
        SKColor next = ReadPixel(pixels, relocated.Left + 4, relocated.Top + 4);
        SKColor clipped = ReadPixel(pixels, 4, 121);
        SKColor? panel = mixed ? ReadPixel(pixels, 211, 137) : null;
        Require(old == (phase.Relocated ? canvasColor : movingColor) &&
            next == (phase.Relocated ? movingColor : canvasColor) &&
            clipped == clippedColor && (!mixed || panel == panelColor),
            $"The composed crop had unexpected markers in {phase.Name}: {old}, {next}, {clipped}, {panel}.");

        var label = phase.Relocated ? relocated : original;
        // Stay clear of the separate overlapped label so only the moving Label supplies ink.
        var text = new Rectangle(label.X + 2, label.Y + 6, phase.Relocated ? label.Width - 4 : 76, label.Height - 12);
        inkPixels = 0;
        for (int y = text.Top; y < text.Bottom; y++)
            for (int x = text.Left; x < text.Right; x++) {
                SKColor pixel = ReadPixel(pixels, x, y);
                if (pixel.Red > 165 && pixel.Green > 170 && pixel.Blue > 175)
                    inkPixels++;
            }
        Require(inkPixels >= 8, $"The moving Label did not contain visible text ink in {phase.Name}.");
        return new(old.ToString(), next.ToString(), clipped.ToString(), panel?.ToString());
    }

    private static SKColor ReadPixel(byte[] pixels, int x, int y)
    {
        int n = (y * CropWidth + x) * 3;
        return new(pixels[n + 2], pixels[n + 1], pixels[n]);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed record Phase(string Name, bool Direct, bool Relocated);
    private sealed record MarkerColors(string Original, string Relocated, string Clipped, string? Panel);
    private sealed record Receipt(string Phase, bool Direct, bool Relocated, long SourceId, long Sequence,
        long? BackingGeneration, string? PixelFormat, string Renderer, PerformanceFrameBoundary FrameBoundary, double Scale,
        long ControlsVisited, long ControlsRepainted,
        long ControlsComposited, long ControlCacheHits, int InkPixels, MarkerColors Markers, string CropSha256, string CropFile);
}
