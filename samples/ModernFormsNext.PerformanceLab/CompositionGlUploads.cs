using System.Runtime.InteropServices;

namespace ModernFormsNext.PerformanceLab;

// Observe dispatched GL commands. Byte sizes describe pixel payload, excluding row padding and driver traffic.
internal sealed class CompositionGlUploads(Func<string, nint> resolve)
{
    internal sealed record Counter(string Api, int Width, int Height, uint Format, uint Type, long Calls, long? Bytes);
    private readonly Dictionary<string, Delegate> wrappers = new();
    private readonly Dictionary<(string Api, int Width, int Height, uint Format, uint Type), long> calls = new();
    private uint unpackBuffer;

    internal nint Resolve(string name)
    {
        nint pointer = resolve(name);
        if (pointer == 0) return 0;
        if (wrappers.TryGetValue(name, out var cached)) return Marshal.GetFunctionPointerForDelegate(cached);
        Delegate? wrapper = name switch
        {
            "glTexSubImage2D" => WrapSub(Marshal.GetDelegateForFunctionPointer<SubImage>(pointer)),
            "glTexImage2D" => WrapImage(Marshal.GetDelegateForFunctionPointer<Image>(pointer)),
            "glBindBuffer" => WrapBind(Marshal.GetDelegateForFunctionPointer<BindBuffer>(pointer)),
            _ => null
        };
        if (wrapper is null) return pointer;
        wrappers.Add(name, wrapper);
        return Marshal.GetFunctionPointerForDelegate(wrapper);
    }

    internal Counter[] Capture() => Result(calls.Select(pair => (pair.Key, pair.Value)));

    internal Counter[] Difference(Counter[] before)
    {
        var old = before.ToDictionary(x => (x.Api, x.Width, x.Height, x.Format, x.Type), x => x.Calls);
        return Result(calls.Select(pair => (pair.Key, pair.Value - old.GetValueOrDefault(pair.Key))));
    }

    private static Counter[] Result(IEnumerable<((string Api, int Width, int Height, uint Format, uint Type) Key, long Calls)> input) =>
        input.Where(pair => pair.Calls > 0).Select(pair =>
        {
            var (api, width, height, format, type) = pair.Key;
            int bytes = type == 0x1401 ? format switch { 0x1908 or 0x80e1 => 4, 0x1907 => 3, 0x8227 => 2, 0x1903 or 0x1906 => 1, _ => 0 } : 0;
            return new Counter(api, width, height, format, type, pair.Calls,
                bytes == 0 ? null : (long)width * height * bytes * pair.Calls);
        }).ToArray();

    private void Count(string api, int width, int height, uint format, uint type, nint pixels)
    {
        if ((pixels == 0 && unpackBuffer == 0) || width <= 0 || height <= 0) return;
        var key = (api, width, height, format, type);
        calls[key] = calls.GetValueOrDefault(key) + 1;
    }

    private SubImage WrapSub(SubImage fn) => (target, level, x, y, width, height, fmt, type, ptr) =>
    {
        fn(target, level, x, y, width, height, fmt, type, ptr);
        Count("glTexSubImage2D", width, height, fmt, type, ptr);
    };

    private Image WrapImage(Image fn) => (target, level, internalFormat, width, height, border, fmt, type, ptr) =>
    {
        fn(target, level, internalFormat, width, height, border, fmt, type, ptr);
        Count("glTexImage2D", width, height, fmt, type, ptr);
    };

    private BindBuffer WrapBind(BindBuffer fn) => (target, id) =>
    {
        fn(target, id);
        if (target == 0x88ec) unpackBuffer = id;
    };

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void SubImage(uint target, int level, int x, int y, int width, int height, uint format, uint type, nint pixels);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void Image(uint target, int level, int internalFormat, int width, int height, int border, uint format, uint type, nint pixels);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void BindBuffer(uint target, uint id);
}
