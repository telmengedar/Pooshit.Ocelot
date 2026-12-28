using System;
using System.Threading.Tasks;
using Npgsql;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresSchemaNoOpTests {

    static async Task Update<T>(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<T>();
        else
            await new SchemaService(client).CreateOrUpdateSchema<T>();
    }

    static async Task AssertNoStatementOnSecondUpdate<T>(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient setup = database.CreateClient();
        await setup.NonQueryAsync("CREATE EXTENSION vector");
        await Update<T>(setup, entityStack);
        using PostgresSchemaObserver observer = new(database.ConnectionString);
        observer.LockAllForReading();
        string connectionString = new NpgsqlConnectionStringBuilder(database.ConnectionString) { Options = "-c lock_timeout=3s" }.ToString();
        IDBClient client = ClientFactory.Create(() => new NpgsqlConnection(connectionString), new PostgreInfo(), true);

        Exception failure = null;
        try {
            await Update<T>(client, entityStack);
        }
        catch (Exception e) {
            failure = e;
        }

        Assert.That(observer.Statements, Is.Empty);
        Assert.That(failure, Is.Null);
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedColumnTypes_IssuesNoStatement(bool entityStack) => AssertNoStatementOnSecondUpdate<SchemaTypesEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedPostgresColumnTypes_IssuesNoStatement(bool entityStack) => AssertNoStatementOnSecondUpdate<SchemaPostgresTypesEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedReservedWordColumns_IssuesNoStatement(bool entityStack) => AssertNoStatementOnSecondUpdate<SchemaReservedWordsEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedStringKey_IssuesNoStatement(bool entityStack) => AssertNoStatementOnSecondUpdate<SchemaStringKeyEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedNullableKey_IssuesNoStatement(bool entityStack) => AssertNoStatementOnSecondUpdate<SchemaNullableKeyEntity>(entityStack);

    [Test, Parallelizable]
    public Task UpdateSchema_UnchangedNullableSerialKey_IssuesNoStatement() => AssertNoStatementOnSecondUpdate<SchemaNullableSerialEntity>(false);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedIndexes_IssuesNoStatement(bool entityStack) => AssertNoStatementOnSecondUpdate<SchemaIndexEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedUniques_IssuesNoStatement(bool entityStack) => AssertNoStatementOnSecondUpdate<SchemaUniqueEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedDefaults_IssuesNoStatement(bool entityStack) => AssertNoStatementOnSecondUpdate<SchemaDefaultsEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedMixedCaseTable_IssuesNoStatement(bool entityStack) => AssertNoStatementOnSecondUpdate<SchemaMixedCaseEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_IndexNamesFoldingToOne_IssuesNoStatement(bool entityStack) => AssertNoStatementOnSecondUpdate<SchemaFoldedIndexEntity>(entityStack);

    [Test, Parallelizable]
    public Task UpdateSchema_UnchangedView_IssuesNoStatement() => AssertNoStatementOnSecondUpdate<TestView>(true);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_HandMadeIndexesOnTable_IssuesNoStatement(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update<SchemaStringKeyEntity>(client, entityStack);
        await client.NonQueryAsync("CREATE UNIQUE INDEX \"HandUnique\" ON schemastringkeyentity (name) WHERE name IS NOT NULL");
        await client.NonQueryAsync("CREATE UNIQUE INDEX hand_pair ON schemastringkeyentity (\"key\", name)");
        await client.NonQueryAsync("CREATE INDEX hand_lower ON schemastringkeyentity ((lower(name)))");
        using PostgresSchemaObserver observer = new(database.ConnectionString);

        await Update<SchemaStringKeyEntity>(client, entityStack);

        Assert.That(observer.Statements, Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_SameNamedTableInOtherSchema_UsesOnlyTheVisibleTable(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await client.NonQueryAsync("CREATE SCHEMA other");
        await client.NonQueryAsync("CREATE TABLE other.schemastringkeyentity (\"key\" int4, foreigncolumn int4)");
        await Update<SchemaStringKeyEntity>(client, entityStack);
        using PostgresSchemaObserver observer = new(database.ConnectionString);

        await Update<SchemaStringKeyEntity>(client, entityStack);

        Assert.That(await client.ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'schemastringkeyentity'"), Is.EqualTo(2L));
        Assert.That(observer.Statements, Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_UnchangedSchemaQualifiedTable_IssuesNoStatement(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await client.NonQueryAsync("CREATE SCHEMA observed");
        await Update<SchemaQualifiedEntity>(client, entityStack);
        using PostgresSchemaObserver observer = new(database.ConnectionString);

        await Update<SchemaQualifiedEntity>(client, entityStack);

        Assert.That(await client.ScalarAsync("SELECT count(*) FROM pg_tables WHERE schemaname = 'observed' AND tablename = 'qualified'"), Is.EqualTo(1L));
        Assert.That(observer.Statements, Is.Empty);
    }
}
