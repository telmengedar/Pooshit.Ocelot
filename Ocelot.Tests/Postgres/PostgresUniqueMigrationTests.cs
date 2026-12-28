using System;
using System.Threading.Tasks;
using Npgsql;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresUniqueMigrationTests {

    static async Task<IDBClient> CreateClient(string table) {
        string connectionString = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION");
        if (string.IsNullOrEmpty(connectionString))
            Assert.Inconclusive("POSTGRES_CONNECTION not set");

        IDBClient client = ClientFactory.Create(() => new NpgsqlConnection(connectionString), new PostgreInfo(), true);
        await client.NonQueryAsync($"DROP TABLE IF EXISTS {table}");
        return client;
    }

    static async Task Update<T>(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<T>();
        else
            await new SchemaService(client).CreateOrUpdateSchema<T>();
    }

    static async Task<long> UniqueIndexCount(IDBClient client, string columns) {
        return (long)await client.ScalarAsync($"SELECT count(*) FROM pg_indexes WHERE tablename = 'uniqueaddedentity' AND indexdef LIKE 'CREATE UNIQUE INDEX %({columns})'");
    }

    [TestCase(false)]
    [TestCase(true)]
    [NonParallelizable]
    public async Task UpdateSchema_UniqueColumnsAddedToExistingTable_CreatesOneConstraintEach(bool entityStack) {
        IDBClient client = await CreateClient("uniqueaddedentity");
        await Update<UniqueAddedBaseEntity>(client, entityStack);

        await Update<UniqueAddedEntity>(client, entityStack);
        await Update<UniqueAddedEntity>(client, entityStack);

        Assert.That(await UniqueIndexCount(client, "slug"), Is.EqualTo(1));
        Assert.That(await UniqueIndexCount(client, "url"), Is.EqualTo(1));
        Assert.That(await UniqueIndexCount(client, "region"), Is.EqualTo(1));
        Assert.That(await UniqueIndexCount(client, "region, code"), Is.EqualTo(1));
    }
}
