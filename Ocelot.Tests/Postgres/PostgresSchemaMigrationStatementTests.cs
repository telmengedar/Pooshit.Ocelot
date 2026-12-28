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
public class PostgresSchemaMigrationStatementTests {

    static async Task Update<T>(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<T>();
        else
            await new SchemaService(client).UpdateSchema<T>();
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_EnumPropertiesMissingInTable_AddsInt4Columns(bool entityStack) {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("nullableenumentity", statements,
                                                              ("id", "bigint", false),
                                                              ("name", "character varying", true));

        await Update<NullableEnumEntity>(client.Object, entityStack);

        Assert.That(statements, Has.Count.EqualTo(1));
        Assert.That(statements[0], Does.Match("ADD COLUMN \"mood\" int4\\s*,"));
        Assert.That(statements[0], Does.Match("ADD COLUMN \"kind\" int4\\s*,"));
        Assert.That(statements[0], Does.Match("ADD COLUMN \"rank\" int4\\s+NOT NULL DEFAULT '0'"));
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_EnumColumnsUpToDate_IssuesNoStatement(bool entityStack) {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("nullableenumentity", statements,
                                                              ("id", "bigint", false),
                                                              ("name", "character varying", true),
                                                              ("mood", "integer", true),
                                                              ("kind", "integer", true),
                                                              ("rank", "integer", false));

        await Update<NullableEnumEntity>(client.Object, entityStack);

        Assert.That(statements, Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_SmallintColumnsUpToDate_IssuesNoStatement(bool entityStack) {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("smallintegerentity", statements,
                                                              ("id", "bigint", false),
                                                              ("short", "smallint", false),
                                                              ("byte", "smallint", false),
                                                              ("sbyte", "smallint", false),
                                                              ("ushort", "smallint", false),
                                                              ("char", "smallint", false));

        await Update<SmallIntegerEntity>(client.Object, entityStack);

        Assert.That(statements, Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_SmallintColumnWidenedInEntity_AltersOnlyThatColumn(bool entityStack) {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("smallintegerentity", statements,
                                                              ("id", "bigint", false),
                                                              ("short", "smallint", false),
                                                              ("byte", "smallint", false),
                                                              ("sbyte", "smallint", false),
                                                              ("ushort", "smallint", false),
                                                              ("char", "smallint", false));

        await Update<WidenedSmallIntegerEntity>(client.Object, entityStack);

        Assert.That(statements, Is.EqualTo(new[] { "ALTER TABLE smallintegerentity ALTER COLUMN \"short\" TYPE int4" }));
    }

    [Test, Parallelizable]
    public async Task UpdateSchema_MandatoryWideEnumsMissingInTable_AddsInt8Columns() {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("wideenumentity", statements,
                                                              ("id", "bigint", false),
                                                              ("name", "character varying", true));

        await Update<WideEnumEntity>(client.Object, true);

        Assert.That(statements, Has.Count.EqualTo(1));
        Assert.That(statements[0], Does.Match("ADD COLUMN \"rights\" int8\\s+NOT NULL"));
        Assert.That(statements[0], Does.Match("ADD COLUMN \"mask\" int8\\s+NOT NULL"));
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_NullableWideEnumsMissingInTable_AddsInt4Columns(bool entityStack) {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("wideenumentity", statements,
                                                              ("id", "bigint", false),
                                                              ("name", "character varying", true));

        await Update<NullableWideEnumEntity>(client.Object, entityStack);

        Assert.That(statements, Has.Count.EqualTo(1));
        Assert.That(statements[0], Does.Match("ADD COLUMN \"rights\" int4\\s*,"));
        Assert.That(statements[0], Does.Match("ADD COLUMN \"mask\" int4"));
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_WideEnumColumnsAreBigint_KeepsThemBigint(bool nullableProperties) {
        List<string> statements = [];
        Mock<IDBClient> client = PostgresCatalogClient.Create("wideenumentity", statements,
                                                              ("id", "bigint", false),
                                                              ("name", "character varying", true),
                                                              ("rights", "bigint", false),
                                                              ("mask", "bigint", false));

        if (nullableProperties)
            await Update<NullableWideEnumEntity>(client.Object, true);
        else
            await Update<WideEnumEntity>(client.Object, true);

        Assert.That(statements, Has.Count.EqualTo(1));
        Assert.That(statements[0], Does.Match("ALTER COLUMN \"rights\" TYPE int8"));
        Assert.That(statements[0], Does.Match("ALTER COLUMN \"mask\" TYPE int8"));
    }
}
