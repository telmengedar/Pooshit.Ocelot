using System;
using System.Linq;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class CapturedValueTests {

    [TestCaseSource(typeof(CapturedValueCases), nameof(CapturedValueCases.Shared))]
    [Parallelizable]
    public void ExecuteEntities_CallsAndConversionsOnSqlite_ReturnsCSharpRows(Expression<Func<Sample, bool>> predicate, Func<Sample, bool> evaluation) {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        Sample[] stored = CapturedValueCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Sample>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    [Test, Parallelizable]
    public void Execute_SetterWithByteEnumBitsOnSqlite_WritesCSharpValue() {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        SampleKind[] expected = CapturedValueCases.Store(entitymanager).OrderBy(r => r.Id).Select(r => r.Kind | SampleKind.First).ToArray();

        entitymanager.Update<Sample>().Set(r => r.Kind == (r.Kind | SampleKind.First)).Execute();

        SampleKind[] result = entitymanager.Load<Sample>().ExecuteEntities().OrderBy(r => r.Id).Select(r => r.Kind).ToArray();
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test, Parallelizable]
    public void Execute_SetterWithNarrowedCapturedValueOnSqlite_WritesConvertedValue() {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        CapturedValueCases.Store(entitymanager);
        double fraction = 7.5;

        entitymanager.Update<Sample>().Set(r => r.Dbl == (int)fraction).Execute();

        double[] result = entitymanager.Load<Sample>().ExecuteEntities().Select(r => r.Dbl).ToArray();
        Assert.That(result, Has.Length.EqualTo(4).And.All.EqualTo(7.0));
    }

    [Test, Parallelizable]
    public void Execute_CapturedCharAsNumber_ReturnsCSharpRows() {
        IEntityManager entitymanager = TestData.CreateEntityManager();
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
        IEntityManager entitymanager = TestData.CreateEntityManager();
        SampleKind[] expected = CapturedValueCases.Store(entitymanager).OrderBy(r => r.Id).Select(r => r.Kind & ~r.Mask).ToArray();

        entitymanager.Update<Sample>().Set(r => r.Kind == (r.Kind & ~r.Mask)).Execute();

        SampleKind[] result = entitymanager.Load<Sample>().ExecuteEntities().OrderBy(r => r.Id).Select(r => r.Kind).ToArray();
        Assert.That(result, Is.EqualTo(expected));
    }
}
