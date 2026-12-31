using ModernFormsNext.WindowKit.Platform.Services;
using ModernFormsNext.WindowKit.Platform.Storage;
using Xunit;
using IOPath = System.IO.Path;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed class AndroidAppPrivateStorageTests
{
    [Fact]
    public void ManagedTargetWithoutNativeBackendReportsUnsupported()
    {
        var error = Assert.Throws<PlatformServiceException>(() => AppPrivateDirectories.Resolve("reader"));
        Assert.Equal(PlatformServiceStatus.NotSupported, error.Status);
    }

    [Fact]
    public void ManagedPackagePathsAreRefreshedAndCacheLossPreservesDurableContent()
    {
        var temporary = Directory.CreateTempSubdirectory();
        try
        {
            string files = IOPath.Combine(temporary.FullName, "files");
            string? cache = IOPath.Combine(temporary.FullName, "cache");
            var provider = new AndroidAppPrivateStorageProvider(() => files, () => cache);
            var first = AppPrivateDirectories.Resolve("reader", provider);
            Assert.True(first.Data == IOPath.Combine(files, "reader"));
            Assert.True(first.Cache == IOPath.Combine(cache, "reader"));
            Assert.Empty(temporary.EnumerateFileSystemInfos());

            Directory.CreateDirectory(first.Data);
            Directory.CreateDirectory(first.Cache);
            File.WriteAllText(IOPath.Combine(first.Data, "index"), "durable");
            File.WriteAllText(IOPath.Combine(first.Cache, "thumbnail"), "regenerable");
            Directory.Delete(first.Cache, true);

            var next = AppPrivateDirectories.Resolve("reader", provider);
            Assert.False(Directory.Exists(next.Cache));
            Assert.Equal("durable", File.ReadAllText(IOPath.Combine(next.Data, "index")));
            cache = null;
            Assert.Equal(PlatformServiceStatus.Unavailable,
                Assert.Throws<PlatformServiceException>(() => AppPrivateDirectories.Resolve("reader", provider)).Status);
            cache = IOPath.Combine(temporary.FullName, "new-cache");
            Assert.True(AppPrivateDirectories.Resolve("reader", provider).Cache == IOPath.Combine(cache, "reader"));
        }
        finally { temporary.Delete(true); }
    }
}
