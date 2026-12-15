using System.ComponentModel;
using ModernFormsNext.DataBinding;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class CompiledBindingSourceReadTests
{
    [Fact]
    public void CompiledReadsUseBindingNotificationsAndRetireWithTheRecycledBinding()
    {
        using var host = ModernFormsTestHost.Create();
        var label = new Label { BindingContext = new BindingContext() };
        using var window = host.Show(label, 240, 80);
        var first = new Row("old");
        var second = new Row("new");
        int reads = 0;
        var accessor = CompiledBindingSourceAccessor.Create<Row, string>(nameof(Row.Value), source =>
        {
            reads++;
            return source.Value;
        });

        var binding = Binding.CreateWithCompiledSourceRead(nameof(Label.Text), first, accessor);
        label.DataBindings.Add(binding);
        Assert.True(binding.IsBinding);
        Assert.Equal("old", label.Text);
        Assert.True(reads > 0);

        int before = reads;
        first.Value = "old update";
        Assert.Equal("old update", label.Text);
        Assert.True(reads > before);

        label.DataBindings.Clear();
        label.DataBindings.Add(Binding.CreateWithCompiledSourceRead(nameof(Label.Text), second, accessor));
        Assert.Equal("new", label.Text);

        before = reads;
        first.Value = "stale";
        Assert.Equal("new", label.Text);
        Assert.Equal(before, reads);
        second.Value = "live";
        Assert.Equal("live", label.Text);
        Assert.True(reads > before);
    }

    [Fact]
    public void IncompatibleModelFallsBackToItsDescriptor()
    {
        using var host = ModernFormsTestHost.Create();
        var label = new Label { BindingContext = new BindingContext() };
        using var window = host.Show(label, 240, 80);

        var accessor = CompiledBindingSourceAccessor.Create<Row, string>(nameof(Row.Value),
            _ => throw new InvalidOperationException("The getter cannot read a different model type."));
        var actual = new OtherRow("descriptor value");

        label.DataBindings.Add(Binding.CreateWithCompiledSourceRead(nameof(Label.Text), actual, accessor));
        Assert.Equal("descriptor value", label.Text);
    }

    private sealed class Row(string value) : INotifyPropertyChanged
    {
        private string current = value;
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Value
        {
            get => current;
            set
            {
                if (current == value)
                    return;
                current = value;
                PropertyChanged?.Invoke(this, new(nameof(Value)));
            }
        }
    }

    private sealed class OtherRow(string value)
    {
        public string Value => value;
    }
}
