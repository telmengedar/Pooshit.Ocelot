using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.CustomTypes;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Entities.Operations.Expressions;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Expressions;
using Pooshit.Ocelot.Tokens.Values;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class OperandGroupingSqlTests {

    static string Render(IDBInfo dbinfo, Expression<Func<Operands, bool>> predicate) {
        OperationPreparator preparator = new();
        CriteriaVisitor.GetCriteriaText(predicate, EntityDescriptor.Create, dbinfo, preparator);
        return preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText;
    }

    static TestCaseData Case(string name, Expression<Func<Operands, bool>> predicate, string expected) {
        return new TestCaseData(predicate, expected).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> Predicates {
        get {
            int[] numbers = [1, 2];
            bool[] no = [false];

            yield return Case("RightSubtraction", r => r.A - (r.B - 1) == -3, "[a] - ( [b] - @1 ) = @2");
            yield return Case("RightSumUnderSubtraction", r => r.A - (r.B + r.C) == 0, "[a] - ( [b] + [c] ) = @1");
            yield return Case("RightSumUnderSum", r => r.A + (r.B + r.C) == 0, "[a] + ( [b] + [c] ) = @1");
            yield return Case("RightQuotientUnderProduct", r => r.A * (r.B / r.C) == 2, "[a] * ( [b] / [c] ) = @1");
            yield return Case("RightQuotientUnderQuotient", r => r.A / (r.B / r.C) == 2, "[a] / ( [b] / [c] ) = @1");
            yield return Case("RightOrUnderAnd", r => (r.A & (r.B | r.C)) == 1, "( [a] & ( [b] | [c] ) ) = @1");
            yield return Case("RightAndUnderOr", r => (r.A | (r.B & r.C)) == 3, "( [a] | ( [b] & [c] ) ) = @1");
            yield return Case("RightSumUnderAnd", r => (r.A & (r.B + r.C)) == 2, "( [a] & ( [b] + [c] ) ) = @1");
            yield return Case("NegatedSum", r => -(r.A + r.B) == r.C, "- ( [a] + [b] ) = [c]");
            yield return Case("ComplementedAnd", r => ~(r.A & r.B) == -1, "~ ( [a] & [b] ) = @1");
            yield return Case("ComplementedQuotient", r => ~(r.A / r.B) == -1, "~ ( [a] / [b] ) = @1");
            yield return Case("ComplementedProduct", r => ~(r.A * r.B) == -1, "~ ( [a] * [b] ) = @1");
            yield return Case("NegatedQuotient", r => -(r.A / r.B) == -1, "- ( [a] / [b] ) = @1");
            yield return Case("NegatedProduct", r => -(r.A * r.B) == -1, "- ( [a] * [b] ) = @1");
            yield return Case("ComplementUnderSum",r => ~r.A + r.B == 4, "( ~ [a] ) + [b] = @1");
            yield return Case("ComparisonUnderEqualityRight", r => r.Flag == r.A < r.B, "[flag] = ( [a] < [b] )");
            yield return Case("ComparisonUnderEqualityLeft", r => r.A < r.B == r.Flag, "( [a] < [b] ) = [flag]");
            yield return Case("ComparisonUnderBitwise", r => r.A == 2 & r.B == 1, "( [a] = @1 ) & ( [b] = @2 )");
            yield return Case("NotOverOr", r => !(r.A == 2 || r.B == 1), "NOT ( [a] = @1 OR [b] = @2 )");
            yield return Case("NotOverAndUnderAndAlso", r => r.C == 1 && !(r.A == 2 && r.B == 1), "[c] = @1 AND NOT ( [a] = @2 AND [b] = @3 )");
            yield return Case("NotUnderEqualityLeft", r => !r.Flag == r.Other, "( NOT [flag] ) = [other]");
            yield return Case("NotUnderEqualityRight", r => r.Other == !r.Flag, "[other] = ( NOT [flag] )");
            yield return Case("InOfConditionalAnd", r => (r.Flag && r.Other).In(no), "( [flag] AND [other] ) IN( @1 )");
            yield return Case("InOfNot", r => (!r.Flag).In(no), "( NOT [flag] ) IN( @1 )");
            yield return Case("InUnderEquality", r => r.Flag == r.A.In(numbers), "[flag] = ( [a] IN( @1 , @2 ) )");
            yield return Case("LikeUnderEquality", r => r.Flag == r.Name.Like("a%"), "[flag] = ( [name] LIKE @1 )");

            yield return Case("LeftSubtraction", r => r.A - r.B - r.C == 0, "[a] - [b] - [c] = @1");
            yield return Case("LeftProductUnderQuotient", r => r.A * r.B / r.C == 2, "( [a] * [b] ) / [c] = @1");
            yield return Case("RightProductUnderSum", r => r.A + r.B * r.C == 2, "[a] + [b] * [c] = @1");
            yield return Case("LeftAndUnderOr", r => (r.A & r.B | r.C) == 3, "( [a] & [b] | [c] ) = @1");
            yield return Case("LeftSumUnderAnd", r => (r.A + r.B & r.C) == 2, "( [a] + [b] & [c] ) = @1");
            yield return Case("ComplementUnderEquality", r => ~r.A == -1, "~ [a] = @1");
            yield return Case("NegationUnderSubtraction", r => r.A - -r.B == 2, "[a] - - [b] = @1");
            yield return Case("NotOverComparison", r => !(r.A == 2), "NOT [a] = @1");
            yield return Case("NotOverIn", r => !r.A.In(numbers), "NOT [a] IN( @1 , @2 )");
            yield return Case("NotUnderAndAlso", r => r.Other && !r.Flag, "[other] AND NOT [flag]");
            yield return Case("RightNestedConditionalAnd", r => r.Flag && (r.Other && r.Flag), "[flag] AND [other] AND [flag]");
            yield return Case("RightNestedConditionalOr", r => r.Flag || (r.Other || r.Flag), "[flag] OR [other] OR [flag]");
            yield return Case("ArithmeticUnderIn", r => (r.A - r.B).In(numbers), "[a] - [b] IN( @1 , @2 )");
        }
    }

    [TestCaseSource(nameof(Predicates))]
    [Parallelizable]
    public void GetCriteriaText_OperandGrouping_RendersTreeGrouping(Expression<Func<Operands, bool>> predicate, string expected) {
        Assert.That(Render(new SQLiteInfo(), predicate), Is.EqualTo(expected));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_ConditionalAndInArrayOnPostgres_ParenthesizesLeftSide() {
        bool[] no = [false];

        string command = Render(new PostgreInfo(), r => (r.Flag && r.Other).In(no));

        Assert.That(command, Is.EqualTo("( \"flag\" AND \"other\" ) = ANY( [0] )"));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_RangeContainsUnderEqualityOnPostgres_ParenthesizesContains() {
        Range<int> range = new(1, 5);

        string command = Render(new PostgreInfo(), r => r.Flag == range.Contains(r.A));

        Assert.That(command, Is.EqualTo("\"flag\" = ( @1 @> \"a\" )"));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_MatchOfBitwiseOperandOnPostgres_ParenthesizesOperand() {
        string command = Render(new PostgreInfo(), r => r.Flag == (r.Name + r.Name).Match("a"));

        Assert.That(command, Is.EqualTo("\"flag\" = ( \"name\" + \"name\" ~ @1 )"));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_ProductUnderExclusiveOrOnMySql_ParenthesizesProduct() {
        string command = Render(new MySQLInfo(), r => (r.A * r.B ^ r.C) == 0);

        Assert.That(command, Is.EqualTo("( ( `a` * `b` ) ^ `c` ) = @1"));
    }

    static IEnumerable<TestCaseData> DialectsOfTranslatedCalls {
        get {
            yield return new TestCaseData(new SQLiteInfo(), "[", "]").SetArgDisplayNames("SQLite");
            yield return new TestCaseData(new PostgreInfo(), "\"", "\"").SetArgDisplayNames("Postgres");
            yield return new TestCaseData(new MySQLInfo(), "`", "`").SetArgDisplayNames("MySql");
            yield return new TestCaseData(new MsSqlInfo(), "\"", "\"").SetArgDisplayNames("MsSql");
        }
    }

    [TestCaseSource(nameof(DialectsOfTranslatedCalls))]
    [Parallelizable]
    public void GetCriteriaText_TranslatedOperands_RendersTreeGrouping(IDBInfo dbinfo, string open, string close) {
        string a = $"{open}a{close}";
        string b = $"{open}b{close}";
        ISqlToken braced = DB.Value<Operands>(x => x.B - x.A);

        Assert.Multiple(() => {
            Assert.That(Render(dbinfo, r => r.A - Xpr.Constant(r.B - 1).Int32 == 0), Is.EqualTo($"{a} - ( {b} - @1 ) = @2"));
            Assert.That(Render(dbinfo, r => !DB.Predicate<Operands>(x => x.A == 2 || x.B == 1).Bool), Is.EqualTo($"NOT ( {a} = @1 OR {b} = @2 )"));
            Assert.That(Render(dbinfo, r => r.A - DB.Property<Operands>(x => x.B - x.A).Int32 == 0), Is.EqualTo($"{a} - ( {b} - {a} ) = @1"));
            Assert.That(Render(dbinfo, r => r.A - braced.Int32 == 0), Is.EqualTo($"{a} - ( {b} - {a} ) = @1"));
            Assert.That(Render(dbinfo, r => DB.Predicate<Operands>(x => x.A == 2 || x.B == 1).Bool), Is.EqualTo($"{a} = @1 OR {b} = @2"));
        });
    }

    [TestCase(CastType.Date)]
    [TestCase(CastType.DateTime)]
    [TestCase(CastType.Year)]
    [TestCase(CastType.Month)]
    [TestCase(CastType.DayOfMonth)]
    [TestCase(CastType.Hour)]
    [TestCase(CastType.Minute)]
    [TestCase(CastType.Second)]
    [TestCase(CastType.DayOfYear)]
    [TestCase(CastType.DayOfWeek)]
    [TestCase(CastType.WeekOfYear)]
    [Parallelizable]
    public void Visit_CompoundDateCastArgumentOnSqlite_ParenthesizesArgument(CastType type) {
        OperationPreparator preparator = new();
        Expression<Func<Operands, object>> cast = r => DB.Cast(r.A - r.B, type);

        CriteriaVisitor.GetCriteriaText(cast, EntityDescriptor.Create, new SQLiteInfo(), preparator);

        Assert.That(preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText, Does.Contain("( [a] - [b] ) /10000000"));
    }

    [TestCase(CastType.Date)]
    [TestCase(CastType.DateTime)]
    [TestCase(CastType.Year)]
    [TestCase(CastType.Month)]
    [TestCase(CastType.DayOfMonth)]
    [TestCase(CastType.Hour)]
    [TestCase(CastType.Minute)]
    [TestCase(CastType.Second)]
    [TestCase(CastType.DayOfYear)]
    [TestCase(CastType.DayOfWeek)]
    [TestCase(CastType.WeekOfYear)]
    [Parallelizable]
    public void Append_DateCastOfTokenOnSqlite_ParenthesizesToken(CastType type) {
        OperationPreparator preparator = new();
        IDBField cast = DB.Cast(DB.Property<Operands>(r => r.A - r.B), type);

        new SQLiteInfo().Append(cast, preparator, EntityDescriptor.Create);

        Assert.That(preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText, Does.Contain("( [a] - [b] ) /10000000"));
    }

    [TestCase(CastType.Date, "date")]
    [TestCase(CastType.DateTime, "timestamp")]
    [TestCase(CastType.Vector, "vector")]
    [Parallelizable]
    public void Visit_CompoundCastArgumentOnPostgres_CastsWholeArgument(CastType type, string sqlType) {
        OperationPreparator preparator = new();
        Expression<Func<Operands, object>> cast = r => DB.Cast(r.A - r.B, type);

        CriteriaVisitor.GetCriteriaText(cast, EntityDescriptor.Create, new PostgreInfo(), preparator);

        Assert.That(preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText, Is.EqualTo($"CAST( \"a\" - \"b\" AS {sqlType})"));
    }

    [TestCase(CastType.Date, "date")]
    [TestCase(CastType.DateTime, "timestamp")]
    [TestCase(CastType.Vector, "vector")]
    [Parallelizable]
    public void Append_CastOfTokenOnPostgres_CastsWholeToken(CastType type, string sqlType) {
        OperationPreparator preparator = new();
        IDBField cast = DB.Cast(DB.Property<Operands>(r => r.A - r.B), type);

        new PostgreInfo().Append(cast, preparator, EntityDescriptor.Create);

        Assert.That(preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText, Is.EqualTo($"CAST( \"a\" - \"b\" AS {sqlType})"));
    }

    static string RenderAssignment(IDBInfo dbinfo, Expression<Func<Operands, bool>> setter) {
        OperationPreparator preparator = new();
        CriteriaVisitor.GetAssignmentText(setter, EntityDescriptor.Create, dbinfo, preparator);
        return preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText;
    }

    static IEnumerable<TestCaseData> RootAssignments {
        get {
            yield return Case("RightSubtraction", r => r.A == r.B - (r.C - 1), "[a] = [b] - ( [c] - @1 )");
            yield return Case("ComparisonChain", r => r.Flag == (r.A < r.B == r.Other), "[flag] = ( ( [a] < [b] ) = [other] )");
            yield return Case("NotInsideComparison", r => r.Flag == (!r.Flag == r.Other), "[flag] = ( ( NOT [flag] ) = [other] )");
            yield return Case("NullComparisonValue", r => r.Flag == (r.Name == null), "[flag] = ( [name] IS NULL )");
            yield return Case("NullValue", r => r.Name == null, "[name] = NULL");
        }
    }

    [TestCaseSource(nameof(RootAssignments))]
    [Parallelizable]
    public void GetAssignmentText_RootAssignment_GroupsValue(Expression<Func<Operands, bool>> setter, string expected) {
        Assert.That(RenderAssignment(new SQLiteInfo(), setter), Is.EqualTo(expected));
    }

    static IEnumerable<TestCaseData> ChainedAssignments {
        get {
            int[] numbers = [1, 2];

            yield return Case("Equality", r => r.Flag == r.Other == r.Flag, "[flag] = [other] = [flag]");
            yield return Case("Inequality", r => r.Flag == r.Other != r.Flag, "[flag] = [other] <> [flag]");
            yield return Case("Or", r => r.Flag == r.Other | r.Flag, "[flag] = [other] | [flag]");
            yield return Case("And", r => r.Flag == r.Other & r.Flag, "[flag] = [other] & [flag]");
            yield return Case("ExclusiveOr", r => r.Flag == r.Other ^ r.Flag, "[flag] = [other] ^ [flag]");
            yield return Case("NegatedMiddleOperand", r => r.Flag == r.Other == !r.Flag == r.Other, "[flag] = [other] = NOT [flag] = [other]");
            yield return Case("ComparisonRightOperand", r => r.Flag == r.Other | r.A == 2, "[flag] = [other] | [a] = @1");
            yield return Case("NegatedAssignedValue", r => r.Flag == !(r.Flag && r.Other) == r.Flag, "[flag] = NOT ( [flag] AND [other] ) = [flag]");
            yield return Case("NullComparisonValue", r => r.Flag == (r.Name == null) == r.Other, "[flag] = [name] = NULL = [other]");
            yield return Case("RightDifference", r => r.A == r.B - (r.C - 1) == r.Flag, "[a] = [b] - [c] - @1 = [flag]");
            yield return Case("NegationInsideToken", r => r.A == DB.Property<Operands>(x => -(x.B - x.C)).Int32 == r.Flag, "[a] = - ( [b] - [c] ) = [flag]");
            yield return Case("ComplementInsideToken", r => r.A == DB.Property<Operands>(x => ~(x.B - x.C)).Int32 == r.Flag, "[a] = ~ ( [b] - [c] ) = [flag]");
            yield return Case("In", r => r.Flag == r.A.In(numbers) == r.Other, "[flag] = [a] IN( @1 , @2 ) = [other]");
            yield return Case("Like", r => r.Flag == r.Name.Like("a%") == r.Other, "[flag] = [name] LIKE @1 = [other]");
            yield return Case("ConvertedAssignment", r => r.Flag == r.Other == r.Maybe, "[flag] = [other] = [maybe]");
            yield return Case("BitwiseOperandOfIn", r => r.Flag == r.Other && (r.A | 1).In(numbers), "[flag] = [other] AND [a] | @1 IN( @2 , @3 )");
        }
    }

    [TestCaseSource(nameof(ChainedAssignments))]
    [Parallelizable]
    public void GetAssignmentText_ChainedAssignment_AddsNoGrouping(Expression<Func<Operands, bool>> setter, string expected) {
        Assert.That(RenderAssignment(new SQLiteInfo(), setter), Is.EqualTo(expected));
    }

    [Test, Parallelizable]
    public void GetAssignmentText_ChainedAssignmentOnPostgres_AddsNoGrouping() {
        string command = RenderAssignment(new PostgreInfo(), r => r.Flag == r.Other == !r.Flag == r.Other);

        Assert.That(command, Is.EqualTo("\"flag\" = \"other\" = NOT \"flag\" = \"other\""));
    }
}
