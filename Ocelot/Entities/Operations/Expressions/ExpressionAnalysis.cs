using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Entities.Operations.Expressions;

/// <summary>
/// determines what the sql translation of an expression preserves of its C# meaning
/// </summary>
static class ExpressionAnalysis {
    static readonly Dictionary<Type, (BigInteger Min, BigInteger Max)> ranges = new() {
        [typeof(sbyte)] = (sbyte.MinValue, sbyte.MaxValue),
        [typeof(byte)] = (byte.MinValue, byte.MaxValue),
        [typeof(short)] = (short.MinValue, short.MaxValue),
        [typeof(ushort)] = (ushort.MinValue, ushort.MaxValue),
        [typeof(char)] = (char.MinValue, char.MaxValue),
        [typeof(int)] = (int.MinValue, int.MaxValue),
        [typeof(uint)] = (uint.MinValue, uint.MaxValue),
        [typeof(long)] = (long.MinValue, long.MaxValue),
        [typeof(ulong)] = (ulong.MinValue, ulong.MaxValue)
    };

    static Type Underlying(Type type) {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsEnum ? Enum.GetUnderlyingType(type) : type;
    }

    /// <summary>
    /// determines whether a type holds numbers
    /// </summary>
    public static bool IsNumeric(Type type) {
        return IsIntegral(type) || IsFractional(type);
    }

    /// <summary>
    /// determines whether a type holds whole numbers
    /// </summary>
    public static bool IsIntegral(Type type) {
        type = Underlying(type);
        return type == typeof(BigInteger) || ranges.ContainsKey(type);
    }

    /// <summary>
    /// determines whether an expression uses neither an outer lambda parameter nor an expression stub
    /// </summary>
    public static bool IsCaptured(Expression expression) {
        HashSet<ParameterExpression> bound = new();
        return !ExpressionSearch.Contains(expression, node => {
            if(node is LambdaExpression lambda)
                bound.UnionWith(lambda.Parameters);
            return node is ParameterExpression parameter && !bound.Contains(parameter) || IsStub(node);
        });
    }

    /// <summary>
    /// computes the value of a captured expression
    /// </summary>
    public static object Evaluate(Expression expression) {
        return Expression.Lambda(expression).Compile(true).DynamicInvoke();
    }

    /// <summary>
    /// determines whether a conversion has to be computed in C# to have its effect
    /// </summary>
    public static bool IsEvaluated(UnaryExpression conversion) {
        if (!IsCaptured(conversion.Operand))
            return false;

        Type source = Underlying(conversion.Operand.Type);
        Type target = Underlying(conversion.Type);
        return source == typeof(char) && target != source && IsNumeric(target) || !KeepsValue(conversion);
    }

    /// <summary>
    /// determines whether a conversion can be left out of the sql without changing the value
    /// </summary>
    public static bool KeepsValue(UnaryExpression conversion) {
        Type source = Underlying(conversion.Operand.Type);
        Type target = Underlying(conversion.Type);
        if (source == target)
            return true;

        if (!IsNumeric(source) || !IsNumeric(target))
            return conversion.Method == null;

        if (source == typeof(char))
            return true;

        if (IsIntegral(target)) {
            if (IsFractional(source))
                return HasNoFraction(conversion.Operand);
            return target == typeof(BigInteger) || FitsIn(conversion.Operand, ranges[target].Min, ranges[target].Max);
        }

        return IsIntegral(source)
               || source == typeof(float) && target == typeof(double)
               || source == typeof(decimal) && target == typeof(double)
               || source == typeof(double) && target == typeof(decimal);
    }

    /// <summary>
    /// removes a narrowing from an operand of a bit mask which discards the same bits anyway
    /// </summary>
    public static Expression DropMaskedNarrowing(Expression operand, Expression mask) {
        UnaryExpression narrowing = Narrowing(operand);
        if (narrowing == null || !FitsIn(Narrowing(mask)?.Operand ?? mask, 0, ranges[Underlying(narrowing.Type)].Max))
            return operand;

        return narrowing.Operand;
    }

