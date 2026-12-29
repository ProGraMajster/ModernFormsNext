using ModernFormsNext.Navigation;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

[Collection(AndroidTextInputUiCollection.Name)]
public sealed class AndroidControlTreeTraversalTests
{
    [Fact]
    public void SurfaceReattachmentDoesNotExposeTheSurfaceRoot()
    {
        using var root = new Panel();
        var button = root.Controls.Add(new Button());
        var ancestors = button.Ancestors();

        for (int i = 0; i < 2; i++)
        {
            using var surface = new SkiaControlSurface(root);
            surface.Resize(480, 160);
            Assert.NotNull(root.Parent);
            Assert.Same(root, Assert.Single(ancestors));
            Assert.Same(button, surface.Root.FirstDescendant<Button>());
        }

        Assert.Null(root.Parent);
        Assert.Same(root, Assert.Single(ancestors));
    }
}
