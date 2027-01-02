using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Models;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresPoolExhaustionTests {
    const int PoolSize = 2;

    static string CreateConnectionString() {
        string connectionString = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION");
        if (string.IsNullOrEmpty(connectionString))
            Assert.Inconclusive("POSTGRES_CONNECTION not set");

        return new NpgsqlConnectionStringBuilder(connectionString) {
            MaxPoolSize = PoolSize,
            Timeout = 10,
            ApplicationName = "exhaust_" + Guid.NewGuid().ToString("N")
        }.ConnectionString;
    }

    static async Task<List<NpgsqlConnection>> OccupyPool(string connectionString) {
        List<NpgsqlConnection> holders = [];
        for (int i = 0; i < PoolSize; ++i) {
            NpgsqlConnection holder = new(connectionString);
            await holder.OpenAsync();
            holders.Add(holder);
        }

        return holders;
    }

    [TestCaseSource(typeof(AsyncClientCalls), nameof(AsyncClientCalls.All)), Parallelizable]
    public async Task AsyncCall_PoolExhausted_CompletesOnceConnectionFrees(Func<IDBClient, CancellationToken, Task> call) {
        string connectionString = CreateConnectionString();
        IDBClient client = ClientFactory.Create(() => new NpgsqlConnection(connectionString), new PostgreInfo(), true);
        List<NpgsqlConnection> holders = await OccupyPool(connectionString);

        try {
            List<Task> pending = [];
            for (int i = 0; i < 100; ++i) {
                Task task = call(client, CancellationToken.None);
                Assert.That(task.IsCompleted, Is.False, task.Exception?.ToString());
                pending.Add(task);
            }

            foreach (NpgsqlConnection holder in holders)
                await holder.DisposeAsync();

            await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(60));
        }
        finally {
            foreach (NpgsqlConnection holder in holders)
                await holder.DisposeAsync();

            await using NpgsqlConnection pooled = new(connectionString);
            NpgsqlConnection.ClearPool(pooled);
        }
    }

    static IEnumerable<TestCaseData> LoadCalls() {
        yield return AsyncClientCalls.Case("ExecuteWindowedAsync", (client, token) => new EntityManager(client).Load<ValueModel>().ExecuteWindowedAsync<long>(DB.CountOver(), token));
        yield return AsyncClientCalls.Case("ExecutePagedAsync", (client, token) => new EntityManager(client).Load<ValueModel>().ExecutePagedAsync(10, 0, token));
    }

    [TestCaseSource(typeof(AsyncClientCalls), nameof(AsyncClientCalls.All)), Parallelizable]
    [TestCaseSource(typeof(AsyncClientCalls), nameof(AsyncClientCalls.EnumeratedWithToken))]
    [TestCaseSource(nameof(LoadCalls))]
    public async Task AsyncCall_CancelledOnExhaustedPool_EndsBeforePoolTimeout(Func<IDBClient, CancellationToken, Task> call) {
        string connectionString = CreateConnectionString();
        IDBClient client = ClientFactory.Create(() => new NpgsqlConnection(connectionString), new PostgreInfo(), true);
        List<NpgsqlConnection> holders = await OccupyPool(connectionString);

        try {
            using CancellationTokenSource source = new();
            Task task = call(client, source.Token);
            Assert.That(task.IsCompleted, Is.False, task.Exception?.ToString());

            source.Cancel();

            Assert.CatchAsync<OperationCanceledException>(() => task.WaitAsync(TimeSpan.FromSeconds(5)));

            foreach (NpgsqlConnection holder in holders)
                await holder.DisposeAsync();

            Assert.That(await client.ScalarAsync(null, "SELECT 1", Array.Empty<object>(), CancellationToken.None), Is.EqualTo(1));
        }
        finally {
            foreach (NpgsqlConnection holder in holders)
                await holder.DisposeAsync();

            await using NpgsqlConnection pooled = new(connectionString);
            NpgsqlConnection.ClearPool(pooled);
        }
    }
}
