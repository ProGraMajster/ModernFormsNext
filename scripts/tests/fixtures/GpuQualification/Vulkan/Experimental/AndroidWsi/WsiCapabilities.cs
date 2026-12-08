using System.Runtime.InteropServices;
using Silk.NET.Core;
using Silk.NET.Core.Contexts;
using Silk.NET.Core.Native;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.EXT;
using Silk.NET.Vulkan.Extensions.KHR;
using Result = Silk.NET.Vulkan.Result;

namespace ModernFormsNext.GpuQualification;

internal sealed unsafe partial class AndroidWsiProbe
{
    private const string ExtMaintenance = "VK_EXT_swapchain_maintenance1";
    private const string KhrMaintenance = "VK_KHR_swapchain_maintenance1";
    private const string ValidationLayer = "VK_LAYER_KHRONOS_validation";
    private const string DebugUtilsExtension = "VK_EXT_debug_utils";
    private const string DebugReportExtension = "VK_EXT_debug_report";
    private readonly Vk vk = new(new SystemLoader());
    private Instance instance;
    private ExtDebugUtils? debugApi;
    private DebugUtilsMessengerEXT messenger;
    private PfnDebugUtilsMessengerCallbackEXT debugCallback;
    private ExtDebugReport? debugReportApi;
    private DebugReportCallbackEXT reportMessenger;
    private PfnDebugReportCallbackEXT reportCallback;
    private KhrSurface? surfaceApi;
    private SurfaceKHR surface;
    private PhysicalDevice physical;
    private Device device;
    private KhrSwapchain? swapchains;
    private Queue queue;
    private uint family;
    private int validationErrors;
    private string? maintenanceExtension;

