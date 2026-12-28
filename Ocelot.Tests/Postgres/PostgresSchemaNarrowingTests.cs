using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresSchemaNarrowingTests {
    const string Table = "rangeexceedingentity";

    static async Task Update(IDBClient client, bool entityStack) {
        if (entityStack)
            new EntityManager(client).UpdateSchema<RangeExceedingEntity>();
        else
            await new SchemaService(client).CreateOrUpdateSchema<RangeExceedingEntity>();
    }

    static async Task AlterColumns(IDBClient client, params (string Column, string Type)[] columns) {
        foreach ((string column, string type) in columns)
            await client.NonQueryAsync($"ALTER TABLE {Table} ALTER COLUMN {column} TYPE {type}");
    }

    static Task InsertRow(IDBClient client, string count, string total, string rights) {
        return client.NonQueryAsync($"INSERT INTO {Table} (count, optional, port, letter, total, rights, mask, plain, big, level) VALUES ({count}, 1, 1, 65, {total}, {rights}, 0, 1, 1, 0)");
    }

    static Task<object> ColumnTypes(IDBClient client) => client.ScalarAsync($"SELECT string_agg(column_name || ' ' || data_type, ', ' ORDER BY column_name) FROM information_schema.columns WHERE table_name = '{Table}'");

    static Task<object> ColumnType(IDBClient client, string column) => client.ScalarAsync($"SELECT data_type::text FROM information_schema.columns WHERE table_name = '{Table}' AND column_name = '{column}'");

    [TestCase(false)]
    [TestCase(true)]
    [Parallelizable]
    public async Task UpdateSchema_WiderIntegerColumnForModelExceedingMappedType_IssuesNoStatement(bool entityStack) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update(client, entityStack);
        await AlterColumns(client, ("count", "bigint"), ("optional", "bigint"), ("port", "integer"), ("letter", "bigint"), ("rights", "bigint"), ("mask", "bigint"));
        await InsertRow(client, "4000000000", "1", "1099511627776");
        using PostgresSchemaObserver observer = new(database.ConnectionString);

        await Update(client, entityStack);
        await Update(client, entityStack);

        Assert.That(observer.Statements, Is.Empty);
        Assert.That(await ColumnTypes(client), Is.EqualTo("big bigint, count bigint, id bigint, letter bigint, level integer, mask bigint, optional bigint, plain integer, port integer, rights bigint, total bigint"));
        Assert.That(await client.ScalarAsync($"SELECT count(*) FROM {Table} WHERE count = 4000000000 AND rights = 1099511627776"), Is.EqualTo(1L));
    }

    [TestCase(false, "numeric", "integer")]
    [TestCase(true, "numeric", "bigint")]
    [TestCase(false, "numeric(3,0)", "integer")]
    [TestCase(true, "numeric(3,0)", "bigint")]
    [TestCase(false, "numeric(12,2)", "integer")]
    [TestCase(true, "numeric(12,2)", "bigint")]
    [Parallelizable]
    public async Task UpdateSchema_NumericColumn_AltersColumnToMappedType(bool entityStack, string numericType, string wideEnumType) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update(client, entityStack);
        await AlterColumns(client, ("count", numericType), ("optional", numericType), ("port", numericType), ("letter", numericType), ("total", numericType), ("rights", numericType), ("mask", numericType), ("big", numericType));
        await InsertRow(client, "1", "1", "1");

        await Update(client, entityStack);

        Assert.That(await ColumnTypes(client), Is.EqualTo($"big bigint, count integer, id bigint, letter smallint, level integer, mask {wideEnumType}, optional integer, plain integer, port smallint, rights {wideEnumType}, total bigint"));
        Assert.That(new EntityManager(client).Load<RangeExceedingEntity>().ExecuteEntity().Letter, Is.EqualTo('A'));
    }

    [TestCase(false, "integer")]
    [TestCase(true, "bigint")]
    [Parallelizable]
    public async Task UpdateSchema_ColumnNarrowerThanMappedType_WidensColumn(bool entityStack, string wideEnumType) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update(client, entityStack);
        await AlterColumns(client, ("count", "smallint"), ("total", "integer"), ("rights", "smallint"));

        await Update(client, entityStack);

        Assert.That(await ColumnTypes(client), Is.EqualTo($"big bigint, count integer, id bigint, letter smallint, level integer, mask integer, optional integer, plain integer, port smallint, rights {wideEnumType}, total bigint"));
    }

    [TestCase(false, "plain")]
    [TestCase(true, "plain")]
    [TestCase(false, "level")]
    [TestCase(true, "level")]
    [Parallelizable]
    public async Task UpdateSchema_WiderColumnForModelFittingMappedType_AltersColumn(bool entityStack, string column) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update(client, entityStack);
        await AlterColumns(client, (column, "bigint"));

        await Update(client, entityStack);

        Assert.That(await ColumnType(client, column), Is.EqualTo("integer"));
    }

    [TestCase("count", "bigint", "int2", "smallint")]
    [TestCase("port", "bigint", "int4", "integer")]
    [TestCase("rights", "bigint", "int2", "smallint")]
    [TestCase("count", "bigint", "character varying", "character varying")]
    [Parallelizable]
    public async Task UpdateSchema_GeneratedSchemaWithTypeSetByCaller_AltersColumn(string column, string existingType, string requestedType, string expectedType) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update(client, false);
        await AlterColumns(client, (column, existingType));
        TableSchema schema = (TableSchema)new SchemaCreator().Create<RangeExceedingEntity>(client.DBInfo);
        schema.Columns.Single(c => c.Name == column).Type = requestedType;

        await new SchemaService(client).UpdateSchema(Table, schema);

        Assert.That(await ColumnType(client, column), Is.EqualTo(expectedType));
    }

    [Test, Parallelizable]
    public async Task UpdateSchema_HandBuiltSchemaWithSmallerType_AltersColumn() {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await client.NonQueryAsync("CREATE TABLE handbuilt (value bigint)");
        TableSchema schema = new() {
            Name = "handbuilt",
            Columns = [new ColumnDescriptor("value", "int4")]
        };

        await new SchemaService(client).UpdateSchema("handbuilt", schema);

        Assert.That(await client.ScalarAsync("SELECT data_type::text FROM information_schema.columns WHERE table_name = 'handbuilt'"), Is.EqualTo("integer"));
    }
}
