using Android.Content;
using Android.Content.Res;

namespace ModernFormsNext.WindowKit.Backend.Android.Lifecycle;

internal sealed class AndroidTrimCallbacks(AndroidMemoryReclamation memory, Action<string>? diagnostics)
    : Java.Lang.Object, IComponentCallbacks2
{
    internal void Register(global::Android.App.Application application)
    {
        // Lifecycle delivery remains available even if Android refuses trim callbacks.
        memory.Attach(
            () =>
            {
                try { application.RegisterComponentCallbacks(this); }
                catch (Java.Lang.RuntimeException error) { Report($"Trim registration failed ({error.GetType().Name})."); }
            },
            () =>
            {
                try { application.UnregisterComponentCallbacks(this); }
                catch (Java.Lang.RuntimeException error) { Report($"Trim unregistration failed ({error.GetType().Name})."); }
            });
    }

    private void Report(string message)
    {
        try { AndroidLogger.Write(message, diagnostics); }
        catch (Exception error)
        {
            // A diagnostic sink must not interrupt native shutdown.
            System.Diagnostics.Trace.TraceError("Memory diagnostic sink failed: {0}", error.GetType().Name);
        }
    }

    public void OnTrimMemory(TrimMemory level)
    {
        try { memory.Trim((int)level); }
        catch (AggregateException error)
        {
            Report($"Memory reclamation failed for {error.InnerExceptions.Count} subscriber(s).");
        }
    }

    // Required by IComponentCallbacks. Configuration and legacy low-memory callbacks
    // provide no additional modern trim opportunity.
    public void OnConfigurationChanged(Configuration newConfig) { }
    public void OnLowMemory() { }
}
