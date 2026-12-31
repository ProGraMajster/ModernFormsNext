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
                     IOPath.GetPathRoot(data), @"\\server\share\cache", @"\\?\C:\cache" })
        {
            Expect(new Parents(data, other), PlatformServiceStatus.Unavailable);
            Expect(new Parents(other, data), PlatformServiceStatus.Unavailable);
        }
        Expect(new Failure(new IOException(data)), PlatformServiceStatus.Unavailable);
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
