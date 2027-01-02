using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using TableDescriptor = Pooshit.Ocelot.Entities.Schema.TableDescriptor;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresSchemaPartialIndexTests {
    const string Table = "schemapartialindexentity";

    static async Task Update(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<SchemaPartialIndexEntity>();
        else
            await new SchemaService(client).CreateOrUpdateSchema<SchemaPartialIndexEntity>();
    }

    static Task<object> IndexId(IDBClient client, string name) => client.ScalarAsync("SELECT max(oid::int8) FROM pg_class WHERE relname = @1", name);

    [TestCase(false, "btree (url) WHERE isactive")]
    [TestCase(false, "brin (jobtype) WHERE isactive")]
    [TestCase(false, "btree (url) WHERE CASE WHEN jobtype = 1 THEN isactive ELSE false END")]
    [TestCase(false, "btree (url) WITH (fillfactor = 70) WHERE isactive")]
    [TestCase(false, "btree (url) WHERE (url IS NOT NULL)")]
    [TestCase(true, "btree (url) WHERE isactive")]
    [Parallelizable]
    public async Task UpdateSchema_HandMadePartialIndex_KeepsIt(bool entityStack, string definition) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        string name = $"idx_{Table}_hand";
        await Update(client, entityStack);
        await client.NonQueryAsync($"CREATE INDEX {name} ON {Table} USING {definition}");
        object id = await IndexId(client, name);
        Assert.That(id, Is.InstanceOf<long>());
        using PostgresSchemaObserver observer = new(database.ConnectionString);

        await Update(client, entityStack);

        Assert.That(observer.Statements, Is.Empty);
        Assert.That(await IndexId(client, name), Is.EqualTo(id));
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_BarePredicateIndexWithDeclaredName_KeepsIt(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        string name = $"idx_{Table}_url";
        await Update(client, entityStack);
        await client.NonQueryAsync($"DROP INDEX {name}");
        await client.NonQueryAsync($"CREATE INDEX {name} ON {Table} (url) WHERE isactive");
        object id = await IndexId(client, name);
        Assert.That(id, Is.InstanceOf<long>());
        using PostgresSchemaObserver observer = new(database.ConnectionString);

        await Update(client, entityStack);

        Assert.That(observer.Statements, Is.Empty);
        Assert.That(await IndexId(client, name), Is.EqualTo(id));
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_ParenthesizedPredicateIndexWithDeclaredName_RebuildsIt(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        string name = $"idx_{Table}_url";
        await Update(client, entityStack);
        await client.NonQueryAsync($"DROP INDEX {name}");
        await client.NonQueryAsync($"CREATE INDEX {name} ON {Table} (url) WHERE jobtype = 1");

        await Update(client, entityStack);

        Assert.That(await client.ScalarAsync("SELECT indexdef FROM pg_indexes WHERE indexname = @1", name),
                    Does.EndWith("USING btree (url)"));
    }

    [TestCase("(url) WHERE isactive", true)]
    [TestCase("(url)", false)]
    [Parallelizable]
    public async Task GetSchema_HandMadeIndex_ReportsWhetherItIsPartial(string definition, bool partial) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update(client, false);
        await client.NonQueryAsync($"CREATE INDEX idx_{Table}_hand ON {Table} {definition}");

        TableDescriptor descriptor = (TableDescriptor)client.DBInfo.GetSchema(client, Table);
        TableSchema schema = (TableSchema)await new SchemaService(client).GetSchema(Table);

        Assert.That(descriptor.Indices.Single(i => i.Name == "hand").IsPartial, Is.EqualTo(partial));
        Assert.That(schema.Index.Single(i => i.Name == "hand").IsPartial, Is.EqualTo(partial));
    }
}
