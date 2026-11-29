using System.Runtime.InteropServices;

namespace ModernFormsNext.PerformanceLab;

/// <summary>GL_TIME_ELAPSED around Ganesh submission. Queries are read only after the workload drains.</summary>
internal sealed class GlTimerQueries : IDisposable
{
    private readonly uint[] ids;
    private readonly BeginQuery begin;
    private readonly EndQuery end;
    private readonly ReadQuery read;
    private readonly DeleteQueries delete;
    private bool disposed;

    private GlTimerQueries(Func<string, nint> resolve, int count)
    {
        var create = Load<CreateQueries>(resolve("glGenQueries"));
        begin = Load<BeginQuery>(resolve("glBeginQuery"));
        end = Load<EndQuery>(resolve("glEndQuery"));
        read = Load<ReadQuery>(resolve("glGetQueryObjectui64v"));
        delete = Load<DeleteQueries>(resolve("glDeleteQueries"));
        ids = new uint[count];
        create(ids.Length, ids);
    }

    internal static GlTimerQueries? TryCreate(Func<string, nint> resolve, int count)
        => resolve("glGetQueryObjectui64v") == 0 ? null : new(resolve, count);

    internal void Begin(int index) => begin(0x88BF, ids[index]);
    internal void End() => end(0x88BF);

    internal double[] ReadMilliseconds()
    {
        var values = new double[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            read(ids[i], 0x8866, out ulong ns);
            values[i] = ns / 1_000_000d;
        }
        if (values.All(time => time <= 0))
            throw new InvalidOperationException("The advertised GL timer provider returned no measurements.");
        return values;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        delete(ids.Length, ids);
    }
    private static T Load<T>(nint address) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(address);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void CreateQueries(int count, [Out] uint[] ids);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void DeleteQueries(int count, uint[] ids);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void BeginQuery(uint target, uint id);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void EndQuery(uint target);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void ReadQuery(uint id, uint name, out ulong ns);
}
