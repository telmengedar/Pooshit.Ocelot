using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Entities.Operations.Tables;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Operations;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// filters composed of tokens, each with its C# evaluation
/// </summary>
public static class TokenGroupingCases {

    static ISqlToken BOne => DB.Predicate<Operands>(r => r.B == 1);

    static ISqlToken BOneOrTwo => DB.Predicate<Operands>(r => r.B == 1 || r.B == 2);

    static ISqlToken COne => DB.Predicate<Operands>(r => r.C == 1);

    static ISqlToken A => DB.Column("a");

    static ISqlToken B => DB.Column("b");

    static ISqlToken C => DB.Column("c");

    static ISqlToken Op(ISqlToken lhs, Operand operand, ISqlToken rhs) => new OperationToken(lhs, operand, rhs);

    static ISqlToken Matches(ISqlToken lhs, int value) => Op(lhs, Operand.Equal, DB.Constant(value));

    static TestCaseData Case(string name, Func<Operands, bool> evaluation, params (ISqlToken, CriteriaOperator)[] clauses) {
        return new TestCaseData(clauses, evaluation).SetArgDisplayNames(name);
    }

    /// <summary>
    /// cases valid on every database
    /// </summary>
    public static IEnumerable<TestCaseData> Shared {
        get {
            yield return Case("OrPredicateBeforeClause", r => (r.B == 1 || r.B == 2) && r.C == 1, (BOneOrTwo, CriteriaOperator.AND), (COne, CriteriaOperator.AND));
            yield return Case("OrPredicateAfterClause", r => r.C == 1 && (r.B == 1 || r.B == 2), (COne, CriteriaOperator.AND), (BOneOrTwo, CriteriaOperator.AND));
            yield return Case("OrMergeBeforeAndMerge", r => (r.B == 1 || r.B == 2) && r.C == 1, (BOne, CriteriaOperator.AND), (DB.Predicate<Operands>(r => r.B == 2), CriteriaOperator.OR), (COne, CriteriaOperator.AND));
            yield return Case("AndMergeBeforeOrMerge", r => r.C == 1 && r.B == 1 || r.A == 2, (COne, CriteriaOperator.AND), (BOne, CriteriaOperator.AND), (DB.Predicate<Operands>(r => r.A == 2), CriteriaOperator.OR));
            yield return Case("OperationTokenOverOrPredicate", r => (r.B == 1 || r.B == 2) && r.C == 1, (Op(BOneOrTwo, Operand.AndAlso, COne), CriteriaOperator.AND));
            yield return Case("OrOperationUnderAnd", r => (r.B == 1 || r.A == 2) && r.C == 1, (Op(Op(Matches(B, 1), Operand.OrElse, Matches(A, 2)), Operand.AndAlso, Matches(C, 1)), CriteriaOperator.AND));
            yield return Case("EqualityOfEquality", r => r.A == r.B == r.Flag, (Op(Op(A, Operand.Equal, B), Operand.Equal, DB.Column("flag")), CriteriaOperator.AND));
            yield return Case("OrderOfOrder", r => (r.A < r.B).CompareTo(r.Flag) < 0, (Op(Op(A, Operand.Less, B), Operand.Less, DB.Column("flag")), CriteriaOperator.AND));
            yield return Case("SumTimesFactor", r => (r.A + r.B) * r.C == 3, (Matches(Op(Op(A, Operand.Add, B), Operand.Multiply, C), 3), CriteriaOperator.AND));
            yield return Case("DifferenceOfDifference", r => r.A - (r.B - r.C) == 2, (Matches(Op(A, Operand.Subtract, Op(B, Operand.Subtract, C)), 2), CriteriaOperator.AND));
            yield return Case("QuotientByProduct", r => r.A / (r.B * r.C) == 1, (Matches(Op(A, Operand.Divide, Op(B, Operand.Multiply, C)), 1), CriteriaOperator.AND));
            yield return Case("DifferenceOfPropertyToken", r => r.A - (r.B - r.C) == 2, (Matches(Op(A, Operand.Subtract, DB.Property<Operands>(r => r.B - r.C)), 2), CriteriaOperator.AND));
            yield return Case("ChainedDifference", r => r.A - r.B - r.C == 0, (Matches(Op(Op(A, Operand.Subtract, B), Operand.Subtract, C), 0), CriteriaOperator.AND));
            yield return Case("SumOfShift", r => r.A + (r.B << 1) == 4, (Matches(Op(A, Operand.Add, Op(B, Operand.ShiftLeft, DB.Constant(1))), 4), CriteriaOperator.AND));
            yield return Case("ShiftOfSum", r => (r.A + r.B) << 1 == 6, (Matches(Op(Op(A, Operand.Add, B), Operand.ShiftLeft, DB.Constant(1)), 6), CriteriaOperator.AND));
            yield return Case("BitwiseAndOfBitwiseOr", r => (r.A & (r.B | 1)) == 1, (Matches(Op(A, Operand.And, Op(B, Operand.Or, DB.Constant(1))), 1), CriteriaOperator.AND));
            yield return Case("BitwiseOrOfBitwiseAnd", r => (r.A | (r.B & 1)) == 3, (Matches(Op(A, Operand.Or, Op(B, Operand.And, DB.Constant(1))), 3), CriteriaOperator.AND));
        }
    }

    /// <summary>
    /// loads, updates and deletes by table name with the composed filter and compares the affected rows with the C# evaluation
    /// </summary>
    /// <param name="client">client of an empty database</param>
    /// <param name="clauses">filter clauses with their merge operators</param>
    /// <param name="evaluation">C# meaning of the filter</param>
    public static void AssertRows(IDBClient client, (ISqlToken, CriteriaOperator)[] clauses, Func<Operands, bool> evaluation) {
        EntityManager entitymanager = new(client);
        Operands[] stored = OperandGroupingCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();
        LoadDataOperation load = entitymanager.LoadData("operands").Columns("id");
        UpdateDataOperation update = entitymanager.UpdateData("operands").Set("name");
        DeleteOperation delete = entitymanager.Delete("operands");
        foreach ((ISqlToken predicate, CriteriaOperator mergeOp) in clauses) {
            load.Where(predicate, mergeOp);
            update.Where(predicate, mergeOp);
            delete.Where(predicate, mergeOp);
        }

        long[] loaded = load.Execute().Rows.Select(r => Convert.ToInt64(r["id"])).ToArray();
        update.Execute("marked");
        long[] updated = entitymanager.Load<Operands>().ExecuteEntities().Where(r => r.Name == "marked").Select(r => r.Id).ToArray();
        delete.Execute();
        long[] deleted = stored.Select(r => r.Id).Except(entitymanager.Load<Operands>().ExecuteEntities().Select(r => r.Id)).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.Multiple(() => {
            Assert.That(loaded, Is.EquivalentTo(expected));
            Assert.That(updated, Is.EquivalentTo(expected));
            Assert.That(deleted, Is.EquivalentTo(expected));
        });
    }
}
