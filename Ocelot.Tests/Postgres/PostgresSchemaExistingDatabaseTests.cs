using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using ViewDescriptor = Pooshit.Ocelot.Entities.Schema.ViewDescriptor;
using Pooshit.Ocelot.Errors;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresSchemaExistingDatabaseTests {
    const string Table = "schemasinglechangeentity";

    static async Task Update<T>(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<T>();
        else
            await new SchemaService(client).CreateOrUpdateSchema<T>();
    }

    static Task<object> ConstraintCount(IDBClient client, string name) => client.ScalarAsync("SELECT count(*) FROM pg_constraint WHERE conname = @1", name);

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_NoAutoIncrementInTable_AltersColumn(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update<SchemaSingleChangeEntity>(client, entityStack);
        await client.NonQueryAsync($"ALTER TABLE {Table} ALTER COLUMN id DROP DEFAULT");

        StatementException failure = Assert.ThrowsAsync<StatementException>(() => Update<SchemaSingleChangeEntity>(client, entityStack));

        Assert.That(failure.Message, Does.Contain("ALTER COLUMN \"id\" TYPE serial8"));
    }

    [Test, Parallelizable]
    public async Task UpdateSchema_HandMadeLowerCaseConstraint_DropsItOnce() {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update<SchemaSingleChangeEntity>(client, false);
        await client.NonQueryAsync($"ALTER TABLE {Table} ADD CONSTRAINT a$b UNIQUE (label)");
        Assert.That(await ConstraintCount(client, "a$b"), Is.EqualTo(1L));

        await Update<SchemaSingleChangeEntity>(client, false);
        using PostgresSchemaObserver observer = new(database.ConnectionString);
        await Update<SchemaSingleChangeEntity>(client, false);

        Assert.That(await ConstraintCount(client, "a$b"), Is.EqualTo(0L));
        Assert.That(observer.Statements, Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_HandMadeMixedCaseConstraintWithForeignKey_IssuesNoStatement(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update<SchemaSingleChangeEntity>(client, entityStack);
        await client.NonQueryAsync($"ALTER TABLE {Table} ADD CONSTRAINT \"UQ_Mixed\" UNIQUE (label)");
        await client.NonQueryAsync($"CREATE TABLE referencing (label character varying REFERENCES {Table} (label))");
        using PostgresSchemaObserver observer = new(database.ConnectionString);

        await Update<SchemaSingleChangeEntity>(client, entityStack);

        Assert.That(observer.Statements, Is.Empty);
        Assert.That(await ConstraintCount(client, "UQ_Mixed"), Is.EqualTo(1L));
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_HandMadeMixedCaseIndexWithPrefix_IssuesNoStatement(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update<SchemaSingleChangeEntity>(client, entityStack);
        await client.NonQueryAsync($"CREATE INDEX \"idx_{Table}_Mixed\" ON {Table} (label)");
        using PostgresSchemaObserver observer = new(database.ConnectionString);

        await Update<SchemaSingleChangeEntity>(client, entityStack);

        Assert.That(observer.Statements, Is.Empty);
    }

    [Test, Parallelizable]
    public async Task GetSchema_TableWithQuotedMixedCaseName_FindsItByExactName() {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await client.NonQueryAsync("CREATE TABLE \"MixedTable\" (id int4)");
        SchemaService service = new(client);

        TableSchema schema = (TableSchema)await service.GetSchema("MixedTable");

        Assert.That(await service.ExistsSchema("MixedTable"), Is.True);
        Assert.That(await service.GetSchemaType("MixedTable"), Is.EqualTo(SchemaType.Table));
        Assert.That(schema.Columns.Select(c => c.Name), Is.EqualTo(new[] { "id" }));
    }

    [Test, Parallelizable]
    public async Task GetSchema_FoldedAndQuotedTableOfSameName_ReadsTheTableRemoveSchemaDrops() {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await client.NonQueryAsync("CREATE TABLE \"MixedTable\" (quoted int4)");
        await client.NonQueryAsync("CREATE TABLE MixedTable (folded int4)");
        SchemaService service = new(client);

        TableSchema schema = (TableSchema)await service.GetSchema("MixedTable");
        await service.RemoveSchema("MixedTable");
        TableSchema remaining = (TableSchema)await service.GetSchema("MixedTable");

        Assert.That(schema.Columns.Select(c => c.Name), Is.EqualTo(new[] { "quoted" }));
        Assert.That(remaining.Columns.Select(c => c.Name), Is.EqualTo(new[] { "folded" }));
    }

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_BigintColumnForStringProperty_AltersColumn(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update<SchemaSingleChangeEntity>(client, entityStack);
        await client.NonQueryAsync($"ALTER TABLE {Table} ALTER COLUMN second TYPE bigint USING NULL");

        await Update<SchemaSingleChangeEntity>(client, entityStack);

        Assert.That(await client.ScalarAsync($"SELECT data_type::text FROM information_schema.columns WHERE table_name = '{Table}' AND column_name = 'second'"),
                    Is.EqualTo("character varying"));
    }

    [Test, Parallelizable]
    public async Task IsViewUnchanged_UnreadableDefinitionWithoutFingerprint_ReturnsFalse() {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await client.NonQueryAsync("CREATE VIEW stableview AS SELECT 2 AS first");
        ViewDescriptor view = (ViewDescriptor)client.DBInfo.GetSchema(client, "stableview");
        Assert.That(client.DBInfo.IsViewUnchanged(client, view, "CREATE VIEW stableview AS SELECT 2 AS first"), Is.True);

        bool unchanged = client.DBInfo.IsViewUnchanged(client, view, "-- header\nCREATE VIEW stableview AS SELECT 2 AS first");

        Assert.That(unchanged, Is.False);
    }

    [TestCase(null)]
    [TestCase("written by somebody else")]
    [Parallelizable]
    public async Task UpdateSchema_ViewWithoutFingerprintMatchingDefinition_KeepsViewAndDependants(string comment) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await client.NonQueryAsync("CREATE VIEW stableview AS SELECT 2 AS first, 3 AS second");
        await client.NonQueryAsync("CREATE VIEW dependant AS SELECT first FROM stableview");
        if (comment != null)
            await client.NonQueryAsync($"COMMENT ON VIEW stableview IS '{comment}'");
        using PostgresSchemaObserver observer = new(database.ConnectionString);

        new EntityManager(client).UpdateSchema<StableView>();

        Assert.That(observer.Statements, Is.Empty);
        Assert.That(await client.ScalarAsync("SELECT first FROM dependant"), Is.EqualTo(2));
    }

    [Test, Parallelizable]
    public async Task UpdateSchema_ViewWithOtherFingerprint_RecreatesView() {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await client.NonQueryAsync("CREATE VIEW stableview AS SELECT 2 AS first, 3 AS second");
        await client.NonQueryAsync("COMMENT ON VIEW stableview IS 'ocelot:other'");
        using PostgresSchemaObserver observer = new(database.ConnectionString);

        new EntityManager(client).UpdateSchema<StableView>();

        Assert.That(observer.Statements.Select(s => s.Split(':')[0]), Is.EqualTo(new[] { "DROP VIEW", "CREATE VIEW", "COMMENT" }));
    }

    [Test, Parallelizable]
    public async Task UpdateSchema_MaterializedViewMissing_CreatesIt() {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();

        new EntityManager(client).UpdateSchema<MaterializedView>();

        Assert.That(await client.ScalarAsync("SELECT first FROM materializedview"), Is.EqualTo(2));
    }
}
