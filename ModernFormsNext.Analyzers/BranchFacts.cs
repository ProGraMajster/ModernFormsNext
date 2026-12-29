using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace ModernFormsNext.Analyzers;

// Facts belong to a single path. The two successors of a conditional must never
// mutate each other's constraints, even if they reconverge in the next block.
internal sealed class BranchFacts
{
    private readonly ImmutableDictionary<ISymbol, Bounds> values;

    private BranchFacts (ImmutableDictionary<ISymbol, Bounds> values) => this.values = values;

    internal static readonly BranchFacts Empty = new (ImmutableDictionary.Create<ISymbol, Bounds> (SymbolEqualityComparer.Default));

    private readonly struct Bounds (long low, long high, ImmutableHashSet<int> excluded)
    {
        internal readonly long Low = low;
        internal readonly long High = high;
        internal readonly ImmutableHashSet<int> Excluded = excluded;

        internal static Bounds Exact (int value) => new (value, value, ImmutableHashSet<int>.Empty);

        // Wider endpoints make strict comparisons at either Int32 limit overflow-safe.
        internal Bounds? Narrow (BinaryOperatorKind kind, int constant, bool condition)
        {
            long low = Low, high = High;
            var excluded = Excluded;
            switch (kind) {
                case BinaryOperatorKind.Equals:
                case BinaryOperatorKind.NotEquals:
                    if (condition == (kind == BinaryOperatorKind.Equals)) {
                        low = Math.Max (low, constant);
                        high = Math.Min (high, constant);
                    } else {
                        excluded = excluded.Add (constant);
                    }
                    break;
                case BinaryOperatorKind.GreaterThan:
                case BinaryOperatorKind.LessThanOrEqual:
                    if (condition == (kind == BinaryOperatorKind.GreaterThan))
                        low = Math.Max (low, (long)constant + 1);
                    else
                        high = Math.Min (high, constant);
                    break;
                case BinaryOperatorKind.LessThan:
                case BinaryOperatorKind.GreaterThanOrEqual:
                    if (condition == (kind == BinaryOperatorKind.LessThan))
                        high = Math.Min (high, (long)constant - 1);
                    else
                        low = Math.Max (low, constant);
                    break;
            }

            while (low <= high && excluded.Contains ((int)low))
                low++;
            return low <= high ? new Bounds (low, high, excluded) : null;
        }
    }

    private static ISymbol? Symbol (IOperation operation) => operation switch {
        ILocalReferenceOperation local => local.Local,
        IParameterReferenceOperation parameter => parameter.Parameter,
        _ => null
    };

    internal BranchFacts ForgetIncrements (IOperation operation)
    {
        if (values.IsEmpty)
            return this;
        var updated = values;
        foreach (var node in operation.DescendantsAndSelf ())
            if (node is IIncrementOrDecrementOperation change && Symbol (change.Target) is { } key)
                updated = updated.Remove (key);
        return updated == values ? this : new BranchFacts (updated);
    }

    internal BranchFacts Assign (IOperation target, IOperation value)
    {
        if (Symbol (target) is not { } key)
            return this;
        if (value.ConstantValue is { HasValue: true, Value: int number })
            return new BranchFacts (values.SetItem (key, Bounds.Exact (number)));
        if (value.Type?.SpecialType == SpecialType.System_Boolean) {
            if (Assume (value, false) == null)
                return new BranchFacts (values.SetItem (key, Bounds.Exact (1)));
            if (Assume (value, true) == null)
                return new BranchFacts (values.SetItem (key, Bounds.Exact (0)));
        }
        return new BranchFacts (values.Remove (key));
    }

    // null means the edge contradicts this path. An unsupported test adds no facts.
    internal BranchFacts? Assume (IOperation test, bool condition)
    {
        if (test.ConstantValue is { HasValue: true, Value: bool constant })
            return constant == condition ? this : null;
        if (test.Type?.SpecialType != SpecialType.System_Boolean)
            return this;
        if (Symbol (test) is { } flag)
            return Narrow (flag, BinaryOperatorKind.Equals, condition ? 1 : 0, true);
        if (test is IUnaryOperation { OperatorKind: UnaryOperatorKind.Not } unary)
            return Assume (unary.Operand, !condition);
        if (test is IIsPatternOperation { Pattern: IConstantPatternOperation pattern } match &&
            pattern.Value.ConstantValue is { HasValue: true, Value: bool expected })
            return Assume (match.Value, condition == expected);

        if (test is not IBinaryOperation binary || binary.OperatorMethod != null)
            return this;
        var kind = binary.OperatorKind;
        var operand = binary.LeftOperand;
        var literal = binary.RightOperand.ConstantValue;
        if (!literal.HasValue) {
            literal = binary.LeftOperand.ConstantValue;
            operand = binary.RightOperand;
            kind = kind switch {
                BinaryOperatorKind.GreaterThan => BinaryOperatorKind.LessThan,
                BinaryOperatorKind.GreaterThanOrEqual => BinaryOperatorKind.LessThanOrEqual,
                BinaryOperatorKind.LessThan => BinaryOperatorKind.GreaterThan,
                BinaryOperatorKind.LessThanOrEqual => BinaryOperatorKind.GreaterThanOrEqual,
                _ => kind
            };
        }

        if (literal is { HasValue: true, Value: bool check } &&
            kind is BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals)
            return Assume (operand, condition == (check == (kind == BinaryOperatorKind.Equals)));
        if (literal is { HasValue: true, Value: int number } &&
            operand.Type?.SpecialType == SpecialType.System_Int32 && Symbol (operand) is { } input)
            return Narrow (input, kind, number, condition);
        return this;
    }

    private BranchFacts? Narrow (ISymbol symbol, BinaryOperatorKind kind, int constant, bool condition)
    {
        if (!values.TryGetValue (symbol, out var bounds))
            bounds = new Bounds (int.MinValue, int.MaxValue, ImmutableHashSet<int>.Empty);
        return bounds.Narrow (kind, constant, condition) is { } refined
            ? new BranchFacts (values.SetItem (symbol, refined)) : null;
    }
}
