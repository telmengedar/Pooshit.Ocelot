using System;
using System.Linq;
using Moq;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tests.Models;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class UntypedJoinTests {
    static void Run(bool postgres, Action<IEntityManager> test) {
        using PostgresTestDatabase database = postgres ? new PostgresTestDatabase() : null;
        IEntityManager em = database == null ? TestData.CreateEntityManager() : new EntityManager(database.CreateClient());
        em.UpdateSchema<ValueModel>();
        em.UpdateSchema<JoinedDetail>();

        for (int i = 0; i < 10; ++i) {
            em.Insert<ValueModel>().Columns(v => v.Integer, v => v.String).Values(i, $"row-{i}").Execute();
            em.Insert<JoinedDetail>().Columns(d => d.Number, d => d.Reference).Values(i + 100, i).Execute();
        }

        test(em);
    }

    static int[] Rows(IEntityManager em, int[] outer, ILoadOperation joined) {
        return ((LoadOperation)joined).From(em.Load<ValueModel>(v => v.Integer).Where(v => v.Integer.In(outer))).ExecuteSet<int>().ToArray();
    }

    static IEntityManager CreateRenderer(IDBInfo info) {
        Mock<IDBClient> client = new();
        client.SetupGet(c => c.DBInfo).Returns(info);
        return new EntityManager(client.Object);
    }

    static string Render(ILoadOperation operation) {
        return ((LoadOperation)operation).Prepare().CommandText;
    }

    static IDBInfo[] Dialects() {
        return [new SQLiteInfo(), new PostgreInfo(), new MySQLInfo(), new MsSqlInfo()];
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public void Join_ParameterWithAlias_ReturnsOnlyMatchingJoinedRow(bool postgres) {
        Run(postgres, em => {
            ILoadOperation operation = em.Load(DB.Column("other", "integer"))
                .Join<ValueModel>(right => DB.Column("t", "integer").Int32 == right.Integer, "other");

            Assert.That(Rows(em, [3], operation), Is.EqualTo(new[] { 3 }));
        });
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public void LeftJoin_ParameterWithAlias_FiltersJoinedTableAndKeepsOuterRows(bool postgres) {
        Run(postgres, em => {
            ILoadOperation operation = em.Load(DB.Column("other", "integer"))
                .LeftJoin<ValueModel>(right => right.Integer == 7, "other");

            Assert.That(Rows(em, [1, 2], operation), Is.EqualTo(new[] { 7, 7 }));
        });
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public void Join_ParameterWithoutAlias_AddressesJoinedTable(bool postgres) {
        Run(postgres, em => {
            ILoadOperation operation = em.Load(DB.Column("joineddetail", "number"))
                .Join<JoinedDetail>(detail => detail.Reference == DB.Column("t", "integer").Int32);

            Assert.That(Rows(em, [3], operation), Is.EqualTo(new[] { 103 }));
        });
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public void LeftJoin_ParameterWithoutAlias_AddressesJoinedTable(bool postgres) {
        Run(postgres, em => {
            ILoadOperation operation = em.Load(DB.Column("valuemodel", "integer"))
                .LeftJoin<ValueModel>(right => right.Integer == 7);

            Assert.That(Rows(em, [1, 2], operation), Is.EqualTo(new[] { 7, 7 }));
        });
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public void Join_SeveralJoins_EachParameterAddressesItsOwnJoin(bool postgres) {
        Run(postgres, em => {
            ILoadOperation operation = em.Load(DB.Column("joineddetail", "number"))
                .Join<ValueModel>(first => first.Integer == DB.Column("t", "integer").Int32 + 1, "a")
                .LeftJoin<ValueModel>(second => second.Integer == DB.Column("a", "integer").Int32 + 1, "b")
                .Join<JoinedDetail>(detail => detail.Reference == DB.Column("b", "integer").Int32 + 1);

            Assert.That(Rows(em, [3], operation), Is.EqualTo(new[] { 106 }));
        });
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public void Join_SchemaQualifiedTableWithoutAlias_AddressesJoinedTable(bool postgres) {
        Run(postgres, em => {
            string schema = postgres ? "CREATE SCHEMA observed" : "ATTACH DATABASE ':memory:' AS observed";
            em.DBClient.NonQuery(schema);
            em.DBClient.NonQuery("CREATE TABLE observed.qualified (id INTEGER, name VARCHAR(16))");
            em.DBClient.NonQuery("INSERT INTO observed.qualified (id, name) VALUES (1, 'row-3'), (2, 'none')");

            ILoadOperation operation = em.Load(DB.Column("integer"))
                .Join<SchemaQualifiedEntity>(qualified => qualified.Name == "row-3");

            Assert.That(Rows(em, [3], operation), Is.EqualTo(new[] { 3 }));
        });
    }

    [TestCaseSource(nameof(Dialects)), Parallelizable]
    public void Join_ParameterWithAndWithoutAlias_RendersJoinedQualifier(IDBInfo info) {
        IEntityManager em = CreateRenderer(info);

        string sql = Render(em.Load(DB.Column("t", "integer"))
            .Join<ValueModel>(first => first.Integer == 1, "a")
            .LeftJoin<ValueModel>(second => second.Integer == 2, "b")
            .Join<JoinedDetail>(detail => detail.Reference == 3)
            .LeftJoin<SchemaQualifiedEntity>(qualified => qualified.Name == "x"));

        Assert.That(sql, Does.Contain($"AS a ON a.{info.MaskColumn("integer")} = "));
        Assert.That(sql, Does.Contain($"AS b ON b.{info.MaskColumn("integer")} = "));
        Assert.That(sql, Does.Contain($"INNER JOIN joineddetail ON joineddetail.{info.MaskColumn("reference")} = "));
        Assert.That(sql, Does.Contain($"LEFT JOIN observed.qualified ON observed.qualified.{info.MaskColumn("name")} = ").IgnoreCase);
    }
}
