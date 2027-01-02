using System;
using System.Linq;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Operations;
using Pooshit.Ocelot.Tokens.Values;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresOperandGroupingTests {

    [TestCaseSource(typeof(OperandGroupingCases), nameof(OperandGroupingCases.Shared))]
    [TestCaseSource(typeof(OperandGroupingCases), nameof(OperandGroupingCases.Translated))]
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

    [Test, Parallelizable]
    public void ExecuteEntities_TicksUnderQuotientOnPostgres_DividesByAllTicks() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        entitymanager.Create<Stamped>();
        foreach (int seconds in new[] { 10, 20 })
            entitymanager.Insert<Stamped>()
                         .Columns(s => s.Time)
                         .Execute(new DateTime(1970, 1, 1).AddSeconds(seconds));

        int[] result = entitymanager.Load<Stamped>()
                                    .Where(s => 1000000000L / DB.Cast(s.Time, CastType.Ticks).Int64 == 10)
                                    .ExecuteEntities()
                                    .Select(s => s.Time.Second)
                                    .ToArray();

        Assert.That(result, Is.EqualTo(new[] { 10 }));
    }

    [Test, Parallelizable]
    public void ExecuteScalar_DateCastOfIntervalPlusTimestampOnPostgres_ReturnsDateOfTheSum() {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        client.NonQuery("CREATE TABLE stamped (gap interval, time timestamp)");
        client.NonQuery("INSERT INTO stamped VALUES (interval '1 day 14 hours', timestamp '2020-03-15 10:20:30')");
        EntityManager entitymanager = new(client);

        object result = entitymanager.Load<Stamped>(DB.Cast(new OperationToken(DB.Column("gap"), Operand.Add, DB.Column("time")), CastType.Date))
                                     .ExecuteScalar<object>();

        Assert.That(result, Is.EqualTo(new DateOnly(2020, 3, 17)));
    }

    [TestCaseSource(typeof(SetterGroupingCases), nameof(SetterGroupingCases.Shared))]
    [TestCaseSource(typeof(SetterGroupingCases), nameof(SetterGroupingCases.Chained))]
    [Parallelizable]
    public void Set_AssignmentOnPostgres_AssignsCSharpValue(Expression<Func<Operands, bool>> setter, Func<Operands, object> column, Func<Operands, object> value) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        object[] expected = OperandGroupingCases.Store(entitymanager).OrderBy(r => r.Id).Select(value).ToArray();

        entitymanager.Update<Operands>().Set(setter).Execute();
        object[] result = entitymanager.Load<Operands>().ExecuteEntities().OrderBy(r => r.Id).Select(column).ToArray();

        Assert.That(result, Is.EqualTo(expected));
    }
}
