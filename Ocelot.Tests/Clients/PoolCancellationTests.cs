using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Mocks;

namespace Pooshit.Ocelot.Tests.Clients;

[TestFixture, Parallelizable]
public class PoolCancellationTests {
    static readonly TimeSpan CancellationBound = TimeSpan.FromSeconds(5);

    static IDBClient CreateClient(Func<DbConnection> connections, bool disposeConnection = true, bool lockConnection = false) {
        return ClientFactory.Create(connections, new SQLiteInfo(), disposeConnection, lockConnection);
    }

    static Task<object> Scalar(IDBClient client, Transaction transaction, CancellationToken cancellationToken) {
        return client.ScalarAsync(transaction, "SELECT 1", Array.Empty<object>(), cancellationToken);
    }

    static async Task AssertCancelEndsWait(Task task, CancellationTokenSource source) {
        Assert.That(task.IsCompleted, Is.False, task.Exception?.ToString());

        await source.CancelAsync();

        Assert.CatchAsync<OperationCanceledException>(() => task.WaitAsync(CancellationBound));
    }

    [TestCaseSource(typeof(AsyncClientCalls), nameof(AsyncClientCalls.All)), Parallelizable(ParallelScope.All)]
    [TestCaseSource(typeof(AsyncClientCalls), nameof(AsyncClientCalls.EnumeratedWithToken))]
    public async Task AsyncCall_CancelledWhileWaitingForConnection_EndsWithOperationCanceled(Func<IDBClient, CancellationToken, Task> call) {
        using SemaphoreSlim pool = new(0);
        IDBClient client = CreateClient(() => new PooledSqliteConnection(pool));
        using CancellationTokenSource source = new();

        await AssertCancelEndsWait(call(client, source.Token), source);

        pool.Release();
        await call(client, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.That(pool.CurrentCount, Is.EqualTo(1));
    }

    [TestCaseSource(typeof(AsyncClientCalls), nameof(AsyncClientCalls.All)), Parallelizable(ParallelScope.All)]
    [TestCaseSource(typeof(AsyncClientCalls), nameof(AsyncClientCalls.EnumeratedWithToken))]
    public void AsyncCall_TokenAlreadyCancelled_AsksForNoConnection(Func<IDBClient, CancellationToken, Task> call) {
        using SemaphoreSlim pool = new(0);
        int connections = 0;
        IDBClient client = CreateClient(() => {
            ++connections;
            return new PooledSqliteConnection(pool);
        });

        Assert.CatchAsync<OperationCanceledException>(() => call(client, new CancellationToken(true)).WaitAsync(CancellationBound));
        Assert.That(connections, Is.Zero);
    }

    [Test, Parallelizable]
    public async Task ScalarAsync_CancelledHoldingClientLock_NextCallerGetsLock() {
        using SemaphoreSlim pool = new(0);
        IDBClient client = CreateClient(() => new PooledSqliteConnection(pool), lockConnection: true);
        using CancellationTokenSource source = new();

        Task<object> first = Scalar(client, null, source.Token);
        Task<object> second = Scalar(client, null, CancellationToken.None);
        Assert.That(second.IsCompleted, Is.False);

        await AssertCancelEndsWait(first, source);

        pool.Release();
        Assert.That(await second.WaitAsync(TimeSpan.FromSeconds(30)), Is.EqualTo(1L));
    }

    [Test, Parallelizable]
    public async Task ScalarAsync_CancelledOpenOfKeptConnection_LeavesConnectionUsable() {
        using SemaphoreSlim pool = new(0);
        using PooledSqliteConnection connection = new(pool);
        bool disposed = false;
        connection.Disposed += (_, _) => disposed = true;
        IDBClient client = CreateClient(() => connection, false);
        using CancellationTokenSource source = new();

        await AssertCancelEndsWait(Scalar(client, null, source.Token), source);

        Assert.That(disposed, Is.False);
        pool.Release();
        Assert.That(await Scalar(client, null, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30)), Is.EqualTo(1L));
    }

    [Test, Parallelizable]
    public async Task ScalarAsync_CancelledWhileReopeningTransactionConnection_EndsWithOperationCanceled() {
        using SemaphoreSlim pool = new(1);
        IDBClient client = CreateClient(() => new PooledSqliteConnection(pool));
        using Transaction transaction = client.Transaction();
        transaction.Commit();
        transaction.Connect().Connection.Close();
        Assert.That(await pool.WaitAsync(TimeSpan.Zero), Is.True);
        using CancellationTokenSource source = new();

        await AssertCancelEndsWait(Scalar(client, transaction, source.Token), source);
    }

    [Test, Parallelizable]
    public async Task ConnectAsync_ProviderCalledWithoutToken_OpensConnection() {
        using SemaphoreSlim pool = new(1);
        IDBClient client = CreateClient(() => new PooledSqliteConnection(pool));

        using IConnection connection = await client.Connection.ConnectAsync().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.That(connection.Connection.State, Is.EqualTo(ConnectionState.Open));
    }

    [Test, Parallelizable]
    public async Task ConnectAsync_ClosedTransactionConnectionWithoutToken_ReopensConnection() {
        using SemaphoreSlim pool = new(1);
        IDBClient client = CreateClient(() => new PooledSqliteConnection(pool));
        using Transaction transaction = client.Transaction();
        transaction.Commit();
        transaction.Connect().Connection.Close();

        IConnection connection = await transaction.ConnectAsync().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.That(connection.Connection.State, Is.EqualTo(ConnectionState.Open));
    }
}
