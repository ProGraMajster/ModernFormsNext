using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed class CSharpDesignerRoundTripTests
{
    [Theory]
    [InlineData("Assets/Embedded/Brand/logo.png", "ModernFormsNext.PictureBox")]
    [InlineData("Assets/Content/logo.png", "ModernFormsNext.Button")]
    public void PortablePictureAssetSurvivesJsonAndCSharpRoundTrip(string id, string typeName)
    {
        var document = CreateDocument();
        var picture = Assert.Single(document.Controls);
        picture.TypeName = typeName;
        picture.Properties.Add("ProjectImageAsset", DesignPropertyValue.FromString(id));
        var serializer = DesignDocumentSerializer.Default;
        var service = new CSharpDesignerRoundTripService();

        var generated = service.Generate(serializer.Deserialize(serializer.Serialize(document)));
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        Assert.Contains($".ApplyImage(this.button1, \"{id}\", typeof(MainForm).Assembly)", generated.Code);
        var parsed = service.ParseDesignerCode(generated.Code);
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics.Select(diagnostic => diagnostic.Message)));
        Assert.Equal(id, Assert.Single(parsed.Document!.Controls).Properties["ProjectImageAsset"].Value);
    }

    [Fact]
    public void AssetCodeGenerationRejectsNonportableIdentifiers()
    {
        var document = CreateDocument();
        var picture = Assert.Single(document.Controls);
        picture.TypeName = "ModernFormsNext.PictureBox";
        picture.Properties.Add("ProjectImageAsset", DesignPropertyValue.FromString("logo.png"));

        var generated = new CSharpDesignerGenerator().Generate(document);

        Assert.False(generated.Succeeded);
        Assert.Empty(generated.Code);
    }

    [Fact]
    public void FormGeneratorUsesClientSizeAndNeverEmitsOuterSize()
    {
        var document = CreateDocument();
        document.Properties["Size"] = DesignPropertyValue.FromInt32(456);
        document.Properties["ClientSize"] = DesignPropertyValue.FromInt32(123);

        var result = new CSharpDesignerGenerator().Generate(document);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Validation.Errors));
        Assert.Contains("this.ClientSize = new System.Drawing.Size(900, 600);", result.Code);
        Assert.DoesNotContain("this.Size =", result.Code);
    }

    [Theory]
    [InlineData("Size")]
    [InlineData("ClientSize")]
    public void ParserAcceptsCanonicalAndLegacyFormSizeAssignments(string propertyName)
    {
        var source = $$"""
            using ModernFormsNext;

            namespace Example;

            public partial class MainForm
            {
                private void InitializeComponent()
                {
                    this.Name = "MainForm";
                    this.Text = "MainForm";
                    this.{{propertyName}} = new System.Drawing.Size(900, 600);
                }
            }
            """;

        var result = new CSharpDesignerParser().Parse(source);

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        Assert.Equal(new DesignSize(900, 600), Assert.IsType<DesignDocument>(result.Document).Size);
    }

    [Fact]
    public void RepeatedMfdesignAndCodeRoundTripsKeepLogicalGeometry()
    {
        var serializer = DesignDocumentSerializer.Default;
        var service = new CSharpDesignerRoundTripService();
        var document = CreateDocument();
        var expectedBounds = document.Controls[0].Bounds;

        for (var iteration = 0; iteration < 5; iteration++)
        {
            document = serializer.Deserialize(serializer.Serialize(document));
            var generated = service.Generate(document);
            Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
            Assert.Contains("this.ClientSize = new System.Drawing.Size(900, 600);", generated.Code);
            Assert.DoesNotContain("this.Size =", generated.Code);

            var parsed = service.ParseDesignerCode(generated.Code);
            Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics.Select(diagnostic => diagnostic.Message)));
            document = Assert.IsType<DesignDocument>(parsed.Document);

            Assert.Equal(new DesignSize(900, 600), document.Size);
            Assert.Equal(expectedBounds, Assert.Single(document.Controls).Bounds);
        }
    }

    [Fact]
    public void VelocitySliderRoundTripsOnlyConfiguration()
    {
        var document = CreateDocument();
        var slider = Assert.Single(document.Controls);
        slider.TypeName = "ModernFormsNext.VelocitySlider";
        slider.Properties["Inverted"] = DesignPropertyValue.FromBoolean(true);
        slider.Properties["AnimateReturn"] = DesignPropertyValue.FromBoolean(false);
        slider.Properties["DeadZone"] = DesignPropertyValue.FromDouble(.25);
        slider.Properties["KeyboardStep"] = DesignPropertyValue.FromDouble(.125);
        slider.Properties["Step"] = DesignPropertyValue.FromDouble(.05);
        slider.Properties["ResponseExponent"] = DesignPropertyValue.FromDouble(2);
        slider.Properties["Orientation"] = DesignPropertyValue.FromEnum("ModernFormsNext.Orientation", "Vertical");
        var service = new CSharpDesignerRoundTripService();
        var generated = service.Generate(document);
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        Assert.DoesNotContain(".Rate =", generated.Code);
        var parsed = service.ParseDesignerCode(generated.Code);
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics.Select(d => d.Message)));
        var copy = Assert.Single(parsed.Document!.Controls);
        foreach (var pair in slider.Properties)
        {
            // The parser treats an integral C# literal such as 2 as Int32. The generated
            // assignment to a double must preserve its exact numeric value.
            var actual = copy.Properties[pair.Key].Value;
            if (pair.Value.Value is double expected && actual is int integer)
                Assert.Equal(expected, (double)integer);
            else
                Assert.Equal(pair.Value.Value, actual);
        }
    }

    private static DesignDocument CreateDocument()
    {
        var document = new DesignDocument
        {
            Namespace = "Example",
            ClassName = "MainForm",
            FormName = "MainForm",
            Size = new DesignSize(900, 600)
        };

        document.Controls.Add(new DesignControlNode
        {
            TypeName = "Button",
            Name = "button1",
            Bounds = new DesignBounds(40, 50, 120, 36),
            MemberVisibility = DesignerMemberVisibility.Private
        });

        return document;
    }
}
