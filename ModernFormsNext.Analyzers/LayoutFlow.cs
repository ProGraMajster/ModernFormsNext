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
    private readonly Queue<(Step Step, ImmutableStack<Location> Open, BranchFacts Facts)> pending = new ();

    internal void Analyze (Action<Location> report)
    {
        pending.Enqueue ((new Step (graph.Blocks[0]), ImmutableStack<Location>.Empty,
            BranchFacts.Empty));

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
                facts = facts.ForgetIncrements (operation);
                if (operation is IExpressionStatementOperation expression)
                    Apply (expression.Operation);
                else
                    Apply (operation);
            }

            // An increment may be embedded in a loop condition rather than a statement.
            if (block.BranchValue != null)
                facts = facts.ForgetIncrements (block.BranchValue);

            void Apply (IOperation operation)
            {
                if (operation is ISimpleAssignmentOperation assignment)
                    facts = facts.Assign (assignment.Target, assignment.Value);
                if (operation is IDeconstructionAssignmentOperation { Target: ITupleOperation targets, Value: ITupleOperation values }) {
                    // Stable accepts only flat constant tuples, so assignment order is immaterial.
                    for (int i = 0; i < targets.Elements.Length; i++)
                        facts = facts.Assign (targets.Elements[i], values.Elements[i]);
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
                    path = facts.Assume (test, condition);
                    if (path == null)
                        return;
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
