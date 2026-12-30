using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Expressions;
using Pooshit.Ocelot.Tokens.Operations;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// predicates whose operand grouping has to survive the translation to sql, each with its C# evaluation
/// </summary>
public static class OperandGroupingCases {

    /// <summary>
    /// creates the table and inserts a row for every combination of the values used by the predicates
    /// </summary>
    /// <param name="entitymanager">access to an empty database</param>
    /// <returns>stored rows</returns>
    public static Operands[] Store(IEntityManager entitymanager) {
        entitymanager.Create<Operands>();
        PreparedOperation insert = entitymanager.Insert<Operands>()
                                                .Columns(r => r.A, r => r.B, r => r.C, r => r.Flag, r => r.Other, r => r.Name)
                                                .Prepare();
        foreach (Operands row in Rows())
            insert.Execute(row.A, row.B, row.C, row.Flag, row.Other, row.Name);
        return entitymanager.Load<Operands>().ExecuteEntities().ToArray();
    }

    static Operands[] Rows() {
        return (from a in new[] { -3, 0, 2, 7 }
                from b in new[] { 1, 2, 5 }
                from c in new[] { -1, 1, 3 }
                from flag in new[] { false, true }
                from other in new[] { false, true }
                select new Operands {
                    A = a,
                    B = b,
                    C = c,
                    Flag = flag,
                    Other = other,
                    Name = a > 0 ? "apple" : "banana"
                }).ToArray();
    }

    /// <summary>
    /// predicates supported by every tested database
    /// </summary>
    public static IEnumerable<TestCaseData> Shared {
        get {
            int[] numbers = [-3, 0];
            bool[] no = [false];

            yield return Case("RightSubtraction", r => r.A - (r.B - 1) == -3);
            yield return Case("RightSumUnderSubtraction", r => r.A - (r.B + r.C) == 0);
            yield return Case("RightDifferenceUnderSum", r => r.A + (r.B - r.C) == 4);
            yield return Case("RightQuotientUnderProduct", r => r.A * (r.B / r.C) == 2);
            yield return Case("RightQuotientUnderQuotient", r => r.A * 7 / (r.B * 5 / r.C) == 1);
            yield return Case("RightProductUnderQuotient", r => r.A / (r.B * r.C) == 1);
            yield return Case("LeftProductUnderQuotient", r => r.A * r.B / r.C == 2);
            yield return Case("RightOrUnderAnd", r => (r.A & (r.B | r.C)) == 1);
            yield return Case("RightAndUnderOr", r => (r.A | (r.B & r.C)) == 3);
            yield return Case("RightSumUnderAnd", r => (r.A & (r.B + r.C)) == 2);
            yield return Case("NegatedSum", r => -(r.A + r.B) == r.C);
            yield return Case("ComplementedAnd", r => ~(r.A & r.B) == -1);
            yield return Case("ComplementedQuotient", r => ~(r.A / r.B) == -1);
            yield return Case("ComplementedProduct", r => ~(r.A * r.B) == -1);
            yield return Case("ComplementUnderSum", r => ~r.A + r.B == 4);
            yield return Case("ComplementUnderProduct", r => r.B * ~r.A == -5);
            yield return Case("ComparisonUnderEqualityRight", r => r.Flag == r.A < r.B);
            yield return Case("ComparisonUnderEqualityLeft", r => r.A < r.B == r.Flag);
            yield return Case("ComparisonsOnBothSides", r => (r.A == 2) != (r.B == 1));
            yield return Case("NotOverOr", r => !(r.A == 2 || r.B == 1));
            yield return Case("NotOverAndUnderAndAlso", r => r.C == 1 && !(r.A == 2 && r.B == 1));
            yield return Case("NotUnderEqualityLeft", r => !r.Flag == r.Other);
            yield return Case("NotUnderEqualityRight", r => r.Other == !r.Flag);
            yield return Case("ConditionalAndRightNested", r => r.Flag && (r.Other && r.A == 2));
            yield return Case("InArrayOfDifference", r => new[] { -3, 0 }.Contains(r.A - (r.B - 1)));
            yield return Case("InArrayOfDifferenceFromClosure", r => numbers.Contains(r.A - (r.B - 1)));
            yield return Case("ContainsOfConditionalAnd", r => new[] { false, false }.Contains(r.Flag && r.Other));
            yield return Case("InOfConditionalAnd", r => (r.Flag && r.Other).In(no), r => no.Contains(r.Flag && r.Other));
            yield return Case("InOfConditionalOr", r => (r.Flag || r.Other).In(no), r => no.Contains(r.Flag || r.Other));
            yield return Case("InOfNot", r => (!r.Flag).In(no), r => no.Contains(!r.Flag));
            yield return Case("InUnderEqualityRight", r => r.Flag == r.A.In(numbers), r => r.Flag == numbers.Contains(r.A));
            yield return Case("InUnderEqualityLeft", r => r.A.In(numbers) == r.Flag, r => numbers.Contains(r.A) == r.Flag);
            yield return Case("LikeUnderEqualityRight", r => r.Flag == r.Name.Like("a%"), r => r.Flag == r.Name.StartsWith("a"));
            yield return Case("LikeUnderEqualityLeft", r => r.Name.Like("a%") == r.Flag, r => r.Name.StartsWith("a") == r.Flag);
            yield return Case("NotOverLike", r => !r.Name.Like("a%"), r => !r.Name.StartsWith("a"));
        }
    }

