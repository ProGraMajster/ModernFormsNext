using Silk.NET.Vulkan;
using SkiaSharp;
using Image = Silk.NET.Vulkan.Image;

namespace ModernFormsNext.GpuQualification;

/// <summary>Owns a non-presentable image borrowed by a shorter-lived Ganesh context.</summary>
internal sealed unsafe class VulkanImage : IDisposable
{
    private readonly Vk vk;
    private readonly Device device;
    private Image image;
    private DeviceMemory memory;

    internal GRVkImageInfo Info { get; }

    internal VulkanImage(Vk vk, PhysicalDevice physical, Device device, uint family)
    {
        this.vk = vk;
        this.device = device;
        const Format format = Format.R8G8B8A8Unorm;
        const ImageUsageFlags usage = ImageUsageFlags.ColorAttachmentBit |
            ImageUsageFlags.TransferSrcBit | ImageUsageFlags.TransferDstBit;
        var create = new ImageCreateInfo {
            SType = StructureType.ImageCreateInfo, ImageType = ImageType.Type2D, Format = format,
            Extent = new Extent3D(256, 256, 1), MipLevels = 1, ArrayLayers = 1,
            Samples = SampleCountFlags.Count1Bit, Tiling = ImageTiling.Optimal, Usage = usage,
            SharingMode = SharingMode.Exclusive, InitialLayout = ImageLayout.Undefined
        };
        VulkanProbe.Check(vk.CreateImage(device, &create, null, out image), "vkCreateImage");
        try {
            vk.GetImageMemoryRequirements(device, image, out var requirements);
            vk.GetPhysicalDeviceMemoryProperties(physical, out var properties);
            var allocate = new MemoryAllocateInfo {
                SType = StructureType.MemoryAllocateInfo, AllocationSize = requirements.Size,
                MemoryTypeIndex = SelectMemoryType(properties, requirements.MemoryTypeBits)
            };
            VulkanProbe.Check(vk.AllocateMemory(device, &allocate, null, out memory), "vkAllocateMemory");
            VulkanProbe.Check(vk.BindImageMemory(device, image, memory, 0), "vkBindImageMemory");
            Info = new GRVkImageInfo {
                Image = image.Handle, Alloc = new GRVkAlloc { Memory = memory.Handle, Size = requirements.Size },
                ImageTiling = (uint)ImageTiling.Optimal, ImageLayout = (uint)ImageLayout.Undefined,
                Format = (uint)format, ImageUsageFlags = (uint)usage, SampleCount = 1, LevelCount = 1,
                CurrentQueueFamily = family, SharingMode = (uint)SharingMode.Exclusive
            };
        }
        catch {
            Dispose();
            throw;
        }
    }

    private static uint SelectMemoryType(PhysicalDeviceMemoryProperties properties, uint bits)
    {
        for (int i = 0; i < properties.MemoryTypeCount; i++) {
            if ((bits & (1u << i)) != 0 && properties.MemoryTypes[i].PropertyFlags.HasFlag(MemoryPropertyFlags.DeviceLocalBit))
                return (uint)i;
        }
        throw new InvalidOperationException("No device-local memory type supports the private Vulkan image.");
    }

    public void Dispose()
    {
        if (image.Handle != 0) vk.DestroyImage(device, image, null);
        if (memory.Handle != 0) vk.FreeMemory(device, memory, null);
        image = default;
        memory = default;
    }
}
