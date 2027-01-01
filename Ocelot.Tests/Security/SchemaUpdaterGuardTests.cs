using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Schema;
using Pooshit.Ocelot.Errors;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Models;

namespace Pooshit.Ocelot.Tests.Security;

[TestFixture, Parallelizable]
public class SchemaUpdaterGuardTests {

    [Test, Parallelizable, Description("a caller-built table descriptor cannot inject through its name on the recreate path")]
    public void Update_InjectedDescriptorName_ThrowsAndExecutesNothing() {
        IDBClient client = TestData.CreateDatabaseAccess();
        client.NonQuery("CREATE TABLE victim (first TEXT)");
        SchemaUpdater updater = new(new EntityDescriptorCache());
        TableDescriptor descriptor = new("victim RENAME TO moved; COMMIT; CREATE TABLE pwned(x); --") {
            Columns = [],
            Indices = [],
            Uniques = []
        };

        InvalidIdentifierException exception = Assert.Throws<InvalidIdentifierException>(() => updater.Update<ValueModel>(client, descriptor));

        Assert.That(exception.Role, Is.EqualTo("table"));
        Assert.That((long)client.Scalar("SELECT count(*) FROM sqlite_master WHERE name IN ('moved','pwned')"), Is.EqualTo(0));
    }
}