    /// <summary>
    /// predicates combining conditions with non short circuit operators
    /// </summary>
    public static IEnumerable<TestCaseData> BitwiseConditions {
        get {
            int[] numbers = [-3, 0];

            yield return Case("ComparisonsUnderAnd", r => r.A == 2 & r.B == 1);
            yield return Case("ComparisonsUnderAndUnderOr", r => r.Flag | r.A == 2 & r.B == 1);
            yield return Case("InUnderAnd", r => r.Flag & r.A.In(numbers), r => r.Flag & numbers.Contains(r.A));
            yield return Case("NotUnderAnd", r => r.Other & !r.Flag);
        }
    }

    /// <summary>
    /// predicates of which parts are translated by a call or a token
    /// </summary>
    public static IEnumerable<TestCaseData> Translated {
        get {
            ISqlToken either = DB.Predicate<Operands>(x => x.A == 2 || x.B == 1);
            ISqlToken difference = DB.Property<Operands>(x => x.B - x.C);
            EntityField sum = EntityField.Create<Operands>(x => x.B + x.C);
            ISqlToken eitherOperation = new OperationToken(DB.Predicate<Operands>(x => x.A == 2), Operand.OrElse, DB.Predicate<Operands>(x => x.B == 1));
            ISqlToken sumOperation = new OperationToken(DB.Column("b"), Operand.Add, DB.Column("c"));
            ISqlToken subtraction = new OperationToken(DB.Column("a"), Operand.Subtract, DB.Property<Operands>(x => x.B - x.C));
            ISqlToken constant = DB.Constant((Expression<Func<Operands, int>>)(x => x.B - x.C));

            yield return Case("ConstantRightDifference", r => r.A - Xpr.Constant(r.B - 1).Int32 == -3, r => r.A - (r.B - 1) == -3);
            yield return Case("PredicateTokenUnderAnd", r => r.Flag && DB.Predicate<Operands>(x => x.A == 2 || x.B == 1).Bool, r => r.Flag && (r.A == 2 || r.B == 1));
            yield return Case("PredicateTokenUnderNot", r => !DB.Predicate<Operands>(x => x.A == 2 || x.B == 1).Bool, r => !(r.A == 2 || r.B == 1));
            yield return Case("CapturedPredicateUnderAnd", r => r.Flag && either.Bool, r => r.Flag && (r.A == 2 || r.B == 1));
            yield return Case("CapturedPredicateTypedUnderNot", r => !either.Type<bool>(), r => !(r.A == 2 || r.B == 1));
            yield return Case("PredicateInsidePredicateToken", r => !DB.Predicate<Operands>(x => Xpr.Predicate(x.A == 2 || x.B == 1).Bool).Bool, r => !(r.A == 2 || r.B == 1));
            yield return Case("PropertyTokenRightDifference", r => r.A - DB.Property<Operands>(x => x.B - x.C).Int32 == 1, r => r.A - (r.B - r.C) == 1);
            yield return Case("CapturedPropertyUnderProduct", r => r.A * difference.Int32 == 14, r => r.A * (r.B - r.C) == 14);
            yield return Case("CapturedEntityFieldRightSum", r => r.A - sum.Int32 == 0, r => r.A - (r.B + r.C) == 0);
            yield return Case("CapturedOperationUnderAnd", r => r.Flag && eitherOperation.Bool, r => r.Flag && (r.A == 2 || r.B == 1));
            yield return Case("CapturedOperationUnderNot", r => !eitherOperation.Bool, r => !(r.A == 2 || r.B == 1));
            yield return Case("CapturedOperationUnderProduct", r => r.A * sumOperation.Int32 == 14, r => r.A * (r.B + r.C) == 14);
            yield return Case("CapturedOperationRightSum", r => r.A - sumOperation.Int32 == 0, r => r.A - (r.B + r.C) == 0);
            yield return Case("PropertyTokenInsideOperation", r => subtraction.Int32 == 1, r => r.A - (r.B - r.C) == 1);
            yield return Case("ConstantExpressionRightDifference", r => r.A - constant.Int32 == 1, r => r.A - (r.B - r.C) == 1);
            yield return Case("TypedPropertyRightDifference", r => r.A - difference.Type<int>() == 1, r => r.A - (r.B - r.C) == 1);
        }
    }

    static TestCaseData Case(string name, Expression<Func<Operands, bool>> predicate) {
        return Case(name, predicate, predicate.Compile());
    }

    static TestCaseData Case(string name, Expression<Func<Operands, bool>> predicate, Func<Operands, bool> evaluation) {
        return new TestCaseData(predicate, evaluation).SetArgDisplayNames(name);
    }
}
