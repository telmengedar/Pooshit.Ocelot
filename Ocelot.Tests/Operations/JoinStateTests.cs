using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Moq;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class JoinStateTests {

    static IEnumerable<IDBInfo> Dialects() => [new SQLiteInfo(), new PostgreInfo(), new MySQLInfo(), new MsSqlInfo()];

    static IEntityManager CreateRenderer(IDBInfo info) {
        Mock<IDBClient> client = new();
        client.SetupGet(c => c.DBInfo).Returns(info);
        return new EntityManager(client.Object);
    }

    static int CountUnions(string statement) => Regex.Matches(statement, "UNION ALL").Count;

    static void AssertSameStatement(string before, string after) {
        Assert.That(after, Does.Contain("FROM (").And.Contain("UNION ALL"));
        Assert.That(before, Is.EqualTo(after));
    }

    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.TypedJoins)), Parallelizable]
    public void Join_FromAndUnionBeforeTypedJoin_RendersSameStatement(Func<IEntityManager, LoadOperation<UnionA>, LoadOperation<UnionA>> join, string[] rows) {
        foreach (IDBInfo info in Dialects()) {
            IEntityManager entitymanager = CreateRenderer(info);

            AssertSameStatement(JoinStateCases.SpecifiedBeforeJoin(entitymanager, join).Prepare(false).CommandText,
                                JoinStateCases.SpecifiedAfterJoin(entitymanager, join).Prepare(false).CommandText);
        }
    }

    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.TypedLateralJoins)), Parallelizable]
    public void LateralJoin_FromAndUnionBeforeTypedJoin_RendersSameStatement(Func<IEntityManager, LoadOperation<UnionA>, LoadOperation<UnionA>> join, string[] rows) {
        foreach (IDBInfo info in Dialects().Where(d => d.SupportsLateralJoin)) {
            IEntityManager entitymanager = CreateRenderer(info);

            AssertSameStatement(JoinStateCases.SpecifiedBeforeJoin(entitymanager, join).Prepare(false).CommandText,
                                JoinStateCases.SpecifiedAfterJoin(entitymanager, join).Prepare(false).CommandText);
        }
    }

    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.UntypedJoins)), Parallelizable]
    public void Join_FromAndUnionBeforeUntypedJoin_RendersSameStatement(Func<IEntityManager, LoadOperation, ILoadOperation> join, string[] rows) {
        foreach (IDBInfo info in Dialects()) {
            IEntityManager entitymanager = CreateRenderer(info);

            AssertSameStatement(JoinStateCases.SpecifiedBeforeJoin(entitymanager, join).Prepare().CommandText,
                                JoinStateCases.SpecifiedAfterJoin(entitymanager, join).Prepare().CommandText);
        }
    }

    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.UntypedLateralJoins)), Parallelizable]
    public void LateralJoin_FromAndUnionBeforeUntypedJoin_RendersSameStatement(Func<IEntityManager, LoadOperation, ILoadOperation> join, string[] rows) {
        foreach (IDBInfo info in Dialects().Where(d => d.SupportsLateralJoin)) {
            IEntityManager entitymanager = CreateRenderer(info);

            AssertSameStatement(JoinStateCases.SpecifiedBeforeJoin(entitymanager, join).Prepare().CommandText,
                                JoinStateCases.SpecifiedAfterJoin(entitymanager, join).Prepare().CommandText);
        }
    }

    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.TypedJoins))]
    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.TypedLateralJoins))]
    [Parallelizable]
    public void Join_DiscardedResultOfTypedJoin_AddsJoinToSpecifiedOperation(Func<IEntityManager, LoadOperation<UnionA>, LoadOperation<UnionA>> join, string[] rows) {
        IEntityManager entitymanager = CreateRenderer(new PostgreInfo());

        string statement = JoinStateCases.SpecifiedBeforeJoin(entitymanager, (e, o) => {
            join(e, o);
            return o;
        }).Prepare(false).CommandText;

        Assert.That(statement, Does.Contain("FROM (").And.Contain(" JOIN ").And.Contain("UNION ALL"));
    }

    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.UntypedJoins))]
    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.UntypedLateralJoins))]
    [Parallelizable]
    public void Join_DiscardedResultOfUntypedJoin_AddsJoinToSpecifiedOperation(Func<IEntityManager, LoadOperation, ILoadOperation> join, string[] rows) {
        IEntityManager entitymanager = CreateRenderer(new PostgreInfo());

        string statement = JoinStateCases.SpecifiedBeforeJoin(entitymanager, (e, o) => {
            join(e, o);
            return o;
        }).Prepare().CommandText;

        Assert.That(statement, Does.Contain("FROM (").And.Contain(" JOIN ").And.Contain("UNION ALL"));
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public void LeftJoin_AliasedFromOperation_KeepsSubqueryUnderAlias(bool discardResult) {
        IEntityManager entitymanager = CreateRenderer(new SQLiteInfo());
        LoadOperation<UnionA> operation = entitymanager.Load<UnionA>(a => a.Name)
                                                       .From(entitymanager.Load<UnionA>(a => a.Name))
                                                       .Alias("s");

        LoadOperation<UnionA> joined = operation.LeftJoin<UnionB>((a, b) => a.Name == b.Name, "u");

        Assert.That((discardResult ? operation : joined).Prepare(false).CommandText,
                    Does.Contain("FROM ( SELECT [name] FROM uniona ) AS s LEFT JOIN unionb AS u"));
    }

    [Test, Parallelizable]
    public void Union_SeveralBeforeTypedJoin_KeepsEveryUnion() {
        IEntityManager entitymanager = CreateRenderer(new SQLiteInfo());

        LoadOperation<UnionA> joined = entitymanager.Load<UnionA>(a => a.Name)
                                                    .Union(entitymanager.Load<UnionB>(b => b.Name))
                                                    .Union(entitymanager.Load<UnionB>(b => b.Name))
                                                    .Join<UnionB>((a, b) => a.Name == b.Name, "u");

        Assert.That(CountUnions(joined.Prepare(false).CommandText), Is.EqualTo(2));
    }

    [Test, Parallelizable]
    public void Union_SeveralBeforeUntypedJoin_KeepsEveryUnion() {
        IEntityManager entitymanager = CreateRenderer(new SQLiteInfo());

        ILoadOperation joined = entitymanager.Load(DB.Property<UnionA>(a => a.Name, "t"))
                                             .Union(entitymanager.Load<UnionB>(b => b.Name))
                                             .Union(entitymanager.Load<UnionB>(b => b.Name))
                                             .Join<UnionB>(b => DB.Property<UnionB>(x => x.Name, "u") == DB.Property<UnionA>(x => x.Name, "t"), "u");

        Assert.That(CountUnions(joined.Prepare().CommandText), Is.EqualTo(2));
    }

    [Test, Parallelizable]
    public void Union_OnResultOfTypedJoin_LeavesSpecifiedOperationUnions() {
        IEntityManager entitymanager = CreateRenderer(new SQLiteInfo());
        LoadOperation<UnionA> operation = entitymanager.Load<UnionA>(a => a.Name)
                                                       .Union(entitymanager.Load<UnionB>(b => b.Name));

        LoadOperation<UnionA> joined = operation.Join<UnionB>((a, b) => a.Name == b.Name, "u");
        joined.Union(entitymanager.Load<UnionB>(b => b.Name));

        Assert.That(CountUnions(joined.Prepare(false).CommandText), Is.EqualTo(2));
        Assert.That(CountUnions(operation.Prepare(false).CommandText), Is.EqualTo(1));
    }

    [Test, Parallelizable]
    public void Union_OnResultOfUntypedJoin_LeavesSpecifiedOperationUnions() {
        IEntityManager entitymanager = CreateRenderer(new SQLiteInfo());
        LoadOperation operation = entitymanager.Load(DB.Property<UnionA>(a => a.Name, "t"));
        operation.Union(entitymanager.Load<UnionB>(b => b.Name));

        ILoadOperation joined = operation.Join<UnionB>(b => DB.Property<UnionB>(x => x.Name, "u") == DB.Property<UnionA>(x => x.Name, "t"), "u");
        joined.Union(entitymanager.Load<UnionB>(b => b.Name));

        Assert.That(CountUnions(joined.Prepare().CommandText), Is.EqualTo(2));
        Assert.That(CountUnions(operation.Prepare().CommandText), Is.EqualTo(1));
    }

    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.TypedJoins)), Parallelizable]
    public void ExecuteSet_FromAndUnionAroundTypedJoin_ReturnsSameRows(Func<IEntityManager, LoadOperation<UnionA>, LoadOperation<UnionA>> join, string[] rows) {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        JoinStateCases.Store(entitymanager);

        Assert.That(JoinStateCases.SpecifiedBeforeJoin(entitymanager, join).ExecuteSet<string>(), Is.EquivalentTo(rows));
        Assert.That(JoinStateCases.SpecifiedAfterJoin(entitymanager, join).ExecuteSet<string>(), Is.EquivalentTo(rows));
    }

    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.UntypedJoins)), Parallelizable]
    public void ExecuteSet_FromAndUnionAroundUntypedJoin_ReturnsSameRows(Func<IEntityManager, LoadOperation, ILoadOperation> join, string[] rows) {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        JoinStateCases.Store(entitymanager);

        Assert.That(JoinStateCases.SpecifiedBeforeJoin(entitymanager, join).ExecuteSet<string>(), Is.EquivalentTo(rows));
        Assert.That(JoinStateCases.SpecifiedAfterJoin(entitymanager, join).ExecuteSet<string>(), Is.EquivalentTo(rows));
    }
}
