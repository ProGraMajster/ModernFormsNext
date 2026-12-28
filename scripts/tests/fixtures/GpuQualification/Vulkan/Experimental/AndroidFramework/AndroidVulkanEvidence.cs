using ModernFormsNext.WindowKit.Platform;
using VkResult = Silk.NET.Vulkan.Result;

namespace ModernFormsNext.GpuQualification;

internal enum AndroidVulkanFault { None, Initialize, Acquire, Submit, Present, Recreate, SurfaceLost, DeviceLost }

internal sealed class AndroidVulkanEvidence(AndroidVulkanFault fault)
{
    internal bool CaptureGraphiteCache { get; init; }
    internal List<VulkanProbe.GraphiteCacheReceipt> GraphiteCaches { get; } = [];

    internal sealed record Presented(int Session, long Generation, int Width, int Height, uint Image,
        VulkanProbe.TrackedImageState? Start, VulkanProbe.TrackedImageState? End, bool ExplicitState);
    internal sealed record Retirement(int Session, int Created, int Destroyed, int ValidationErrors, bool Unresolved);
    internal List<Presented> Frames { get; } = [];
    internal List<Retirement> Retirements { get; } = [];
    internal bool Armed { get; set; } = fault == AndroidVulkanFault.Initialize;
    internal int Injected { get; private set; }
    internal int Sessions { get; private set; }
    internal int Aborted { get; set; }
    internal string? Device { get; private set; }
    internal uint DriverVersion { get; private set; }
    internal uint DeviceApiVersion { get; private set; }
    internal string? MaintenanceExtension { get; private set; }
    internal string? UnexpectedRetirement { get; set; }
    // A reference deliberately roots unresolved native resources and rejects reentry.
    private AndroidVulkanDrawable? unresolvedSession;
    internal bool HasUnresolvedSession => unresolvedSession is not null;

    internal void BeginSession() => Sessions++;
    internal void RetainUnresolved(AndroidVulkanDrawable drawable)
    {
        if (unresolvedSession is not null) return;
        unresolvedSession = drawable;
        Retirements.Add(new(Sessions, 0, 0, 0, true));
    }

    internal void Observe(long generation, int width, int height, uint index,
        VulkanProbe.PresentationSession session, VulkanProbe.TrackedImageState? start,
        VulkanProbe.TrackedImageState? end, bool explicitState)
    {
        Device = session.DeviceName;
        DriverVersion = session.DriverVersion;
        DeviceApiVersion = session.DeviceApiVersion;
        MaintenanceExtension = session.MaintenanceExtension;
        Frames.Add(new(Sessions, generation, width, height, index, start, end, explicitState));
    }

    internal void Retired(VulkanProbe.PresentationSession session) =>
        Retirements.Add(new(Sessions, session.SwapchainsCreated, session.SwapchainsDestroyed, session.ValidationErrors, false));

    internal void BeforeInitialize()
    {
        if (fault != AndroidVulkanFault.Initialize || !Armed || Injected != 0) return;
        Injected++;
        throw new GpuTargetException(GpuTargetFailure.InitializationFailed, "Injected Android Vulkan initialization failure.");
    }

    internal void BeforeSubmit() => BeforeOperation(VulkanProbe.PresentationStep.Submit);

    internal void BeforeOperation(VulkanProbe.PresentationStep step)
    {
        if (!Armed || Injected >= (fault is AndroidVulkanFault.DeviceLost or AndroidVulkanFault.SurfaceLost ? 2 : 1)) return;
        var expected = fault switch {
            AndroidVulkanFault.Acquire or AndroidVulkanFault.SurfaceLost => VulkanProbe.PresentationStep.Acquire,
            AndroidVulkanFault.Submit => VulkanProbe.PresentationStep.Submit,
            AndroidVulkanFault.Present or AndroidVulkanFault.DeviceLost => VulkanProbe.PresentationStep.Present,
            AndroidVulkanFault.Recreate => VulkanProbe.PresentationStep.Recreate,
            _ => (VulkanProbe.PresentationStep?)null
        };
        if (step != expected) return;
        Injected++;
        if (fault is AndroidVulkanFault.DeviceLost or AndroidVulkanFault.SurfaceLost) {
            var code = fault == AndroidVulkanFault.DeviceLost ? VkResult.ErrorDeviceLost : VkResult.ErrorSurfaceLostKhr;
            throw new VulkanProbe.PresentationException(code, $"Injected {step} failure {Injected}");
        }

        var reason = fault == AndroidVulkanFault.Recreate ? GpuTargetFailure.SurfaceLost : GpuTargetFailure.PresentationFailed;
        throw new GpuTargetException(reason, $"Injected Android Vulkan {step} failure {Injected}.");
    }
}
