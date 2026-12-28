using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresSchemaObsoleteIndexTests {

    static async Task Update(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<SchemaIndexEntity>();
        else
            await new SchemaService(client).CreateOrUpdateSchema<SchemaIndexEntity>();
    }

    static async Task<(List<string> First, List<string> Later)> UpdateWithObsoleteIndex(bool entityStack, string definition) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update(client, entityStack);
        await client.NonQueryAsync($"CREATE INDEX {definition}");
        using PostgresSchemaObserver observer = new(database.ConnectionString);
        await Update(client, entityStack);
        List<string> first = observer.Statements;
        await Update(client, entityStack);
        await Update(client, entityStack);
        return (first, observer.Statements.GetRange(first.Count, observer.Statements.Count - first.Count));
    }

    [Test, Parallelizable]
    public async Task UpdateSchema_ObsoleteIndexOnSchemaService_DropsItOnce() {
        (List<string> first, List<string> later) = await UpdateWithObsoleteIndex(false, "idx_schemaindexentity_extra ON schemaindexentity (second)");

        Assert.That(first, Has.Count.EqualTo(1));
        Assert.That(first[0], Does.StartWith("DROP INDEX"));
        Assert.That(later, Is.Empty);
    }

    [TestCase(true, "idx_schemaindexentity_extra ON schemaindexentity (second)")]
    [TestCase(true, "idx_schemaindexentity_lower ON schemaindexentity (lower(first))")]
    [TestCase(false, "idx_schemaindexentity_lower ON schemaindexentity (lower(first))")]
    [TestCase(false, "\"idx_schemaindexentity_Upper\" ON schemaindexentity (second)")]
    [Parallelizable]
    public async Task UpdateSchema_ObsoleteIndexItDoesNotDrop_IssuesNoStatement(bool entityStack, string definition) {
        (List<string> first, List<string> later) = await UpdateWithObsoleteIndex(entityStack, definition);

        Assert.That(first, Is.Empty);
        Assert.That(later, Is.Empty);
    }
}
