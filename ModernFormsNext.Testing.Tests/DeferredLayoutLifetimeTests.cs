using System.Runtime.CompilerServices;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class DeferredLayoutLifetimeTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NestedResumeReleasesRemovedChildWithoutAnExtraLayout(bool performLayout)
    {
        using var host = ModernFormsTestHost.Create();
        var parent = new Panel();
        host.Show(parent);
        var child = RemoveWhileSuspended(parent, performLayout);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(child.IsAlive);
        GC.KeepAlive(parent);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference RemoveWhileSuspended(Panel parent, bool performLayout)
    {
        var child = parent.Controls.Add(new Control());
        int layouts = 0;
        parent.Layout += (_, _) => layouts++;
        parent.SuspendLayout();
        parent.SuspendLayout();
        parent.PerformLayout(child, nameof(Control.Width));
        parent.Controls.Remove(child);
        parent.ResumeLayout();
        Assert.Equal(0, layouts);
        parent.PerformLayout(child, nameof(Control.Height));
        Assert.Equal(0, layouts);
        parent.ResumeLayout(performLayout);
        Assert.Equal(performLayout ? 1 : 0, layouts);
        return new WeakReference(child);
    }
}
