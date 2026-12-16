using System.ComponentModel;
using System.Runtime.CompilerServices;
using ModernFormsNext.DataBinding;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class CompiledBindingSourceReadTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompiledReadsUseBindingNotificationsAndRetireWithTheRecycledBinding(bool coalesce)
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

        var binding = Binding.CreateWithCompiledSourceRead(nameof(Label.Text), first, accessor, coalesce);
        label.DataBindings.Add(binding);
        Assert.True(binding.IsBinding);
        Assert.Equal("old", label.Text);
        Assert.True(reads > 0);

        int before = reads;
        first.Value = "old update";
        Assert.Equal("old update", label.Text);
        Assert.True(reads > before);

        label.DataBindings.Clear();
        label.DataBindings.Add(Binding.CreateWithCompiledSourceRead(nameof(Label.Text), second, accessor, coalesce));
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
    public void CompiledContextSweepsRetiredManagersAfterCollection()
    {
        using var host = ModernFormsTestHost.Create();
        var context = new BindingContext();
        var label = new Label { BindingContext = context };
        using var window = host.Show(label, 240, 80);

        var retired = new Row("old");
        RegisterWeakManager(context, retired);
        Assert.True(context.Contains(retired));
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);

        var live = new Row("live");
        var accessor = CompiledBindingSourceAccessor.Create<Row, string>(nameof(Row.Value), static row => row.Value);
        label.DataBindings.Add(Binding.CreateWithCompiledSourceRead(nameof(Label.Text), live, accessor, coalesceWeakManagerSweeps: true));
        Assert.False(context.Contains(retired));
        Assert.Same(context[live], label.DataBindings[0].BindingManagerBase);
        Assert.Equal("live", label.Text);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RegisterWeakManager(BindingContext context, Row item)
        => GC.KeepAlive(context[item]);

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
