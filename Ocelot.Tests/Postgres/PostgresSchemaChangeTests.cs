using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresSchemaChangeTests {

    static async Task Update<T>(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<T>();
        else
            await new SchemaService(client).CreateOrUpdateSchema<T>();
    }

    static async Task<string> Aggregate(IDBClient client, string query) => (string)await client.ScalarAsync($"SELECT string_agg(item, ', ' ORDER BY item COLLATE \"C\") FROM ({query}) entries(item)");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_ChangedModel_AppliesChangesOnce(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update<SchemaChangeBaseEntity>(client, entityStack);
        await client.NonQueryAsync("INSERT INTO schemachange (kept, widened, \"DroppedUnique\", newunique, required) VALUES ('row', 7, 'a', 'b', 'c')");

        using PostgresSchemaObserver observer = new(database.ConnectionString);
        await Update<SchemaChangedEntity>(client, entityStack);
        int applied = observer.Statements.Count;
        await Update<SchemaChangedEntity>(client, entityStack);

        Assert.That(applied, Is.GreaterThan(0));
        Assert.That(observer.Statements, Has.Count.EqualTo(applied));
        Assert.That(await Aggregate(client, "SELECT column_name || ' ' || data_type FROM information_schema.columns WHERE table_name = 'schemachange' AND column_name IN ('widened', 'added', 'removed')"),
                    Is.EqualTo("added character varying, widened bigint"));
        Assert.That(await Aggregate(client, "SELECT regexp_replace(indexdef, '^.* USING ', indexname || ' ') FROM pg_indexes WHERE indexname LIKE 'idx%'"),
                    Is.EqualTo(entityStack
                                   ? "idx_schemachange_byadded btree (added), idx_schemachange_dropped btree (third), idx_schemachange_reindexed btree (first, second), idx_schemachange_typed btree (typed)"
                                   : "idx_schemachange_byadded btree (added), idx_schemachange_reindexed btree (first, second), idx_schemachange_typed hash (typed)"));
        Assert.That(await Aggregate(client, "SELECT conname::text FROM pg_constraint WHERE conrelid = 'schemachange'::regclass AND contype = 'u'"),
                    Is.EqualTo("schemachange_DroppedUnique_key, schemachange_newunique_key"));
        Assert.That(await client.ScalarAsync("SELECT kept FROM schemachange WHERE widened = 7"), Is.EqualTo("row"));
    }

    [Test, Parallelizable]
    public async Task UpdateSchema_ViewWithoutFingerprint_RecreatesView() {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await client.NonQueryAsync("CREATE VIEW testview AS SELECT 1 AS first");

        new EntityManager(client).UpdateSchema<TestView>();

        Assert.That(await client.ScalarAsync("SELECT third FROM testview"), Is.EqualTo("test"));
    }
}
