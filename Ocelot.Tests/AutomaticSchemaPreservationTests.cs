using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Npgsql;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Attributes;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Entities.Schema;
using Pooshit.Ocelot.Errors;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Schemas;

namespace Pooshit.Ocelot.Tests;

[TestFixture(false, false), TestFixture(false, true), TestFixture(true, false), TestFixture(true, true)]
[Parallelizable(ParallelScope.All)]
public class AutomaticSchemaPreservationTests {
    readonly bool postgres;
    readonly bool service;

    public AutomaticSchemaPreservationTests(bool postgres, bool service) {
        this.postgres = postgres;
        this.service = service;
    }

    IDBClient CreateClient() {
        IDBClient target;
        if (postgres) {
            string connection = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION");
            if (string.IsNullOrEmpty(connection))
                Assert.Inconclusive("POSTGRES_CONNECTION not set; live PostgreSQL qualification required");
            target = ClientFactory.Create(() => new NpgsqlConnection(connection), new PostgreInfo(), true);
        }
        else
            target = ClientFactory.Create(new SqliteConnection("Data Source=:memory:"), new SQLiteInfo());
        IDBClient client = DispatchProxy.Create<IDBClient, CommandRecorder>();
        ((CommandRecorder)client).Target = target;
        return client;
    }

    static string TableName() => "preserve_" + Guid.NewGuid().ToString("N");

    // Fresh model types carry each test's unique table name through the public generic APIs.
    static Type Model(Type shape, string table) {
        AssemblyBuilder assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Preservation" + Guid.NewGuid().ToString("N")), AssemblyBuilderAccess.RunAndCollect);
        TypeBuilder builder = assembly.DefineDynamicModule("Models").DefineType("Model", TypeAttributes.Public, shape);
        builder.SetCustomAttribute(new CustomAttributeBuilder(typeof(TableAttribute).GetConstructor([typeof(string)]), [table]));
        return builder.CreateType();
    }

    async Task Update(IDBClient client, Type model, bool updateOnly = false) {
        object owner = service ? new SchemaService(client) : new EntityManager(client);
        string method = service ? (updateOnly ? "UpdateSchema" : "CreateOrUpdateSchema") : "UpdateSchema";
        MethodInfo update = owner.GetType().GetMethods().Single(m => m.Name == method && m.IsGenericMethodDefinition);
        try {
            object result = update.MakeGenericMethod(model).Invoke(owner, service ? new object[] { null } : null);
            if (result is Task task)
                await task;
        }
        catch (TargetInvocationException error) when (error.InnerException != null) {
            ExceptionDispatchInfo.Capture(error.InnerException).Throw();
            throw;
        }
    }

    static List<string> Commands(IDBClient client) => ((CommandRecorder)client).Commands;

    string[] Catalog(IDBClient client, string table) {
        if (postgres)
            return client.Query("SELECT pg_class.oid::text AS identity, relname, relkind::text AS kind FROM pg_class WHERE relname=@1 OR relname=@2 OR relname LIKE @3 ORDER BY relname", table, table + "_original", "idx_" + table + "%")
                .Rows.Select(r => $"{r["identity"]}|{r["relname"]}|{r["kind"]}").ToArray();
        return client.Query("SELECT type, name, rootpage, sql FROM sqlite_master WHERE tbl_name=@1 OR tbl_name=@2 ORDER BY name", table, table + "_original")
            .Rows.Select(r => $"{r["type"]}|{r["name"]}|{r["rootpage"]}|{r["sql"]}").ToArray();
    }

    string[] UnknownColumnMetadata(IDBClient client, string table) {
        if (postgres) {
            var column = client.Query("SELECT data_type, is_nullable, column_default FROM information_schema.columns WHERE table_name=@1 AND column_name='future'", table).Rows.Single();
            return [column["data_type"].ToString(), column["is_nullable"].ToString(), column["column_default"].ToString()];
        }
        var sqliteColumn = client.Query($"PRAGMA table_info({table})").Rows.Single(c => c["name"].ToString() == "future");
        return [sqliteColumn["type"].ToString(), sqliteColumn["notnull"].ToString(), sqliteColumn["dflt_value"].ToString()];
    }

    static void Drop(IDBClient client, string table) {
        client.NonQuery($"DROP TABLE IF EXISTS {table}");
        client.NonQuery($"DROP TABLE IF EXISTS {table}_original");
    }

