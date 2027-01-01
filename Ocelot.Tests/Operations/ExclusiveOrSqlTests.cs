using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations.Expressions;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Operations;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class ExclusiveOrSqlTests {

    static string Render(Action<OperationPreparator> append) {
        OperationPreparator preparator = new();
        append(preparator);
        return preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText;
    }

    static string Criteria(IDBInfo dbinfo, Expression<Func<Operands, bool>> predicate) {
        return Render(p => CriteriaVisitor.GetCriteriaText(predicate, EntityDescriptor.Create, dbinfo, p));
    }

    static IEnumerable<TestCaseData> Dialects {
        get {
            yield return Dialect("SQLite", new SQLiteInfo(), "[a]", "^", "[b]");
            yield return Dialect("Postgres", new PostgreInfo(), "\"a\"", "#", "\"b\"");
            yield return Dialect("MySql", new MySQLInfo(), "`a`", "^", "`b`");
            yield return Dialect("MsSql", new MsSqlInfo(), "\"a\"", "^", "\"b\"");
        }
    }

    static TestCaseData Dialect(string name, IDBInfo dbinfo, string left, string term, string right) {
        return new TestCaseData(dbinfo, left, term, right).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(Dialects))]
    [Parallelizable]
    public void GetCriteriaText_ExclusiveOr_RendersDialectOperator(IDBInfo dbinfo, string left, string term, string right) {
        Assert.That(Criteria(dbinfo, r => (r.A ^ r.B) == 0), Is.EqualTo($"( {left} {term} {right} ) = @1"));
    }

    [TestCaseSource(nameof(Dialects))]
    [Parallelizable]
    public void ToSql_ExclusiveOrToken_RendersDialectOperator(IDBInfo dbinfo, string left, string term, string right) {
        OperationToken token = new(DB.Property<Operands>(r => r.A), Operand.ExclusiveOr, DB.Property<Operands>(r => r.B));

        string command = Render(p => token.ToSql(dbinfo, p, EntityDescriptor.Create, null));

        Assert.That(command, Is.EqualTo($"( {left} ) {term} ( {right} )"));
    }

    [Test, Parallelizable]
    public void ExecuteEntities_ExclusiveOrOnSqlite_Throws() {
        EntityManager entitymanager = new(TestData.CreateDatabaseAccess());
        entitymanager.Create<Operands>();

        Assert.That(() => entitymanager.Load<Operands>().Where(r => (r.A ^ r.B) == 0).ExecuteEntities(),
                    Throws.InstanceOf<SqliteException>().With.Message.Contains("unrecognized token"));
    }
}
