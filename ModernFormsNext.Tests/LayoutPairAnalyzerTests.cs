using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ModernFormsNext.Analyzers;
using Xunit;
using Diagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace ModernFormsNext.Tests;

public sealed class LayoutPairAnalyzerTests
{
    private static readonly MetadataReference[] References =
        ((string)AppContext.GetData ("TRUSTED_PLATFORM_ASSEMBLIES")!).Split (System.IO.Path.PathSeparator)
        .Where (path => System.IO.Path.GetFileName (path) is "System.Private.CoreLib.dll" or "System.Runtime.dll"
            or "System.ComponentModel.Primitives.dll" or "System.ComponentModel.TypeConverter.dll" or "System.dll"
            or "System.Collections.dll" or "netstandard.dll")
        .Append (typeof (Control).Assembly.Location)
        .Select (path => MetadataReference.CreateFromFile (path)).ToArray ();

    private static Document Consumer (AdhocWorkspace workspace, string body, string file = "Consumer.cs")
    {
        var source = $$"""
            using System;
            using ModernFormsNext;
            class Other { public void SuspendLayout() {} public void ResumeLayout() {} }
            class Consumer : Control {
                static void Helper(Control c) => c.ResumeLayout();
                static void Replace(ref Control c) => c = new Control();
                static bool Evaluate() => true;
                void Batch(Control c, Control other, bool skip, int count) {
                    {{body}}
                }
            }
            """;
        var project = workspace.AddProject ("Application", LanguageNames.CSharp)
            .WithCompilationOptions (new CSharpCompilationOptions (OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true))
            .AddMetadataReferences (References);
        return project.AddDocument (file, SourceText.From (source), filePath: file);
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze (Document document)
    {
        var compilation = (await document.Project.GetCompilationAsync ())!;
        Assert.Empty (compilation.GetDiagnostics ().Where (d => d.Severity == DiagnosticSeverity.Error));
        var diagnostics = await compilation.WithAnalyzers (
            ImmutableArray.Create<DiagnosticAnalyzer> (new LayoutPairAnalyzer ())).GetAnalyzerDiagnosticsAsync ();
        Assert.All (diagnostics, d => Assert.Equal ("MFN0001", d.Id));
        return diagnostics;
    }

    [Theory]
    [InlineData ("c.SuspendLayout(); if (skip) return; c.ResumeLayout();")]
    [InlineData ("if (skip) { SuspendLayout(); return; } else { return; }")]
    [InlineData ("var local = new Control(); local.SuspendLayout(); throw new Exception();")]
    [InlineData ("c.SuspendLayout(); try { throw new ArgumentException(); } catch (FormatException) { c.ResumeLayout(); } catch (Exception) { return; }")]
    [InlineData ("try { c.SuspendLayout(); throw new Exception(); } catch { }")]
    [InlineData ("try { c.SuspendLayout(); return; } finally { other.ResumeLayout(); }")]
    [InlineData ("c.SuspendLayout(); try { return; } finally { throw new Exception(); }")]
    [InlineData ("while (count-- > 0) { c.SuspendLayout(); if (skip) break; c.ResumeLayout(); }")]
    [InlineData ("for (int i = 0; i < count; i++) { c.SuspendLayout(); if (skip) continue; c.ResumeLayout(); }")]
    [InlineData ("if (skip) c.SuspendLayout(); skip = false; if (skip) c.ResumeLayout();")]
    [InlineData ("this.SuspendLayout(); SuspendLayout(); ResumeLayout();")]
    [InlineData ("try { c.SuspendLayout(); throw new Exception(); } catch { throw; }")]
    [InlineData ("c.SuspendLayout(); try { if (skip) return; } finally { if (!skip) c.ResumeLayout(); }")]
    [InlineData ("try { c.SuspendLayout(); throw new Exception(); } catch { if (skip) return; c.ResumeLayout(); }")]
    [InlineData ("c.SuspendLayout(); try { throw new Exception(); } catch (ArgumentException) { c.ResumeLayout(); }")]
    [InlineData ("if (count > 0) c.SuspendLayout(); count--; if (count > 0) c.ResumeLayout();")]
    [InlineData ("if (count > 0) c.SuspendLayout(); if (count > 1) c.ResumeLayout();")]
    [InlineData ("if (0 < count) c.SuspendLayout(); if (1 < count) c.ResumeLayout();")]
    [InlineData ("if (!skip) c.SuspendLayout(); (skip, count) = (false, 0); if (skip) c.ResumeLayout();")]
    [InlineData ("if (count > 0) { c.SuspendLayout(); while (count < 0) { c.ResumeLayout(); break; } }")]
    public async Task ReportsOutstandingSuspension (string body)
    {
        using var workspace = new AdhocWorkspace ();
        var document = Consumer (workspace, body);
        var diagnostic = Assert.Single (await Analyze (document));
        var text = (await document.GetTextAsync ()).ToString (diagnostic.Location.SourceSpan);
        Assert.EndsWith ("SuspendLayout()", text);
    }

    [Theory]
    [InlineData ("c.SuspendLayout(); c.SuspendLayout(); c.ResumeLayout(false); c.ResumeLayout();")]
    [InlineData ("c.SuspendLayout(); try { if (skip) return; throw new Exception(); } finally { c.ResumeLayout(); }")]
    [InlineData ("try { try { c.SuspendLayout(); throw new Exception(); } finally { c.ResumeLayout(); } } catch { return; }")]
    [InlineData ("try { c.SuspendLayout(); throw new ArgumentException(); } catch (ArgumentException) { c.ResumeLayout(); } catch { return; }")]
    [InlineData ("c.SuspendLayout(); while (count-- > 0) { if (skip) break; continue; } c.ResumeLayout();")]
    [InlineData ("while (count-- > 0) { c.SuspendLayout(); try { if (skip) continue; break; } finally { c.ResumeLayout(); } }")]
    [InlineData ("if (skip) c.SuspendLayout(); else other.SuspendLayout(); if (!skip) other.ResumeLayout(); else c.ResumeLayout();")]
    [InlineData ("if (skip) c.SuspendLayout(); skip = true; if (skip) c.ResumeLayout();")]
    [InlineData ("var x = new Other(); x.SuspendLayout();")]
    [InlineData ("var alias = c; c.SuspendLayout(); alias.ResumeLayout();")]
    [InlineData ("c.SuspendLayout(); Helper(c);")]
    [InlineData ("Action<bool> resume = c.ResumeLayout; c.SuspendLayout(); resume(true);")]
    [InlineData ("c.SuspendLayout(); c = other; c.ResumeLayout();")]
    [InlineData ("c.SuspendLayout(); Replace(ref c);")]
    [InlineData ("c.SuspendLayout(); Action resume = () => c.ResumeLayout(); resume();")]
    [InlineData ("c.SuspendLayout(); Evaluate(); c.ResumeLayout();")]
    [InlineData ("c.SuspendLayout(); while (true) { }")]
    [InlineData ("#pragma warning disable MFN0001\nc.SuspendLayout();")]
    [InlineData ("var alias = c; alias.SuspendLayout(); c.ResumeLayout();")]
    [InlineData ("if (skip) c.SuspendLayout(); if (skip == true) c.ResumeLayout();")]
    [InlineData ("if (skip) c.SuspendLayout(); skip ^= true; if (!skip) c.ResumeLayout();")]
    [InlineData ("c.SuspendLayout(); try { return; } finally { try { throw new Exception(); } catch { c.ResumeLayout(); } }")]
    [InlineData ("try { c.SuspendLayout(); throw new Exception(); } catch (Exception) when (skip) { c.ResumeLayout(); } catch { c.ResumeLayout(); }")]
    [InlineData ("try { c.SuspendLayout(); try { return; } finally { throw new Exception(); } } catch { c.ResumeLayout(); }")]
    [InlineData ("c.SuspendLayout(); try { throw new Exception(); } catch { throw; } finally { c.ResumeLayout(); }")]
    [InlineData ("c.SuspendLayout(); try { throw new Exception(); } finally { c.ResumeLayout(); }")]
    [InlineData ("if (false) c.SuspendLayout();")]
    [InlineData ("if (skip) c.SuspendLayout(); Action set = () => skip = true; set(); if (skip) c.ResumeLayout();")]
    [InlineData ("if (skip == true) c.SuspendLayout(); if (skip) c.ResumeLayout();")]
    [InlineData ("if (skip) c.SuspendLayout(); if (skip is true) c.ResumeLayout();")]
    [InlineData ("if (count > 0) c.SuspendLayout(); if (count > 0) c.ResumeLayout();")]
    [InlineData ("if (count > 0) c.SuspendLayout(); if (count <= 0) return; c.ResumeLayout();")]
    [InlineData ("if (count > 0) c.SuspendLayout(); count = 1; if (count > 0) c.ResumeLayout();")]
    [InlineData ("if (count > 1) c.SuspendLayout(); if (count > 0) c.ResumeLayout();")]
    [InlineData ("if (1 < count) c.SuspendLayout(); if (0 < count) c.ResumeLayout();")]
    [InlineData ("if (!skip) c.SuspendLayout(); (skip, count) = (true, 0); if (skip) c.ResumeLayout();")]
    [InlineData ("if (count <= 0) { while (count > 1) { c.SuspendLayout(); break; } }")]
    [InlineData ("if (count > int.MaxValue) c.SuspendLayout();")]
    [InlineData ("if (count < int.MinValue) c.SuspendLayout();")]
    [InlineData ("if (count != 0) { if (count >= 0) c.SuspendLayout(); if (count > 0) c.ResumeLayout(); }")]
    [InlineData ("if (count > 1) { if (count < 4) c.SuspendLayout(); if (count >= 2 && count <= 3) c.ResumeLayout(); }")]
    [InlineData ("if (!skip) c.SuspendLayout(); (skip, count) = (Evaluate(), 0); if (skip) c.ResumeLayout();")]
    [InlineData ("if (!skip) c.SuspendLayout(); ref bool flag = ref skip; flag = true; if (skip) c.ResumeLayout();")]
    [InlineData ("if (!skip) c.SuspendLayout(); unsafe { bool* address = &skip; *address = true; } if (skip) c.ResumeLayout();")]
    [InlineData ("if (!skip) c.SuspendLayout(); bool.TryParse(\"true\", out skip); if (skip) c.ResumeLayout();")]
    [InlineData ("if (count <= -2) c.SuspendLayout(); if (-1 >= count) c.ResumeLayout();")]
    public async Task SkipsBalancedOrUncertainPaths (string body)
    {
        using var workspace = new AdhocWorkspace ();
        Assert.Empty (await Analyze (Consumer (workspace, body)));
    }

    [Fact]
    public async Task SkipsSourceDefinedControlLookalike ()
    {
        using var workspace = new AdhocWorkspace ();
        var document = Consumer (workspace, "c.SuspendLayout();");
        var source = await document.GetTextAsync ();
        var shadow = document.WithText (SourceText.From (source + """
            namespace ModernFormsNext {
                class Control {
                    public void SuspendLayout() {}
                    public void ResumeLayout(bool performLayout = true) {}
                }
            }
            """));
        Assert.Empty (await Analyze (shadow));
    }

    [Fact]
    public async Task SkipsGeneratedConsumers ()
    {
        using var workspace = new AdhocWorkspace ();
        Assert.Empty (await Analyze (Consumer (workspace, "c.SuspendLayout();", "Consumer.g.cs")));
    }

    private static async Task<List<CodeAction>> Fixes (Document document)
    {
        var diagnostic = Assert.Single (await Analyze (document));
        var actions = new List<CodeAction> ();
        var context = new CodeFixContext (document, diagnostic, (action, _) => actions.Add (action), default);
        await new LayoutPairCodeFix ().RegisterCodeFixesAsync (context);
        return actions;
    }

    [Theory]
    [InlineData ("")]
    [InlineData ("true")]
    [InlineData ("false")]
    [InlineData ("performLayout: false")]
    public async Task MovesExactlyOneResumeAndRecompiles (string argument)
    {
        using var workspace = new AdhocWorkspace ();
        var document = Consumer (workspace, $"c.SuspendLayout(); if (skip) return; c.Enabled = true; c.ResumeLayout({argument});");
        var action = Assert.Single (await Fixes (document));
        var change = Assert.Single ((await action.GetOperationsAsync (default)).OfType<ApplyChangesOperation> ());
        var updated = change.ChangedSolution.GetDocument (document.Id)!;
        var text = (await updated.GetTextAsync ()).ToString ();
        var expected = $"c.SuspendLayout(); try {{ if (skip) return; c.Enabled = true; }} finally {{ c.ResumeLayout({argument}); }}";
        Assert.Contains (expected.Replace (" ", ""), string.Concat (text.Where (c => !char.IsWhiteSpace (c))));
        Assert.Equal (2, text.Split ("c.ResumeLayout(").Length - 1); // Includes Helper's separate resume.
        Assert.Empty (await Analyze (updated));
    }

    [Theory]
    [InlineData ("c.SuspendLayout(); if (skip) return;")]
    [InlineData ("c.SuspendLayout(); if (skip) return; c.ResumeLayout(Evaluate());")]
    [InlineData ("c.SuspendLayout(); if (skip) return; c.ResumeLayout(skip);")]
    [InlineData ("c.SuspendLayout(); if (skip) return; bool flag = true; c.ResumeLayout(flag);")]
    [InlineData ("c.SuspendLayout(); if (skip) return; int x = 1; c.ResumeLayout(); count = x;")]
    [InlineData ("c.SuspendLayout(); if (skip) return; label: c.ResumeLayout();")]
    [InlineData ("c.SuspendLayout(); if (skip) goto done; c.ResumeLayout(); done: return;")]
    [InlineData ("c.SuspendLayout(); if (skip) return; if (count > 0) c.ResumeLayout();")]
    [InlineData ("c.SuspendLayout(); if (skip) return; other.ResumeLayout();")]
    [InlineData ("try { c.SuspendLayout(); if (skip) return; c.ResumeLayout(); } finally { if (skip && count > 0) c.ResumeLayout(); }")]
    public async Task RefusesUnsafeMove (string body)
    {
        using var workspace = new AdhocWorkspace ();
        Assert.Empty (await Fixes (Consumer (workspace, body)));
    }
}
