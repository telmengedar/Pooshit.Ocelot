using System;
using System.Linq;
using System.Text.RegularExpressions;
using Moq;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class JoinParameterTests {

    static void Run(string engine, Action<IEntityManager> test) {
        using PostgresTestDatabase database = engine == "postgres" ? new() : null;
        IEntityManager entitymanager = database == null ? TestData.CreateEntityManager() : new EntityManager(database.CreateClient());
        entitymanager.UpdateSchema<Operands>();
        entitymanager.UpdateSchema<OperandLabel>();
        for(int i = 1; i <= 6; ++i) {
            entitymanager.Insert<Operands>().Columns(o => o.A, o => o.B, o => o.C, o => o.Flag, o => o.Other, o => o.Name)
                         .Values(i, i % 2, i % 3, false, false, $"n{i}")
                         .Execute();
            entitymanager.Insert<OperandLabel>().Columns(l => l.Number, l => l.Label)
                         .Values(i, $"l{i}")
                         .Execute();
        }
        test(entitymanager);
    }

    static int[] Values(LoadOperation<Operands> load) {
        return load.ExecuteEntities<Operands>().Select(o => o.A).OrderBy(a => a).ToArray();
    }

    static LoadOperation<Operands, Operands> JoinSame(IEntityManager entitymanager) {
        return entitymanager.Load<Operands>(o => o.A)
                            .Join<Operands>((l, r) => l.A == r.A, "same");
    }

    [TestCase("sqlite"), TestCase("postgres"), Parallelizable]
    public void Where_CallOnSecondJoin_FiltersSecondJoin(string engine) {
        Run(engine, entitymanager => {
            LoadOperation<Operands> load = JoinSame(entitymanager)
                                           .Join<Operands>((l, r) => r.A == l.A + 1, "next")
                                           .Where((l, q) => q.A == 3);

            Assert.That(Values(load), Is.EqualTo(new[] { 2 }));
        });
    }

    [TestCase("sqlite"), TestCase("postgres"), Parallelizable]
    public void Where_CallOnFirstJoinAfterFurtherJoin_FiltersFirstJoin(string engine) {
        Run(engine, entitymanager => {
            LoadOperation<Operands, Operands> first = JoinSame(entitymanager);
            first.Join<Operands>((l, r) => r.A == l.A + 1, "next");

            first.Where((l, q) => q.A == 3);

            Assert.That(first.Prepare().CommandText, Does.Contain("next"));
            Assert.That(Values(first), Is.EqualTo(new[] { 3 }));
        });
    }

    [TestCase("sqlite"), TestCase("postgres"), Parallelizable]
    public void Where_CallsThroughDifferentJoins_KeepsEachBinding(string engine) {
        Run(engine, entitymanager => {
            LoadOperation<Operands> load = JoinSame(entitymanager)
                                           .Where((l, q) => q.A > 2)
                                           .Join<Operands>((l, r) => r.A == l.A + 1, "next")
                                           .Where((l, q) => q.A < 6);

            Assert.That(Values(load), Is.EqualTo(new[] { 3, 4 }));
        });
    }

    [TestCase("sqlite"), TestCase("postgres"), Parallelizable]
    public void Where_JoinsOfDifferentTypes_FiltersColumnOfProducingJoin(string engine) {
        Run(engine, entitymanager => {
            LoadOperation<Operands> load = JoinSame(entitymanager)
                                           .Join<OperandLabel>((l, r) => l.A + 1 == r.Number, "label")
                                           .Where((l, q) => q.Label == "l3");

            Assert.That(Values(load), Is.EqualTo(new[] { 2 }));
        });
    }

    [TestCase("sqlite"), TestCase("postgres"), Parallelizable]
    public void Where_CallOnUnaliasedJoinBeforeAliasedJoin_DoesNotUseLaterAlias(string engine) {
        Run(engine, entitymanager => {
            LoadOperation<Operands, OperandLabel> first = entitymanager.Load<Operands>(o => o.A)
                                                                       .Join<OperandLabel>((l, r) => l.A == r.Number);
            first.Join<Operands>((l, r) => r.A == l.A + 1, "next");

            first.Where((l, q) => q.Label == "l3");

            Assert.That(Values(first), Is.EqualTo(new[] { 3 }));
        });
    }

    [TestCase("sqlite"), TestCase("postgres"), Parallelizable]
    public void Having_CallOnSecondJoin_FiltersSecondJoin(string engine) {
        Run(engine, entitymanager => {
            LoadOperation<Operands> load = JoinSame(entitymanager)
                                           .Join<Operands>((l, r) => r.A == l.A + 1, "next")
                                           .Having((l, q) => q.A == 3)
                                           .GroupBy(DB.Property<Operands>(o => o.A, "t"), DB.Property<Operands>(o => o.A, "next"));

            Assert.That(Values(load), Is.EqualTo(new[] { 2 }));
        });
    }

    [TestCase("sqlite"), TestCase("postgres"), Parallelizable]
    public void Where_FirstParameterWithCustomAlias_FiltersLoadedEntity(string engine) {
        Run(engine, entitymanager => {
            LoadOperation<Operands> load = entitymanager.Load<Operands>(o => o.A)
                                                        .Alias("source")
                                                        .Join<Operands>((l, r) => r.A == l.A + 1, "next")
                                                        .Where((l, q) => l.A == 2);

            Assert.That(Values(load), Is.EqualTo(new[] { 2 }));
        });
    }

    [TestCase("sqlite"), TestCase("postgres"), Parallelizable]
    public void Having_FirstParameterWithCustomAlias_FiltersLoadedEntity(string engine) {
        Run(engine, entitymanager => {
            LoadOperation<Operands> load = entitymanager.Load<Operands>(o => o.A)
                                                        .Alias("source")
                                                        .Join<Operands>((l, r) => r.A == l.A + 1, "next")
                                                        .Having((l, q) => l.A == 2)
                                                        .GroupBy(DB.Property<Operands>(o => o.A, "source"), DB.Property<Operands>(o => o.A, "next"));

            Assert.That(Values(load), Is.EqualTo(new[] { 2 }));
        });
    }

    [TestCase("sqlite"), TestCase("postgres"), Parallelizable]
    public void Having_CallOnFirstJoinAfterFurtherJoin_FiltersFirstJoin(string engine) {
        Run(engine, entitymanager => {
            LoadOperation<Operands, Operands> first = JoinSame(entitymanager);
            first.Join<Operands>((l, r) => r.A == l.A + 1, "next");

            first.Having((l, q) => q.A == 3)
                 .GroupBy(DB.Property<Operands>(o => o.A, "t"), DB.Property<Operands>(o => o.A, "same"), DB.Property<Operands>(o => o.A, "next"));

            Assert.That(first.Prepare().CommandText, Does.Contain("next"));
            Assert.That(Values(first), Is.EqualTo(new[] { 3 }));
        });
    }

    [TestCase("sqlite"), TestCase("postgres"), TestCase("mysql"), TestCase("mssql"), Parallelizable]
    public void Where_CallsOnBothJoins_RendersEachJoinAlias(string dialect) {
        IDBInfo info = dialect switch { "sqlite" => new SQLiteInfo(), "postgres" => new PostgreInfo(), "mysql" => new MySQLInfo(), _ => new MsSqlInfo() };
        Mock<IDBClient> client = new();
        client.SetupGet(c => c.DBInfo).Returns(info);
        EntityDescriptorCache cache = new();
        string column = Regex.Escape(info.MaskColumn("a"));

        string command = new LoadOperation<Operands>(client.Object, cache.Get, DB.Property<Operands>(o => o.A, "t"))
                         .Join<Operands>((l, r) => l.A == r.A, "same")
                         .Where((l, q) => q.A > 2)
                         .Join<Operands>((l, r) => r.A == l.A + 1, "next")
                         .Where((l, q) => q.A < 6)
                         .Prepare().CommandText;

        Assert.That(command, Does.Match($@"WHERE \( same\.{column} > \S+ \) AND \( next\.{column} < "));
    }

    [Test, Parallelizable]
    public void Where_CallOnTypedLateralJoin_RendersLateralAlias() {
        Mock<IDBClient> client = new();
        client.SetupGet(c => c.DBInfo).Returns(new PostgreInfo());
        EntityDescriptorCache cache = new();
        LoadOperation<Operands> inner = new(client.Object, cache.Get, DB.Property<Operands>(o => o.A));

        string command = new LoadOperation<Operands>(client.Object, cache.Get, DB.Property<Operands>(o => o.A, "t"))
                         .Join<Operands>((l, r) => l.A == r.A, "same")
                         .LateralJoin<Operands>(inner, joinAlias: "side")
                         .Where((l, q) => q.A == 3)
                         .Prepare().CommandText;

        Assert.That(command, Does.Contain("WHERE side.\"a\" ="));
    }
}
