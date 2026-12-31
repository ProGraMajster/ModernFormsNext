using ModernFormsNext.WindowKit.Platform.Services;
using IOPath = System.IO.Path;

namespace ModernFormsNext.WindowKit.Platform.Storage;

/// <summary>Supplies purpose-specific parent paths for <see cref="AppPrivateDirectories.Resolve"/>.</summary>
/// <remarks>
/// Implementations are caller-owned. Return stable absolute local paths without probing, creating
/// or deleting anything. The resolver appends the validated application identity to each parent.
/// Avoid aliases including links and short names. Calls are synchronous on the caller's thread.
/// </remarks>
public interface IAppPrivateStorageProvider
{
    /// <summary>Looks up the durable and disposable parent paths for this session.</summary>
    /// <returns>Distinct, non-nested paths, or a null entry if a parent is unavailable.</returns>
    (string? Data, string? Cache) GetParents();
}

/// <summary>Immutable paths for one application in the current user or package context.</summary>
/// <remarks>
/// Keep the result with the application session. Lookup does not create application directories,
/// check access, transfer data or change the UI. The OS can provision its own parent directories.
/// Parent names retain their Unicode spelling. Comparison also checks NFC equivalents.
/// Path isolation is lexical and does not protect against links or other processes.
/// </remarks>
/// <example>
/// <code>
/// var roots = AppPrivateDirectories.Resolve("example-reader");
/// string index = System.IO.Path.Combine(roots.Data, "index.json");
/// </code>
/// </example>
public sealed class AppPrivateDirectories
{
    private AppPrivateDirectories(string data, string cache) => (Data, Cache) = (data, cache);

    /// <summary>Gets the durable directory for application-owned data.</summary>
    /// <value>An absolute path that might not exist or be writable.</value>
    public string Data { get; }

    /// <summary>Gets the disposable directory for regenerable content.</summary>
    /// <value>An absolute path whose contents may disappear at any time.</value>
    public string Cache { get; }

    /// <summary>Resolves both paths without registering the application or its provider globally.</summary>
    /// <param name="identity">A stable 1–64 character lowercase ASCII identifier. Start and end
    /// with a letter or digit. Interior hyphens are allowed. Windows device names are reserved.</param>
    /// <param name="provider">An explicit provider for this call, or null for the active backend.</param>
    /// <returns>A snapshot of both paths. The caller controls all file operations and backup policy.</returns>
    /// <exception cref="ArgumentNullException">The identity is null.</exception>
    /// <exception cref="ArgumentException">The identity violates the identifier rules.</exception>
    /// <exception cref="PlatformServiceException">NotSupported for a missing or unsupported provider,
    /// PermissionDenied on denied lookup, or Unavailable for other provider or path failures.</exception>
    /// <exception cref="OperationCanceledException">The provider canceled lookup. Only the
    /// cancellation token is preserved.</exception>
    /// <remarks>Call after backend initialization unless supplying a provider. No UI thread is
    /// required by the native providers. Handle write errors at the point of use.</remarks>
    public static AppPrivateDirectories Resolve(string identity, IAppPrivateStorageProvider? provider = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (identity.Length is < 1 or > 64 || identity[0] == '-' || identity[^1] == '-' ||
            identity.Any(c => c != '-' && !char.IsAsciiDigit(c) && !char.IsAsciiLetterLower(c)) ||
            IsDevice(identity))
            throw new ArgumentException("Invalid application identity.", nameof(identity));

        provider ??= AvaloniaGlobals.GetService<IAppPrivateStorageProvider>()
            ?? throw new PlatformServiceException(PlatformServiceStatus.NotSupported);
        try
        {
            var (data, cache) = provider.GetParents();
            string first = Parent(data);
            string second = Parent(cache);
            // Normalizing an actual profile path could select a different directory.
            // Use NFC copies only to catch additional aliases on normalizing file systems.
            if (Overlap(first, second) || Overlap(first.Normalize(), second.Normalize()))
                throw new InvalidOperationException();

            return new(first + identity, second + identity);
        }
        catch (OperationCanceledException canceled)
        {
            throw new OperationCanceledException(canceled.CancellationToken);
        }
        catch (PlatformServiceException failure) when (failure.Status is
            PlatformServiceStatus.NotSupported or PlatformServiceStatus.PermissionDenied)
        {
            // Preserve only storage outcomes. Exception.Data may itself contain private values.
            throw new PlatformServiceException(failure.Status);
        }
        catch (UnauthorizedAccessException)
        {
            throw new PlatformServiceException(PlatformServiceStatus.PermissionDenied);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Provider and file-system exceptions can include private paths, even in inner exceptions.
            throw new PlatformServiceException(PlatformServiceStatus.Unavailable);
        }
    }

    // Parent includes the separator so siblings such as data and database remain valid.
    private static bool Overlap(string first, string second) =>
        first.StartsWith(second, StringComparison.OrdinalIgnoreCase) ||
        second.StartsWith(first, StringComparison.OrdinalIgnoreCase);

    private static string Parent(string? path)
    {
        // Validate components directly. Expanding short paths can consult the file system,
        // and collapsing ".." before checking containment would hide a provider error.
        if (string.IsNullOrWhiteSpace(path) || !IOPath.IsPathFullyQualified(path))
            throw new ArgumentException();

        char separator = IOPath.DirectorySeparatorChar;
        string root = IOPath.GetPathRoot(path)!;
        if (separator == '\\' && (root.Length != 3 || !char.IsAsciiLetter(root[0]) || root[1] != ':'))
            throw new ArgumentException();

        string full = IOPath.TrimEndingDirectorySeparator(path);
        if (full.Length <= root.Length || path.Any(char.IsControl) ||
            path.Contains(separator == '/' ? '\\' : '/'))
            throw new ArgumentException();

        var invalid = IOPath.GetInvalidFileNameChars();
        foreach (string segment in full[root.Length..].Split(separator))
        {
            if (segment.Length == 0 || segment.EndsWith('.') || segment.EndsWith(' ') ||
                segment.Contains(':') || segment.IndexOfAny(invalid) >= 0 ||
                IsDevice(segment.Split('.')[0].TrimEnd(' ')))
                throw new ArgumentException();
        }

        return full + IOPath.DirectorySeparatorChar;
    }

    private static bool IsDevice(string name) => name.ToLowerInvariant() is
        "con" or "aux" or "nul" or "prn" or "conin$" or "conout$" or
        ['c', 'o', 'm', >= '0' and <= '9' or '¹' or '²' or '³'] or
        ['l', 'p', 't', >= '0' and <= '9' or '¹' or '²' or '³'];
}
