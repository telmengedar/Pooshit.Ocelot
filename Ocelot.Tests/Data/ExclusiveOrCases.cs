using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Operations;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// filters, values and tokens using exclusive or, each with its C# evaluation
/// </summary>
public static class ExclusiveOrCases {

    /// <summary>
    /// filters over the rows of <see cref="OperandGroupingCases"/>
    /// </summary>
    public static IEnumerable<TestCaseData> Predicates {
        get {
            int first = 5;
            int second = 3;
            long big = 6;
            int? optional = 6;
            DayOfWeek day = DayOfWeek.Friday;
            int[] numbers = [1, 2, 6];

            yield return Filter("Plain", r => (r.A ^ r.B) == 1);
            yield return Filter("CapturedOperands", r => r.B == (first ^ second) - 1);
            yield return Filter("UnderAnd", r => ((r.A ^ r.B) & r.C) == 1);
            yield return Filter("AndUnder", r => (r.A ^ (r.B & r.C)) == 3);
            yield return Filter("UnderOr", r => ((r.A ^ r.B) | r.C) == 3);
            yield return Filter("OrUnder", r => (r.A ^ (r.B | r.C)) == 2);
            yield return Filter("SumUnder", r => (r.A + r.B ^ r.C - 1) == 2);
            yield return Filter("UnderProduct", r => (r.A ^ r.B) * (r.C ^ r.B) == 0);
            yield return Filter("Complement", r => ~(r.A ^ r.B) == -2);
            yield return Filter("UnaryOperands", r => (~r.A ^ -r.B) == 1);
            yield return Filter("Nested", r => (r.A ^ r.B ^ (r.C ^ r.A)) == 2);
            yield return Filter("WideOperand", r => (r.A ^ big) == 1);
            yield return Filter("NullableOperand", r => (r.A ^ optional) == 1);
            yield return Filter("EnumOperand", r => (r.A ^ (int)day) == 2);
            yield return Filter("Absolute", r => Math.Abs(r.A ^ r.B) == 5);
            yield return Filter("In", r => (r.A ^ r.B).In(numbers), r => numbers.Contains(r.A ^ r.B));
            yield return Filter("PropertyToken", r => (DB.Property<Operands>(x => x.A ^ x.B).Int32 & r.C) == 1, r => ((r.A ^ r.B) & r.C) == 1);
            yield return Filter("WholeQuotient", r => (r.A ^ r.C) / r.B == 1);
            yield return Filter("ScaledQuotient", r => 1.0 * (r.A ^ r.B) / r.C > 2.4);
        }
    }

    /// <summary>
    /// random values built from <see cref="Operands.A"/>, <see cref="Operands.B"/> and constants, each holding an exclusive or
    /// </summary>
    public static IEnumerable<Expression<Func<Operands, bool>>> Assignments(int seed, int count) {
        Random random = new(seed);
        ParameterExpression row = Expression.Parameter(typeof(Operands), "r");
        while (count > 0) {
            Expression value = Number(random, row, 4);
            if (!HoldsExclusiveOr(value))
                continue;

            --count;
            yield return Expression.Lambda<Func<Operands, bool>>(Expression.Equal(Expression.Property(row, nameof(Operands.C)), value), row);
        }
    }

    /// <summary>
    /// random comparisons of values, combined logically, each holding an exclusive or
    /// </summary>
    public static IEnumerable<Expression<Func<Operands, bool>>> Comparisons(int seed, int count) {
        Random random = new(seed);
        ParameterExpression row = Expression.Parameter(typeof(Operands), "r");
        while (count > 0) {
            Expression predicate = Comparison(random, row);
            if (random.Next(3) == 0)
                predicate = random.Next(2) == 0
                                ? Expression.AndAlso(predicate, Comparison(random, row))
                                : Expression.OrElse(predicate, Comparison(random, row));
            if (!HoldsExclusiveOr(predicate))
                continue;

            --count;
            yield return Expression.Lambda<Func<Operands, bool>>(predicate, row);
        }
    }

