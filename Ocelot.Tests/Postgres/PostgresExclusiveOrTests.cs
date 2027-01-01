using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresExclusiveOrTests {

    [TestCaseSource(typeof(ExclusiveOrCases), nameof(ExclusiveOrCases.Predicates))]
    [Parallelizable]
    public void Where_ExclusiveOrOnPostgres_ReturnsCSharpRows(Expression<Func<Operands, bool>> predicate, Func<Operands, bool> evaluation) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        Operands[] stored = OperandGroupingCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Operands>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    static IEnumerable<TestCaseData> EvaluatedFilters {
        get {
            int first = 5;
            int big = 300;

            yield return Filter("Or", r => (double)(r.A | (byte)(first ^ big)) / r.B >= 1);
            yield return Filter("And", r => (double)(r.A & (byte)(first ^ big)) / r.B >= 1);
        }
    }

    static TestCaseData Filter(string name, Expression<Func<Operands, bool>> predicate) {
        return new TestCaseData(predicate, predicate.Compile()).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(EvaluatedFilters))]
    [Parallelizable]
    public void Where_ExclusiveOrEvaluatedInCSharpOnPostgres_ReturnsCSharpRows(Expression<Func<Operands, bool>> predicate, Func<Operands, bool> evaluation) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        Operands[] stored = OperandGroupingCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Operands>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    static IEnumerable<TestCaseData> EvaluatedSetters {
        get {
            int first = 5;
            int second = 3;
            int big = 300;

            yield return Setter("Argument", r => r.Flag == r.Other && r.Name == "xxxxxxapple".Substring(first ^ second), r => r.Other && r.Name == "apple");
            yield return Setter("Conversion", r => r.Flag == r.Other && r.A == (byte)(first ^ big) - 39, r => r.Other && r.A == 2);
        }
    }

    static TestCaseData Setter(string name, Expression<Func<Operands, bool>> setter, Func<Operands, bool> value) {
        return new TestCaseData(setter, value).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> ChainedSetters {
        get {
            yield return Setter("Plain", r => r.Flag == r.Other && (r.A ^ r.B) == 1, r => r.Other && (r.A ^ r.B) == 1);
            yield return Setter("UnderAnd", r => r.Flag == r.Other && ((r.A ^ r.B) & r.C) == 1, r => r.Other && ((r.A ^ r.B) & r.C) == 1);
        }
    }

    [TestCaseSource(nameof(ChainedSetters))]
    [Parallelizable]
    public void Set_ChainedExclusiveOrOnPostgres_AssignsCSharpValue(Expression<Func<Operands, bool>> setter, Func<Operands, bool> value) {
        AssertFlags(setter, value);
    }

    [TestCaseSource(nameof(EvaluatedSetters))]
    [Parallelizable]
    public void Set_ExclusiveOrEvaluatedInCSharpOnPostgres_AssignsCSharpValue(Expression<Func<Operands, bool>> setter, Func<Operands, bool> value) {
        AssertFlags(setter, value);
    }

    static void AssertFlags(Expression<Func<Operands, bool>> setter, Func<Operands, bool> value) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        bool[] expected = OperandGroupingCases.Store(entitymanager).OrderBy(r => r.Id).Select(value).ToArray();

        entitymanager.Update<Operands>().Set(setter).Execute();
        bool[] result = entitymanager.Load<Operands>().ExecuteEntities().OrderBy(r => r.Id).Select(r => r.Flag).ToArray();

        Assert.That(expected, Has.Some.True.And.Some.False);
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test, Parallelizable]
    public void Where_NestedExclusiveOrComparisonsOnPostgres_ReturnsCSharpRows() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        Operands[] stored = OperandGroupingCases.Store(entitymanager);

        Assert.Multiple(() => {
            foreach (Expression<Func<Operands, bool>> predicate in ExclusiveOrCases.Comparisons(17, 300)) {
                long[] expected = stored.Where(predicate.Compile()).Select(r => r.Id).ToArray();
                long[] result = entitymanager.Load<Operands>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();
                Assert.That(result, Is.EquivalentTo(expected), predicate.ToString());
            }
        });
    }

    [Test, Parallelizable]
    public void Set_NestedExclusiveOrOnPostgres_AssignsCSharpValue() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        Operands[] stored = OperandGroupingCases.Store(entitymanager).OrderBy(r => r.Id).ToArray();

        Assert.Multiple(() => {
            foreach (Expression<Func<Operands, bool>> setter in ExclusiveOrCases.Assignments(23, 300)) {
                BinaryExpression assignment = (BinaryExpression)setter.Body;
                Func<Operands, int> value = Expression.Lambda<Func<Operands, int>>(assignment.Right, setter.Parameters).Compile();

                entitymanager.Update<Operands>().Set(setter).Execute();
                int[] result = entitymanager.Load<Operands>().ExecuteEntities().OrderBy(r => r.Id).Select(r => r.C).ToArray();

                Assert.That(result, Is.EqualTo(stored.Select(value).ToArray()), setter.ToString());
            }
        });
    }

    [Test, Parallelizable]
    public void Set_NestedExclusiveOrTokensOnPostgres_AssignsCSharpValue() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        Operands[] stored = OperandGroupingCases.Store(entitymanager).OrderBy(r => r.Id).ToArray();

        Assert.Multiple(() => {
            int tree = 0;
            foreach ((ISqlToken token, Func<Operands, int> value) in ExclusiveOrCases.Tokens(31, 200)) {
                entitymanager.Update<Operands>().Set(r => r.C == token.Int32).Execute();
                int[] result = entitymanager.Load<Operands>().ExecuteEntities().OrderBy(r => r.Id).Select(r => r.C).ToArray();

                Assert.That(result, Is.EqualTo(stored.Select(value).ToArray()), $"token tree {tree++}");
            }
        });
    }
}
