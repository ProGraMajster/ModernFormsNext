using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class RecordComparisonDesignerTests
{
    [Fact]
    public void ToolboxExposesTheFilterAndKeepsLocalizedDataAtRuntime()
    {
        var item = Assert.Single(new DesignerToolboxService().GetItems(), i => i.TypeName == nameof(RecordComparisonView));
        Assert.Equal("Data", item.Category);
        using var session = new DesignerSession();
        Assert.Equal(typeof(RecordComparisonView), session.ResolveControlType(item.TypeName));
        var metadata = new DesignMetadataReader().ReadControl(typeof(RecordComparisonView));
        Assert.Contains(metadata.Properties, p => p.Name == nameof(RecordComparisonView.ChangedOnly) && p.Serialize);
        Assert.DoesNotContain(metadata.Properties, p => p.Name == nameof(RecordComparisonView.Labels));
        Assert.Contains(metadata.Events, e => e.Name == nameof(RecordComparisonView.ChoicesChanged));
    }
}