    private void Initialize(nint window, bool maintenance)
    {
        var advertised = EnumerateExtensions(null);
        if (!advertised.Contains("VK_KHR_surface") || !advertised.Contains("VK_KHR_android_surface"))
            throw new InvalidOperationException("The Android loader did not advertise its WSI extensions.");
        bool useDebugUtils = advertised.Contains(DebugUtilsExtension) ||
            vk.IsInstanceExtensionPresent(DebugUtilsExtension, ValidationLayer);
        if (!useDebugUtils && !advertised.Contains(DebugReportExtension))
            throw new InvalidOperationException("No Android Vulkan validation callback extension is available.");
        string diagnostics = useDebugUtils ? DebugUtilsExtension : DebugReportExtension;
        List<string> enabled = ["VK_KHR_surface", "VK_KHR_android_surface", diagnostics, "VK_EXT_validation_features"];
        if (maintenance)
            enabled.AddRange(advertised.Where(name => name is "VK_KHR_get_surface_capabilities2"
                or "VK_EXT_surface_maintenance1" or "VK_KHR_surface_maintenance1"));

        nint names = SilkMarshal.StringArrayToPtr(enabled.ToArray());
        nint layers = SilkMarshal.StringArrayToPtr([ValidationLayer]);
        var synchronize = ValidationFeatureEnableEXT.SynchronizationValidationExt;
        var validation = new ValidationFeaturesEXT {
            SType = StructureType.ValidationFeaturesExt, EnabledValidationFeatureCount = 1,
            PEnabledValidationFeatures = &synchronize
        };
        if (useDebugUtils) debugCallback = new PfnDebugUtilsMessengerCallbackEXT(DebugMessage);
        else reportCallback = new PfnDebugReportCallbackEXT(DebugReport);
        var debug = new DebugUtilsMessengerCreateInfoEXT {
            SType = StructureType.DebugUtilsMessengerCreateInfoExt, PNext = &validation,
            MessageSeverity = DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt | DebugUtilsMessageSeverityFlagsEXT.WarningBitExt,
            MessageType = DebugUtilsMessageTypeFlagsEXT.GeneralBitExt | DebugUtilsMessageTypeFlagsEXT.ValidationBitExt
                | DebugUtilsMessageTypeFlagsEXT.PerformanceBitExt, PfnUserCallback = debugCallback
        };
        // Android 12 may expose only the older report callback. The same
        // validation-features chain still enables synchronization validation.
        var report = new DebugReportCallbackCreateInfoEXT {
            SType = StructureType.DebugReportCallbackCreateInfoExt, PNext = &validation,
            Flags = DebugReportFlagsEXT.ErrorBitExt | DebugReportFlagsEXT.WarningBitExt
                | DebugReportFlagsEXT.PerformanceWarningBitExt,
            PfnCallback = reportCallback
        };
        try {
            var app = new ApplicationInfo { SType = StructureType.ApplicationInfo, ApiVersion = Vk.Version11 };
            var info = new InstanceCreateInfo {
                SType = StructureType.InstanceCreateInfo, PNext = useDebugUtils ? (void*)&debug : &report, PApplicationInfo = &app,
                EnabledExtensionCount = (uint)enabled.Count, PpEnabledExtensionNames = (byte**)names,
                EnabledLayerCount = 1, PpEnabledLayerNames = (byte**)layers
            };
            Check(vk.CreateInstance(&info, null, out instance), "vkCreateInstance");
        }
        finally { SilkMarshal.Free(layers); SilkMarshal.Free(names); }

        vk.CurrentInstance = instance;
        // Resolve commands from the instance that enabled the advertised extensions.
        // The older Android loader can return a different list when queried through
        // the created instance's dispatch table.
        var instanceCommands = new EntryPoints(symbol => vk.GetInstanceProcAddr(instance, symbol));
        if (useDebugUtils) {
            debugApi = new(instanceCommands);
            debug.PNext = null;
            Check(debugApi.CreateDebugUtilsMessenger(instance, &debug, null, out messenger), "vkCreateDebugUtilsMessengerEXT");
        } else {
            debugReportApi = new(instanceCommands);
            report.PNext = null;
            Check(debugReportApi.CreateDebugReportCallback(instance, &report, null, out reportMessenger),
                "vkCreateDebugReportCallbackEXT");
        }
        surfaceApi = new(instanceCommands);
        using (var android = new KhrAndroidSurface(instanceCommands)) {
            var info = new AndroidSurfaceCreateInfoKHR {
                SType = StructureType.AndroidSurfaceCreateInfoKhr, Window = (nint*)window
            };
            Check(android.CreateAndroidSurface(instance, &info, null, out surface), "vkCreateAndroidSurfaceKHR");
        }

        SelectPhysicalDevice(maintenance, enabled, advertised);
        string[] deviceExtensions = maintenanceExtension is { } ext ? ["VK_KHR_swapchain", ext] : ["VK_KHR_swapchain"];
        names = SilkMarshal.StringArrayToPtr(deviceExtensions);
        // The promoted KHR structure is ABI-identical to EXT.
        var feature = new PhysicalDeviceSwapchainMaintenance1FeaturesEXT {
            SType = StructureType.PhysicalDeviceSwapchainMaintenance1FeaturesExt, SwapchainMaintenance1 = true
        };
        float priority = 1;
        var queueInfo = new DeviceQueueCreateInfo {
            SType = StructureType.DeviceQueueCreateInfo, QueueFamilyIndex = family, QueueCount = 1, PQueuePriorities = &priority
        };
        try {
            var create = new DeviceCreateInfo {
                SType = StructureType.DeviceCreateInfo, QueueCreateInfoCount = 1, PQueueCreateInfos = &queueInfo,
                EnabledExtensionCount = (uint)deviceExtensions.Length, PpEnabledExtensionNames = (byte**)names,
                PNext = maintenanceExtension is null ? null : &feature
            };
            Check(vk.CreateDevice(physical, &create, null, out device), "vkCreateDevice");
        }
        finally { SilkMarshal.Free(names); }
        vk.CurrentDevice = device;
        vk.GetDeviceQueue(device, family, 0, out queue);
        swapchains = new(new EntryPoints(symbol => vk.GetDeviceProcAddr(device, symbol)));
        Log("enabled", new { InstanceExtensions = enabled, DeviceExtensions = deviceExtensions, Family = family,
            Diagnostics = diagnostics, SynchronizationValidation = true });
    }

