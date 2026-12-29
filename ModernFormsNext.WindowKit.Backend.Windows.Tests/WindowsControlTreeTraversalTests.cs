using ModernFormsNext.Navigation;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

[Collection(WindowsUiCollection.Name)]
public sealed class WindowsControlTreeTraversalTests
{
    [Fact]
    public void ShownFormKeepsClientAreaAndWindowAdapterPrivate()
    {
        using var form = new Form();
        var panel = form.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var button = panel.Controls.Add(new Button());
        form.Show();
        try
        {
            Assert.Same(button, Assert.Single(panel.Descendants()));
            Assert.Same(panel, Assert.Single(button.Ancestors()));
            Assert.Empty(panel.Ancestors());
        }
        finally { form.Close(); }
    }
}
