using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Mocks;
using Pooshit.Ocelot.Tests.Models;

namespace Pooshit.Ocelot.Tests.Clients;

[TestFixture, Parallelizable]
public class PoolExhaustionTests {

    static IDBClient CreatePooledClient(SemaphoreSlim pool, Task preparation = null) {
        return ClientFactory.Create(() => new PooledSqliteConnection(pool, preparation), new SQLiteInfo(), true);
    }

    static IEnumerable<TestCaseData> SchemaCalls() {
        yield return AsyncClientCalls.Case("CreateSchema", (client, _) => new SchemaService(client).CreateSchema<ValueModel>());
    }

    [TestCaseSource(typeof(AsyncClientCalls), nameof(AsyncClientCalls.All)), TestCaseSource(nameof(SchemaCalls)), Parallelizable]
    public async Task AsyncCall_PoolExhausted_CompletesOnceConnectionFrees(Func<IDBClient, CancellationToken, Task> call) {
        using SemaphoreSlim pool = new(0);
        IDBClient client = CreatePooledClient(pool);

        List<Task> pending = [];
        for (int i = 0; i < 50; ++i) {
            Task task = call(client, CancellationToken.None);
            Assert.That(task.IsCompleted, Is.False, task.Exception?.ToString());
            pending.Add(task);
        }

        pool.Release();

        await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.That(pool.CurrentCount, Is.EqualTo(1));
    }

    [Test, Parallelizable]
    public async Task ScalarPreparedAsync_PreparationPending_ReturnsPendingTask() {
        using SemaphoreSlim pool = new(1);
        TaskCompletionSource preparation = new();
        IDBClient client = CreatePooledClient(pool, preparation.Task);

        Task<object> task = client.ScalarPreparedAsync(null, "SELECT 1", Array.Empty<object>(), CancellationToken.None);
        Assert.That(task.IsCompleted, Is.False);

        preparation.SetResult();

        Assert.That(await task.WaitAsync(TimeSpan.FromSeconds(30)), Is.EqualTo(1L));
    }
}