    [Test]
    public async Task AutomaticSchemaUpdate_OlderPatchedModel_PreservesNewerColumnAndRows() {
        IDBClient client = CreateClient();
        string table = TableName();
        Type oldModel = Model(typeof(OldShape), table);
        Type newModel = Model(typeof(NewShape), table);
        try {
            await Update(client, oldModel);
            await Update(client, newModel);
            Assert.That(((TableSchema)await client.DBInfo.GetSchemaAsync(client, table)).Columns.Any(c => c.Name == "future"), Is.True);
            client.NonQuery($"INSERT INTO {table} (id, future) VALUES (1, @1), (2, NULL)", "future: sentinel 7'!\nsecond line");
            string[] before = Catalog(client, table);
            Commands(client).Clear();
            await Update(client, oldModel);
            await Update(client, oldModel, true);
            Assert.That(Commands(client), Is.Empty);
            Assert.That(Catalog(client, table), Is.EqualTo(before));
            await Update(client, newModel, true);
            var rows = client.Query($"SELECT id, future FROM {table} ORDER BY id").Rows;
            Assert.That(rows.Length, Is.EqualTo(2));
            Assert.That(rows[0]["future"], Is.EqualTo("future: sentinel 7'!\nsecond line"));
            Assert.That(rows[1]["future"], Is.EqualTo(DBNull.Value).Or.Null);
        }
        finally { Drop(client, table); }
    }

    void SeedMetadata(IDBClient client, string table) {
        client.NonQuery($"CREATE TABLE {table} (id {(postgres ? "bigint" : "INTEGER")} NOT NULL, future text DEFAULT 'future-default', UNIQUE(id, future))");
        client.NonQuery($"CREATE INDEX idx_{table}_future ON {table} (future, id)");
        client.NonQuery($"CREATE INDEX idx_{table}_known ON {table} (id)");
        client.NonQuery($"INSERT INTO {table} (id, future) VALUES (1, 'sentinel')");
    }

    [Test]
    public async Task AutomaticSchemaUpdate_UnknownColumnsAndOrdinaryAdd_PreservesExistingSchema() {
        IDBClient client = CreateClient();
        string table = TableName();
        try {
            SeedMetadata(client, table);
            string[] before = Catalog(client, table);
            TableSchema schemaBefore = (TableSchema)await client.DBInfo.GetSchemaAsync(client, table);
            string[] unknownMetadataBefore = UnknownColumnMetadata(client, table);
            Assert.That(unknownMetadataBefore[2], Does.Contain("future-default"));
            Commands(client).Clear();
            await Update(client, Model(typeof(AddShape), table));
            Assert.That(Commands(client).Count, Is.EqualTo(2));
            Assert.That(Commands(client).All(sql => sql.StartsWith("ALTER TABLE") && sql.Contains("ADD COLUMN")), Is.True);
            TableSchema after = (TableSchema)await client.DBInfo.GetSchemaAsync(client, table);
            Assert.That(after.Columns.Any(c => c.Name == "optional" && !c.NotNull), Is.True);
            Assert.That(after.Columns.Any(c => c.Name == "required" && c.NotNull), Is.True);
            Assert.That(UnknownColumnMetadata(client, table), Is.EqualTo(unknownMetadataBefore));
            ColumnDescriptor unknown = after.Columns.Single(c => c.Name == "future");
            ColumnDescriptor priorUnknown = schemaBefore.Columns.Single(c => c.Name == "future");
            Assert.That((unknown.Type, unknown.NotNull, unknown.DefaultValue), Is.EqualTo((priorUnknown.Type, priorUnknown.NotNull, priorUnknown.DefaultValue)));
            Assert.That(after.Index.Select(i => i.Name), Is.EquivalentTo(schemaBefore.Index.Select(i => i.Name)));
            Assert.That(after.Unique.Select(u => string.Join(",", u.Columns)), Is.EquivalentTo(schemaBefore.Unique.Select(u => string.Join(",", u.Columns))));
            if (postgres)
                Assert.That(Catalog(client, table), Is.EqualTo(before));
            var row = client.Query($"SELECT future, optional, required FROM {table}").Rows.Single();
            Assert.That(row["future"], Is.EqualTo("sentinel"));
            Assert.That(row["optional"], Is.EqualTo(DBNull.Value).Or.Null);
            Assert.That(row["required"], Is.EqualTo("added-default"));
            Assert.Catch(() => client.NonQuery($"INSERT INTO {table} (id, future) VALUES (1, 'sentinel')"));
            Commands(client).Clear();
            await Update(client, Model(typeof(AddShape), table), true);
            Assert.That(Commands(client), Is.Empty);
        }
        finally { Drop(client, table); }
    }

