using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Schema;
using Pooshit.Ocelot.Errors;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using SchemaCreator = Pooshit.Ocelot.Entities.Schema.SchemaCreator;

namespace Pooshit.Ocelot.Tests.Security;

[TestFixture, Parallelizable]
public class CreateIndicesGuardTests {

    static IDBClient CreateVictim() {
        IDBClient client = TestData.CreateDatabaseAccess();
        client.NonQuery("CREATE TABLE victim (first TEXT)");
        return client;
    }

    static long CountObjects(IDBClient client, string name) {
        return (long)client.Scalar("SELECT count(*) FROM sqlite_master WHERE name=@1", name);
    }

    [Test, Parallelizable, Description("an injected table name is rejected before the batch reaches the database")]
    public void CreateIndices_InjectedTableName_ThrowsAndExecutesNothing() {
        IDBClient client = CreateVictim();
        SchemaCreator creator = new(new EntityDescriptorCache());

        InvalidIdentifierException exception = Assert.Throws<InvalidIdentifierException>(() => creator.CreateIndices(client, "victim; CREATE TABLE pwned(x); --", [new IndexDescriptor("first", ["first"], null)]));

        Assert.That(exception.Role, Is.EqualTo("table"));
        Assert.That(CountObjects(client, "pwned"), Is.EqualTo(0));
    }

    [Test, Parallelizable, Description("an injected index name is rejected before the batch reaches the database")]
    public void CreateIndices_InjectedIndexName_ThrowsAndExecutesNothing() {
        IDBClient client = CreateVictim();
        SchemaCreator creator = new(new EntityDescriptorCache());

        InvalidIdentifierException exception = Assert.Throws<InvalidIdentifierException>(() => creator.CreateIndices(client, "victim", [new IndexDescriptor("x; CREATE TABLE pwned(x); --", ["first"], null)]));

        Assert.That(exception.Role, Is.EqualTo("index"));
        Assert.That(CountObjects(client, "pwned"), Is.EqualTo(0));
    }

    [Test, Parallelizable, Description("an invalid later index keeps the valid earlier ones from being created")]
    public void CreateIndices_InvalidSecondIndex_CreatesNoIndex() {
        IDBClient client = CreateVictim();
        SchemaCreator creator = new(new EntityDescriptorCache());

        Assert.Throws<InvalidIdentifierException>(() => creator.CreateIndices(client, "victim", [
            new IndexDescriptor("first", ["first"], null),
            new IndexDescriptor("bad name", ["first"], null)
        ]));

        Assert.That(CountObjects(client, "idx_victim_first"), Is.EqualTo(0));
    }

    [TestCase("first", "idx_victim_first")]
    [TestCase("1", "idx_victim_1")]
    [TestCase(null, "idx_victim_")]
    [Parallelizable]
    [Description("index names which compose to a valid identifier are still created")]
    public void CreateIndices_ComposedNameValid_CreatesIndex(string name, string expected) {
        IDBClient client = CreateVictim();
        SchemaCreator creator = new(new EntityDescriptorCache());

        creator.CreateIndices(client, "victim", [new IndexDescriptor(name, ["first"], null)]);

        Assert.That(CountObjects(client, expected), Is.EqualTo(1));
    }
}
