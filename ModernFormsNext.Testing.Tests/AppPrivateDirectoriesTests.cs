using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform.Services;
using ModernFormsNext.WindowKit.Platform.Storage;
using Xunit;
using IOPath = System.IO.Path;

namespace ModernFormsNext.Testing.Tests;

public sealed class AppPrivateDirectoriesTests
{
    private sealed class Parents(string? data, string? cache) : IAppPrivateStorageProvider
    {
        public (string? Data, string? Cache) GetParents() => (data, cache);
    }

    private sealed class Failure(Exception error) : IAppPrivateStorageProvider
    {
        public (string? Data, string? Cache) GetParents() => throw error;
    }

    private static readonly string Base = IOPath.Combine(IOPath.GetTempPath(), "synthetic-615");
    private static Parents Portable(string session) =>
        new(IOPath.Combine(Base, session, "data"), IOPath.Combine(Base, session, "database"));

    [Fact]
    public void RejectsUnsafeOrAmbiguousIdentityBeforeProviderLookup()
    {
        var provider = new Failure(new IOException());
        Assert.Throws<ArgumentNullException>(() => AppPrivateDirectories.Resolve(null!, provider));
        foreach (string name in new[] { "", ".", "..", "../value", "a/b", @"a\b", @"\\host\share", "/root",
                     "c:relative", @"c:\root", "a:stream", "a.", "a ", " a", "a\0", "a\n", "con", "prn", "nul",
                     "aux", "com1", "lpt9", "com0", "lpt¹", "con.txt", "App", "é", "e\u0301", "ａ", "a~1",
                     "-a", "a-", new string('a', 65) })
            Assert.Throws<ArgumentException>(() => AppPrivateDirectories.Resolve(name, provider));

        foreach (string name in new[] { "a", "1", "com10", "app-1", new string('b', 64) })
            Assert.True(AppPrivateDirectories.Resolve(name, Portable("one")).Data ==
                IOPath.Combine(Base, "one", "data", name));
    }

    [Fact]
    public void RejectsInvalidOrOverlappingParentsWithoutLeakingPaths()
    {
        string data = IOPath.Combine(Base, "private-value");
        foreach (string? other in new[] { null, "", "relative", data, data.ToUpperInvariant(), Base,
                     data + IOPath.DirectorySeparatorChar, IOPath.Combine(data, "nested"), IOPath.Combine(Base, "..", "cache"),
                     IOPath.Combine(Base, "cache."), IOPath.Combine(Base, "cache "), IOPath.Combine(Base, "nul"),
                     IOPath.Combine(Base, "aux.txt"), IOPath.Combine(Base, "COM¹.log"),
                     IOPath.Combine(Base, "stream:cache"), IOPath.Combine(Base, "bad\nname"),
                     IOPath.Combine(Base, "bad\0name"),
                     IOPath.Combine(Base, "a") + new string(IOPath.DirectorySeparatorChar, 2) + "b",
                     IOPath.Combine(Base, "cache") + new string(IOPath.DirectorySeparatorChar, 2),
                     IOPath.GetPathRoot(data), @"\\server\share\cache", @"\\?\C:\cache" })
        {
            Expect(new Parents(data, other), PlatformServiceStatus.Unavailable);
            Expect(new Parents(other, data), PlatformServiceStatus.Unavailable);
        }
        Expect(new Parents(IOPath.Combine(Base, "CAFÉ"), IOPath.Combine(Base, "café")),
            PlatformServiceStatus.Unavailable);
        string composed = IOPath.Combine(Base, "café");
        string decomposed = IOPath.Combine(Base, "CAFE\u0301");
        Expect(new Parents(composed, decomposed), PlatformServiceStatus.Unavailable);
        Expect(new Parents(decomposed, IOPath.Combine(composed, "nested")), PlatformServiceStatus.Unavailable);
        Expect(new Parents(IOPath.Combine(decomposed, "nested"), composed), PlatformServiceStatus.Unavailable);
        Expect(new Failure(new IOException(data, new Exception(data))), PlatformServiceStatus.Unavailable);
        Expect(new Failure(new UnauthorizedAccessException(data)), PlatformServiceStatus.PermissionDenied);

        static void Expect(IAppPrivateStorageProvider provider, PlatformServiceStatus expected)
        {
            var error = Assert.Throws<PlatformServiceException>(() => AppPrivateDirectories.Resolve("reader", provider));
            Assert.Equal(expected, error.Status);
            Assert.Null(error.InnerException);
            Assert.DoesNotContain("private-value", error.ToString());
        }
    }

    [Fact]
    public void PreservesOnlyStorageStatusOrCancellationWithoutProviderDetails()
    {
        foreach (var status in new[] { PlatformServiceStatus.NotSupported, PlatformServiceStatus.PermissionDenied,
                     PlatformServiceStatus.Unavailable, PlatformServiceStatus.Busy, PlatformServiceStatus.Success,
                     (PlatformServiceStatus)999 })
        {
            var failure = new PlatformServiceException(status);
            failure.Data["secret"] = "private-value";
            var error = Assert.Throws<PlatformServiceException>(() =>
                AppPrivateDirectories.Resolve("reader", new Failure(failure)));
            Assert.NotSame(failure, error);
            Assert.Equal(status is PlatformServiceStatus.PermissionDenied or PlatformServiceStatus.NotSupported
                ? status : PlatformServiceStatus.Unavailable, error.Status);
            Assert.Empty(error.Data);
            Assert.Null(error.InnerException);
        }

        using var source = new CancellationTokenSource();
        source.Cancel();
        var canceled = new OperationCanceledException("private-value", new IOException("private-value"), source.Token);
        var result = Assert.Throws<OperationCanceledException>(() =>
            AppPrivateDirectories.Resolve("reader", new Failure(canceled)));
        Assert.Equal(source.Token, result.CancellationToken);
        Assert.Null(result.InnerException);
        Assert.DoesNotContain("private-value", result.ToString());
    }

