using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Npgsql;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;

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
    public async Task AsyncCall_PoolExhausted_CompletesOnceConnectionFrees(Func<IDBClient, Task> call) {
        string connectionString = CreateConnectionString();
        IDBClient client = ClientFactory.Create(() => new NpgsqlConnection(connectionString), new PostgreInfo(), true);
        List<NpgsqlConnection> holders = await OccupyPool(connectionString);

        try {
            List<Task> pending = [];
            for (int i = 0; i < 100; ++i) {
                Task task = call(client);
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
}
