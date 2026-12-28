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
public class PostgresSchemaMigrationTests {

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

    static async Task<string> ColumnTypes(IDBClient client, string table) {
        return (string)await client.ScalarAsync($"SELECT string_agg(attname || ' ' || format_type(atttypid, atttypmod), ', ' ORDER BY attname) FROM pg_attribute WHERE attrelid = '{table}'::regclass AND attnum > 0 AND NOT attisdropped");
    }

    static async Task<string> ColumnVersions(IDBClient client, string table) {
        return (string)await client.ScalarAsync($"SELECT string_agg(xmin::text, ',' ORDER BY attnum) FROM pg_attribute WHERE attrelid = '{table}'::regclass AND attnum > 0");
    }

    [TestCase(false)]
    [TestCase(true)]
    [NonParallelizable]
    public async Task UpdateSchema_EnumPropertiesAddedToFilledTable_MatchesCreatedTypesAndKeepsRows(bool entityStack) {
        IDBClient client = await CreateClient("nullableenumentity");
        await Update<NullableEnumEntity>(client, entityStack);
        string createdTypes = await ColumnTypes(client, "nullableenumentity");
        await client.NonQueryAsync("DROP TABLE nullableenumentity");
        await Update<NullableEnumBaseEntity>(client, entityStack);
        await client.NonQueryAsync("INSERT INTO nullableenumentity (name) VALUES ('kept')");

        await Update<NullableEnumEntity>(client, entityStack);
        string versions = await ColumnVersions(client, "nullableenumentity");
        await Update<NullableEnumEntity>(client, entityStack);

        Assert.That(await ColumnTypes(client, "nullableenumentity"), Is.EqualTo(createdTypes));
        Assert.That(await ColumnVersions(client, "nullableenumentity"), Is.EqualTo(versions));
        Assert.That(await client.ScalarAsync("SELECT count(*) FROM nullableenumentity WHERE name = 'kept' AND mood IS NULL AND kind IS NULL AND rank = 0"), Is.EqualTo(1L));
    }

    [TestCase(false)]
    [TestCase(true)]
    [NonParallelizable]
    public async Task UpdateSchema_UnchangedSmallintTable_IssuesNoAlter(bool entityStack) {
        IDBClient client = await CreateClient("smallintegerentity");
        await Update<SmallIntegerEntity>(client, entityStack);
        string versions = await ColumnVersions(client, "smallintegerentity");

        await Update<SmallIntegerEntity>(client, entityStack);

        Assert.That(await ColumnTypes(client, "smallintegerentity"), Is.EqualTo("byte smallint, char smallint, id bigint, sbyte smallint, short smallint, ushort smallint"));
        Assert.That(await ColumnVersions(client, "smallintegerentity"), Is.EqualTo(versions));
    }

    [TestCase(false)]
    [TestCase(true)]
    [NonParallelizable]
    public async Task UpdateSchema_SmallintColumnWidenedInEntity_AppliesChange(bool entityStack) {
        IDBClient client = await CreateClient("smallintegerentity");
        await Update<SmallIntegerEntity>(client, entityStack);
        await client.NonQueryAsync("INSERT INTO smallintegerentity (short, byte, sbyte, ushort, char) VALUES (7, 1, 1, 1, 1)");

        await Update<WidenedSmallIntegerEntity>(client, entityStack);
        string versions = await ColumnVersions(client, "smallintegerentity");
        await Update<WidenedSmallIntegerEntity>(client, entityStack);

        Assert.That(await ColumnTypes(client, "smallintegerentity"), Is.EqualTo("byte smallint, char smallint, id bigint, sbyte smallint, short integer, ushort smallint"));
        Assert.That(await ColumnVersions(client, "smallintegerentity"), Is.EqualTo(versions));
        Assert.That(await client.ScalarAsync("SELECT short FROM smallintegerentity"), Is.EqualTo(7));
    }

    [Test, NonParallelizable]
    public async Task UpdateSchema_WideEnumColumnsHoldingLargeValues_KeepsTypeAndValues() {
        IDBClient client = await CreateClient("wideenumentity");
        await Update<WideEnumBaseEntity>(client, true);
        await Update<WideEnumEntity>(client, true);
        await client.NonQueryAsync("INSERT INTO wideenumentity (name, rights, mask) VALUES ('kept', 1099511627776, 1099511627776)");

        await Update<WideEnumEntity>(client, true);
        await Update<WideEnumEntity>(client, true);
        await Update<NullableWideEnumEntity>(client, true);
        await Update<NullableWideEnumEntity>(client, true);

        Assert.That(await ColumnTypes(client, "wideenumentity"), Is.EqualTo("id bigint, mask bigint, name character varying, rights bigint"));
        Assert.That(await client.ScalarAsync("SELECT count(*) FROM wideenumentity WHERE rights = 1099511627776 AND mask = 1099511627776"), Is.EqualTo(1L));
    }
}