    /// <summary>
    /// determines whether an operand of a division is known to be a whole number in sql
    /// </summary>
    public static bool IsProvenWhole(Expression expression, DBInfo dbinfo) {
        switch (expression) {
            case UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion:
                return IsEvaluated(conversion)
                           ? IsWholeValue(conversion.Type, dbinfo)
                           : IsProvenWhole(conversion.Operand, dbinfo);
            case UnaryExpression { NodeType: ExpressionType.Negate or ExpressionType.NegateChecked } negation:
                return IsProvenWhole(negation.Operand, dbinfo);
            case BinaryExpression { NodeType: ExpressionType.Add or ExpressionType.AddChecked or ExpressionType.Subtract or ExpressionType.SubtractChecked or ExpressionType.Multiply or ExpressionType.MultiplyChecked or ExpressionType.Divide } arithmetic:
                return IsProvenWhole(arithmetic.Left, dbinfo) && IsProvenWhole(arithmetic.Right, dbinfo);
            case MethodCallExpression call:
                return IsProvenWholeCall(call, dbinfo);
            case MemberExpression member when typeof(DBParameter).IsAssignableFrom(member.Member.DeclaringType):
                return IsWholeValue(member.Type, dbinfo);
            case MemberExpression { Expression: MethodCallExpression host } member when IsStubMember(member):
                return IsProvenWhole(host, dbinfo);
            case MemberExpression { Expression: ParameterExpression } member:
                return IsWholeValue(member.Type, dbinfo);
            default:
                return IsCaptured(expression) && IsWholeValue(expression.Type, dbinfo);
        }
    }

    /// <summary>
    /// determines whether an operand leaves out a truncation which the database may not perform
    /// </summary>
    public static bool HoldsUnprovenTruncation(Expression expression, DBInfo dbinfo) {
        return ExpressionSearch.Contains(expression,
                                         node => node is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion
                                                 && IsIntegral(conversion.Type)
                                                 && (IsFractional(conversion.Operand.Type)
                                                     || Underlying(conversion.Operand.Type) == typeof(BigInteger) && Underlying(conversion.Type) != typeof(BigInteger))
                                                 && !IsProvenWhole(conversion.Operand, dbinfo),
                                         node => node is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion
                                                 && IsEvaluated(conversion));
    }

    static bool IsFractional(Type type) {
        type = Underlying(type);
        return type == typeof(float) || type == typeof(double) || type == typeof(decimal);
    }

    static bool IsStub(Expression expression) {
        switch (expression) {
            case MethodCallExpression call:
                return typeof(IDBField).IsAssignableFrom(call.Method.DeclaringType)
                       || call.Method.IsStatic && call.Method.DeclaringType?.Assembly == typeof(IDBField).Assembly;
            case MemberExpression member:
                bool isStatic = member.Expression == null;
                return typeof(IDBField).IsAssignableFrom(member.Member.DeclaringType)
                       || isStatic && member.Member.DeclaringType?.Assembly == typeof(IDBField).Assembly;
            default:
                return false;
        }
    }

    /// <summary>
    /// determines whether a member of a call result stands for the sql of the call itself
    /// </summary>
    public static bool IsStubMember(MemberExpression member) {
        return typeof(IDBField).IsAssignableFrom(member.Member.DeclaringType)
               || member.Member.Name == nameof(Nullable<int>.Value) && Nullable.GetUnderlyingType(member.Member.DeclaringType) != null;
    }

    static UnaryExpression Narrowing(Expression operand) {
        if (operand is UnaryExpression { NodeType: ExpressionType.Convert } widening && KeepsValue(widening))
            operand = widening.Operand;

        return operand is UnaryExpression { NodeType: ExpressionType.Convert } narrowing
               && IsIntegral(narrowing.Operand.Type)
               && IsIntegral(narrowing.Type)
               && !KeepsValue(narrowing)
               && !IsCaptured(narrowing.Operand)
                   ? narrowing
                   : null;
    }

    static bool FitsIn(Expression expression, BigInteger min, BigInteger max) {
        Type source = Underlying(expression.Type);
        if (ranges.TryGetValue(source, out (BigInteger Min, BigInteger Max) values) && values.Min >= min && values.Max <= max)
            return true;

        if (IsIntegral(source) && IsCaptured(expression)) {
            object value = Evaluate(expression);
            if (value == null)
                return true;

            BigInteger number = value switch {
                BigInteger big => big,
                char character => character,
                _ => new(Convert.ToDecimal(value))
            };
            return number >= min && number <= max;
        }

        switch (expression) {
            case BinaryExpression { NodeType: ExpressionType.And } bits:
                return FitsIn(bits.Left, 0, max) || FitsIn(bits.Right, 0, max) || FitsIn(bits.Left, min, max) && FitsIn(bits.Right, min, max);
            case BinaryExpression { NodeType: ExpressionType.Or or ExpressionType.ExclusiveOr } bits:
                return FitsIn(bits.Left, min, max) && FitsIn(bits.Right, min, max);
            case UnaryExpression { NodeType: ExpressionType.Not } complement:
                return min < 0 && FitsIn(complement.Operand, min, max);
            case UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion when IsIntegral(conversion.Operand.Type) && IsIntegral(conversion.Type):
                return FitsIn(conversion.Operand, min, max);
            default:
                return false;
        }
    }

