using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace ModernFormsNext.Analyzers;

/// <summary>Finds C# method exits with an outstanding ModernFormsNext layout suspension.</summary>
/// <remarks>Only direct calls on a stable receiver are considered. Implicit exceptions are not modeled.</remarks>
[DiagnosticAnalyzer (LanguageNames.CSharp)]
public sealed class LayoutPairAnalyzer : DiagnosticAnalyzer
{
    internal const string Id = "MFN0001";
    private static readonly DiagnosticDescriptor Rule = new (Id, "Resume suspended layout",
        "Layout can remain suspended when this method exits", "Layout", DiagnosticSeverity.Warning, true);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create (Rule);

    /// <inheritdoc/>
    public override void Initialize (AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis (GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution ();
        context.RegisterCompilationStartAction (start => {
            var control = start.Compilation.GetTypeByMetadataName ("ModernFormsNext.Control");
            if (control?.ContainingAssembly.Name != "ModernFormsNext" ||
                SymbolEqualityComparer.Default.Equals (control.ContainingAssembly, start.Compilation.Assembly))
                return;

            start.RegisterOperationBlockAction (block => {
                foreach (var operation in block.OperationBlocks) {
                    if (operation is not IBlockOperation body)
                        continue;

                    var receivers = new HashSet<ISymbol> (SymbolEqualityComparer.Default);
                    foreach (var node in body.Descendants ()) {
                        block.CancellationToken.ThrowIfCancellationRequested ();
                        if (node is IInvocationOperation call && IsLayout (call, control, "SuspendLayout") &&
                            Receiver (call.Instance, control) is { } receiver)
                            receivers.Add (receiver);
                    }

                    if (receivers.Count == 0)
                        continue;

                    var graph = block.GetControlFlowGraph (body);
                    foreach (var receiver in receivers) {
                        if (Stable (body, receiver, control, block.CancellationToken))
                            new LayoutFlow (graph, control, receiver, block.CancellationToken).Analyze (
                                location => block.ReportDiagnostic (Diagnostic.Create (Rule, location)));
                    }
                }
            });
        });
    }

    internal static bool IsLayout (IInvocationOperation call, INamedTypeSymbol control, string name)
    {
        var method = call.TargetMethod;
        return !method.IsStatic && method.Name == name &&
            SymbolEqualityComparer.Default.Equals (method.ContainingType, control) &&
            (name == "SuspendLayout" ? method.Parameters.Length == 0 :
                method.Parameters.Length == 1 && method.Parameters[0].Type.SpecialType == SpecialType.System_Boolean);
    }

    // The type symbol serves as a unique key for the containing instance in this body.
    internal static ISymbol? Receiver (IOperation? value, INamedTypeSymbol control) => value switch {
        IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } => control,
        ILocalReferenceOperation { Local.RefKind: RefKind.None } local => local.Local,
        IParameterReferenceOperation { Parameter.RefKind: RefKind.None } parameter => parameter.Parameter,
        _ => null
    };

    private static bool Stable (IBlockOperation body, ISymbol receiver, INamedTypeSymbol control, CancellationToken token)
    {
        foreach (var node in body.Descendants ()) {
            token.ThrowIfCancellationRequested ();
            if (node is IVariableDeclaratorOperation declaration &&
                SymbolEqualityComparer.Default.Equals (declaration.Symbol, receiver) &&
                declaration.Initializer?.Value is not IObjectCreationOperation)
                return false;

            if (node is IDeconstructionAssignmentOperation tuple) {
                if (tuple.Parent is not IExpressionStatementOperation || tuple.Target is not ITupleOperation targets ||
                    tuple.Value is not ITupleOperation values || targets.Elements.Length != values.Elements.Length)
                    return false;
                for (int i = 0; i < targets.Elements.Length; i++)
                    if (targets.Elements[i] is not (ILocalReferenceOperation or IParameterReferenceOperation) ||
                        values.Elements[i].ConstantValue is not { HasValue: true, Value: bool or int })
                        return false;
            }

            // Branch facts cannot survive indirect writes or writes nested inside
            // another expression. Leave these bodies to a more general analysis.
            if (node.Type?.SpecialType is SpecialType.System_Boolean or SpecialType.System_Int32 &&
                node is IParameterReferenceOperation or ILocalReferenceOperation) {
                for (var parent = node.Parent; parent != null; parent = parent.Parent)
                    if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation)
                        return false;
                if (node.Syntax.Parent is RefExpressionSyntax || node.Parent is IAddressOfOperation ||
                    node.Parent is IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } ||
                    node.Parent is IAssignmentOperation write && write.Target == node &&
                    (write is not ISimpleAssignmentOperation || write.Parent is not IExpressionStatementOperation))
                    return false;
            }

            if (!SymbolEqualityComparer.Default.Equals (Receiver (node, control), receiver))
                continue;

            // A value passed to another method, copied, captured, or used as an assignment
            // target may be resumed or replaced outside the direct call sequence.
            if (node.Parent is IInvocationOperation call && call.Instance == node) {
                if (!IsLayout (call, control, "SuspendLayout") && !IsLayout (call, control, "ResumeLayout"))
                    return false;
            } else if (node.Parent is IMethodReferenceOperation || node.Parent is not IMemberReferenceOperation member || member.Instance != node) {
                return false;
            }

            for (var parent = node.Parent; parent != null; parent = parent.Parent)
                if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation)
                    return false;
        }

        return true;
    }
}
