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

    static string Quoted(string name) => $"\"{name.Replace("\"", "\"\"")}\"";

    static async Task<(List<string> First, List<string> Later, long Remaining, bool BystanderExists)> UpdateWithForeignObject(bool entityStack, string creation, string catalogQuery, string name) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        await Update(client, entityStack);
        await client.NonQueryAsync("CREATE TABLE bystander(first int4)");
        await client.NonQueryAsync(creation);
        using PostgresSchemaObserver observer = new(database.ConnectionString);
        await Update(client, entityStack);
        List<string> first = observer.Statements;
        await Update(client, entityStack);
        return (first,
                observer.Statements.GetRange(first.Count, observer.Statements.Count - first.Count),
                (long)await client.ScalarAsync(catalogQuery, name),
                (bool)await client.ScalarAsync("SELECT to_regclass('bystander') IS NOT NULL"));
    }

    static Task<(List<string> First, List<string> Later, long Remaining, bool BystanderExists)> UpdateWithIndex(bool entityStack, string suffix) {
        string name = $"idx_schemaindexentity_{suffix}";
        return UpdateWithForeignObject(entityStack, $"CREATE INDEX {Quoted(name)} ON schemaindexentity (second)", "SELECT count(*) FROM pg_indexes WHERE indexname = @1", name);
    }

    static Task<(List<string> First, List<string> Later, long Remaining, bool BystanderExists)> UpdateWithConstraint(bool entityStack, string name) {
        return UpdateWithForeignObject(entityStack, $"ALTER TABLE schemaindexentity ADD CONSTRAINT {Quoted(name)} UNIQUE (second)", "SELECT count(*) FROM pg_constraint WHERE conname = @1", name);
    }

    static async Task<long> UpdateVictim(string modelName, params string[] setup) {
        using PostgresTestDatabase database = new();
        IDBClient client = database.CreateClient();
        foreach (string statement in setup)
            await client.NonQueryAsync(statement);
        TableSchema model = new() {
            Name = modelName,
            Columns = [new ColumnDescriptor("first") { Type = "int4" }]
        };
        await new SchemaService(client).UpdateSchema(modelName, model);
        return (long)await client.ScalarAsync("SELECT count(*) FROM pg_indexes WHERE tablename = 'victim'");
    }

    [TestCase("a$b")]
    [TestCase("\u00e4")]
    [TestCase("1a")]
    [Parallelizable]
    public async Task UpdateSchema_ObsoleteIndexWithIdentifierName_DropsIt(string suffix) {
        (List<string> first, List<string> later, long remaining, bool bystanderExists) = await UpdateWithIndex(false, suffix);

        Assert.That(first, Has.Count.EqualTo(1));
        Assert.That(remaining, Is.Zero);
        Assert.That(bystanderExists, Is.True);
        Assert.That(later, Is.Empty);
    }

    [TestCase("a$b")]
    [TestCase("\u00e4")]
    [TestCase("order")]
    [TestCase("_a")]
    [Parallelizable]
    public async Task UpdateSchema_ObsoleteConstraintWithIdentifierName_DropsIt(string name) {
        (List<string> first, List<string> later, long remaining, bool bystanderExists) = await UpdateWithConstraint(false, name);

        Assert.That(first, Has.Count.EqualTo(1));
        Assert.That(remaining, Is.Zero);
        Assert.That(bystanderExists, Is.True);
        Assert.That(later, Is.Empty);
    }

    [TestCase(false, "a;drop/**/table/**/bystander")]
    [TestCase(false, "a\";drop/**/table/**/bystander;--")]
    [TestCase(false, "a--b")]
    [TestCase(false, "a-b")]
    [TestCase(false, "a.b")]
    [TestCase(false, "a\"b")]
    [TestCase(false, "a ;drop table bystander")]
    [TestCase(false, "A")]
    [TestCase(false, "\u00c4")]
    [TestCase(true, "a;drop/**/table/**/bystander")]
    [Parallelizable]
    public async Task UpdateSchema_IndexWithNameItDoesNotDrop_LeavesItAlone(bool entityStack, string suffix) {
        (List<string> first, List<string> later, long remaining, bool bystanderExists) = await UpdateWithIndex(entityStack, suffix);

        Assert.That(first, Is.Empty);
        Assert.That(later, Is.Empty);
        Assert.That(remaining, Is.EqualTo(1));
        Assert.That(bystanderExists, Is.True);
    }

    [TestCase(false, "a;drop/**/table/**/bystander")]
    [TestCase(false, "a\";drop/**/table/**/bystander;--")]
    [TestCase(false, "a--b")]
    [TestCase(false, "a-b")]
    [TestCase(false, "a.b")]
    [TestCase(false, "a\"b")]
    [TestCase(false, "1a")]
    [TestCase(false, "a\n")]
    [TestCase(false, "a ;drop table bystander")]
    [TestCase(false, "A")]
    [TestCase(false, "\u00c4")]
    [TestCase(true, "a;drop/**/table/**/bystander")]
    [Parallelizable]
    public async Task UpdateSchema_ConstraintWithNameItDoesNotDrop_LeavesItAlone(bool entityStack, string name) {
        (List<string> first, List<string> later, long remaining, bool bystanderExists) = await UpdateWithConstraint(entityStack, name);

        Assert.That(first, Is.Empty);
        Assert.That(later, Is.Empty);
        Assert.That(remaining, Is.EqualTo(1));
        Assert.That(bystanderExists, Is.True);
    }

    [TestCase("a--b")]
    [TestCase("a;")]
    [TestCase("a/**/cascade")]
    [Parallelizable]
    public async Task UpdateSchema_ReferencedConstraintWithNameItDoesNotDrop_LeavesItAlone(string name) {
        long remaining = await UpdateVictim("victim",
                                            "CREATE TABLE victim(first int4)",
                                            $"ALTER TABLE victim ADD CONSTRAINT {Quoted(name)} UNIQUE (first)",
                                            "CREATE TABLE referencing(first int4 REFERENCES victim(first))");

        Assert.That(remaining, Is.EqualTo(1));
    }

    [TestCase("a.b")]
    [TestCase("a--b")]
    [TestCase("a;")]
    [Parallelizable]
    public async Task UpdateSchema_AttachedIndexWithNameItDoesNotDrop_LeavesItAlone(string suffix) {
        string index = Quoted($"idx_victim_{suffix}");

        long remaining = await UpdateVictim("victim",
                                            "CREATE TABLE parent(first int4) PARTITION BY LIST (first)",
                                            "CREATE TABLE victim PARTITION OF parent DEFAULT",
                                            $"CREATE INDEX {index} ON victim (first)",
                                            "CREATE INDEX parentindex ON ONLY parent (first)",
                                            $"ALTER INDEX parentindex ATTACH PARTITION {index}");

        Assert.That(remaining, Is.EqualTo(1));
    }

    [Test, Parallelizable]
    public async Task UpdateSchema_ObsoleteIndexOfMixedCaseModelTable_DropsIt() {
        long remaining = await UpdateVictim("VicTim",
                                            "CREATE TABLE victim(first int4)",
                                            "CREATE INDEX idx_victim_extra ON victim (first)");

        Assert.That(remaining, Is.Zero);
    }
}