    private void SelectPhysicalDevice(bool maintenance, List<string> enabled, HashSet<string> instanceExtensions)
    {
        uint count = 0;
        Check(vk.EnumeratePhysicalDevices(instance, &count, null), "vkEnumeratePhysicalDevices(count)");
        var adapters = new PhysicalDevice[count];
        fixed (PhysicalDevice* devices = adapters)
            Check(vk.EnumeratePhysicalDevices(instance, &count, devices), "vkEnumeratePhysicalDevices");
        foreach (var adapter in adapters) {
            vk.GetPhysicalDeviceProperties(adapter, out var props);
            string name = Marshal.PtrToStringUTF8((nint)props.DeviceName)!;
            var extensions = EnumerateExtensions(adapter);
            bool? ext = QueryFeature(adapter, extensions, ExtMaintenance, StructureType.PhysicalDeviceSwapchainMaintenance1FeaturesExt);
            bool? khr = QueryFeature(adapter, extensions, KhrMaintenance, StructureType.PhysicalDeviceSwapchainMaintenance1FeaturesExt);
            uint? presentFamily = FindQueue(adapter);
            Log("capabilities", new {
                Name = name, ApiVersion = VersionOf(props.ApiVersion), DriverVersion = $"0x{props.DriverVersion:x8}",
                props.VendorID, props.DeviceID, Driver = DriverOf(adapter, props.ApiVersion, extensions), PresentFamily = presentFamily,
                InstanceExtensions = instanceExtensions.Where(x => x.Contains("surface", StringComparison.Ordinal)).Order().ToArray(),
                DeviceExtensions = extensions.Where(x => x.Contains("present", StringComparison.Ordinal)
                    || x.Contains("swapchain", StringComparison.Ordinal) || x == "VK_KHR_driver_properties").Order().ToArray(),
                Features = new {
                    ExtMaintenance = ext, KhrMaintenance = khr,
                    PresentId = QueryFeature(adapter, extensions, "VK_KHR_present_id", StructureType.PhysicalDevicePresentIDFeaturesKhr),
                    PresentWait = QueryFeature(adapter, extensions, "VK_KHR_present_wait", StructureType.PhysicalDevicePresentWaitFeaturesKhr),
                    PresentId2 = QueryFeature(adapter, extensions, "VK_KHR_present_id2", StructureType.PhysicalDevicePresentID2FeaturesKhr),
                    PresentWait2 = QueryFeature(adapter, extensions, "VK_KHR_present_wait2", StructureType.PhysicalDevicePresentWait2FeaturesKhr)
                }
            });
            if (physical.Handle != 0 || !presentFamily.HasValue || props.ApiVersion < Vk.Version11 ||
                !extensions.Contains("VK_KHR_swapchain")) continue;

            if (maintenance) {
                if (khr == true && enabled.Contains("VK_KHR_surface_maintenance1")) maintenanceExtension = KhrMaintenance;
                else if (ext == true && enabled.Contains("VK_EXT_surface_maintenance1")) maintenanceExtension = ExtMaintenance;
                else continue;
            }
            physical = adapter;
            family = presentFamily.Value;
        }

        if (physical.Handle == 0) throw new InvalidOperationException("No Android Vulkan graphics/present queue supports the requested profile.");
    }

    private uint? FindQueue(PhysicalDevice adapter)
    {
        uint count = 0;
        vk.GetPhysicalDeviceQueueFamilyProperties(adapter, &count, null);
        var families = new QueueFamilyProperties[count];
        fixed (QueueFamilyProperties* items = families)
            vk.GetPhysicalDeviceQueueFamilyProperties(adapter, &count, items);
        for (uint index = 0; index < count; index++) {
            Check(surfaceApi!.GetPhysicalDeviceSurfaceSupport(adapter, index, surface, out var supports), "vkGetPhysicalDeviceSurfaceSupportKHR");
            if (supports && families[index].QueueCount != 0 && families[index].QueueFlags.HasFlag(QueueFlags.GraphicsBit)) return index;
        }
        return null;
    }

