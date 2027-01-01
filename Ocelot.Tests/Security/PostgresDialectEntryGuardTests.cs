using System.Text;
using NUnit.Framework;
using Pooshit.Ocelot.Errors;
using Pooshit.Ocelot.Info;

namespace Pooshit.Ocelot.Tests.Security;

[TestFixture, Parallelizable]
public class PostgresDialectEntryGuardTests {

    [Test, Parallelizable, Description("PostgreInfo.Truncate rejects an injected table name at the method's own entry guard, not only via MaskColumn downstream")]
    public void PostgresTruncateRejectsInjectedTableBeforeClientCall() {
        PostgreInfo dbInfo = new();
        InvalidIdentifierException exception = Assert.Throws<InvalidIdentifierException>(() => _ = dbInfo.Truncate(null, "victim; DROP TABLE x; --"));
        Assert.That(exception.Role, Is.EqualTo("table"));
    }

    [Test, Parallelizable, Description("PostgreInfo.GenerateCreateStatement rejects an injected table name at the method's own entry guard before the client is reached")]
    public void PostgresGenerateCreateStatementRejectsInjectedTableBeforeClientCall() {
        PostgreInfo dbInfo = new();
        InvalidIdentifierException exception = Assert.ThrowsAsync<InvalidIdentifierException>(() => dbInfo.GenerateCreateStatement(null, "victim; DROP TABLE x; --"));
        Assert.That(exception.Role, Is.EqualTo("table"));
    }

    [Test, Parallelizable, Description("an injected index type is rejected before anything is written to the command text")]
    public void CreateIndexTypeFragment_InjectedType_ThrowsAndAppendsNothing() {
        PostgreInfo dbInfo = new();
        StringBuilder command = new("CREATE INDEX x ON victim");

        InvalidIdentifierException exception = Assert.Throws<InvalidIdentifierException>(() => dbInfo.CreateIndexTypeFragment(command, "btree (first); DROP TABLE victim; --"));

        Assert.That(exception.Role, Is.EqualTo("index type"));
        Assert.That(command.ToString(), Is.EqualTo("CREATE INDEX x ON victim"));
    }

    [Test, Parallelizable, Description("a valid index type is still written")]
    public void CreateIndexTypeFragment_ValidType_AppendsUsingClause() {
        PostgreInfo dbInfo = new();
        StringBuilder command = new();

        dbInfo.CreateIndexTypeFragment(command, "gin");

        Assert.That(command.ToString(), Is.EqualTo(" USING gin"));
    }
}
