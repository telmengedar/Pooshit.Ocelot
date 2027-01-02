using System.Collections.Generic;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Models;

namespace Pooshit.Ocelot.Tests.Sqlite;

[TestFixture, Parallelizable]
public class SqliteLoadResultTests {

    [Test, Parallelizable]
    public void ExecuteTypes_RowsChangedBeforeEnumeration_ReturnsRowsOfTheCall() {
        IDBClient client = TestData.CreateDatabaseAccess();
        client.NonQuery("CREATE TABLE valuemodel (\"integer\" integer)");
        client.NonQuery("INSERT INTO valuemodel VALUES (1), (2)");
        IEnumerable<int> result = new EntityManager(client).Load<ValueModel>(v => v.Integer).ExecuteTypes(r => r.GetValue<int>(0));

        client.NonQuery("INSERT INTO valuemodel VALUES (3)");

        Assert.That(result, Is.EquivalentTo(new[] { 1, 2 }));
    }
}
