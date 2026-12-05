using System.Runtime.InteropServices;
using System.Text.Json;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;

namespace ModernFormsNext.GpuQualification;

internal static class Program
{
    [STAThread]
    private static unsafe int Main(string[] args)
    {
        if (args.Length is < 1 or > 3 || args.Skip(1).Any(arg => arg is not ("--validation" or "--graphite")))
            throw new ArgumentException("Usage: VulkanQualification.Windows <new output directory> [--validation] [--graphite]");
        bool graphite = args.Skip(1).Contains("--graphite");
        if (Directory.Exists(args[0])) throw new IOException("Choose a new results directory.");
        Directory.CreateDirectory(args[0]);
        nint module = GetModuleHandle(null);
        nint window = CreateWindowEx(0, "STATIC", "Vulkan WSI qualification", 0x00CF0000, 0, 0, 512, 512,
            0, 0, module, 0);
        if (window == 0) throw new InvalidOperationException("Could not create the hidden Win32 probe window.");
        try {
            var observation = VulkanProbe.Run("VK_KHR_win32_surface", CreateSurface, png => {
                using var file = File.Create(Path.Combine(args[0], "ganesh.png"));
                png.SaveTo(file);
            }, args.Skip(1).Contains("--validation"), graphite ? (name, png) => {
                using var file = File.Create(Path.Combine(args[0], $"{name}.png"));
                png.SaveTo(file);
            } : null);
            var json = JsonSerializer.Serialize(observation, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Path.Combine(args[0], "result.json"), json);
            Console.WriteLine(json);
            return 0;
        }
        finally { DestroyWindow(window); }

        SurfaceKHR CreateSurface(Vk vk, Instance instance)
        {
            if (!vk.TryGetInstanceExtension(instance, out KhrWin32Surface extension))
                throw new InvalidOperationException("VK_KHR_win32_surface could not be loaded.");
            using (extension) {
                var info = new Win32SurfaceCreateInfoKHR {
                    SType = StructureType.Win32SurfaceCreateInfoKhr, Hinstance = module, Hwnd = window
                };
                VulkanProbe.Check(extension.CreateWin32Surface(instance, &info, null, out var handle), "vkCreateWin32SurfaceKHR");
                return handle;
            }
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowEx(uint exStyle, string className, string title, uint style, int x, int y,
        int width, int height, nint parent, nint menu, nint instance, nint data);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint hwnd);
}