    [Fact]
    public void SingleTrailingSeparatorAndBoundaryIdentitiesRemainStableAcrossSessions()
    {
        foreach (string id in new[] { "x", new string('x', 64) })
        {
            string data = IOPath.Combine(Base, "data");
            string cache = IOPath.Combine(Base, "cache");
            var first = AppPrivateDirectories.Resolve(id, new Parents(data, cache));
            var next = AppPrivateDirectories.Resolve(id,
                new Parents(data + IOPath.DirectorySeparatorChar, cache + IOPath.DirectorySeparatorChar));
            Assert.True(first.Data == IOPath.Combine(data, id) && first.Data == next.Data);
            Assert.True(first.Cache == IOPath.Combine(cache, id) && first.Cache == next.Cache);
        }
    }

    [Fact]
    public async Task ConcurrentExplicitSessionsNeverReplaceTheActiveProvider()
    {
        var original = AvaloniaGlobals.GetService<IAppPrivateStorageProvider>();
        await Task.WhenAll(Enumerable.Range(0, 16).Select(index => Task.Run(() =>
        {
            string session = $"session-{index}";
            var roots = AppPrivateDirectories.Resolve("reader", Portable(session));
            Assert.True(roots.Data == IOPath.Combine(Base, session, "data", "reader"));
            Assert.True(roots.Cache == IOPath.Combine(Base, session, "database", "reader"));
            Assert.Same(original, AvaloniaGlobals.GetService<IAppPrivateStorageProvider>());
        })));
        Assert.Same(original, AvaloniaGlobals.GetService<IAppPrivateStorageProvider>());
    }

    [Fact]
    public void ScopedHostAndExplicitProviderRemainIndependentAcrossSessions()
    {
        var original = AvaloniaGlobals.GetService<IAppPrivateStorageProvider>();
        ExecutionContext captured;
        TestAppPrivateStorageProvider retained;
        using (var host = ModernFormsTestHost.Create())
        {
            retained = host.Services.PrivateStorage;
            retained.Provider = Portable("one");
            captured = ExecutionContext.Capture()!;
            var first = AppPrivateDirectories.Resolve("reader");
            var second = AppPrivateDirectories.Resolve("reader", Portable("two"));
            Assert.True(first.Cache == IOPath.Combine(Base, "one", "database", "reader"));
            Assert.True(second.Data == IOPath.Combine(Base, "two", "data", "reader"));
            Assert.True(first.Data == AppPrivateDirectories.Resolve("reader").Data);
            Assert.True(first.Data != AppPrivateDirectories.Resolve("other").Data);
        }
        Assert.Throws<ObjectDisposedException>(() => retained.GetParents());
        ExecutionContext.Run(captured, _ =>
            Assert.Same(original, AvaloniaGlobals.GetService<IAppPrivateStorageProvider>()), null);
        using var next = ModernFormsTestHost.Create();
        Assert.Equal(PlatformServiceStatus.Unavailable,
            Assert.Throws<PlatformServiceException>(() => AppPrivateDirectories.Resolve("reader")).Status);
    }

    [Fact]
    public void MissingRootsStayMissingAndReadOnlyFileIsPreserved()
    {
        var temporary = Directory.CreateTempSubdirectory();
        try
        {
            var provider = new Parents(IOPath.Combine(temporary.FullName, "durable"),
                IOPath.Combine(temporary.FullName, "cache"));
            var roots = AppPrivateDirectories.Resolve("reader", provider);
            Assert.Empty(temporary.EnumerateFileSystemInfos());
            Directory.CreateDirectory(roots.Data);
            // On Windows a directory's ReadOnly attribute does not deny writes. Avoid
            // changing ACLs and exercise a real unwritable parent on unprivileged Unix hosts.
            if (!OperatingSystem.IsWindows() && Environment.UserName != "root")
            {
                var mode = File.GetUnixFileMode(roots.Data);
                File.SetUnixFileMode(roots.Data, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                try
                {
                    var readOnly = AppPrivateDirectories.Resolve("reader", provider);
                    Assert.True(readOnly.Data == roots.Data);
                    Assert.Throws<UnauthorizedAccessException>(() =>
                        Directory.CreateDirectory(IOPath.Combine(readOnly.Data, "blocked")));
                    Assert.Empty(Directory.EnumerateFileSystemEntries(readOnly.Data));
                }
                finally { File.SetUnixFileMode(roots.Data, mode); }
            }
            string file = IOPath.Combine(roots.Data, "index");
            File.WriteAllText(file, "original");
            File.SetAttributes(file, FileAttributes.ReadOnly);
            try
            {
                var again = AppPrivateDirectories.Resolve("reader", provider);
                Assert.True(again.Data == roots.Data);
                Assert.False(Directory.Exists(roots.Cache));
                Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(file, "changed"));
                Assert.Equal("original", File.ReadAllText(file));
            }
            finally { File.SetAttributes(file, FileAttributes.Normal); }
        }
        finally { temporary.Delete(true); }
    }
}
