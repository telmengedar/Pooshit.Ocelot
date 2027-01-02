using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Npgsql;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Extensions;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Models;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresLazyResultTests {
    const int PoolSize = 2;

    static EntityManager CreateEntityManager(PostgresTestDatabase database) {
        string connectionString = new NpgsqlConnectionStringBuilder(database.ConnectionString) {
            MaxPoolSize = PoolSize,
            Timeout = 3
        }.ConnectionString;
        return new EntityManager(ClientFactory.Create(() => new NpgsqlConnection(connectionString), new PostgreInfo(), true));
    }

    static void CreateTable(EntityManager entitymanager) {
        entitymanager.DBClient.NonQuery("CREATE TABLE valuemodel (\"integer\" integer)");
        entitymanager.DBClient.NonQuery("INSERT INTO valuemodel VALUES (1), (2)");
    }

    static (string Name, Func<EntityManager, Transaction, IEnumerable> Load)[] LazyLoads() => [
        ("ExecuteEntities_TypedResult", (e, t) => e.Load<ValueModel>(v => v.Integer).ExecuteEntities(t)),
        ("ExecuteEntities_GenericResult", (e, t) => e.Load<ValueModel>(v => v.Integer).ExecuteEntities<ValueModel>(t)),
        ("ExecuteEntities_ArrayParameterResult", (e, t) => e.Load<ValueModel>(v => v.Integer)
                                                           .Where(v => v.Integer.In(DBParameter<int[]>.Value))
                                                           .Prepare()
                                                           .ExecuteEntities(t, new[] { 1, 2 })),
        ("ExecuteTypes_Result", (e, t) => e.Load<ValueModel>(v => v.Integer).ExecuteTypes(r => r.GetValue<int>(0), t))
    ];

    static IEnumerable<TestCaseData> NeverEnumeratedCases() {
        return LazyLoads().Select(l => new TestCaseData(l.Load).SetName($"{l.Name}NeverEnumerated_KeepsNoConnection"));
    }

    static IEnumerable<TestCaseData> NeverEnumeratedInTransactionCases() {
        return LazyLoads().Select(l => new TestCaseData(l.Load).SetName($"{l.Name}NeverEnumeratedInTransaction_TransactionCommits"));
    }

    static IEnumerable<TestCaseData> EnumeratedInTransactionCases() {
        return LazyLoads().Select(l => new TestCaseData(l.Load).SetName($"{l.Name}EnumeratedInTransaction_ReadsItsUncommittedRows"));
    }

    static IEnumerable<TestCaseData> PartiallyEnumeratedCases() {
        return LazyLoads().Select(l => new TestCaseData(l.Load).SetName($"{l.Name}PartiallyEnumerated_KeepsNoConnection"));
    }

    static IEnumerable<TestCaseData> EmptyWindowCases() {
        yield return new TestCaseData((Func<LoadOperation<ValueModel>, Task<WindowResult<ValueModel, long>>>)(o => o.ExecutePagedAsync(2, 0)))
            .SetName("ExecutePagedAsync_NoRows_KeepsNoConnection");
        yield return new TestCaseData((Func<LoadOperation<ValueModel>, Task<WindowResult<ValueModel, long>>>)(o => o.ExecuteWindowedAsync<long>(DB.CountOver())))
            .SetName("ExecuteWindowedAsync_NoRows_KeepsNoConnection");
    }

    [TestCaseSource(nameof(EmptyWindowCases)), Parallelizable]
    public async Task EmptyWindow(Func<LoadOperation<ValueModel>, Task<WindowResult<ValueModel, long>>> load) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = CreateEntityManager(database);
        CreateTable(entitymanager);

        List<WindowResult<ValueModel, long>> results = [];
        for (int attempt = 0; attempt <= PoolSize; ++attempt)
            results.Add(await load(entitymanager.Load<ValueModel>(v => v.Integer).Where(v => v.Integer > 100)));

        Assert.That(entitymanager.DBClient.Scalar("SELECT 1"), Is.EqualTo(1));
        Assert.That(await results[PoolSize].WindowValue, Is.EqualTo(0));
        Assert.That(await results[PoolSize].Items.ToArray(), Is.Empty);
    }

    [TestCaseSource(nameof(NeverEnumeratedCases)), Parallelizable]
    public void NeverEnumerated(Func<EntityManager, Transaction, IEnumerable> load) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = CreateEntityManager(database);
        CreateTable(entitymanager);

        List<IEnumerable> results = [];
        for (int attempt = 0; attempt <= PoolSize; ++attempt)
            results.Add(load(entitymanager, null));

        Assert.That(entitymanager.DBClient.Scalar("SELECT 1"), Is.EqualTo(1));
        Assert.That(results[PoolSize].Cast<object>().Count(), Is.EqualTo(2));
    }

    [TestCaseSource(nameof(NeverEnumeratedInTransactionCases)), Parallelizable]
    public void NeverEnumeratedInTransaction(Func<EntityManager, Transaction, IEnumerable> load) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = CreateEntityManager(database);
        CreateTable(entitymanager);
        using Transaction transaction = entitymanager.Transaction();

        IEnumerable result = load(entitymanager, transaction);

        Assert.That(result, Is.Not.Null);
        Assert.That(entitymanager.DBClient.Scalar(transaction, "SELECT 1"), Is.EqualTo(1));
        Assert.DoesNotThrow(transaction.Commit);
    }

    [TestCaseSource(nameof(EnumeratedInTransactionCases)), Parallelizable]
    public void EnumeratedInTransaction(Func<EntityManager, Transaction, IEnumerable> load) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = CreateEntityManager(database);
        CreateTable(entitymanager);
        using Transaction transaction = entitymanager.Transaction();
        entitymanager.DBClient.NonQuery(transaction, "INSERT INTO valuemodel VALUES (2)");

        IEnumerable result = load(entitymanager, transaction);

        Assert.That(result.Cast<object>().Count(), Is.EqualTo(3));
    }

    [TestCaseSource(nameof(PartiallyEnumeratedCases)), Parallelizable]
    public void PartiallyEnumerated(Func<EntityManager, Transaction, IEnumerable> load) {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = CreateEntityManager(database);
        CreateTable(entitymanager);

        int read = 0;
        for (int attempt = 0; attempt <= PoolSize; ++attempt) {
            foreach (object _ in load(entitymanager, null)) {
                ++read;
                break;
            }
        }

        Assert.That(read, Is.EqualTo(PoolSize + 1));
        Assert.That(entitymanager.DBClient.Scalar("SELECT 1"), Is.EqualTo(1));
    }

    [Test, Parallelizable]
    public void ExecuteTypes_ArrayParameter_ReadsMatchingRows() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = CreateEntityManager(database);
        CreateTable(entitymanager);

        IEnumerable<int> result = entitymanager.Load<ValueModel>(v => v.Integer)
                                               .Where(v => v.Integer.In(DBParameter<int[]>.Value))
                                               .Prepare()
                                               .ExecuteTypes((Transaction)null, r => r.GetValue<int>(0), new[] { 2 });

        Assert.That(result, Is.EqualTo(new[] { 2 }));
    }

    [Test, Parallelizable]
    public void ExecuteEntities_ResultEnumeratedAgain_ReadsCurrentRows() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = CreateEntityManager(database);
        CreateTable(entitymanager);
        IEnumerable<ValueModel> result = entitymanager.Load<ValueModel>(v => v.Integer).ExecuteEntities();
        int[] first = result.Select(v => v.Integer).ToArray();

        entitymanager.DBClient.NonQuery("INSERT INTO valuemodel VALUES (3)");

        Assert.That(first, Is.EquivalentTo(new[] { 1, 2 }));
        Assert.That(result.Select(v => v.Integer), Is.EquivalentTo(new[] { 1, 2, 3 }));
    }

    [Test, Parallelizable]
    public void ExecuteEntities_StatementFails_ThrowsOnEnumeration() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = CreateEntityManager(database);
        IEnumerable<ValueModel> result = null;

        Assert.DoesNotThrow(() => result = entitymanager.Load<ValueModel>(v => v.Integer).ExecuteEntities());

        PostgresException error = Assert.Throws<PostgresException>(() => result.ToArray());
        Assert.That(error.SqlState, Is.EqualTo("42P01"));
    }
}
