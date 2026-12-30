using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Operations;
using Pooshit.Ocelot.Tokens.Values;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class OperandGroupingTests {

    [TestCaseSource(typeof(OperandGroupingCases), nameof(OperandGroupingCases.Shared))]
    [TestCaseSource(typeof(OperandGroupingCases), nameof(OperandGroupingCases.BitwiseConditions))]
    [TestCaseSource(typeof(OperandGroupingCases), nameof(OperandGroupingCases.Translated))]
    [Parallelizable]
    public void ExecuteEntities_GroupedOperandsOnSqlite_ReturnsCSharpRows(Expression<Func<Operands, bool>> predicate, Func<Operands, bool> evaluation) {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        Operands[] stored = OperandGroupingCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Operands>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    static IEnumerable<TestCaseData> SqliteCasts {
        get {
            IDBField dayOfProperty = DB.Cast(DB.Property<Operands>(x => x.A * 864000000000L + 630822816000000000L), CastType.DayOfMonth);
            IDBField dayOfOperation = DB.Cast(new OperationToken(new OperationToken(DB.Column("a"), Operand.Multiply, DB.Constant(864000000000L)),
                                                                 Operand.Add,
                                                                 DB.Constant(630822816000000000L)), CastType.DayOfMonth);
            IDBField dayOfConstant = DB.Cast(DB.Constant((Expression<Func<Operands, long>>)(x => x.A * 864000000000L + 630822816000000000L)), CastType.DayOfMonth);
            IDBField dayOfEntityField = new CastToken(EntityField.Create<Operands>(x => x.A * 864000000000L + 630822816000000000L), CastType.DayOfMonth);

            yield return Case("DayOfMonthOfConstantExpression", r => dayOfConstant.String == "03",
                r => new DateTime(r.A * 864000000000L + 630822816000000000L).ToString("dd") == "03");
            yield return Case("DayOfMonthOfEntityField", r => dayOfEntityField.String == "03",
                r => new DateTime(r.A * 864000000000L + 630822816000000000L).ToString("dd") == "03");
            yield return Case("DayOfMonthOfPropertyToken", r => dayOfProperty.String == "03",
                r => new DateTime(r.A * 864000000000L + 630822816000000000L).ToString("dd") == "03");
            yield return Case("DayOfMonthOfOperationToken", r => dayOfOperation.String == "03",
                r => new DateTime(r.A * 864000000000L + 630822816000000000L).ToString("dd") == "03");
            yield return Case("TicksRightDifference", r => r.A - DB.Cast(r.B - 1, CastType.Ticks).Int64 == -3, r => r.A - (r.B - 1) == -3);
            yield return Case("DayOfMonthOfSum", r => DB.Cast(r.A * 864000000000L + 630822816000000000L, CastType.DayOfMonth).String == "03",
                r => new DateTime(r.A * 864000000000L + 630822816000000000L).ToString("dd") == "03");
        }
    }

    static TestCaseData Case(string name, Expression<Func<Operands, bool>> predicate, Func<Operands, bool> evaluation) {
        return new TestCaseData(predicate, evaluation).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(SqliteCasts))]
    [Parallelizable]
    public void ExecuteEntities_CompoundCastArgumentOnSqlite_ReturnsCSharpRows(Expression<Func<Operands, bool>> predicate, Func<Operands, bool> evaluation) {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        Operands[] stored = OperandGroupingCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Operands>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    [TestCaseSource(typeof(SetterGroupingCases), nameof(SetterGroupingCases.Shared))]
    [TestCaseSource(typeof(SetterGroupingCases), nameof(SetterGroupingCases.Chained))]
    [Parallelizable]
    public void Set_AssignmentOnSqlite_AssignsCSharpValue(Expression<Func<Operands, bool>> setter, Func<Operands, object> column, Func<Operands, object> value) {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        object[] expected = OperandGroupingCases.Store(entitymanager).OrderBy(r => r.Id).Select(value).ToArray();

        entitymanager.Update<Operands>().Set(setter).Execute();
        object[] result = entitymanager.Load<Operands>().ExecuteEntities().OrderBy(r => r.Id).Select(column).ToArray();

        Assert.That(result, Is.EqualTo(expected));
    }
}
