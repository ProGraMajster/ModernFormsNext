using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using static ModernFormsNext.Analyzers.LayoutPairAnalyzer;

namespace ModernFormsNext.Analyzers;

internal sealed class LayoutFlow (ControlFlowGraph graph, INamedTypeSymbol control, ISymbol receiver, CancellationToken token)
{
    // Each pending finally remembers where normal completion of its last block continues.
    // A throw can supersede that continuation, unlike a normal edge to a method exit.
    private sealed class Step (BasicBlock block, Step? next = null)
    {
        internal readonly BasicBlock Block = block;
        internal readonly Step? Next = next;
    }

    private readonly HashSet<int> reported = new ();
    private readonly Queue<(Step Step, ImmutableStack<Location> Open, ImmutableDictionary<ISymbol, bool> Facts)> pending = new ();

    internal void Analyze (Action<Location> report)
    {
        pending.Enqueue ((new Step (graph.Blocks[0]), ImmutableStack<Location>.Empty,
            ImmutableDictionary.Create<ISymbol, bool> (SymbolEqualityComparer.Default)));

        var visits = new int[graph.Blocks.Length];
        // Bound work on cyclic graphs and branch-heavy methods. Exhaustion discards
        // unexplored paths; only a completed exit can produce a diagnostic.
        for (int budget = 2048; budget > 0 && pending.Count > 0; budget--) {
            token.ThrowIfCancellationRequested ();
            var (step, open, facts) = pending.Dequeue ();
            var block = step.Block;
            if (++visits[block.Ordinal] > 32)
                continue;
            if (block.Kind == BasicBlockKind.Exit) {
                foreach (var location in open)
                    if (reported.Add (location.SourceSpan.Start))
                        report (location);
                continue;
            }

            foreach (var operation in block.Operations) {
                token.ThrowIfCancellationRequested ();
                if (operation is IExpressionStatementOperation expression)
                    Apply (expression.Operation);
                else
                    Apply (operation);
            }

            void Apply (IOperation operation)
            {
                if (operation is ISimpleAssignmentOperation assignment && Flag (assignment.Target) is { } target) {
                    facts = Value (assignment.Value, facts) is bool value
                        ? facts.SetItem (target, value) : facts.Remove (target);
                }
                if (operation is not IInvocationOperation call ||
                    !SymbolEqualityComparer.Default.Equals (Receiver (call.Instance, control), receiver))
                    return;

                if (IsLayout (call, control, "SuspendLayout"))
                    open = open.Push (call.Syntax.GetLocation ());
                else if (IsLayout (call, control, "ResumeLayout") && !open.IsEmpty)
                    open = open.Pop ();
            }

            void Follow (ControlFlowBranch? edge, bool condition)
            {
                if (edge == null)
                    return;
                var path = facts;
                if (block.ConditionKind != ControlFlowConditionKind.None && block.BranchValue is { } test) {
                    if (Value (test, facts) is bool known && condition != known)
                        return;
                    if (Flag (test) is { } flag)
                        path = facts.SetItem (flag, condition);
                }

                Step? destination = edge.Semantics switch {
                    ControlFlowBranchSemantics.StructuredExceptionHandling => step.Next,
                    ControlFlowBranchSemantics.Throw or ControlFlowBranchSemantics.Rethrow => ThrowTarget (block, step.Next),
                    ControlFlowBranchSemantics.Regular or ControlFlowBranchSemantics.Return
                        when edge.Destination != null => new Step (edge.Destination, step.Next),
                    _ => null
                };
                if (destination == null)
                    return;
                for (int i = edge.FinallyRegions.Length - 1; i >= 0; i--)
                    destination = new Step (graph.Blocks[edge.FinallyRegions[i].FirstBlockOrdinal], destination);
                pending.Enqueue ((destination, open, path));
            }

            bool whenTrue = block.ConditionKind == ControlFlowConditionKind.WhenTrue;
            Follow (block.ConditionalSuccessor, whenTrue);
            Follow (block.FallThroughSuccessor, !whenTrue);
        }
    }

    private static ISymbol? Flag (IOperation operation) => operation switch {
        ILocalReferenceOperation local when local.Type?.SpecialType == SpecialType.System_Boolean => local.Local,
        IParameterReferenceOperation parameter when parameter.Type?.SpecialType == SpecialType.System_Boolean => parameter.Parameter,
        _ => null
    };

    private static bool? Value (IOperation operation, ImmutableDictionary<ISymbol, bool> facts)
    {
        if (operation.ConstantValue is { HasValue: true, Value: bool constant })
            return constant;
        if (operation is IUnaryOperation { OperatorKind: UnaryOperatorKind.Not } unary)
            return !Value (unary.Operand, facts);
        if (operation is IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } binary &&
            Value (binary.LeftOperand, facts) is bool left && Value (binary.RightOperand, facts) is bool right)
            return (left == right) == (binary.OperatorKind == BinaryOperatorKind.Equals);
        return Flag (operation) is { } key && facts.TryGetValue (key, out bool value) ? value : null;
    }

    private Step? ThrowTarget (BasicBlock block, Step? continuation)
    {
        // Roslyn gives an explicit throw no destination. Search only handlers of
        // enclosing try bodies, in source order, unwinding intervening finally blocks.
        var thrown = block.BranchValue;
        while (thrown is IConversionOperation { IsImplicit: true } conversion)
            thrown = conversion.Operand;
        var cleanup = new Stack<BasicBlock> ();
        for (var region = block.EnclosingRegion; region != null; region = region.EnclosingRegion) {
            if (region.Kind == ControlFlowRegionKind.Finally)
                continuation = continuation?.Next;
            if (region.Kind != ControlFlowRegionKind.Try || region.EnclosingRegion is not { } parent)
                continue;

            if (parent.Kind == ControlFlowRegionKind.TryAndFinally) {
                cleanup.Push (graph.Blocks[parent.NestedRegions[1].FirstBlockOrdinal]);
            } else if (parent.Kind == ControlFlowRegionKind.TryAndCatch) {
                foreach (var handler in parent.NestedRegions) {
                    if (handler == region)
                        continue;
                    if (handler.Kind != ControlFlowRegionKind.Catch)
                        return null;

                    if (handler.ExceptionType == null || handler.ExceptionType.SpecialType == SpecialType.System_Object ||
                        DerivesFrom (thrown?.Type, handler.ExceptionType))
                        return Unwind (new Step (graph.Blocks[handler.FirstBlockOrdinal], continuation));

                    // A variable may hold a more specific exception at run time.
                    if (thrown is not IObjectCreationOperation)
                        return null;
                }
            }
        }

        return Unwind (new Step (graph.Blocks[graph.Blocks.Length - 1]));

        Step Unwind (Step target)
        {
            foreach (var entry in cleanup)
                target = new Step (entry, target);
            return target;
        }
    }

    private static bool DerivesFrom (ITypeSymbol? type, ITypeSymbol expected)
    {
        for (; type != null; type = type.BaseType)
            if (SymbolEqualityComparer.Default.Equals (type, expected))
                return true;
        return false;
    }
}
