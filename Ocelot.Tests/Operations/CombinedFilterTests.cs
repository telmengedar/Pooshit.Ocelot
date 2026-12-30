using System;
using System.Linq;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class CombinedFilterTests {

    static IEntityManager CreateData() {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        entitymanager.Create<Operands>();
        for(int i = 1; i <= 6; ++i)
            entitymanager.Insert<Operands>().Columns(o => o.A, o => o.B, o => o.C, o => o.Flag, o => o.Other, o => o.Name)
                         .Values(i, i % 2, i % 3, false, false, $"n{i}")
                         .Execute();
        return entitymanager;
    }

    static int[] Values(LoadOperation<Operands> load) {
        return load.ExecuteEntities<Operands>().Select(o => o.A).OrderBy(a => a).ToArray();
    }

    static int[] Remaining(IEntityManager entitymanager) {
        return Values(entitymanager.Load<Operands>());
    }

    [Test, Parallelizable]
    public void Where_SecondCallOnLoad_KeepsBothPredicatesWithTheirOrs() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>()
                                                    .Where(x => x.A == 1 || x.A == 2 || x.A == 3)
                                                    .Where(y => y.A == 2 || y.A == 3 || y.A == 4);

        Assert.That(Values(load), Is.EqualTo(new[] { 2, 3 }));
    }

    [Test, Parallelizable]
    public void Where_PositionalParametersInSeveralCalls_BindsValuesInCallOrder() {
        IEntityManager entitymanager = CreateData();

        int[] result = entitymanager.Load<Operands>()
                                    .Where(x => x.A > DBParameter.Int32)
                                    .Where(y => y.A < DBParameter.Int32)
                                    .Where(z => z.B == DBParameter.Int32)
                                    .Prepare()
                                    .ExecuteEntities<Operands>(1, 5, 0)
                                    .Select(o => o.A)
                                    .OrderBy(a => a)
                                    .ToArray();

        Assert.That(result, Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Where_ThirdCallOnLoad_KeepsAllPredicates() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>()
                                                    .Where(x => x.A > 1)
                                                    .Where(y => y.A < 5)
                                                    .Where(z => z.B == 0);

        Assert.That(Values(load), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Where_SecondCallOnJoin_KeepsBothPredicates() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>()
                                                    .Where(o => o.A > 1)
                                                    .Join<Operands>((l, r) => l.A == r.A, "other")
                                                    .Where((left, right) => left.A == 1 || right.A < 5)
                                                    .Where((x, y) => y.B == 0 || x.A == 5)
                                                    .Where(single => single.A != 4);

        Assert.That(Values(load), Is.EqualTo(new[] { 2 }));
    }

    [Test, Parallelizable]
    public void Where_SecondCallOnInterfaceLoad_KeepsBothPredicates() {
        IEntityManager entitymanager = CreateData();

        ILoadOperation load = entitymanager.Load(DB.Property<Operands>(o => o.A))
                                           .From(entitymanager.Load<Operands>())
                                           .Where(() => DB.Property<Operands>(o => o.A).Int32 < 3 || DB.Property<Operands>(o => o.A).Int32 == 4)
                                           .Where(() => DB.Property<Operands>(o => o.A).Int32 > 1);

        Assert.That(load.ExecuteSet<int>().OrderBy(a => a), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Having_SecondCallOnLoad_KeepsBothPredicates() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>(o => o.A)
                                                    .GroupBy(o => o.A)
                                                    .Having(x => x.A < 3 || x.A == 4)
                                                    .Having(y => y.A > 1);

        Assert.That(Values(load), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Having_SecondCallOnJoin_KeepsBothPredicates() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>(o => o.A)
                                                    .Join<Operands>((l, r) => l.A == r.A, "other")
                                                    .Having((left, right) => left.A < 3 || right.A == 4)
                                                    .Having((x, y) => y.A > 1)
                                                    .GroupBy(o => o.A);

        Assert.That(Values(load), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Having_SecondCallOnInterfaceLoad_KeepsBothPredicates() {
        IEntityManager entitymanager = CreateData();

        ILoadOperation load = entitymanager.Load(DB.Property<Operands>(o => o.A))
                                           .From(entitymanager.Load<Operands>())
                                           .GroupBy(DB.Property<Operands>(o => o.A))
                                           .Having(() => DB.Property<Operands>(o => o.A).Int32 < 3 || DB.Property<Operands>(o => o.A).Int32 == 4)
                                           .Having(() => DB.Property<Operands>(o => o.A).Int32 > 1);

        Assert.That(load.ExecuteSet<int>().OrderBy(a => a), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Where_SecondCallOnUpdate_ChangesOnlyRowsMatchingBoth() {
        IEntityManager entitymanager = CreateData();

        long affected = entitymanager.Update<Operands>()
                                     .Set(o => o.Flag == true)
                                     .Where(x => x.A == 1 || x.A == 2)
                                     .Where(y => y.A == 2 || y.A == 3)
                                     .Execute();

        Assert.That(affected, Is.EqualTo(1));
        Assert.That(Values(entitymanager.Load<Operands>().Where(o => o.Flag)), Is.EqualTo(new[] { 2 }));
    }

    [Test, Parallelizable]
    public void Where_SecondCallOnDelete_RemovesOnlyRowsMatchingBoth() {
        IEntityManager entitymanager = CreateData();

        long affected = entitymanager.Delete<Operands>()
                                     .Where(x => x.A == 1 || x.A == 2)
                                     .Where(y => y.A == 2 || y.A == 3)
                                     .Execute();

        Assert.That(affected, Is.EqualTo(1));
        Assert.That(Remaining(entitymanager), Is.EqualTo(new[] { 1, 3, 4, 5, 6 }));
    }

    [Test, Parallelizable]
    public void Where_NullFirstCallOnLoad_AddsNoPredicate() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>()
                                                    .Where((Expression<Func<Operands, bool>>)null);

        Assert.That(load.Prepare().CommandText, Does.Not.Contain("WHERE"));
        Assert.That(Values(load), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
    }

    [Test, Parallelizable]
    public void Where_NullSecondCallOnLoad_KeepsEarlierPredicate() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>()
                                                    .Where(x => x.A == 2 || x.A == 4)
                                                    .Where((Expression<Func<Operands, bool>>)null);

        Assert.That(Values(load), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Where_NullFirstCallOnJoin_AddsNoPredicate() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>()
                                                    .Join<Operands>((l, r) => l.A == r.A, "other")
                                                    .Where((Expression<Func<Operands, Operands, bool>>)null);

        Assert.That(load.Prepare().CommandText, Does.Not.Contain("WHERE"));
        Assert.That(Values(load), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
    }

    [Test, Parallelizable]
    public void Where_NullSecondCallOnJoin_KeepsEarlierPredicate() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>()
                                                    .Join<Operands>((l, r) => l.A == r.A, "other")
                                                    .Where((x, y) => x.A == 2 || y.A == 4)
                                                    .Where((Expression<Func<Operands, Operands, bool>>)null);

        Assert.That(Values(load), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Where_NullFirstCallOnInterfaceLoad_AddsNoPredicate() {
        IEntityManager entitymanager = CreateData();

        ILoadOperation load = entitymanager.Load(DB.Property<Operands>(o => o.A))
                                           .From(entitymanager.Load<Operands>())
                                           .Where((Expression<Func<bool>>)null);

        Assert.That(load.Prepare().CommandText, Does.Not.Contain("WHERE"));
        Assert.That(load.ExecuteSet<int>().OrderBy(a => a), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
    }

    [Test, Parallelizable]
    public void Where_NullSecondCallOnInterfaceLoad_KeepsEarlierPredicate() {
        IEntityManager entitymanager = CreateData();

        ILoadOperation load = entitymanager.Load(DB.Property<Operands>(o => o.A))
                                           .From(entitymanager.Load<Operands>())
                                           .Where(() => DB.Property<Operands>(o => o.A).Int32 == 2 || DB.Property<Operands>(o => o.A).Int32 == 4)
                                           .Where((Expression<Func<bool>>)null);

        Assert.That(load.ExecuteSet<int>().OrderBy(a => a), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Having_NullFirstCallOnLoad_AddsNoPredicate() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>(o => o.A)
                                                    .Having((Expression<Func<Operands, bool>>)null)
                                                    .GroupBy(o => o.A);

        Assert.That(load.Prepare().CommandText, Does.Not.Contain("HAVING"));
        Assert.That(Values(load), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
    }

    [Test, Parallelizable]
    public void Having_NullSecondCallOnLoad_KeepsEarlierPredicate() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>(o => o.A)
                                                    .Having(x => x.A == 2 || x.A == 4)
                                                    .Having((Expression<Func<Operands, bool>>)null)
                                                    .GroupBy(o => o.A);

        Assert.That(Values(load), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Having_NullFirstCallOnJoin_AddsNoPredicate() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>(o => o.A)
                                                    .Join<Operands>((l, r) => l.A == r.A, "other")
                                                    .Having((Expression<Func<Operands, Operands, bool>>)null)
                                                    .GroupBy(o => o.A);

        Assert.That(load.Prepare().CommandText, Does.Not.Contain("HAVING"));
        Assert.That(Values(load), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
    }

    [Test, Parallelizable]
    public void Having_NullSecondCallOnJoin_KeepsEarlierPredicate() {
        IEntityManager entitymanager = CreateData();

        LoadOperation<Operands> load = entitymanager.Load<Operands>(o => o.A)
                                                    .Join<Operands>((l, r) => l.A == r.A, "other")
                                                    .Having((x, y) => x.A == 2 || y.A == 4)
                                                    .Having((Expression<Func<Operands, Operands, bool>>)null)
                                                    .GroupBy(o => o.A);

        Assert.That(Values(load), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Having_NullFirstCallOnInterfaceLoad_AddsNoPredicate() {
        IEntityManager entitymanager = CreateData();

        ILoadOperation load = entitymanager.Load(DB.Property<Operands>(o => o.A))
                                           .From(entitymanager.Load<Operands>())
                                           .GroupBy(DB.Property<Operands>(o => o.A))
                                           .Having((Expression<Func<bool>>)null);

        Assert.That(load.Prepare().CommandText, Does.Not.Contain("HAVING"));
        Assert.That(load.ExecuteSet<int>().OrderBy(a => a), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
    }

    [Test, Parallelizable]
    public void Having_NullSecondCallOnInterfaceLoad_KeepsEarlierPredicate() {
        IEntityManager entitymanager = CreateData();

        ILoadOperation load = entitymanager.Load(DB.Property<Operands>(o => o.A))
                                           .From(entitymanager.Load<Operands>())
                                           .GroupBy(DB.Property<Operands>(o => o.A))
                                           .Having(() => DB.Property<Operands>(o => o.A).Int32 == 2 || DB.Property<Operands>(o => o.A).Int32 == 4)
                                           .Having((Expression<Func<bool>>)null);

        Assert.That(load.ExecuteSet<int>().OrderBy(a => a), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Where_NullFirstCallOnUpdate_AddsNoPredicate() {
        IEntityManager entitymanager = CreateData();

        UpdateValuesOperation<Operands> operation = entitymanager.Update<Operands>()
                                                        .Set(o => o.Flag == true)
                                                        .Where((Expression<Func<Operands, bool>>)null);

        Assert.That(operation.Prepare().CommandText, Does.Not.Contain("WHERE"));
        Assert.That(operation.Execute(), Is.EqualTo(6));
        Assert.That(Values(entitymanager.Load<Operands>().Where(o => o.Flag)), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
    }

    [Test, Parallelizable]
    public void Where_NullSecondCallOnUpdate_KeepsEarlierPredicate() {
        IEntityManager entitymanager = CreateData();

        UpdateValuesOperation<Operands> operation = entitymanager.Update<Operands>()
                                                        .Set(o => o.Flag == true)
                                                        .Where(x => x.A == 2 || x.A == 4)
                                                        .Where((Expression<Func<Operands, bool>>)null);

        Assert.That(operation.Execute(), Is.EqualTo(2));
        Assert.That(Values(entitymanager.Load<Operands>().Where(o => o.Flag)), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test, Parallelizable]
    public void Where_NullFirstCallOnDelete_AddsNoPredicate() {
        IEntityManager entitymanager = CreateData();

        DeleteOperation<Operands> operation = entitymanager.Delete<Operands>()
                                                        .Where((Expression<Func<Operands, bool>>)null);

        Assert.That(operation.Prepare().CommandText, Does.Not.Contain("WHERE"));
        Assert.That(operation.Execute(), Is.EqualTo(6));
        Assert.That(Remaining(entitymanager), Is.EqualTo(Array.Empty<int>()));
    }

    [Test, Parallelizable]
    public void Where_NullSecondCallOnDelete_KeepsEarlierPredicate() {
        IEntityManager entitymanager = CreateData();

        DeleteOperation<Operands> operation = entitymanager.Delete<Operands>()
                                                        .Where(x => x.A == 2 || x.A == 4)
                                                        .Where((Expression<Func<Operands, bool>>)null);

        Assert.That(operation.Execute(), Is.EqualTo(2));
        Assert.That(Remaining(entitymanager), Is.EqualTo(new[] { 1, 3, 5, 6 }));
    }

    [Test, Parallelizable]
    public void Where_SingleCall_RendersPredicateWithoutGrouping() {
        IEntityManager entitymanager = CreateData();

        string command = entitymanager.Delete<Operands>()
                                      .Where(o => o.A == 1 || o.A == 2)
                                      .Prepare().CommandText;

        Assert.That(command, Does.Contain("WHERE"));
        Assert.That(command, Does.Not.Contain("("));
    }
}
