using System.Globalization;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class NumericUpDownEditingTests : IDisposable
{
    private readonly CultureInfo originalCulture = CultureInfo.CurrentCulture;
    private readonly ModernFormsTestHost host = ModernFormsTestHost.Create();

    private (NumericUpDown Number, TextBox Editor, TestInput Input) Show(string culture, decimal value, int places = 0)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        var root = new Panel();
        var number = root.Controls.Add(new NumericUpDown { Minimum = -100, DecimalPlaces = places, Value = value });
        var input = host.Show(root, 400, 160).Input;
        var editor = (TextBox)((Control.ControlAccessibleObject)number.AccessibilityObject.GetChild(0)!).Owner!;
        Assert.True(input.Focus(editor));
        return (number, editor, input);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("pl-PL")]
    public void SelectAllThenTypeNegativeUpdatesValueBeforeCommit(string culture)
    {
        var (number, editor, input) = Show(culture, 12);
        var events = new List<string>();
        number.ValueChanged += (_, _) => events.Add($"change {number.Value}");
        number.ValueCommitted += (_, _) => events.Add($"commit {number.Value}");

        input.PressKey(Keys.Control | Keys.A);
        input.TextInput("-");
        Assert.Equal("-", editor.Text);
        Assert.Equal(12, number.Value);
        Assert.Empty(events);
        input.TextInput("5");
        Assert.Equal("-5", number.Text);
        Assert.Equal(-5, number.Value);
        Assert.Equal(["change -5"], events);
        input.PressKey(Keys.Enter);
        Assert.Equal(["change -5", "commit -5"], events);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("pl-PL")]
    public void LeadingSignCanBeInsertedOrReplacedButNotDuplicatedOrMoved(string culture)
    {
        var (number, editor, input) = Show(culture, 12);
        input.PressKey(Keys.Home);
        input.TextInput("-");
        Assert.Equal("-12", editor.Text);
        Assert.Equal(-12, number.Value);
        input.PressKey(Keys.Home);
        input.TextInput("-");
        Assert.Equal("-12", editor.Text);
        input.PressKey(Keys.Shift | Keys.Right);
        input.TextInput("-");
        // Retyping an identical character must consume the selection.
        input.TextInput("3");
        Assert.Equal("-312", editor.Text);
        Assert.Equal(-100, number.Value);
        input.PressKey(Keys.Enter);
        Assert.Equal("-100", editor.Text);

        number.Value = 12;
        input.PressKey(Keys.Home);
        input.PressKey(Keys.Right);
        input.PressKey(Keys.Shift | Keys.Right);
        input.TextInput("-");
        Assert.Equal("12", editor.Text);
        input.TextInput("4");
        Assert.Equal("14", editor.Text);
    }

    [Theory]
    [InlineData("en-US", ".", ",")]
    [InlineData("pl-PL", ",", ".")]
    public void RetypingSeparatorConsumesBackwardSelectionAndPreservesPrecision(string culture, string separator, string other)
    {
        var (number, editor, input) = Show(culture, 12.35m, 2);
        int changes = 0;
        number.ValueChanged += (_, _) => changes++;
        input.PressKey(Keys.End);
        input.PressKey(Keys.Left);
        input.PressKey(Keys.Left);
        input.PressKey(Keys.Shift | Keys.Left);
        input.TextInput(other);
        Assert.Equal($"12{separator}35", editor.Text);
        input.TextInput(separator);
        Assert.Equal(0, changes);
        input.TextInput(separator);
        Assert.Equal($"12{separator}35", editor.Text);
        input.TextInput("4");
        Assert.Equal($"12{separator}435", editor.Text);
        Assert.Equal(12.44m, number.Value);
        input.PressKey(Keys.Enter);
        Assert.Equal($"12{separator}44", editor.Text);
        Assert.Equal(1, changes);
    }

    [Theory]
    [InlineData("en-US", ".")]
    [InlineData("pl-PL", ",")]
    public void EditingRestrictionsPreserveTextAndValue(string culture, string separator)
    {
        var (number, editor, input) = Show(culture, 12);
        number.Minimum = 0;
        input.PressKey(Keys.Control | Keys.A);
        input.TextInput("-");
        input.TextInput(separator);
        Assert.Equal("12", editor.Text);
        number.AllowDecimalValues = true;
        input.TextInput(separator);
        Assert.Equal("12", editor.Text);
        number.Minimum = -100;
        number.DecimalPlaces = 2;
        number.ReadOnly = true;
        input.PressKey(Keys.Control | Keys.A);
        input.TextInput("-5");
        Assert.Equal($"12{separator}00", editor.Text);
        number.ReadOnly = false;
        number.AllowManualEdit = false;
        input.PressKey(Keys.Control | Keys.A);
        input.TextInput("-5");
        Assert.Equal($"12{separator}00", editor.Text);
        Assert.Equal(12, number.Value);
    }

    [Theory]
    [InlineData("en-US", ".")]
    [InlineData("pl-PL", ",")]
    public void TextInputValidatesTheWholeReplacementAndKeepsTheSignFirst(string culture, string separator)
    {
        var (number, editor, input) = Show(culture, 12, 2);
        input.PressKey(Keys.Control | Keys.A);
        input.TextInput("5-");
        input.TextInput($"1{separator}2{separator}3");
        Assert.Equal($"12{separator}00", editor.Text);
        input.TextInput("-5");
        Assert.Equal("-5", editor.Text);
        input.PressKey(Keys.Home);
        input.TextInput(separator);
        Assert.Equal("-5", editor.Text);
        input.PressKey(Keys.Right);
        input.TextInput(separator);
        Assert.Equal($"-{separator}5", editor.Text);
        Assert.Equal(-0.5m, number.Value);
    }

    [Theory]
    [InlineData("en-US", ".")]
    [InlineData("pl-PL", ",")]
    public void IncompleteSignRestoresValueAndRejectedSeparatorPreservesSelection(string culture, string separator)
    {
        var (number, editor, input) = Show(culture, 12, 2);
        int commits = 0;
        number.ValueCommitted += (_, _) => commits++;
        input.PressKey(Keys.Control | Keys.A);
        input.TextInput("-");
        Assert.Equal("-", editor.Text);
        input.PressKey(Keys.Enter);
        Assert.Equal($"12{separator}00", editor.Text);
        Assert.Equal(0, commits);

        input.PressKey(Keys.Home);
        input.PressKey(Keys.Shift | Keys.Right);
        input.TextInput(separator);
        Assert.Equal($"12{separator}00", editor.Text);
        input.TextInput("98");
        Assert.Equal($"982{separator}00", editor.Text);
        Assert.Equal(100, number.Value);
        input.PressKey(Keys.Enter);
        Assert.Equal($"100{separator}00", editor.Text);
        Assert.Equal(1, commits);
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = originalCulture;
        host.Dispose();
    }
}
