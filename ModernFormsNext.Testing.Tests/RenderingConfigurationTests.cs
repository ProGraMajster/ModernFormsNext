using ModernFormsNext.Diagnostics;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

// These tests cover the pre-2.0 API in addition to the primary configuration path.
#pragma warning disable CS0618
public sealed class RenderingConfigurationTests
{
    [Theory]
    [InlineData(RenderingBackend.Auto)]
    [InlineData(RenderingBackend.Software)]
    public void CopiedChoiceFreezesAtFirstWindowAndSurvivesClose(RenderingBackend requested)
    {
        using var host = ModernFormsTestHost.Create();
        Assert.Null(Application.ActiveRenderingBackend);
        var options = new RenderingOptions { Backend = requested };
        Application.ConfigureRendering(options);
        options.Backend = requested == RenderingBackend.Auto ? RenderingBackend.Software : RenderingBackend.Auto;
        Assert.Equal(requested, Application.RequestedRenderingBackend);
        using var profiler = PerformanceProfiler.Start();
        var window = host.Show(new Button(), 100, 40);
        using var snapshot = window.CaptureRenderedSnapshot();
        Assert.Equal(RenderingBackend.Software, Application.ActiveRenderingBackend);
        var info = profiler.Capture().LatestFrame!.Value.RenderInfo;
        Assert.Equal(requested, info.RequestedBackend);
        Assert.Equal(RenderingBackend.Software, info.ActiveBackend);
        Assert.Equal("Skia Raster", info.Renderer);
        Assert.Equal("Headless", info.Backend);
        Assert.Equal(PerformanceAcceleration.Software, info.Acceleration);
        Assert.Null(info.FallbackReason);
        Assert.Throws<InvalidOperationException>(() => Application.ConfigureRendering(options));
        window.Close();
        Assert.Throws<InvalidOperationException>(() => Application.ConfigureRendering(options));
    }

    [Fact]
    public void InvalidOptionsDoNotChangeTheRequestedChoice()
    {
        using var host = ModernFormsTestHost.Create();
        Assert.Throws<ArgumentNullException>(() => Application.ConfigureRendering(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderingOptions { Backend = (RenderingBackend)999 });
        Assert.Equal(RenderingBackend.Auto, Application.RequestedRenderingBackend);
        Assert.Null(Application.ActiveRenderingBackend);
    }

    [Fact]
    public void ExplicitGpuFallbackPolicyIsCopiedAndExposedPerWindow()
    {
        using var host = ModernFormsTestHost.Create();
        var options = new RenderingOptions {
            Backend = RenderingBackend.OpenGL, FallbackPolicy = RenderingFallbackPolicy.Software
        };
        Application.ConfigureRendering(options);
        options.FallbackPolicy = RenderingFallbackPolicy.Disabled;
        using var form = new Form();
        var window = host.Show(form);
        Assert.Equal(RenderingAvailability.Unsupported, form.GetRenderingBackendAvailability(RenderingBackend.OpenGL));
        Assert.Equal(RenderingAvailability.Available, form.GetRenderingBackendAvailability(RenderingBackend.Software));
        Assert.Null(form.RenderingDiagnostics.ActiveBackend);
        using var snapshot = window.CaptureRenderedSnapshot();
        Assert.Equal(RenderingBackend.OpenGL, form.RenderingDiagnostics.RequestedBackend);
        Assert.Equal(RenderingBackend.Software, form.RenderingDiagnostics.ActiveBackend);
        Assert.Equal(RenderingFailureReason.UnsupportedConfiguration, form.RenderingDiagnostics.FailureReason);
        Assert.Equal(RenderingBackend.Software, Application.ActiveRenderingBackend);
        Assert.Null(form.RenderingDiagnostics.DeviceName);
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderingOptions { FallbackPolicy = (RenderingFallbackPolicy)42 });
    }

