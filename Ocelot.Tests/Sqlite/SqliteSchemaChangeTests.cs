using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Sqlite;

[TestFixture, Parallelizable]
public class SqliteSchemaChangeTests {

    static async Task Update<T>(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<T>();
        else
            await new SchemaService(client).CreateOrUpdateSchema<T>();
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_ChangedModel_AppliesChangesOnce(bool entityStack) {
        IDBClient client = TestData.CreateDatabaseAccess();
        await Update<SchemaChangeBaseEntity>(client, entityStack);
        await client.NonQueryAsync("INSERT INTO schemachange (kept, widened, DroppedUnique, newunique, required) VALUES ('row', 7, 'a', 'b', 'c')");

        long baseVersion = Convert.ToInt64(client.Scalar("PRAGMA schema_version"));
        await Update<SchemaChangedEntity>(client, entityStack);
        long version = Convert.ToInt64(client.Scalar("PRAGMA schema_version"));
        await Update<SchemaChangedEntity>(client, entityStack);

        TableSchema schema = (TableSchema)await new SchemaService(client).GetSchema("schemachange");
        ColumnDescriptor Column(string name) => schema.Columns.Single(c => c.Name == name);
        Assert.That(version, Is.GreaterThan(baseVersion));
        Assert.That(Convert.ToInt64(client.Scalar("PRAGMA schema_version")), Is.EqualTo(version));
        Assert.That(schema.Columns.Select(c => c.Name), Does.Contain("added").And.Not.Contain("removed"));
        Assert.That(schema.Index.Select(i => $"{i.Name}({string.Join(",", i.Columns)})"), Is.EquivalentTo(new[] { "reindexed(first,second)", "Typed(typed)", "ByAdded(added)" }));
        Assert.That(Column("DroppedUnique").IsUnique, Is.False);
        Assert.That(Column("newunique").IsUnique, Is.True);
        Assert.That(Column("label").DefaultValue, Is.EqualTo("new"));
        Assert.That(Column("required").NotNull, Is.True);
        Assert.That(client.Scalar("SELECT kept FROM schemachange WHERE widened = 7"), Is.EqualTo("row"));
    }
}
