using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Sqlite;

[TestFixture, Parallelizable]
public class SqliteConnectionReleaseTests {

    static IDBClient CreateClientWithRow() {
        IDBClient client = TestData.CreateDatabaseAccess();
        client.NonQuery("CREATE TABLE kept (id integer)");
        client.NonQuery("INSERT INTO kept VALUES (1)");
        return client;
    }

    static object CountRows(IDBClient client) {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        return client.ScalarAsync(null, "SELECT count(*) FROM kept", Array.Empty<object>(), timeout.Token).GetAwaiter().GetResult();
    }

    static Task<Transaction> BeginInBackground(IDBClient client) {
        return Task.Run(client.Transaction);
    }

    static void AssertLockHeldUntilDisposed(IDBClient client, Transaction holder) {
        Task<Transaction> waiting = BeginInBackground(client);
        bool completedWhileHeld = Task.WaitAny([waiting], TimeSpan.FromMilliseconds(500)) == 0;
        holder.Commit();
        holder.Dispose();

        Assert.That(waiting.Wait(TimeSpan.FromSeconds(5)), Is.True);
        waiting.Result.Dispose();
        Assert.That(completedWhileHeld, Is.False);
    }

    [Test, Parallelizable]
    public void Dispose_RollbackFails_ReleasesTransactionLock() {
        SqliteConnection connection = new("Data Source=:memory:");
        IDBClient client = ClientFactory.Create(connection, new SQLiteInfo());
        Transaction transaction = client.Transaction();
        connection.Close();

        Assert.Catch<InvalidOperationException>(transaction.Dispose);

        Task<Transaction> next = BeginInBackground(client);
        Assert.That(next.Wait(TimeSpan.FromSeconds(5)), Is.True);
        next.Result.Dispose();
    }

    [Test, Parallelizable]
    public void Dispose_UncommittedTransactionDisposedAgain_KeepsLockOfNextTransaction() {
        IDBClient client = TestData.CreateDatabaseAccess();
        Transaction first = client.Transaction();
        first.Dispose();
        Transaction second = client.Transaction();

        Assert.Throws<InvalidOperationException>(first.Dispose);

        AssertLockHeldUntilDisposed(client, second);
    }

    [Test, Parallelizable]
    public void Dispose_CommittedTransactionDisposedAgain_KeepsLockOfNextTransaction() {
        IDBClient client = TestData.CreateDatabaseAccess();
        Transaction first = client.Transaction();
        first.Commit();
        first.Dispose();
        Transaction second = client.Transaction();

        Assert.DoesNotThrow(first.Dispose);

        AssertLockHeldUntilDisposed(client, second);
    }

    [Test, Parallelizable]
    public void Dispose_ReaderDisposedAgain_ReleasesConnectionLockOnce() {
        IDBClient client = CreateClientWithRow();
        Reader reader = client.Reader("SELECT id FROM kept");
        reader.Dispose();

        Assert.DoesNotThrow(reader.Dispose);

        Assert.That(CountRows(client), Is.EqualTo(1L));
    }

    [Test, Parallelizable]
    public void QueryPrepared_PrepareFails_KeepsSharedConnectionOpen() {
        IDBClient client = CreateClientWithRow();

        Assert.Throws<SqliteException>(() => client.QueryPrepared("SELECT * FROM missing"));

        Assert.That(CountRows(client), Is.EqualTo(1L));
    }

    [Test, Parallelizable]
    public void WindowedFromOperation_FirstRowMappingFails_ReleasesConnectionLock() {
        IDBClient client = CreateClientWithRow();
        EntityManager entitymanager = new(client);
        FieldMapper<Schema> mapper = new(new FieldMapping<Schema, long>("id", DB.Column("id"), (_, _) => throw new InvalidDataException()));
        client.NonQuery("CREATE TABLE schema (id integer)");
        client.NonQuery("INSERT INTO schema VALUES (1)");
        LoadOperation<Schema> operation = entitymanager.Load<Schema>(mapper.DbFields.ToArray());

        Assert.ThrowsAsync<InvalidDataException>(() => mapper.WindowedFromOperation<long>(operation, DB.CountOver()));

        Assert.That(CountRows(client), Is.EqualTo(1L));
    }
}
