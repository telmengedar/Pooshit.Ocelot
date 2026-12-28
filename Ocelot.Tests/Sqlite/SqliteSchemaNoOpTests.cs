using System;
using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Schema;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Sqlite;

[TestFixture, Parallelizable]
public class SqliteSchemaNoOpTests {

    static async Task Update<T>(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<T>();
        else
            await new SchemaService(client).CreateOrUpdateSchema<T>();
    }

    static long SchemaVersion(IDBClient client) => Convert.ToInt64(client.Scalar("PRAGMA schema_version"));

    static async Task AssertNoSchemaChangeOnSecondUpdate<T>(bool entityStack) {
        IDBClient client = TestData.CreateDatabaseAccess();
        await Update<T>(client, entityStack);
        long version = SchemaVersion(client);

        await Update<T>(client, entityStack);

        Assert.That(version, Is.GreaterThan(0));
        Assert.That(SchemaVersion(client), Is.EqualTo(version));
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedColumnTypes_KeepsSchema(bool entityStack) => AssertNoSchemaChangeOnSecondUpdate<SchemaTypesEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedReservedWordColumns_KeepsSchema(bool entityStack) => AssertNoSchemaChangeOnSecondUpdate<SchemaReservedWordsEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedStringKey_KeepsSchema(bool entityStack) => AssertNoSchemaChangeOnSecondUpdate<SchemaStringKeyEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedNullableKey_KeepsSchema(bool entityStack) => AssertNoSchemaChangeOnSecondUpdate<SchemaNullableKeyEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedIndexes_KeepsSchema(bool entityStack) => AssertNoSchemaChangeOnSecondUpdate<SchemaIndexEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedUniques_KeepsSchema(bool entityStack) => AssertNoSchemaChangeOnSecondUpdate<SchemaUniqueEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedDefaults_KeepsSchema(bool entityStack) => AssertNoSchemaChangeOnSecondUpdate<SchemaDefaultsEntity>(entityStack);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_UnchangedMixedCaseTable_KeepsSchema(bool entityStack) => AssertNoSchemaChangeOnSecondUpdate<SchemaMixedCaseEntity>(entityStack);

    [Test, Parallelizable]
    public void UpdateSchema_ViewWithOtherDefinition_RecreatesView() {
        IDBClient client = TestData.CreateDatabaseAccess();
        client.NonQuery("CREATE VIEW testview AS SELECT 1 AS first");

        new EntityManager(client).UpdateSchema<TestView>();

        Assert.That(client.Scalar("SELECT third FROM testview"), Is.EqualTo("test"));
    }

    [Test, Parallelizable]
    public void IsViewUnchanged_DefinitionStartingWithComment_ReturnsTrue() {
        IDBClient client = TestData.CreateDatabaseAccess();
        string definition = "-- header\nCREATE VIEW commented AS\nSELECT 1 AS first;\n";
        client.NonQuery(definition);
        ViewDescriptor view = (ViewDescriptor)client.DBInfo.GetSchema(client, "commented");

        Assert.That(client.DBInfo.IsViewUnchanged(client, view, definition), Is.True);
    }
}
