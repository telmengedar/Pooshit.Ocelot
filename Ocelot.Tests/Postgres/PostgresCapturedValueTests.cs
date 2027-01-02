using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresCapturedValueTests {

    [TestCaseSource(typeof(CapturedValueCases), nameof(CapturedValueCases.Shared))]
    [Parallelizable]
    public void ExecuteEntities_CallsAndConversionsOnPostgres_ReturnsCSharpRows(Expression<Func<Sample, bool>> predicate, Func<Sample, bool> evaluation) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        Sample[] stored = CapturedValueCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Sample>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    static TestCaseData BigIntegerDivision(string name, Expression<Func<Sample, bool>> predicate) {
        return new TestCaseData(predicate, predicate.Compile()).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> BigIntegerDivisions {
        get {
            BigInteger two = 2;

            yield return BigIntegerDivision("Column", r => (decimal)r.Huge / r.B == 3.5m);
            yield return BigIntegerDivision("CapturedValue", r => (decimal)r.A / (decimal)two == 3.5m);
        }
    }

    [TestCaseSource(nameof(BigIntegerDivisions))]
    [Parallelizable]
    public void ExecuteEntities_FractionalDivisionByBigIntegerOnPostgres_ReturnsCSharpRows(Expression<Func<Sample, bool>> predicate, Func<Sample, bool> evaluation) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        Sample[] stored = CapturedValueCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Sample>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    [Test, Parallelizable]
    public void Execute_SetterWithNarrowedCapturedValueOnPostgres_WritesConvertedValue() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        CapturedValueCases.Store(entitymanager);
        double fraction = 7.5;

        entitymanager.Update<Sample>().Set(r => r.Dbl == (int)fraction).Execute();

        double[] result = entitymanager.Load<Sample>().ExecuteEntities().Select(r => r.Dbl).ToArray();
        Assert.That(result, Has.Length.EqualTo(4).And.All.EqualTo(7.0));
    }

    [Test, Parallelizable]
    public void Execute_CapturedCharAsNumber_ReturnsCSharpRows() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        Sample[] stored = CapturedValueCases.Store(entitymanager);
        string text = "x\u0007";
        long[] expected = stored.Where(r => r.A == text[1]).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Sample>().Where(r => r.A == text[1]).ExecuteEntities().Select(r => r.Id).ToArray();
        entitymanager.Update<Sample>().Set(r => r.B == text[1]).Execute();
        int[] written = entitymanager.Load<Sample>().ExecuteEntities().Select(r => r.B).ToArray();

        Assert.That(expected, Is.Not.Empty);
        Assert.That(result, Is.EquivalentTo(expected));
        Assert.That(written, Has.Length.EqualTo(stored.Length).And.All.EqualTo(7));
    }

    [Test, Parallelizable]
    public void Execute_SetterRemovingByteEnumFlags_WritesCSharpValue() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        SampleKind[] expected = CapturedValueCases.Store(entitymanager).OrderBy(r => r.Id).Select(r => r.Kind & ~r.Mask).ToArray();

        entitymanager.Update<Sample>().Set(r => r.Kind == (r.Kind & ~r.Mask)).Execute();

        SampleKind[] result = entitymanager.Load<Sample>().ExecuteEntities().OrderBy(r => r.Id).Select(r => r.Kind).ToArray();
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCaseSource(typeof(ClientCallCases), nameof(ClientCallCases.Shared))]
    [Parallelizable]
    public void ExecuteEntities_CapturedValuesIntoClientCallsOnPostgres_ReturnsCSharpRows(Expression<Func<Sample, bool>> predicate, Func<Sample, bool> evaluation) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        Sample[] stored = ClientCallCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Sample>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    [Test, Parallelizable]
    public void Execute_SetterWithCapturedValueIntoClientCallOnPostgres_WritesCSharpValue() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        ClientCallCases.Store(entitymanager);
        int number = 7;

        entitymanager.Update<Sample>().Set(r => r.Text == ClientCalls.Format(number)).Execute();

        string[] result = entitymanager.Load<Sample>().ExecuteEntities().Select(r => r.Text).ToArray();
        Assert.That(result, Has.Length.EqualTo(6).And.All.EqualTo("7"));
    }
}
