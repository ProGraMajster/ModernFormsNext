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
    private readonly Queue<(Step Step, ImmutableStack<Location> Open, ImmutableDictionary<ISymbol, Fact> Facts)> pending = new ();

    internal void Analyze (Action<Location> report)
    {
        pending.Enqueue ((new Step (graph.Blocks[0]), ImmutableStack<Location>.Empty,
            ImmutableDictionary.Create<ISymbol, Fact> (SymbolEqualityComparer.Default)));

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
                ForgetWrites (operation);
                if (operation is IExpressionStatementOperation expression)
                    Apply (expression.Operation);
                else
                    Apply (operation);
            }

            // An increment may be embedded in a loop condition rather than a statement.
            if (block.BranchValue != null)
                ForgetWrites (block.BranchValue);

            void ForgetWrites (IOperation operation)
            {
                if (facts.IsEmpty)
                    return;
                foreach (var node in operation.DescendantsAndSelf ()) {
                    if (node is IIncrementOrDecrementOperation change && Symbol (change.Target) is { } key)
                        facts = facts.Remove (key);
                }
            }

            void Apply (IOperation operation)
            {
                if (operation is ISimpleAssignmentOperation assignment && Symbol (assignment.Target) is { } target) {
                    if (assignment.Value.ConstantValue is { HasValue: true, Value: int number })
                        facts = facts.SetItem (target, new Fact (BinaryOperatorKind.Equals, number, true));
                    else if (Value (assignment.Value, facts) is bool value)
                        facts = facts.SetItem (target, new Fact (BinaryOperatorKind.None, 0, value));
                    else
                        facts = facts.Remove (target);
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
                    if (Predicate (test, condition) is { } predicate)
                        path = facts.SetItem (predicate.Symbol, predicate.Fact);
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

    // Store the last supported predicate on a symbol, including its polarity.
    // Normalizing complementary comparisons prevents infeasible combinations
    // such as taking both "count > 0" and "count <= 0" without an intervening write.
    private readonly struct Fact (BinaryOperatorKind kind, int constant, bool value)
    {
        internal readonly BinaryOperatorKind Kind = kind;
        internal readonly int Constant = constant;
        internal readonly bool Value = value;
    }

    private static ISymbol? Symbol (IOperation operation) => operation switch {
        ILocalReferenceOperation local => local.Local,
        IParameterReferenceOperation parameter => parameter.Parameter,
        _ => null
    };

    private static (ISymbol Symbol, Fact Fact)? Predicate (IOperation test, bool condition)
    {
        if (test.Type?.SpecialType != SpecialType.System_Boolean)
            return null;
        if (Symbol (test) is { } flag)
            return (flag, new Fact (BinaryOperatorKind.None, 0, condition));
        if (test is IUnaryOperation { OperatorKind: UnaryOperatorKind.Not } unary)
            return Predicate (unary.Operand, !condition);
        if (test is IIsPatternOperation { Pattern: IConstantPatternOperation pattern } match &&
            pattern.Value.ConstantValue is { HasValue: true, Value: bool expected })
            return Predicate (match.Value, condition == expected);

        if (test is not IBinaryOperation binary || binary.OperatorMethod != null ||
            binary.RightOperand.ConstantValue is not { HasValue: true } literal)
            return null;
        var kind = binary.OperatorKind;
        if (literal.Value is bool check && kind is BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals)
            return Predicate (binary.LeftOperand, condition == (check == (kind == BinaryOperatorKind.Equals)));

        if (literal.Value is not int number || binary.LeftOperand.Type?.SpecialType != SpecialType.System_Int32 ||
            Symbol (binary.LeftOperand) is not { } input)
            return null;
        return kind switch {
            BinaryOperatorKind.Equals => (input, new Fact (kind, number, condition)),
            BinaryOperatorKind.NotEquals => (input, new Fact (BinaryOperatorKind.Equals, number, !condition)),
            BinaryOperatorKind.GreaterThan => (input, new Fact (kind, number, condition)),
            BinaryOperatorKind.LessThanOrEqual => (input, new Fact (BinaryOperatorKind.GreaterThan, number, !condition)),
            BinaryOperatorKind.LessThan => (input, new Fact (kind, number, condition)),
            BinaryOperatorKind.GreaterThanOrEqual => (input, new Fact (BinaryOperatorKind.LessThan, number, !condition)),
            _ => null
        };
    }

    private static bool? Value (IOperation operation, ImmutableDictionary<ISymbol, Fact> facts)
    {
        if (operation.ConstantValue is { HasValue: true, Value: bool constant })
            return constant;
        if (Predicate (operation, true) is not { } predicate ||
            !facts.TryGetValue (predicate.Symbol, out var known))
            return null;
        var test = predicate.Fact;
        if (known.Kind == test.Kind && known.Constant == test.Constant)
            return known.Value == test.Value;
        if (known.Kind != BinaryOperatorKind.Equals || !known.Value)
            return null;
        return test.Kind switch {
            BinaryOperatorKind.Equals => (known.Constant == test.Constant) == test.Value,
            BinaryOperatorKind.GreaterThan => (known.Constant > test.Constant) == test.Value,
            BinaryOperatorKind.LessThan => (known.Constant < test.Constant) == test.Value,
            _ => null
        };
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
