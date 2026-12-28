using System.Collections.Generic;
using System.Threading.Tasks;
using Moq;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tests.Mocks;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresUniqueMigrationStatementTests {

    static async Task Update<T>(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<T>();
        else
            await new SchemaService(client).UpdateSchema<T>();
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_UniqueColumnsMissingInTable_DeclaresEachConstraintOnce(bool entityStack) {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("uniqueaddedentity", statements, ("id", "bigint", false));

        await Update<UniqueAddedEntity>(client.Object, entityStack);

        Assert.That(statements, Has.Count.EqualTo(2));
        Assert.That(statements[0], Does.Match("ADD COLUMN \"slug\" character varying\\s+UNIQUE"));
        Assert.That(statements[0], Does.Match("ADD COLUMN \"url\" character varying\\s+UNIQUE"));
        Assert.That(statements[0], Does.Match("ADD COLUMN \"region\" character varying\\s+UNIQUE"));
        Assert.That(statements[1], Is.EqualTo("ALTER TABLE uniqueaddedentity ADD UNIQUE (\"region\",\"code\");"));
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_ExistingColumnsBecomeUniqueWhileOneIsAdded_AddsTheirConstraints(bool entityStack) {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("uniqueaddedentity", statements,
                                                              ("id", "bigint", false),
                                                              ("url", "character varying", true),
                                                              ("region", "character varying", true),
                                                              ("code", "character varying", true));

        await Update<UniqueAddedEntity>(client.Object, entityStack);

        Assert.That(statements, Has.Some.Match("ADD COLUMN \"slug\" character varying\\s+UNIQUE"));
        Assert.That(statements, Does.Contain("ALTER TABLE uniqueaddedentity ADD UNIQUE (\"url\");"));
        Assert.That(statements, Does.Contain("ALTER TABLE uniqueaddedentity ADD UNIQUE (\"region\");"));
        Assert.That(statements, Does.Not.Contain("ALTER TABLE uniqueaddedentity ADD UNIQUE (\"slug\");"));
    }

    [Test, Parallelizable]
    public void UpdateSchema_UniqueDroppedOnMissingColumnOnly_AddsConstraintSeparately() {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("uniqueaddedentity", statements, ("id", "bigint", false));
        EntityManager entityManager = new(client.Object);
        entityManager.Model<UniqueAddedEntity>().DropUnique(e => e.Slug);

        entityManager.UpdateSchema<UniqueAddedEntity>();

        Assert.That(statements, Has.None.Match("ADD COLUMN \"slug\" character varying\\s+UNIQUE"));
        Assert.That(statements, Does.Contain("ALTER TABLE uniqueaddedentity ADD UNIQUE (\"slug\");"));
    }

    [Test, Parallelizable]
    public async Task UpdateSchema_UniqueDeclaredOnlyOnTable_AddsConstraintForNewColumn() {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("handbuilt", statements, ("id", "bigint", false));

        await new SchemaService(client.Object).UpdateSchema("handbuilt", new TableSchema {
            Name = "handbuilt",
            Columns = [
                new("id", "int64") {
                    PrimaryKey = true,
                    AutoIncrement = true,
                    NotNull = true
                },
                new("slug", "string")
            ],
            Unique = [new("slug", ["slug"])]
        });

        Assert.That(statements, Does.Contain("ALTER TABLE handbuilt ADD UNIQUE (\"slug\");"));
    }
}