    /// <summary>
    /// random token trees over the number columns, each with its C# evaluation
    /// </summary>
    public static IEnumerable<(ISqlToken Token, Func<Operands, int> Evaluation)> Tokens(int seed, int count) {
        Random random = new(seed);
        for (int i = 0; i < count; ++i) {
            (ISqlToken left, Func<Operands, int> leftValue) = Token(random, 3);
            (ISqlToken right, Func<Operands, int> rightValue) = Token(random, 3);
            yield return (new OperationToken(left, Operand.ExclusiveOr, right), r => leftValue(r) ^ rightValue(r));
        }
    }

    static (ISqlToken, Func<Operands, int>) Token(Random random, int depth) {
        if (depth == 0 || random.Next(4) == 0)
            return random.Next(2) == 0 ? (DB.Column("a"), r => r.A) : (DB.Column("b"), r => r.B);

        (ISqlToken left, Func<Operands, int> x) = Token(random, depth - 1);
        (ISqlToken right, Func<Operands, int> y) = Token(random, depth - 1);
        return random.Next(6) switch {
            0 => (new OperationToken(left, Operand.Add, right), r => x(r) + y(r)),
            1 => (new OperationToken(left, Operand.Subtract, right), r => x(r) - y(r)),
            2 => (new OperationToken(left, Operand.Multiply, right), r => x(r) * y(r)),
            3 => (new OperationToken(left, Operand.And, right), r => x(r) & y(r)),
            4 => (new OperationToken(left, Operand.Or, right), r => x(r) | y(r)),
            _ => (new OperationToken(left, Operand.ExclusiveOr, right), r => x(r) ^ y(r))
        };
    }

    static bool HoldsExclusiveOr(Expression expression) {
        return expression switch {
            BinaryExpression binary => binary.NodeType == ExpressionType.ExclusiveOr || HoldsExclusiveOr(binary.Left) || HoldsExclusiveOr(binary.Right),
            UnaryExpression unary => HoldsExclusiveOr(unary.Operand),
            _ => false
        };
    }

    static Expression Comparison(Random random, ParameterExpression row) {
        Expression left = Number(random, row, 3);
        Expression right = Number(random, row, 2);
        return random.Next(6) switch {
            0 => Expression.Equal(left, right),
            1 => Expression.NotEqual(left, right),
            2 => Expression.LessThan(left, right),
            3 => Expression.LessThanOrEqual(left, right),
            4 => Expression.GreaterThan(left, right),
            _ => Expression.GreaterThanOrEqual(left, right)
        };
    }

    static Expression Number(Random random, ParameterExpression row, int depth) {
        if (depth == 0 || random.Next(5) == 0)
            return Leaf(random, row);

        Expression left = Number(random, row, depth - 1);
        return random.Next(10) switch {
            0 => Expression.Add(left, Number(random, row, depth - 1)),
            1 => Expression.Subtract(left, Number(random, row, depth - 1)),
            2 => Expression.Multiply(left, Leaf(random, row)),
            3 => Expression.Divide(left, Expression.Property(row, nameof(Operands.B))),
            4 => Expression.And(left, Number(random, row, depth - 1)),
            5 => Expression.Or(left, Number(random, row, depth - 1)),
            6 => Expression.Not(left),
            7 => Expression.Negate(left),
            _ => Expression.ExclusiveOr(left, Number(random, row, depth - 1))
        };
    }

    static Expression Leaf(Random random, ParameterExpression row) {
        return random.Next(3) switch {
            0 => Expression.Property(row, nameof(Operands.A)),
            1 => Expression.Property(row, nameof(Operands.B)),
            _ => Expression.Constant(random.Next(-4, 6))
        };
    }

    static TestCaseData Filter(string name, Expression<Func<Operands, bool>> predicate, Func<Operands, bool> evaluation = null) {
        return new TestCaseData(predicate, evaluation ?? predicate.Compile()).SetArgDisplayNames(name);
    }
}