    [Test]
    public async Task AutomaticSchemaUpdate_UnknownColumnsOnly_LeavesMetadataUntouched() {
        IDBClient client = CreateClient();
        string table = TableName();
        try {
            SeedMetadata(client, table);
            string[] before = Catalog(client, table);
            Commands(client).Clear();
            await Update(client, Model(typeof(OldShape), table));
            await Update(client, Model(typeof(OldShape), table), true);
            Assert.That(Commands(client), Is.Empty);
            Assert.That(Catalog(client, table), Is.EqualTo(before));
            Assert.That(client.Query($"SELECT future FROM {table}").Rows.Single()["future"], Is.EqualTo("sentinel"));
            Assert.Catch(() => client.NonQuery($"INSERT INTO {table} (id, future) VALUES (1, 'sentinel')"));
        }
        finally { Drop(client, table); }
    }

    [Test]
    public async Task AutomaticSchemaUpdate_UnknownColumns_ExistingRequestedMetadataIsNotAChange() {
        IDBClient client = CreateClient();
        string table = TableName();
        try {
            client.NonQuery($"CREATE TABLE {table} (id {(postgres ? "bigint" : "INTEGER")} NOT NULL, future {(postgres ? "character varying" : "TEXT")}, extra text, UNIQUE(id, future))");
            client.NonQuery($"CREATE INDEX idx_{table}_ordered ON {table} (id, future)");
            string[] before = Catalog(client, table);
            Commands(client).Clear();
            await Update(client, Model(typeof(MetadataShape), table));
            Assert.That(Commands(client), Is.Empty);
            Assert.That(Catalog(client, table), Is.EqualTo(before));
        }
        finally { Drop(client, table); }
    }

    [TestCase(false), TestCase(true)]
    public async Task AutomaticSchemaUpdate_UnknownColumns_PreservesOmittedKnownColumnUnique(bool addColumns) {
        IDBClient client = CreateClient();
        string table = TableName();
        try {
            client.NonQuery($"CREATE TABLE {table} (id {(postgres ? "bigint" : "INTEGER")} UNIQUE NOT NULL, future text)");
            client.NonQuery($"INSERT INTO {table} VALUES (1, 'sentinel')");
            string[] before = Catalog(client, table);
            Assert.That(((TableSchema)await client.DBInfo.GetSchemaAsync(client, table)).Columns.Single(c => c.Name == "id").IsUnique, Is.True);
            Assert.Catch(() => client.NonQuery($"INSERT INTO {table} (id, future) VALUES (1, 'different')"));
            Commands(client).Clear();
            await Update(client, Model(addColumns ? typeof(AddShape) : typeof(OldShape), table));
            Assert.That(Commands(client).Count, Is.EqualTo(addColumns ? 2 : 0));
            if (!addColumns || postgres)
                Assert.That(Catalog(client, table), Is.EqualTo(before));
            Assert.That(client.Query($"SELECT future FROM {table}").Rows.Single()["future"], Is.EqualTo("sentinel"));
            Assert.Catch(() => client.NonQuery($"INSERT INTO {table} (id, future) VALUES (1, 'different')"));
        }
        finally { Drop(client, table); }
    }

    [Test]
    public void AutomaticSchemaUpdate_UnknownColumns_RefusesReorderedIndex() {
        IDBClient client = CreateClient();
        string table = TableName();
        try {
            client.NonQuery($"CREATE TABLE {table} (id {(postgres ? "bigint" : "INTEGER")} NOT NULL, future {(postgres ? "character varying" : "TEXT")}, extra text, UNIQUE(id, future))");
            client.NonQuery($"CREATE INDEX idx_{table}_ordered ON {table} (future, id)");
            string[] before = Catalog(client, table);
            Commands(client).Clear();
            Assert.ThrowsAsync<SchemaException>(async () => await Update(client, Model(typeof(MetadataShape), table)));
            Assert.That(Commands(client), Is.Empty);
            Assert.That(Catalog(client, table), Is.EqualTo(before));
        }
        finally { Drop(client, table); }
    }

    [TestCase(typeof(KnownUniqueShape)), TestCase(typeof(AlterShape)), TestCase(typeof(NullabilityShape)), TestCase(typeof(UniqueShape)), TestCase(typeof(PrimaryShape)), TestCase(typeof(IndexShape)), TestCase(typeof(CompositeUniqueShape)), TestCase(typeof(RequiredShape))]
    public void AutomaticSchemaUpdate_UnknownColumnsAndIncompatibleChange_RefusesBeforeDdl(Type shape) {
        IDBClient client = CreateClient();
        string table = TableName();
        try {
            SeedMetadata(client, table);
            client.NonQuery($"CREATE TABLE {table}_original (marker text)");
            client.NonQuery($"INSERT INTO {table}_original VALUES ('backup-sentinel')");
            string[] before = Catalog(client, table);
            Commands(client).Clear();
            SchemaException error = Assert.ThrowsAsync<SchemaException>(async () => await Update(client, Model(shape, table)));
            Assert.That(error.Message, Does.Contain(table).And.Contain("future").And.Contain("migration"));
            Assert.That(Commands(client), Is.Empty, "no partial ADD, backup cleanup or reconstruction is allowed");
            Assert.That(Catalog(client, table), Is.EqualTo(before));
            Assert.That(client.Query($"SELECT future FROM {table}").Rows.Single()["future"], Is.EqualTo("sentinel"));
            Assert.That(client.Query($"SELECT marker FROM {table}_original").Rows.Single()["marker"], Is.EqualTo("backup-sentinel"));
        }
        finally { Drop(client, table); }
    }

