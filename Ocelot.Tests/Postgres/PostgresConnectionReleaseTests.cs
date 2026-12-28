using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.CustomTypes;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Info.Postgre;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresConnectionReleaseTests {
    const int PoolSize = 2;
    const string MissingTableQuery = "SELECT * FROM rel_missing_table";

    static string CreateConnectionString() {
        string connectionString = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION");
        if (string.IsNullOrEmpty(connectionString))
            Assert.Inconclusive("POSTGRES_CONNECTION not set");

        return new NpgsqlConnectionStringBuilder(connectionString) {
            MaxPoolSize = PoolSize,
            Timeout = 3,
            ApplicationName = "rel_" + Guid.NewGuid().ToString("N")
        }.ConnectionString;
    }

    static IDBClient CreateClient(string connectionString) {
        return ClientFactory.Create(() => new NpgsqlConnection(connectionString), new PostgreInfo(), true);
    }

    static (string Name, Func<IDBClient, Transaction, string, object[], Task> Execute)[] UnpreparedEntryPoints() => [
        ("NonQuery", (c, t, q, p) => Task.FromResult(c.NonQuery(t, q, p))),
        ("Query", (c, t, q, p) => Task.FromResult(c.Query(t, q, p))),
        ("Scalar", (c, t, q, p) => Task.FromResult(c.Scalar(t, q, p))),
        ("Set", (c, t, q, p) => Task.FromResult(c.Set(t, q, p).ToArray())),
        ("Reader", (c, t, q, p) => {
            using Reader reader = c.Reader(t, q, p);
            return Task.CompletedTask;
        }),
        ("NonQueryAsync", (c, t, q, p) => c.NonQueryAsync(t, q, p)),
        ("QueryAsync", (c, t, q, p) => c.QueryAsync(t, q, p)),
        ("ScalarAsync", (c, t, q, p) => c.ScalarAsync(t, q, p)),
        ("SetAsync", async (c, t, q, p) => {
            await foreach (object _ in c.SetAsync(t, q, p)) { }
        }),
        ("ReaderAsync", async (c, t, q, p) => {
            using Reader reader = await c.ReaderAsync(t, q, p);
        })
    ];

    static (string Name, Func<IDBClient, Transaction, string, object[], Task> Execute)[] PreparedEntryPoints() => [
        ("NonQueryPrepared", (c, t, q, p) => Task.FromResult(c.NonQueryPrepared(t, q, p))),
        ("QueryPrepared", (c, t, q, p) => Task.FromResult(c.QueryPrepared(t, q, p))),
        ("ScalarPrepared", (c, t, q, p) => Task.FromResult(c.ScalarPrepared(t, q, p))),
        ("SetPrepared", (c, t, q, p) => Task.FromResult(c.SetPrepared(t, q, p).ToArray())),
        ("ReaderPrepared", (c, t, q, p) => {
            using Reader reader = c.ReaderPrepared(t, q, p);
            return Task.CompletedTask;
        }),
        ("NonQueryPreparedAsync", (c, t, q, p) => c.NonQueryPreparedAsync(t, q, p)),
        ("QueryPreparedAsync", (c, t, q, p) => c.QueryPreparedAsync(t, q, p)),
        ("ScalarPreparedAsync", (c, t, q, p) => c.ScalarPreparedAsync(t, q, p)),
        ("SetPreparedAsync", async (c, t, q, p) => {
            await foreach (object _ in c.SetPreparedAsync(t, q, p)) { }
        }),
        ("ReaderPreparedAsync", async (c, t, q, p) => {
            using Reader reader = await c.ReaderPreparedAsync(t, q, p);
        })
    ];

    static IEnumerable<TestCaseData> PrepareFailureCases() {
        return PreparedEntryPoints().Select(e => new TestCaseData(e.Execute).SetName($"{e.Name}_PrepareFails_ReleasesConnection"));
    }

    static IEnumerable<TestCaseData> ExecutionFailureCases() {
        return UnpreparedEntryPoints().Concat(PreparedEntryPoints())
                                      .Select(e => new TestCaseData(e.Execute).SetName($"{e.Name}_ExecutionFails_ReleasesConnection"));
    }

    static IEnumerable<TestCaseData> BindingFailureCases() {
        return UnpreparedEntryPoints().Concat(PreparedEntryPoints())
                                      .Select(e => new TestCaseData(e.Execute).SetName($"{e.Name}_ParameterBindingFails_ReleasesConnection"));
    }

    [TestCaseSource(nameof(PrepareFailureCases)), Parallelizable]
    public void PrepareFailure(Func<IDBClient, Transaction, string, object[], Task> execute) {
        IDBClient client = CreateClient(CreateConnectionString());

        for (int attempt = 0; attempt <= PoolSize; ++attempt) {
            Exception error = Assert.CatchAsync(() => execute(client, null, MissingTableQuery, []));
            Assert.That(error, Is.TypeOf<PostgresException>());
            Assert.That(((PostgresException)error).SqlState, Is.EqualTo("42P01"));
        }

        Assert.That(client.Scalar("SELECT 1"), Is.EqualTo(1));
    }

    [TestCaseSource(nameof(ExecutionFailureCases)), Parallelizable]
    public void ExecutionFailure(Func<IDBClient, Transaction, string, object[], Task> execute) {
        IDBClient client = CreateClient(CreateConnectionString());

        for (int attempt = 0; attempt <= PoolSize; ++attempt) {
            Exception error = Assert.CatchAsync(() => execute(client, null, "SELECT 1/@1", [0]));
            PostgresException cause = error as PostgresException ?? error.InnerException as PostgresException;
            Assert.That(cause?.SqlState, Is.EqualTo("22012"), error.ToString());
        }

        Assert.That(client.Scalar("SELECT 1"), Is.EqualTo(1));
    }

    [TestCaseSource(nameof(BindingFailureCases)), Parallelizable]
    public void BindingFailure(Func<IDBClient, Transaction, string, object[], Task> execute) {
        IDBClient client = CreateClient(CreateConnectionString());

        for (int attempt = 0; attempt <= PoolSize; ++attempt) {
            using DeflateStream unseekable = new(new MemoryStream(), CompressionMode.Decompress);
            Assert.CatchAsync<NotSupportedException>(() => execute(client, null, "SELECT @1", [new StreamParameter(unseekable, 1)]));
        }

        Assert.That(client.Scalar("SELECT 1"), Is.EqualTo(1));
    }

    [Test, Parallelizable]
    public void NonQueryPrepared_PrepareFailsInTransaction_ReleasesConnectionWithTransaction() {
        IDBClient client = CreateClient(CreateConnectionString());

        for (int attempt = 0; attempt <= PoolSize; ++attempt) {
            using Transaction transaction = client.Transaction();
            PostgresException error = Assert.Throws<PostgresException>(() => client.NonQueryPrepared(transaction, MissingTableQuery));
            Assert.That(error.SqlState, Is.EqualTo("42P01"));
        }

        Assert.That(client.Scalar("SELECT 1"), Is.EqualTo(1));
    }

    [Test, Parallelizable]
    public void NonQuery_ParameterBindingFailsInTransaction_TransactionStaysUsable() {
        IDBClient client = CreateClient(CreateConnectionString());
        using Transaction transaction = client.Transaction();
        client.NonQuery(transaction, "CREATE TEMPORARY TABLE rel_kept (id integer)");
        using DeflateStream unseekable = new(new MemoryStream(), CompressionMode.Decompress);

        Assert.Throws<NotSupportedException>(() => client.NonQuery(transaction, "SELECT @1", new StreamParameter(unseekable, 1)));

        Assert.That(client.Scalar(transaction, "SELECT count(*) FROM rel_kept"), Is.EqualTo(0L));
        transaction.Commit();
    }

    [Test, Parallelizable]
    public void Transaction_BeginFails_ReleasesConnection() {
        string connectionString = CreateConnectionString();
        IDBClient client = ClientFactory.Create(() => {
            NpgsqlConnection connection = new(connectionString);
            connection.Open();
            connection.BeginTransaction();
            return connection;
        }, new PostgreInfo(), true);

        for (int attempt = 0; attempt <= PoolSize; ++attempt)
            Assert.Throws<InvalidOperationException>(() => client.Transaction());

        Assert.That(CreateClient(connectionString).Scalar("SELECT 1"), Is.EqualTo(1));
    }

    [Test, Parallelizable]
    public void Dispose_CommitFailed_ReleasesConnection() {
        IDBClient client = CreateClient(CreateConnectionString());

        for (int attempt = 0; attempt <= PoolSize; ++attempt) {
            Transaction transaction = client.Transaction();
            client.NonQuery(transaction, "CREATE TEMPORARY TABLE rel_deferred (id integer UNIQUE DEFERRABLE INITIALLY DEFERRED) ON COMMIT DROP");
            client.NonQuery(transaction, "INSERT INTO rel_deferred VALUES (1), (1)");
            PostgresException error = Assert.Throws<PostgresException>(transaction.Commit);
            Assert.That(error.SqlState, Is.EqualTo("23505"));
            Assert.Throws<InvalidOperationException>(transaction.Dispose);
        }

        Assert.That(client.Scalar("SELECT 1"), Is.EqualTo(1));
    }

    [Test, Parallelizable]
    public void Dispose_LaterStatementOfReaderFails_ReleasesConnection() {
        IDBClient client = CreateClient(CreateConnectionString());

        for (int attempt = 0; attempt <= PoolSize; ++attempt) {
            Reader reader = client.Reader("SELECT 1; SELECT 1/0");
            PostgresException error = Assert.Throws<PostgresException>(reader.Dispose);
            Assert.That(error.SqlState, Is.EqualTo("22012"));
        }

        Assert.That(client.Scalar("SELECT 1"), Is.EqualTo(1));
    }

    [Test, Parallelizable]
    public async Task Dispose_LaterStatementOfLockedReaderFails_ReleasesConnectionLockOnce() {
        string connectionString = CreateConnectionString();
        IDBClient client = ClientFactory.Create(() => new NpgsqlConnection(connectionString), new PostgreInfo(), true, true);
        Reader reader = client.Reader("SELECT 1; SELECT 1/0");

        Assert.Throws<PostgresException>(reader.Dispose);
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        Assert.That(await client.ScalarAsync(null, "SELECT 1", Array.Empty<object>(), timeout.Token), Is.EqualTo(1));
        Assert.DoesNotThrow(reader.Dispose);
    }

    [Test, Parallelizable]
    public void WindowedFromOperation_FirstRowMappingFails_ReleasesConnection() {
        IDBClient client = CreateClient(CreateConnectionString());
        EntityManager entitymanager = new(client);
        FieldMapper<PgView> mapper = new(new FieldMapping<PgView, string>("name", DB.Property<PgView>(v => v.Name), (_, _) => throw new InvalidDataException()));

        for (int attempt = 0; attempt <= PoolSize; ++attempt) {
            LoadOperation<PgView> operation = entitymanager.Load<PgView>(mapper.DbFields.ToArray());
            Assert.ThrowsAsync<InvalidDataException>(() => mapper.WindowedFromOperation<long>(operation, DB.CountOver()));
        }

        Assert.That(client.Scalar("SELECT 1"), Is.EqualTo(1));
    }
}
