using System;
using System.Linq;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Fields;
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

    [TestCaseSource(typeof(ClientCallCases), nameof(ClientCallCases.Shared))]
    [Parallelizable]
    public void ExecuteEntities_CapturedValuesIntoClientCallsOnSqlite_ReturnsCSharpRows(Expression<Func<Sample, bool>> predicate, Func<Sample, bool> evaluation) {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        Sample[] stored = ClientCallCases.Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Sample>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    [Test, Parallelizable]
    public void Execute_SetterWithCapturedValueIntoClientCallOnSqlite_WritesCSharpValue() {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        ClientCallCases.Store(entitymanager);
        int number = 7;

        entitymanager.Update<Sample>().Set(r => r.Text == ClientCalls.Format(number)).Execute();

        string[] result = entitymanager.Load<Sample>().ExecuteEntities().Select(r => r.Text).ToArray();
        Assert.That(result, Has.Length.EqualTo(6).And.All.EqualTo("7"));
    }

    [Test, Parallelizable]
    public void ExecuteEntities_WidenedCapturedValueIntoSubqueryLimit_ReturnsCSharpRows() {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        Sample[] stored = ClientCallCases.Store(entitymanager);
        int two = 2;
        long[] expected = stored.Where(r => r.A == 7).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Sample>()
                                     .Where(r => r.A.In(entitymanager.Load<Sample>(s => s.A).Where(s => s.A == 7).Limit((long)two)))
                                     .ExecuteEntities()
                                     .Select(r => r.Id)
                                     .ToArray();

        Assert.That(expected, Is.Not.Empty);
        Assert.That(result, Is.EquivalentTo(expected));
    }

    [Test, Parallelizable]
    public void Prepare_ConstructorWithBoxedArgument_BindsConstructedValue() {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        int number = 7;

        PreparedLoadOperation<Sample> operation = entitymanager.Load<Sample>().Where(r => (object)r.Text == new ClientLabel(number)).Prepare();

        Assert.That(operation.ConstantParameters.Cast<ClientLabel>().Select(l => l.Text), Is.EqualTo(new[] { "7" }));
    }

    [Test, Parallelizable]
    public void ExecuteEntities_ConstantTokenFromClientHelper_ComparesStoredRepresentation() {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        entitymanager.Create<TokenRow>();
        SampleKind kind = SampleKind.Second;
        DateTime time = new(2020, 1, 1);
        Guid key = Guid.NewGuid();
        entitymanager.Insert<TokenRow>().Columns(r => r.Kind, r => r.Time, r => r.Key).Prepare().Execute(kind, time, key);
        entitymanager.Insert<TokenRow>().Columns(r => r.Kind, r => r.Time, r => r.Key).Prepare().Execute(SampleKind.First, time.AddDays(1), Guid.NewGuid());

        long[] byKind = entitymanager.Load<TokenRow>().Where(r => r.Kind == ClientCalls.Token(kind).Type<SampleKind>()).ExecuteEntities().Select(r => r.Id).ToArray();
        long[] byTime = entitymanager.Load<TokenRow>().Where(r => r.Time == ClientCalls.Token(time).DateTime).ExecuteEntities().Select(r => r.Id).ToArray();
        long[] byKey = entitymanager.Load<TokenRow>().Where(r => r.Key == ClientCalls.Token(key).Guid).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(byKind, Is.EqualTo(new[] { 1L }));
        Assert.That(byTime, Is.EqualTo(new[] { 1L }));
        Assert.That(byKey, Is.EqualTo(new[] { 1L }));
    }
}
