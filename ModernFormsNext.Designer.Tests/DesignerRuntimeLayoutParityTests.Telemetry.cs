using ModernFormsNext.CodeGeneration.CSharp;
using ModernFormsNext.CodeGeneration.Reverse;
using ModernFormsNext.Designer.Properties;
using ModernFormsNext.Designer.Services;
using ModernFormsNext.Designer.Surface;
using ModernFormsNext.Designing;
using Xunit;

namespace ModernFormsNext.Designer.Tests;

public sealed partial class DesignerRuntimeLayoutParityTests
{
    [Fact]
    public void TelemetryPairsSurviveSerializationPreviewParsingAndGeneratedInitialization()
    {
        var document = BasicDocument();
        var expected = new Dictionary<string, (double Low, double Medium)>();
        (double? Low, double? Medium)[] cases = [
            (70, 80), (5, 10), (70, 70), (5, 5), (50, null), (null, 20), (null, null), (50.25, 50.5)
        ];
        foreach (string type in new[] { nameof(BatteryIndicator), "ModernFormsNext.SignalIndicator" })
        foreach (var pair in cases)
        {
            var node = Node("meter" + expected.Count, type, 0, 0, 150, 40);
            if (pair.Low is double low) node.Properties["LowThreshold"] = DesignPropertyValue.FromDouble(low);
            if (pair.Medium is double medium) node.Properties["MediumThreshold"] = DesignPropertyValue.FromDouble(medium);
            expected.Add(node.Name, (pair.Low ?? 20, pair.Medium ?? 50));
            document.Controls.Add(node);
        }

        var parsed = RoundTripPageDocument(document);
        Assert.Equal(expected.Count, parsed.Controls.Count);
        foreach (var node in parsed.Controls)
        {
            using TelemetryIndicator preview = node.TypeName.EndsWith(nameof(BatteryIndicator), StringComparison.Ordinal)
                ? new BatteryIndicator() : new SignalIndicator();
            int lows = 0, mediums = 0;
            preview.LowThresholdChanged += (_, _) => lows++;
            preview.MediumThresholdChanged += (_, _) => mediums++;
            var errors = new List<string>();
            DesignerSurfaceRenderer.ApplyPreviewProperties(preview, node, errors, includeLayout: true);
            Assert.Empty(errors);
            var pair = expected[node.Name];
            Assert.Equal(pair, (preview.LowThreshold, preview.MediumThreshold));
            Assert.Equal((pair.Low == 20 ? 0 : 1, pair.Medium == 50 ? 0 : 1), (lows, mediums));
        }

        using var generated = CompileAndCreateGeneratedRoot(parsed);
        var root = Assert.IsAssignableFrom<Control>(generated.Instance);
        Assert.Equal(expected.Count, root.Controls.Count);
        foreach (TelemetryIndicator indicator in root.Controls)
            Assert.Equal(expected[indicator.Name!], (indicator.LowThreshold, indicator.MediumThreshold));
    }

    [Fact]
    public void InheritedTelemetryUsesDeclaringLimitsDuringGeneratedInitialization()
    {
        var document = BasicDocument();
        document.BaseTypeName = document.Namespace + ".MeterBase";
        foreach (string type in new[] { nameof(BatteryIndicator), nameof(SignalIndicator) })
        {
            var node = Node("meter" + document.Controls.Count, type, 0, 0, 150, 40);
            node.InheritedFrom = document.BaseTypeName;
            node.MemberVisibility = DesignerMemberVisibility.Protected;
            node.InheritanceState = new(document.BaseTypeName, node.Name, type, null, node.Bounds,
                node.MemberVisibility, true, new Dictionary<string, DesignPropertyValue>
                {
                    ["LowThreshold"] = DesignPropertyValue.FromDouble(5),
                    ["MediumThreshold"] = DesignPropertyValue.FromDouble(10)
                }, new Dictionary<string, string?>(), []);
            node.Properties["LowThreshold"] = DesignPropertyValue.FromDouble(30);
            node.Properties["MediumThreshold"] = DesignPropertyValue.FromDouble(40);
            document.Controls.Add(node);
        }

        var source = $$"""
            namespace {{document.Namespace}};
            public class MeterBase : ModernFormsNext.UserControl
            {
                protected ModernFormsNext.BatteryIndicator meter0 = new() { LowThreshold = 5, MediumThreshold = 10 };
                protected ModernFormsNext.SignalIndicator meter1 = new() { LowThreshold = 5, MediumThreshold = 10 };
                public MeterBase() { Controls.Add(meter0); Controls.Add(meter1); }
            }
            public partial class {{document.ClassName}} : MeterBase
            {
                public {{document.ClassName}}() => InitializeComponent();
            }
            """;
        using var generated = CompileAndCreateGeneratedRoot(document, source);
        var root = Assert.IsAssignableFrom<Control>(generated.Instance);
        Assert.Equal(2, root.Controls.Count);
        foreach (TelemetryIndicator meter in root.Controls)
            Assert.Equal((30d, 40d), (meter.LowThreshold, meter.MediumThreshold));

        var service = new CSharpDesignerRoundTripService();
        var parsed = new CSharpDesignerParser().Parse(service.Generate(document).Code);
        Assert.True(parsed.Success, string.Join(Environment.NewLine, parsed.Diagnostics));
        Assert.All(parsed.Document!.Controls, node => Assert.Null(node.InheritanceState));
        Assert.Equal(2, parsed.Document.Controls.Count);
        foreach (var patch in new[] { parsed.Document,
            DesignDocumentSerializer.Default.Deserialize(DesignDocumentSerializer.Default.Serialize(document)) })
        {
            void VerifyBlocked()
            {
                var blocked = service.Generate(patch);
                Assert.False(blocked.Succeeded);
                Assert.Empty(blocked.Code);
                foreach (var node in patch.Controls)
                    Assert.Contains(blocked.Validation.Errors, error => error.Contains(node.Name)
                        && error.Contains("Resolve the declaring design"));
            }
            VerifyBlocked();
            patch.Controls[0].Properties.Remove("LowThreshold");
            patch.Controls[1].Properties.Remove("MediumThreshold");
            VerifyBlocked();
            foreach (var node in patch.Controls)
            {
                node.Properties.Clear();
                node.Properties["Value"] = DesignPropertyValue.FromDouble(42);
            }
            using var regenerated = CompileAndCreateGeneratedRoot(patch, source);
            var derived = Assert.IsAssignableFrom<Control>(regenerated.Instance);
            foreach (TelemetryIndicator meter in derived.Controls)
                Assert.Equal((5d, 10d, 42d), (meter.LowThreshold, meter.MediumThreshold, meter.Value));
        }
    }

