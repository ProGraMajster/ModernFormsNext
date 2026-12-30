using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class ConstrainedBoxDesignerTests
{
    [Fact]
    public void ToolboxExposesScalarConstraintsAndOmitsRuntimeContent()
    {
        Assert.Single(new DesignerToolboxService().GetItems(), item => item.TypeName == nameof(ConstrainedBox));
        var reader = new DesignMetadataReader();
        var type = typeof(ConstrainedBox);
        foreach (string name in new[] { "WidthScale", "HeightScale", "ContentAlignment", "Rounding" })
            Assert.True(reader.ReadProperty(type.GetProperty(name)!).Serialize);
        foreach (string name in new[] { "AspectRatio", "SizeIncrement", "MinimumContentSize", "MaximumContentSize" })
            Assert.False(reader.ReadProperty(type.GetProperty(name)!).Serialize);
        foreach (string name in new[] { "Content", "ContentRectangle" }) {
            var metadata = reader.ReadProperty(type.GetProperty(name)!);
            Assert.True(metadata.IsHidden);
            Assert.False(metadata.Serialize);
        }
    }
}
