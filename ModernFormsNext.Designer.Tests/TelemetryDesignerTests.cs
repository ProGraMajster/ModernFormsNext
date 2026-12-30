using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class TelemetryDesignerTests
{
    [Theory]
    [InlineData(typeof(BatteryIndicator), "Charging", "True")]
    [InlineData(typeof(BatteryIndicator), "LowBattery", "True")]
    [InlineData(typeof(BatteryIndicator), "Value", "40")]
    [InlineData(typeof(BatteryIndicator), "LowThreshold", "15")]
    [InlineData(typeof(BatteryIndicator), "MediumThreshold", "65")]
    [InlineData(typeof(BatteryIndicator), "SegmentCount", "6")]
    [InlineData(typeof(SignalIndicator), "Spacing", "3")]
    [InlineData(typeof(SignalIndicator), "StrokeWidth", "4")]
    [InlineData(typeof(SignalIndicator), "ShowValue", "True")]
    [InlineData(typeof(SignalIndicator), "HighContrast", "True")]
    [InlineData(typeof(SignalIndicator), "Orientation", "Vertical")]
    [InlineData(typeof(SignalIndicator), "Presentation", "Arcs")]
    [InlineData(typeof(SignalIndicator), "State", "Unavailable")]
    public void ScalarMetadataAndEditorRoundTrip(Type type, string name, string text)
    {
        using var instance = Assert.IsAssignableFrom<TelemetryIndicator>(Activator.CreateInstance(type));
        var property = type.GetProperty(name)!;
        var metadata = new DesignMetadataReader().ReadProperty(property);
        Assert.True(metadata.Serialize && metadata.HasDefaultValue);
        Assert.False(metadata.ReadOnly);
        Assert.Equal(metadata.DefaultValue, property.GetValue(instance));
        Assert.True(DesignerPropertyValueEditor.TryConvert(text, property.PropertyType, out var value, out var error), error);
        var stored = DesignerPropertyValueEditor.ToDesignPropertyValue(value, property.PropertyType);
        property.SetValue(instance, DesignerPropertyValueEditor.FromDesignPropertyValue(stored, property.PropertyType));
        Assert.Equal(value, property.GetValue(instance));
        Assert.NotEqual(metadata.DefaultValue, value);
    }
}
