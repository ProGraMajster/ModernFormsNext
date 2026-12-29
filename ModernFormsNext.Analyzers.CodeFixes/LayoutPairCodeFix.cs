using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Operations;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace ModernFormsNext.Analyzers;

/// <summary>Moves a single existing layout resume into a finally block after a conditional exit.</summary>
/// <remarks>Only stable direct receivers and omitted or literal Boolean arguments are eligible.</remarks>
[ExportCodeFixProvider (LanguageNames.CSharp, Name = nameof (LayoutPairCodeFix)), Shared]
public sealed class LayoutPairCodeFix : CodeFixProvider
{
    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create ("MFN0001");

    /// <inheritdoc/>
    public override FixAllProvider? GetFixAllProvider () => null;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync (CodeFixContext context)
    {
        var document = context.Document;
        var token = context.CancellationToken;
        var root = await document.GetSyntaxRootAsync (token).ConfigureAwait (false);
        var model = await document.GetSemanticModelAsync (token).ConfigureAwait (false);
        if (root == null || model == null ||
            root.FindNode (context.Span) is not InvocationExpressionSyntax { Parent: ExpressionStatementSyntax start } suspend ||
            start.Parent is not BlockSyntax block || block.ContainsDirectives ||
            model.GetOperation (suspend, token) is not IInvocationOperation first ||
            !HasSinglePair (block))
            return;

        var statements = block.Statements;
        int index = statements.IndexOf (start);
        bool hasExit = false;
        for (int i = index + 1; i < statements.Count; i++) {
            var statement = statements[i];
            if (statement is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation } &&
                model.GetOperation (invocation, token) is IInvocationOperation last &&
                last.TargetMethod.Name == "ResumeLayout") {
                if (!hasExit || !SymbolEqualityComparer.Default.Equals (first.TargetMethod.ContainingType, last.TargetMethod.ContainingType) ||
                    !SameReceiver (first.Instance, last.Instance) ||
                    invocation.ArgumentList.Arguments.Any (a => !a.Expression.IsKind (SyntaxKind.TrueLiteralExpression)
                        && !a.Expression.IsKind (SyntaxKind.FalseLiteralExpression)))
                    return;

                var body = statements.Skip (index + 1).Take (i - index - 1);
                var replacement = TryStatement (Block (body), default, FinallyClause (Block (statement)))
                    .WithAdditionalAnnotations (Formatter.Annotation);
                var updated = block.WithStatements (List (statements.Take (index + 1).Append (replacement)
                    .Concat (statements.Skip (i + 1))));
                context.RegisterCodeFix (CodeAction.Create ("Resume layout in a finally block",
                    _ => Task.FromResult (document.WithSyntaxRoot (root.ReplaceNode (block, updated))),
                    nameof (LayoutPairCodeFix)), context.Diagnostics);
                return;
            }

            // A declaration could escape the new scope. A conditional resume, nested
            // batch or alternate entry point could cause the cleanup to run twice.
            if (statement.DescendantNodesAndSelf ().Any (n => n is VariableDesignationSyntax
                or AnonymousFunctionExpressionSyntax or DeclarationExpressionSyntax ||
                n is SimpleNameSyntax name && name.Identifier.ValueText is "SuspendLayout" or "ResumeLayout"))
                return;
            if (statement is IfStatementSyntax { Else: null } branch && IsExit (branch.Statement))
                hasExit = true;
            else if (statement is not ExpressionStatementSyntax)
                return;
        }
    }

    // A second cleanup (including one in an enclosing finally) might already
    // balance a subset of early exits. Do not insert another resume on those paths.
    private static bool HasSinglePair (BlockSyntax block)
    {
        var body = block.AncestorsAndSelf ().OfType<BlockSyntax> ().Last ();
        int suspends = 0, resumes = 0;
        foreach (var node in body.DescendantNodes ()) {
            if (node is LabeledStatementSyntax or GotoStatementSyntax)
                return false;
            if (node is SimpleNameSyntax name) {
                if (name.Identifier.ValueText == "SuspendLayout")
                    suspends++;
                if (name.Identifier.ValueText == "ResumeLayout")
                    resumes++;
            }
        }
        return suspends == 1 && resumes == 1;
    }

    private static bool IsExit (StatementSyntax statement) =>
        statement is ReturnStatementSyntax or ThrowStatementSyntax ||
        statement is BlockSyntax { Statements.Count: 1 } block &&
            block.Statements[0] is ReturnStatementSyntax or ThrowStatementSyntax;

    private static bool SameReceiver (IOperation? left, IOperation? right) => (left, right) switch {
        (IInstanceReferenceOperation, IInstanceReferenceOperation) => true,
        (ILocalReferenceOperation a, ILocalReferenceOperation b) => SymbolEqualityComparer.Default.Equals (a.Local, b.Local),
        (IParameterReferenceOperation a, IParameterReferenceOperation b) => SymbolEqualityComparer.Default.Equals (a.Parameter, b.Parameter),
        _ => false
    };
}
