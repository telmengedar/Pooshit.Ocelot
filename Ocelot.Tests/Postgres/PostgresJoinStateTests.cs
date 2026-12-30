using System;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresJoinStateTests {

    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.TypedJoins))]
    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.TypedLateralJoins))]
    [Parallelizable]
    public void ExecuteSet_FromAndUnionAroundTypedJoinOnPostgres_ReturnsSameRows(Func<IEntityManager, LoadOperation<UnionA>, LoadOperation<UnionA>> join, string[] rows) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        JoinStateCases.Store(entitymanager);

        Assert.That(JoinStateCases.SpecifiedBeforeJoin(entitymanager, join).ExecuteSet<string>(), Is.EquivalentTo(rows));
        Assert.That(JoinStateCases.SpecifiedAfterJoin(entitymanager, join).ExecuteSet<string>(), Is.EquivalentTo(rows));
    }

    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.UntypedJoins))]
    [TestCaseSource(typeof(JoinStateCases), nameof(JoinStateCases.UntypedLateralJoins))]
    [Parallelizable]
    public void ExecuteSet_FromAndUnionAroundUntypedJoinOnPostgres_ReturnsSameRows(Func<IEntityManager, LoadOperation, ILoadOperation> join, string[] rows) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        JoinStateCases.Store(entitymanager);

        Assert.That(JoinStateCases.SpecifiedBeforeJoin(entitymanager, join).ExecuteSet<string>(), Is.EquivalentTo(rows));
        Assert.That(JoinStateCases.SpecifiedAfterJoin(entitymanager, join).ExecuteSet<string>(), Is.EquivalentTo(rows));
    }
}