    [Theory]
    [InlineData(nameof(BatteryIndicator))]
    [InlineData(nameof(SignalIndicator))]
    public void TelemetryGridRejectsIncompatibleEditsAndResetsWithoutLosingUndo(string type)
    {
        using var session = new DesignerSession();
        var node = Node("meter", type, 0, 0, 150, 40);
        session.LoadDocument(WithChildren(node));
        session.SelectNode(node);
        var grid = new DesignerPropertyGridState(session);
        bool Edit(string key, string value)
        {
            grid.SelectRow(new DesignerPropertyGridRow(Assert.Single(grid.Properties, p => p.Name == key)));
            return grid.CommitSelectedValue(value);
        }
        Assert.False(Edit("LowThreshold", "70"));
        Assert.False(Edit("SegmentCount", "0"));
        Assert.False(Edit("Spacing", "33"));
        Assert.False(Edit("StrokeWidth", "-1"));
        Assert.False(Edit("State", "9"));
        Assert.False(Edit("Value", "NaN"));
        Assert.False(Edit("MediumThreshold", "10"));
        Assert.False(session.Transactions.CanUndo);
        Commit(grid, "MediumThreshold", "80");
        Commit(grid, "LowThreshold", "70");
        Assert.False(Edit("MediumThreshold", ""));
        Assert.False(Edit("MediumThreshold", "50"));
        Assert.Equal(80d, node.Properties["MediumThreshold"].Value);
        Assert.True(session.Transactions.Undo());
        Assert.False(node.Properties.ContainsKey("LowThreshold"));
        Assert.True(session.Transactions.Redo());
        Assert.Equal(70d, node.Properties["LowThreshold"].Value);
        Assert.True(Edit("LowThreshold", ""));
        Assert.True(Edit("MediumThreshold", ""));
        Assert.False(node.Properties.ContainsKey("MediumThreshold"));
        Assert.True(session.Transactions.Undo());
        Assert.Equal(80d, node.Properties["MediumThreshold"].Value);
        Assert.True(session.Transactions.Redo());
        Commit(grid, "LowThreshold", "5");
        Commit(grid, "MediumThreshold", "10");
        Assert.False(Edit("LowThreshold", ""));
        Assert.Equal(5d, node.Properties["LowThreshold"].Value);
        using var generated = CompileAndCreateGeneratedRoot(RoundTripPageDocument(session.Document));
        var meter = Assert.IsAssignableFrom<TelemetryIndicator>(Assert.Single(Assert.IsAssignableFrom<Control>(generated.Instance).Controls));
        Assert.Equal((5d, 10d), (meter.LowThreshold, meter.MediumThreshold));
    }

    [Fact]
    public void InvalidTelemetryPairsCannotGenerateOrPartiallyApplyAndUnrelatedTypesKeepOrdinalOrder()
    {
        foreach (string type in new[] { nameof(BatteryIndicator), nameof(SignalIndicator) })
        foreach (var pair in new (int? Low, int? Medium)[] { (70, null), (null, 10), (81, 80), (-1, 10), (70, 101) })
        {
            var node = Node("invalid", type, 0, 0, 150, 40);
            if (pair.Low is int low) node.Properties["LowThreshold"] = DesignPropertyValue.FromInt32(low);
            if (pair.Medium is int medium) node.Properties["MediumThreshold"] = DesignPropertyValue.FromInt32(medium);
            var result = new CSharpDesignerGenerator().Generate(WithChildren(node));
            Assert.False(result.Succeeded);
            Assert.Empty(result.Code);
            var errors = new List<string>();
            using TelemetryIndicator preview = type == nameof(BatteryIndicator) ? new BatteryIndicator() : new SignalIndicator();
            DesignerSurfaceRenderer.ApplyPreviewProperties(preview, node, errors, includeLayout: true);
            Assert.NotEmpty(errors);
            Assert.Equal((20d, 50d), (preview.LowThreshold, preview.MediumThreshold));
        }
        var custom = Node("custom", "Project.BatteryIndicator", 0, 0, 120, 40);
        custom.Properties["LowThreshold"] = DesignPropertyValue.FromDouble(70);
        custom.Properties["MediumThreshold"] = DesignPropertyValue.FromDouble(80);
        var other = new CSharpDesignerGenerator().Generate(WithChildren(custom));
        Assert.True(other.Succeeded);
        Assert.True(other.Code.IndexOf(".LowThreshold =", StringComparison.Ordinal)
            < other.Code.IndexOf(".MediumThreshold =", StringComparison.Ordinal));
    }
}