    static bool HasNoFraction(Expression expression) {
        if (IsNumeric(expression.Type) && IsCaptured(expression))
            return Evaluate(expression) switch {
                null => true,
                decimal number => decimal.Truncate(number) == number,
                float number => Math.Truncate(number) == number,
                double number => Math.Truncate(number) == number,
                _ => true
            };

        if (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion)
            return HasNoFraction(conversion.Operand);

        if (IsIntegral(expression.Type))
            return true;

        switch (expression) {
            case UnaryExpression { NodeType: ExpressionType.Negate or ExpressionType.NegateChecked } negation:
                return HasNoFraction(negation.Operand);
            case BinaryExpression { NodeType: ExpressionType.Add or ExpressionType.AddChecked or ExpressionType.Subtract or ExpressionType.SubtractChecked or ExpressionType.Multiply or ExpressionType.MultiplyChecked } arithmetic:
                return HasNoFraction(arithmetic.Left) && HasNoFraction(arithmetic.Right);
            case MethodCallExpression call when call.Method.DeclaringType == typeof(Math):
                return call.Method.Name switch {
                    nameof(Math.Floor) or nameof(Math.Ceiling) => true,
                    nameof(Math.Abs) => HasNoFraction(call.Arguments[0]),
                    nameof(Math.Round) => call.Arguments.Count == 1
                                          || call.Arguments.Count == 2
                                          && call.Arguments[1].Type == typeof(int)
                                          && IsCaptured(call.Arguments[1])
                                          && (int)Evaluate(call.Arguments[1]) == 0,
                    _ => false
                };
            default:
                return false;
        }
    }

    static bool IsWholeValue(Type type, DBInfo dbinfo) {
        return IsIntegral(type) && (dbinfo?.DividesAsWhole(null, Underlying(type)) ?? true);
    }

    static bool IsProvenWholeCall(MethodCallExpression call, DBInfo dbinfo) {
        Type declaringType = call.Method.DeclaringType;
        if (declaringType == typeof(IDBField) || declaringType == typeof(DBField) || declaringType == typeof(SqlToken))
            return IsProvenWhole(call.Object, dbinfo);

        if (typeof(DBParameter).IsAssignableFrom(declaringType))
            return declaringType.IsGenericType && IsWholeValue(declaringType.GetGenericArguments()[0], dbinfo);

        if (declaringType != typeof(Math) && declaringType != typeof(DB) && declaringType != typeof(DBFunction))
            return IsCaptured(call) && IsWholeValue(call.Type, dbinfo);

        switch (call.Method.Name) {
            case "Count":
                return declaringType != typeof(Math) && (dbinfo?.DividesAsWhole(call.Method, null) ?? true);
            case "Abs" or "Min" or "Max" or "Sum" or "Floor" or "Ceiling" when call.Arguments.Count == 1:
                Expression argument = call.Arguments[0];
                bool whole = argument is NewArrayExpression values
                                 ? values.Expressions.All(value => IsProvenWhole(value, dbinfo))
                                 : IsProvenWhole(argument, dbinfo);
                return whole && (dbinfo?.DividesAsWhole(call.Method, NumberType(argument)) ?? true);
            case "Property" when declaringType == typeof(DB) && SelectedProperty(call) is { } property:
                return IsWholeValue(property.Type, dbinfo);
            default:
                return false;
        }
    }

    static Type NumberType(Expression argument) {
        switch (argument) {
            case UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion:
                return NumberType(conversion.Operand);
            case MemberExpression { Expression: MethodCallExpression host } member when IsStubMember(member):
                return NumberType(host);
            case MethodCallExpression call when SelectedProperty(call) is { } property:
                return Underlying(property.Type);
            default:
                return Underlying(argument.Type);
        }
    }

    static Expression SelectedProperty(MethodCallExpression call) {
        if (call.Method.DeclaringType != typeof(DB) || call.Method.Name != nameof(DB.Property))
            return null;

        Expression selector = call.Arguments[0] is UnaryExpression { NodeType: ExpressionType.Quote } quote ? quote.Operand : call.Arguments[0];
        if (selector is not LambdaExpression lambda)
            return null;

        return lambda.Body is UnaryExpression { NodeType: ExpressionType.Convert } boxing ? boxing.Operand : lambda.Body;
    }
}
