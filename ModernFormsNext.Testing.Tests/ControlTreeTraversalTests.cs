using ModernFormsNext.Navigation;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class ControlTreeTraversalTests
{
    [Fact]
    public void FormQueryIncludesTopLevelMatchesAndStopsBeforeWindowChrome()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var direct = form.Controls.Add(new Button());
        var group = form.Controls.Add(new Panel());
        var nested = group.Controls.Add(new Button());
        using var window = host.Show(form, 320, 180);

        var buttons = form.Controls.SelectMany(root => root.Descendants<Button>(includeSelf: true));
        Assert.Equal(new[] { direct, nested }, buttons);
        Assert.Empty(direct.Ancestors());
        Assert.Same(group, Assert.Single(nested.Ancestors()));
        Assert.Same(form, nested.FindForm());
    }

    [Fact]
    public void ClickHandlerFindsTheAuthoredPanelAndUpdatesItsLabel()
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var panel = form.Controls.Add(new Panel { Dock = DockStyle.Fill });
        var status = panel.Controls.Add(new Label { Top = 60, Text = "Pending" });
        var save = panel.Controls.Add(new Button { Text = "Save", Bounds = new(10, 10, 90, 30) });
        save.Click += (_, _) =>
        {
            var owner = save.ClosestAncestor<Panel>();
            Assert.NotNull(owner);
            Assert.Same(panel, owner);
            Assert.Single(save.Ancestors());
            var message = owner.FirstDescendant<Label>();
            Assert.NotNull(message);
            message.Text = "Saved";
        };

        using var window = host.Show(form, 320, 180);
        var action = panel.FirstDescendant<Button>(button => button.Text == "Save");
        Assert.NotNull(action);
        Assert.Same(save, action);
        window.Input.Click(action);
        Assert.Equal("Saved", status.Text);
        Assert.Equal(new Control[] { status, save }, panel.Descendants());
    }
}