    [Test]
    public async Task SchemaService_DirectUpdateSchema_PreservesCallerTransaction() {
        if (!service)
            Assert.Ignore("Direct SchemaService transaction contract applies to the service stack");
        IDBClient client = CreateClient();
        string table = TableName();
        try {
            SeedMetadata(client, table);
            using Transaction transaction = client.Transaction();
            client.NonQuery(transaction, $"UPDATE {table} SET future='caller-write'");
            Commands(client).Clear();
            await new SchemaService(client).UpdateSchema(table, new TableSchema {
                Name = table,
                Columns = [new("id", postgres ? "bigint" : "INTEGER") { NotNull = true }, new("optional", postgres ? "character varying" : "TEXT")]
            }, transaction);
            Assert.That(Commands(client).Count, Is.EqualTo(1));
            Assert.That(client.Query(transaction, $"SELECT future, optional FROM {table}").Rows.Single()["future"], Is.EqualTo("caller-write"));
            Assert.ThrowsAsync<SchemaException>(async () => await new SchemaService(client).UpdateSchema(table, new TableSchema {
                Name = table,
                Columns = [new("id", postgres ? "character varying" : "TEXT"), new("partial", postgres ? "character varying" : "TEXT")]
            }, transaction));
            Assert.That(Commands(client).Count, Is.EqualTo(1));
            transaction.Commit();
            Assert.That(client.Query($"SELECT future FROM {table}").Rows.Single()["future"], Is.EqualTo("caller-write"));
        }
        finally { Drop(client, table); }
    }

    [Test]
    public void ExplicitAlterTableDrop_Postgres_RemainsExplicit() {
        if (!postgres)
            Assert.Ignore("Explicit DROP remains supported by the PostgreSQL dialect");
        IDBClient client = CreateClient();
        string table = TableName();
        try {
            SeedMetadata(client, table);
            new AlterTableOperation(client, table).Drop("future").Prepare().Execute();
            Assert.That(((TableDescriptor)client.DBInfo.GetSchema(client, table)).Columns.Any(c => c.Name == "future"), Is.False);
            Assert.That(client.Query($"SELECT id FROM {table}").Rows.Length, Is.EqualTo(1));
        }
        finally { Drop(client, table); }
    }

    public class OldShape {
        public long Id { get; set; }
    }

    public class NewShape : OldShape {
        public string Future { get; set; }
    }

    public class AddShape : OldShape {
        public string Optional { get; set; }

        [NotNull, DefaultValue("added-default")]
        public string Required { get; set; }
    }

    public class MetadataShape {
        [Index("ordered"), Unique("pair")]
        public long Id { get; set; }

        [Index("ordered"), Unique("pair")]
        public string Future { get; set; }
    }

    public class AlterShape {
        public string Id { get; set; }

        public string Partial { get; set; }
    }

    public class NullabilityShape {
        public long? Id { get; set; }

        public string Partial { get; set; }
    }

    public class KnownUniqueShape {
        [Unique]
        public long Id { get; set; }

        public string Partial { get; set; }
    }

    public class UniqueShape : OldShape {
        public string Partial { get; set; }

        [Unique]
        public string Added { get; set; }
    }

    public class PrimaryShape : OldShape {
        public string Partial { get; set; }

        [PrimaryKey]
        public long Added { get; set; }
    }

    public class IndexShape {
        [Index("known", "hash")]
        public long Id { get; set; }

        public string Partial { get; set; }
    }

    public class CompositeUniqueShape {
        [Unique("requested")]
        public long Id { get; set; }

        [Unique("requested")]
        public string Partial { get; set; }
    }

    public class RequiredShape : OldShape {
        public string Partial { get; set; }

        [NotNull]
        public string Required { get; set; }
    }
}

public class CommandRecorder : DispatchProxy {
    public IDBClient Target { get; set; }

    public List<string> Commands { get; } = [];

    protected override object Invoke(MethodInfo method, object[] arguments) {
        if (method.Name.StartsWith("NonQuery"))
            Commands.Add(arguments.OfType<string>().First());
        try {
            return method.Invoke(Target, arguments);
        }
        catch (TargetInvocationException error) when (error.InnerException != null) {
            ExceptionDispatchInfo.Capture(error.InnerException).Throw();
            throw;
        }
    }
}
