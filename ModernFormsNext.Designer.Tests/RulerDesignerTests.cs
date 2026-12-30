using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class RulerDesignerTests
{
    [Fact]
    public void RulerMetadataMatchesTheRuntimeDefaultsAndExcludesCallbacks()
    {
        using var ruler = new Ruler();
        var metadata = new DesignMetadataReader().ReadControl(typeof(Ruler));
        foreach (string name in new[] { "Minimum", "Maximum", "Value", "Origin", "Zoom", "Offset", "MajorInterval",
            "MinorInterval", "Orientation", "Marker", "Editable", "FixedCursor", "Mirrored", "SnapToTicks" })
        {
            var property = Assert.Single(metadata.Properties, p => p.Name == name);
            Assert.True(property.Serialize && property.HasDefaultValue && !property.ReadOnly, name);
            Assert.Equal(property.DefaultValue, property.Property.GetValue(ruler));
        }
        Assert.DoesNotContain(metadata.Properties, p => p.Name == nameof(Ruler.UnitFormatter));
    }
}
