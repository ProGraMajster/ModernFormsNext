namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

// Native context details stay below the shared Win32 child/Skia frame lease.
internal interface IWindowsGlContext : IDisposable
{
    bool UsesGles { get; }
    bool ContextDestroyed { get; }
    string? BudgetDeviceId => null;
    nint Resolve(string name);
    void Enter();
    void Leave();
    bool TryEnterForCleanup();
    (string Device, string Vendor, string Version) ReadIdentity();
    void CheckStatus() { }
    void Swap();
}
