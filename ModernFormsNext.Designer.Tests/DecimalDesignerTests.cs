using System.Text.Json;
using ModernFormsNext.Designer.Clipboard;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class DecimalDesignerTests
{
    [Fact]
    public void LegacyGalleryAndNumericMetadataRemainStable()
    {
        var serializer = DesignDocumentSerializer.Default;
        string file = System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "DesignedPages", "DesignedPagesView.mfdesign");
        var canonical = serializer.Serialize(serializer.Deserialize(File.ReadAllText(file))).ReplaceLineEndings("\n");
        // Canonical UTF-8 produced by the pre-decimal serializer for this existing example.
        Assert.Equal("B1A033B88B4F3299F7C8E7DE99F88C8531AAE8B3B5A300050FAE6FABD9C53D6B",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(canonical))));
        Assert.Equal(canonical, serializer.Serialize(serializer.Deserialize(canonical)).ReplaceLineEndings("\n"));
        foreach (string name in new[] { "Minimum", "Maximum", "Increment", "Value" })
        {
            var metadata = new DesignMetadataReader().ReadProperty(typeof(NumericUpDown).GetProperty(name)!);
            Assert.True(metadata.IsHidden);
            Assert.False(metadata.Serialize);
        }
    }

    [Fact]
    public void DocumentAndClipboardKeepDecimalBits()
    {
        foreach (decimal amount in new[] { decimal.MinValue, decimal.MaxValue, 1e-28m, -1.2300m, 0.000m })
        {
            var node = new DesignControlNode { Name = "gain", TypeName = "Knob", Bounds = new(0, 0, 96, 96) };
            node.Properties["Value"] = DesignPropertyValue.FromObject(amount);
            var document = new DesignDocument { Namespace = "Example", ClassName = "MainForm", FormName = "mainForm",
                Size = new(320, 200), Controls = [node] };
            var serializer = DesignDocumentSerializer.Default;
            var saved = serializer.Serialize(document);
            var loaded = serializer.Deserialize(saved);
            Assert.Equal(saved, serializer.Serialize(loaded));
            Assert.True(DesignerClipboardSerializer.TrySerialize(node, out var content, out var error), error);
            Assert.True(DesignerClipboardSerializer.TryDeserialize(content, out var copy, out error), error);
            foreach (var item in new[] { Assert.Single(loaded.Controls), copy! })
                Assert.Equal(decimal.GetBits(amount), decimal.GetBits(Assert.IsType<decimal>(item.Properties["Value"].Value)));
        }
    }

    [Theory]
    [InlineData("\"value\":\"1.25\",\"extra\":false")]
    [InlineData("\"value\":\"1\",\"value\":\"2\"")]
    [InlineData("\"value\":\"79228162514264337593543950336\"")]
    [InlineData("\"value\":\"0.00000000000000000000000000001\"")]
    [InlineData("\"value\":\"NaN\"")]
    [InlineData("\"value\":\"1e-2\"")]
    [InlineData("\"value\":null")]
    [InlineData("\"value\":2")]
    [InlineData("\"value\":\"1\",\"typeName\":null")]
    public void RejectMalformedDecimal(string member)
    {
        var json = "{\"properties\":{\"Value\":{\"kind\":\"decimal\"," + member + "}}}";
        Assert.Throws<JsonException>(() => DesignDocumentSerializer.Default.Deserialize(json));
    }

    [Theory]
    [InlineData("\"stringValue\":\"1.25\",\"extra\":false")]
    [InlineData("\"stringValue\":\"1\",\"stringValue\":\"2\"")]
    [InlineData("\"stringValue\":\"0.00000000000000000000000000001\"")]
    [InlineData("\"stringValue\":\"79228162514264337593543950336\"")]
    public void RejectMalformedClipboardDecimal(string member)
    {
        var node = new DesignControlNode { Name = "gain", TypeName = "Knob", Bounds = new(0, 0, 96, 96) };
        node.Properties["Value"] = DesignPropertyValue.FromObject(15.25m);
        Assert.True(DesignerClipboardSerializer.TrySerialize(node, out var content, out var error), error);
        string malformed = content!.Replace("\"stringValue\":\"15.25\"", member, StringComparison.Ordinal);
        Assert.NotEqual(content, malformed);
        Assert.False(DesignerClipboardSerializer.TryDeserialize(malformed, out _, out _));
    }
}
