using ModernFormsNext.WindowKit.Platform.Storage;

namespace ModernFormsNext.Testing;

/// <summary>Provides caller-selected private directory parents in one test host.</summary>
/// <remarks>Configure before use on the host thread. The host never manages files or disposes the supplied provider.</remarks>
public sealed class TestAppPrivateStorageProvider : IAppPrivateStorageProvider
{
    private bool disposed;
    private IAppPrivateStorageProvider? provider;

    internal TestAppPrivateStorageProvider() { }

    /// <summary>Gets or sets the provider used by the host.</summary>
    /// <value>Null by default to simulate unavailable storage without consulting a native profile.</value>
    /// <exception cref="ObjectDisposedException">The owning host was disposed.</exception>
    public IAppPrivateStorageProvider? Provider
    {
        get { ObjectDisposedException.ThrowIf(disposed, this); return provider; }
        set { ObjectDisposedException.ThrowIf(disposed, this); provider = value; }
    }

    /// <inheritdoc/>
    public (string? Data, string? Cache) GetParents() => Provider?.GetParents() ?? default;

    internal void Dispose()
    {
        disposed = true;
        provider = null;
    }
}
