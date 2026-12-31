using ModernFormsNext.WindowKit.Backend.Windows.Win32;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

public sealed class WindowIconOwnershipTests
{
    [Fact]
    public void OnlyCreatedHandlesAreReleasedOnceAfterDetachment()
    {
        using var source = new SKBitmap(2, 2);
        var api = new IconApi { Current = 99 }; // Borrowed class handle.
        var window = new WindowIcon(api);
        window.Replace(source);
        window.Replace(source);
        Assert.Equal(new nint[] { 1 }, api.Released);
        api.Current = 100; // Native client displaced our second allocation.
        window.Replace(source);
        window.Replace(null);
        window.Replace(null);
        Assert.Equal(new nint[] { 1, 2, 3 }, api.Released);
        window.Replace(source);
        api.Current = 0;
        window.WindowDestroyed();
        window.WindowDestroyed();
        Assert.Throws<ObjectDisposedException>(() => window.Replace(source));
        Assert.Equal(new nint[] { 1, 2, 3, 4 }, api.Released);
        Assert.NotEqual(0, source.Handle);
    }

    [Fact]
    public void FailedCreationAndRejectedInstallKeepPreviousIconAlive()
    {
        using var source = new SKBitmap(2, 2);
        var api = new IconApi();
        var window = new WindowIcon(api);
        window.Replace(source);
        api.FailCreation = true;
        Assert.Throws<InvalidOperationException>(() => window.Replace(source));
        Assert.Empty(api.Released);
        api.FailCreation = false;
        api.Reject = true;
        Assert.Throws<InvalidOperationException>(() => window.Replace(source));
        Assert.Throws<InvalidOperationException>(() => window.Replace(null));
        Assert.Equal(1, api.Current);
        Assert.Equal(new nint[] { 2 }, api.Released);
        api.Reject = false;
        window.Replace(null);
        Assert.Equal(new nint[] { 2, 1 }, api.Released);
    }

    [Fact]
    public void DestructionInsideInstallDefersBothReleasesUntilSendReturns()
    {
        using var source = new SKBitmap(2, 2);
        var api = new IconApi();
        var window = new WindowIcon(api);
        window.Replace(source);
        api.OnInstall = () =>
        {
            Assert.Throws<InvalidOperationException>(() => window.Replace(null));
            api.Current = 0;
            window.WindowDestroyed();
            Assert.Empty(api.Released);
        };
        Assert.Throws<ObjectDisposedException>(() => window.Replace(source));
        window.WindowDestroyed();
        Assert.Equal(new nint[] { 2, 1 }, api.Released);
    }

    [Theory]
    [InlineData("before", false)]
    [InlineData("after", false)]
    [InlineData("read", false)]
    [InlineData("before", true)]
    [InlineData("after", true)]
    [InlineData("read", true)]
    public void UncertainInstallPreservesErrorAndHandlesUntilDisplacementOrTeardown(string stage, bool close)
    {
        using var source = new SKBitmap(2, 2);
        var api = new IconApi();
        var window = new WindowIcon(api);
        window.Replace(source);
        var failure = new InvalidOperationException("Native callback failure");
        if (stage == "before") api.BeforeInstall = () => throw failure;
        if (stage == "after") api.OnInstall = () => throw failure;
        if (stage == "read") api.OnRead = () => throw failure;
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => window.Replace(source)));
        api.BeforeInstall = api.OnInstall = api.OnRead = null;
        Assert.Equal(stage == "before" ? 1 : 2, api.Current);
        Assert.DoesNotContain(api.Current, api.Released);
        if (!close)
        {
            window.Replace(source);
            Assert.Equal(3, api.Current);
            Assert.Equal(new nint[] { 1, 2 }, api.Released.Order());
        }
        api.Current = 0;
        window.WindowDestroyed();
        window.WindowDestroyed();
        Assert.Equal(close ? new nint[] { 1, 2 } : new nint[] { 1, 2, 3 }, api.Released.Order());
    }

    [Fact]
    public void BorrowedSmallIconAndAliasedOwnedHandleAreNeverDestroyedWhileInstalled()
    {
        using var source = new SKBitmap(2, 2);
        var api = new IconApi { Small = 99 };
        var window = new WindowIcon(api);
        window.Replace(source);
        api.Small = api.Current;
        window.Replace(source);
        Assert.Empty(api.Released);
        window.Replace(null);
        Assert.Equal(new nint[] { 2 }, api.Released);
        api.Small = 99;
        window.Replace(null);
        window.WindowDestroyed();
        Assert.Equal(new nint[] { 2, 1 }, api.Released);
    }

    private sealed class IconApi : IWindowIconApi
    {
        private int next;
        internal List<nint> Released { get; } = [];
        internal bool FailCreation, Reject;
        internal Action? BeforeInstall, OnInstall, OnRead;
        public nint Small { get; set; }
        private nint current;
        public nint Current
        {
            get { OnRead?.Invoke(); return current; }
            set => current = value;
        }
        public nint Create(SKBitmap source) => FailCreation ? 0 : ++next;

        public void Install(nint icon)
        {
            BeforeInstall?.Invoke();
            if (!Reject) Current = icon;
            OnInstall?.Invoke();
        }

        public void Release(nint icon)
        {
            Assert.NotEqual(current, icon);
            Assert.NotEqual(Small, icon);
            Released.Add(icon);
        }
    }
}