    [Fact]
    public void TestRuntimeRestoresBorrowedSelectionAndNextHostStartsWithAuto()
    {
        var previousRequested = Application.RequestedRenderingBackend;
        var previousActive = Application.ActiveRenderingBackend;
        using (var host = ModernFormsTestHost.Create()) {
            Application.ConfigureRendering(new RenderingOptions { Backend = RenderingBackend.Software });
            host.Show(new Button());
            Assert.Equal(RenderingBackend.Software, Application.ActiveRenderingBackend);
        }
        Assert.Equal(previousRequested, Application.RequestedRenderingBackend);
        Assert.Equal(previousActive, Application.ActiveRenderingBackend);
        using var next = ModernFormsTestHost.Create();
        Assert.Equal(RenderingBackend.Auto, Application.RequestedRenderingBackend);
        Assert.Null(Application.ActiveRenderingBackend);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConflictingLegacyAndModernOptionsFailRegardlessOfAssignmentOrder(bool legacyFirst)
    {
        using var host = ModernFormsTestHost.Create();
        var options = legacyFirst
            ? new RenderingOptions { Backend = RenderingBackend.Software, Mode = RenderingMode.Hardware }
            : new RenderingOptions { Mode = RenderingMode.Hardware, Backend = RenderingBackend.Software };
        Assert.Throws<ArgumentException>(() => Application.ConfigureRendering(options));
        Assert.Equal(RenderingMode.Auto, Application.RenderingDiagnostics.RequestedMode);
        Assert.Null(Application.RenderingDiagnostics.ActiveMode);
        Assert.Equal(0, (int)RenderingBackend.Auto);
        Assert.Equal(1, (int)RenderingBackend.Software);
        Application.ConfigureRendering(new RenderingOptions { Mode = RenderingMode.Software, Backend = RenderingBackend.Software });
        Assert.Equal(RenderingMode.Software, Application.RenderingDiagnostics.RequestedMode);
    }

    [Theory]
    [InlineData(RenderingMode.Software)]
    [InlineData(RenderingMode.Auto)]
    public void AConcreteTechnologyRequiresHardwareMode(RenderingMode mode)
    {
        using var host = ModernFormsTestHost.Create();
        Assert.Throws<ArgumentException>(() => Application.ConfigureRendering(new RenderingOptions {
            Mode = mode, HardwareBackend = HardwareRenderingBackend.OpenGLES
        }));
        Assert.Null(Application.RenderingDiagnostics.ActiveMode);
    }

    [Fact]
    public void ModernPoliciesAreCopiedAndFrameDiagnosticsDistinguishFallbackFromHardware()
    {
        using var host = ModernFormsTestHost.Create();
        var options = new RenderingOptions {
            Mode = RenderingMode.Hardware,
            HardwareBackend = HardwareRenderingBackend.OpenGLES,
            FallbackPolicy = RenderingFallbackPolicy.Software
        };
        Application.ConfigureRendering(options);
        options.HardwareBackend = HardwareRenderingBackend.OpenGL;
        options.FallbackPolicy = RenderingFallbackPolicy.Disabled;
        Assert.Equal(RenderingMode.Hardware, Application.RenderingDiagnostics.RequestedMode);
        Assert.Equal(HardwareRenderingBackend.OpenGLES, Application.RenderingDiagnostics.RequestedHardwareBackend);
        Assert.Null(Application.RenderingDiagnostics.ActiveMode);

        using var profiler = PerformanceProfiler.Start();
        using var form = new Form();
        var window = host.Show(form);
        Assert.Equal(RenderingAvailability.Unsupported, form.GetRenderingModeAvailability(RenderingMode.Hardware));
        Assert.Equal(RenderingAvailability.Available, form.GetRenderingModeAvailability(RenderingMode.Software));
        using var snapshot = window.CaptureRenderedSnapshot();
        var frame = profiler.Capture().LatestFrame!.Value.RenderInfo;
        Assert.Equal(RenderingMode.Hardware, frame.RequestedMode);
        Assert.Equal(RenderingMode.Software, frame.ActiveMode);
        Assert.Equal(HardwareRenderingBackend.OpenGLES, frame.RequestedHardwareBackend);
        Assert.Null(frame.ActiveHardwareBackend);
        Assert.Equal(RenderingFallbackPolicy.Software, frame.FallbackPolicy);
        Assert.Equal(RenderingFailureReason.UnsupportedConfiguration, frame.FallbackCode);
        Assert.Throws<InvalidOperationException>(() => Application.ConfigureRendering(options));
    }
}
#pragma warning restore CS0618
