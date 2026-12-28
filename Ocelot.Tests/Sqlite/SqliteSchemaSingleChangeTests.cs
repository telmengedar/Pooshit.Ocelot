using System.Collections.Generic;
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
public class SqliteSchemaSingleChangeTests {
    const string Table = "schemasinglechangeentity";

    static async Task Update<T>(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<T>();
        else
            await new SchemaService(client).CreateOrUpdateSchema<T>();
    }

    static List<string> Statements(IDBClient client, string table, string type) {
        return client.Query("SELECT sql FROM sqlite_master WHERE tbl_name = @1 AND type = @2 AND sql IS NOT NULL ORDER BY name", table, type)
                     .Rows.Select(r => (string)r["sql"])
                     .ToList();
    }

    static string Definition(IDBClient client, string table) {
        return string.Join(";", Statements(client, table, "table").Concat(Statements(client, table, "index")));
    }

    static async Task AssertColumnChangeApplied<T>(bool entityStack, string table, string modelText, string tableText) {
        IDBClient client = TestData.CreateDatabaseAccess();
        await Update<T>(client, entityStack);
        string expected = Definition(client, table);
        string create = Statements(client, table, "table").Single();
        List<string> indices = Statements(client, table, "index");
        Assert.That(create, Does.Contain(modelText));
        client.NonQuery($"DROP TABLE {table}");
        client.NonQuery(create.Replace(modelText, tableText));
        foreach (string index in indices)
            client.NonQuery(index);

        await Update<T>(client, entityStack);

        Assert.That(Definition(client, table), Is.EqualTo(expected));
    }

    static async Task AssertChangeApplied(bool entityStack, params string[] statements) {
        IDBClient client = TestData.CreateDatabaseAccess();
        await Update<SchemaSingleChangeEntity>(client, entityStack);
        string expected = Definition(client, Table);
        foreach (string statement in statements)
            client.NonQuery(statement);
        Assert.That(Definition(client, Table), Is.Not.EqualTo(expected));

        await Update<SchemaSingleChangeEntity>(client, entityStack);

        Assert.That(Definition(client, Table), Is.EqualTo(expected));
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_OtherDefaultInTable_AppliesModel(bool entityStack) => AssertColumnChangeApplied<SchemaSingleChangeEntity>(entityStack, Table, "DEFAULT 'x'", "DEFAULT 'y'");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_NullableColumnInTable_AppliesModel(bool entityStack) => AssertColumnChangeApplied<SchemaSingleChangeEntity>(entityStack, Table, "[required] TEXT NOT NULL", "[required] TEXT");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_NoAutoIncrementInTable_AppliesModel(bool entityStack) => AssertColumnChangeApplied<SchemaSingleChangeEntity>(entityStack, Table, " AUTOINCREMENT", "");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_NoPrimaryKeyInTable_AppliesModel(bool entityStack) => AssertColumnChangeApplied<SchemaStringKeyEntity>(entityStack, "schemastringkeyentity", " PRIMARY KEY", "");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_AdditionalUniqueInTable_AppliesModel(bool entityStack) => AssertColumnChangeApplied<SchemaSingleChangeEntity>(entityStack, Table, "[label] TEXT", "[label] TEXT UNIQUE");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_IndexMissingInTable_AppliesModel(bool entityStack) => AssertChangeApplied(entityStack, $"DROP INDEX idx_{Table}_pair");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_AdditionalColumnInTable_AppliesModel(bool entityStack) => AssertChangeApplied(entityStack, $"ALTER TABLE {Table} ADD COLUMN extra TEXT");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_OtherColumnTypeInTable_AppliesModel(bool entityStack) => AssertColumnChangeApplied<SchemaSingleChangeEntity>(entityStack, Table, "[second] TEXT", "[second] INTEGER");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_AdditionalIndexInTable_AppliesModel(bool entityStack) => AssertChangeApplied(entityStack, $"CREATE INDEX idx_{Table}_extra ON {Table} ([label])");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_IndexWithOtherColumnsInTable_AppliesModel(bool entityStack) => AssertChangeApplied(entityStack, $"DROP INDEX idx_{Table}_pair", $"CREATE INDEX idx_{Table}_pair ON {Table} ([first])");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public Task UpdateSchema_IndexWithOtherColumnOrderInTable_AppliesModel(bool entityStack) => AssertChangeApplied(entityStack, $"DROP INDEX idx_{Table}_pair", $"CREATE INDEX idx_{Table}_pair ON {Table} ([second], [first])");
}
