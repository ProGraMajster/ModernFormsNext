using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class DisabledReasonMetadataTests
{
    [Fact]
    public void PresenterSerializesDataAndExcludesBorrowedTarget()
    {
        var reader = new DesignMetadataReader();
        DesignPropertyMetadata Metadata(string name) =>
            reader.ReadProperty(typeof(DisabledReasonPresenter).GetProperty(name)!);
        foreach (string name in new[] { "Reason", "IndicatorText", "Details", "IncludeInherited" })
        {
            var property = Metadata(name);
            Assert.True(property.Serialize);
            Assert.False(property.IsHidden);
            Assert.Equal(name == "IncludeInherited" ? (object)false : "", property.DefaultValue);
        }
        Assert.True(Metadata("Target").IsHidden);
        Assert.False(Metadata("Target").Serialize);
    }
}
