using System.Reflection;
using SkiaSharp;

var assembly = typeof(GRContext).Assembly;
Console.WriteLine(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
Console.WriteLine($"Native Skia: {SkiaSharpVersion.Native}");

string[] concepts = ["Vulkan", "Flush", "Submit", "Semaphore", "Wait", "ImageInfo", "Layout", "State"];
var types = new[] { typeof(GRContext), typeof(SKSurface), typeof(GRBackendRenderTarget), typeof(GRBackendTexture) };
foreach (var type in types) {
    Console.WriteLine(type.FullName);
    foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                 .Where(member => concepts.Any(concept => member.Name.Contains(concept, StringComparison.Ordinal)))
                 .OrderBy(member => member.Name, StringComparer.Ordinal))
        Console.WriteLine($"  {method}");
}

// In a native client the next steps require vkAcquireNextImageKHR, a wait for Ganesh,
// a flush that signals completion and supplies a presentable layout, and a checked submit.
// This audit lists the published contract without issuing unsupported WSI operations.