    private HashSet<string> EnumerateExtensions(PhysicalDevice? adapter)
    {
        Result Query(uint* count, ExtensionProperties* values) => adapter is { } physicalDevice
            ? vk.EnumerateDeviceExtensionProperties(physicalDevice, (byte*)null, count, values)
            : vk.EnumerateInstanceExtensionProperties((byte*)null, count, values);
        uint count = 0;
        Check(Query(&count, null), "Enumerate extension count");
        var extensions = new ExtensionProperties[count];
        var names = new HashSet<string>(StringComparer.Ordinal);
        fixed (ExtensionProperties* items = extensions) {
            Check(Query(&count, items), "Enumerate extension names");
            for (int i = 0; i < count; i++) names.Add(Marshal.PtrToStringUTF8((nint)items[i].ExtensionName)!);
        }
        return names;
    }

    private bool? QueryFeature(PhysicalDevice adapter, HashSet<string> extensions, string extension, StructureType structure)
    {
        if (!extensions.Contains(extension)) return null;
        var field = new BooleanFeature { Type = structure };
        var info = new PhysicalDeviceFeatures2 { SType = StructureType.PhysicalDeviceFeatures2, PNext = &field };
        vk.GetPhysicalDeviceFeatures2(adapter, &info);
        return field.Enabled != 0;
    }

    private string? DriverOf(PhysicalDevice adapter, uint apiVersion, HashSet<string> extensions)
    {
        if (apiVersion < Vk.Version12 && !extensions.Contains("VK_KHR_driver_properties")) return null;
        var driver = new PhysicalDeviceDriverProperties { SType = StructureType.PhysicalDeviceDriverProperties };
        var props = new PhysicalDeviceProperties2 { SType = StructureType.PhysicalDeviceProperties2, PNext = &driver };
        vk.GetPhysicalDeviceProperties2(adapter, &props);
        return $"{driver.DriverID}: {Marshal.PtrToStringUTF8((nint)driver.DriverName)}, {Marshal.PtrToStringUTF8((nint)driver.DriverInfo)}";
    }

    private uint DebugMessage(DebugUtilsMessageSeverityFlagsEXT severity, DebugUtilsMessageTypeFlagsEXT types,
        DebugUtilsMessengerCallbackDataEXT* data, void* user)
    {
        if ((severity & DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt) != 0) Interlocked.Increment(ref validationErrors);
        Android.Util.Log.Warn("MfnWsiValidation", Marshal.PtrToStringUTF8((nint)data->PMessage) ?? "Vulkan message");
        return 0;
    }

    private uint DebugReport(uint flags, DebugReportObjectTypeEXT objectType, ulong handle,
        nuint location, int code, byte* layer, byte* message, void* user)
    {
        if ((flags & (uint)DebugReportFlagsEXT.ErrorBitExt) != 0) Interlocked.Increment(ref validationErrors);
        Android.Util.Log.Warn("MfnWsiValidation", Marshal.PtrToStringUTF8((nint)message) ?? "Vulkan message");
        return 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BooleanFeature
    {
        internal StructureType Type;
        internal void* Next;
        internal uint Enabled;
    }

    private static string VersionOf(uint v) => $"{(v >> 22) & 127}.{(v >> 12) & 1023}.{v & 4095}";

    private sealed class EntryPoints(Func<string, nint> resolve) : INativeContext
    {
        public nint GetProcAddress(string proc, int? slot = null) => resolve(proc);

        public bool TryGetProcAddress(string proc, out nint address, int? slot = null)
        {
            address = GetProcAddress(proc, slot);
            return address != 0;
        }

        public void Dispose() { }
    }

    private sealed class SystemLoader : INativeContext
    {
        private readonly nint module = NativeLibrary.Load("libvulkan.so");

        public nint GetProcAddress(string proc, int? slot = null) =>
            TryGetProcAddress(proc, out var address, slot) ? address : 0;

        public bool TryGetProcAddress(string proc, out nint address, int? slot = null) =>
            NativeLibrary.TryGetExport(module, proc, out address);

        public void Dispose() => NativeLibrary.Free(module);
    }
}
