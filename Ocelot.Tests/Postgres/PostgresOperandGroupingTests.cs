using System;
using System.Linq;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresOperandGroupingTests {

    [TestCaseSource(typeof(OperandGroupingCases), nameof(OperandGroupingCases.Shared))]
    [Parallelizable]
    public void ExecuteEntities_GroupedOperandsOnPostgres_ReturnsCSharpRows(Expression<Func<Operands, bool>> predicate, Func<Operands, bool> evaluation) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        Operands[] stored = OperandGroupingCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Operands>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    [TestCaseSource(typeof(SetterGroupingCases), nameof(SetterGroupingCases.Shared))]
    [Parallelizable]
    public void Set_RootAssignmentOnPostgres_AssignsCSharpValue(Expression<Func<Operands, bool>> setter, Func<Operands, object> column, Func<Operands, object> value) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        object[] expected = OperandGroupingCases.Store(entitymanager).OrderBy(r => r.Id).Select(value).ToArray();

        entitymanager.Update<Operands>().Set(setter).Execute();
        object[] result = entitymanager.Load<Operands>().ExecuteEntities().OrderBy(r => r.Id).Select(column).ToArray();

        Assert.That(result, Is.EqualTo(expected));
    }
}
