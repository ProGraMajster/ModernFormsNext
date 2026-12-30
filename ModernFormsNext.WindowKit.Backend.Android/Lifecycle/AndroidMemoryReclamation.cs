using ModernFormsNext.WindowKit.Backend.Lifecycle;

namespace ModernFormsNext.WindowKit.Backend.Android.Lifecycle;

// Application callbacks and the lifecycle publisher share the main Looper. Only the
// aggregated lifecycle crosses this boundary, never an Activity or its Context.
internal sealed class AndroidMemoryReclamation
{
    private readonly PlatformApplicationLifecyclePublisher lifecycle;
    private bool hidden;
    private bool stopped;

    internal AndroidMemoryReclamation(PlatformApplicationLifecyclePublisher lifecycle)
    {
        this.lifecycle = lifecycle;
        Service = new MemoryReclamationService(lifecycle);
        lifecycle.LifecycleChanged += Changed;
        Service.Stopping += () =>
        {
            stopped = true;
            lifecycle.LifecycleChanged -= Changed;
        };
    }

    internal MemoryReclamationService Service { get; }

    internal void Attach(Action register, Action unregister)
    {
        // Install cleanup first. Registration can report failure after taking ownership.
        // Stopping marks this instance stale before calling the native unregister method.
        Service.Stopping += unregister;
        register();
    }

    private void Changed(object? sender, PlatformApplicationLifecycleEventArgs args)
    {
        if (args.Current.State == PlatformApplicationLifecycleState.Foreground)
            hidden = false;
        else if (args.Current.Phase == PlatformApplicationPhase.Suspended)
            Hidden();
    }

    internal void Trim(int level)
    {
        // TRIM_MEMORY_UI_HIDDEN and TRIM_MEMORY_BACKGROUND only. Ignore late callbacks
        // after return and deprecated foreground pressure levels.
        if (!stopped && level is 20 or 40 && lifecycle.State == PlatformApplicationLifecycleState.Background)
            Hidden();
    }

    private void Hidden()
    {
        if (hidden || stopped) return;
        hidden = true;
        Service.Publish(MemoryReclamationReason.UiHidden);
    }
}
