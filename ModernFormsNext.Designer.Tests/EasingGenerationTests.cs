using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ModernFormsNext.Animations;
using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designing;
using ModernFormsNext.Testing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

[Collection("AnimationRecipeHostCollection")]
public sealed class EasingGenerationTests
{
    [Fact]
    public void RegisteredDataRoundTripsAndCompiledFixtureRunsOnTheSharedClock()
    {
        foreach (var token in KnownEasingDesignValue.Identifiers.Where(x => x.Contains(':')))
            Assert.Equal(token, EasingCurve.Parse(token).Identifier);

        const string id = "Power:In:4.5";
        const string recipe = "Click\nRotation 160 1000 Power:In:4";
        var document = new DesignDocument
        {
            Namespace = "Example", ClassName = "Card", FormName = "Card",
            RootKind = DesignRootKind.UserControl, Size = new(300, 180),
            Controls = [new DesignControlNode { Name = "action", TypeName = "ModernFormsNext.Button", Bounds = new(10, 20, 120, 40) }]
        };
        var properties = document.Controls[0].Properties;
        properties["$animationRecipe"] = DesignPropertyValue.FromString(recipe);
        properties[LayoutTransitionDesignValue.PropertyName] = LayoutTransitionDesignValue.Create(true, 100, id);
        properties[VisualStateTransitionDesignValue.PropertyName] =
            VisualStateTransitionDesignValue.Create([new("Normal", "Hover", 120, "Sine:InOut")]);
        properties[InteractionEffectDesignValue.PropertyName] = InteractionEffectDesignValue.Create([
            DesignPropertyValue.FromStructuredObject(BuiltInAnimationDefinitionCatalog.PressScaleEffectTypeName,
                new Dictionary<string, DesignPropertyValue> { ["Easing"] = DesignPropertyValue.FromString("Circular:Out") })
        ]);
        var serializer = DesignDocumentSerializer.Default;
        var reopened = serializer.Deserialize(serializer.Serialize(document));
        var generated = new CSharpDesignerGenerator().Generate(reopened);
        Assert.True(generated.Succeeded, string.Join(Environment.NewLine, generated.Validation.Errors));
        Assert.Empty(generated.Validation.Warnings);
        var options = new CSharpDesignerParseOptions { RootKind = DesignRootKind.UserControl };
        var parser = new CSharpDesignerParser();
        var parsed = parser.Parse(generated.Code, options);
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics.Select(x => x.Message)));
        var values = parsed.Document!.Controls[0].Properties;
        Assert.Equal(recipe, values["$animationRecipe"].Value);
        Assert.True(LayoutTransitionDesignValue.TryRead(values["LayoutTransition"], out _, out _, out var restored, out _));
        Assert.Equal(id, restored);
        Assert.True(VisualStateTransitionDesignValue.TryRead(values["StyleTransitions"], out var transitions, out _));
        Assert.Equal("Sine:InOut", Assert.Single(transitions).Easing);
        Assert.True(InteractionEffectDesignValue.TryRead(values["InteractionEffects"], out var effects, out _));
        Assert.Equal("Circular:Out", Assert.Single(effects).ObjectProperties!["Easing"].Value);
        Assert.False(parser.Parse(generated.Code.Replace("\"Power:In:4.5\"", "ProjectCallback()"), options).Success);

        // Only this test-owned literal document is compiled and executed. The Designer never
        // loads a project assembly and the rejected expression above never enters compilation.
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(System.IO.Path.PathSeparator);
        var compilation = CSharpCompilation.Create("EasingConsumer",
            [CSharpSyntaxTree.ParseText(generated.Code), CSharpSyntaxTree.ParseText(
                "namespace Example; public partial class Card : ModernFormsNext.UserControl { public Card() => InitializeComponent(); }")],
            paths.Append(typeof(Button).Assembly.Location).Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        using var host = ModernFormsTestHost.Create();
        var assembly = System.Reflection.Assembly.Load(stream.ToArray());
        using var card = Assert.IsAssignableFrom<UserControl>(assembly.CreateInstance("Example.Card"));
        using var window = host.Show(card);
        var button = Assert.IsType<Button>(Assert.Single(card.Controls));
        Assert.Equal((float)Math.Pow(0.5, 4.5), button.LayoutTransition!.Easing(0.5f));
        Assert.Equal((float)Math.Sqrt(0.75), button.InteractionEffects.OfType<PressScaleEffect>().Single().Easing(0.5f));
        button.PerformClick();
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(10, button.Rotation);
        host.Clock.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(160, button.Rotation);
    }
}
