using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Clients.Tables;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Entities.Operations.Tables;
using Pooshit.Ocelot.Extensions;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Models;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Operations;
using DataTable = Pooshit.Ocelot.Clients.Tables.DataTable;

namespace Pooshit.Ocelot.Tests;

[TestFixture, Parallelizable]
public class LoadDataOperationTests {

    [Test, Parallelizable]
    public void LoadWithCriterias() {
        IDBClient dbclient = TestData.CreateDatabaseAccess();
        EntityManager entitymanager = new(dbclient);

        entitymanager.CreateTable("testtable")
                     .Column("first")
                     .Column("last")
                     .Execute();

        Assert.IsTrue(entitymanager.Exists("testtable"));

        PreparedOperation insertoperation=entitymanager.InsertData("testtable")
                                                       .Columns("first", "last")
                                                       .Prepare();

        insertoperation.Execute("neubert", "sonne");
        insertoperation.Execute("newbert", "sonne");
        insertoperation.Execute("nawbert", "sonne");
        insertoperation.Execute("lisa", "bensch");
        insertoperation.Execute("herbert", "sonne");
        insertoperation.Execute("thomas", "bensch");

        DataTable data = entitymanager.LoadData("testtable")
                                      .Columns("first", "last")
                                      .Where( new OperationToken(DB.Column("last"), Operand.Equal, DB.Constant("sonne")))
                                      .Execute();

        Assert.AreEqual(4, data.Rows.Length);
        Assert.That(data.Rows.All(r => r["last"]?.ToString() == "sonne"));
        Assert.That(new[] {"neubert", "newbert", "nawbert", "herbert"}.SequenceEqual(data.Rows.Select(r => r["first"])));
    }
        
    [Test, Parallelizable]
    public void LoadOffsetAndLimit() {
        IDBClient dbclient = TestData.CreateDatabaseAccess();
        EntityManager entitymanager = new EntityManager(dbclient);

        entitymanager.CreateTable("testtable")
                     .Column("first")
                     .Column("last")
                     .Execute();

        Assert.IsTrue(entitymanager.Exists("testtable"));

        PreparedOperation insertoperation=entitymanager.InsertData("testtable")
                                                       .Columns("first", "last")
                                                       .Prepare();

        insertoperation.Execute("neubert", "sonne");
        insertoperation.Execute("newbert", "sonne");
        insertoperation.Execute("nawbert", "sonne");
        insertoperation.Execute("lisa", "bensch");
        insertoperation.Execute("herbert", "sonne");
        insertoperation.Execute("thomas", "bensch");

        DataTable data = entitymanager.LoadData("testtable")
                                      .Columns("first", "last")
                                      .Offset(3)
                                      .Limit(2)
                                      .Execute();

        Assert.AreEqual(2, data.Rows.Length);
        Assert.That(new[] {"lisa", "herbert"}.SequenceEqual(data.Rows.Select(r => r["first"])));
    }

    [Test, Parallelizable]
    public void LoadWithoutExplicitColumns() {
        IDBClient dbclient = TestData.CreateDatabaseAccess();
        EntityManager entitymanager = new EntityManager(dbclient);

        entitymanager.CreateTable("testtable")
                     .Column("first")
                     .Column("last")
                     .Execute();

        Assert.IsTrue(entitymanager.Exists("testtable"));

        PreparedOperation insertoperation=entitymanager.InsertData("testtable")
                                                       .Columns("first", "last")
                                                       .Prepare();

        insertoperation.Execute("neubert", "sonne");
        insertoperation.Execute("newbert", "sonne");
        insertoperation.Execute("nawbert", "sonne");
        insertoperation.Execute("lisa", "bensch");
        insertoperation.Execute("herbert", "sonne");
        insertoperation.Execute("thomas", "bensch");

        DataTable data = entitymanager.LoadData("testtable")
                                      .Offset(3)
                                      .Limit(2)
                                      .Execute();

        Assert.AreEqual(2, data.Rows.Length);
        Assert.That(new[] {"lisa", "herbert"}.SequenceEqual(data.Rows.Select(r => r["first"]))); 
    }

    static EntityManager CreateValues() {
        return CreateValues(TestData.CreateDatabaseAccess());
    }

    static EntityManager CreateValues(IDBClient dbclient) {
        EntityManager entitymanager = new(dbclient);
        entitymanager.UpdateSchema<ValueModel>();
        entitymanager.InsertEntities<ValueModel>().Execute(new ValueModel(1), new ValueModel(2), new ValueModel(3), new ValueModel(5), new ValueModel(6));
        return entitymanager;
    }

    static IDBClient CreateFileDatabaseAccess(string path) {
        return ClientFactory.Create(() => new SqliteConnection($"Data Source={path};Pooling=False"), new SQLiteInfo(), true);
    }

    static LoadDataOperation LoadByArrayParameter(EntityManager entitymanager) {
        return entitymanager.LoadData("valuemodel")
                            .Columns("integer")
                            .Where(DB.Predicate<ValueModel>(m => DBParameter<int[]>.Value.Contains(m.Integer) && m.Integer > 1 && m.Integer < DBParameter<int>.Value))
                            .Where(new OperationToken(DB.Column("integer"), Operand.NotEqual, DB.CustomFunction("max", DB.Constant(new[] {2, 3}))));
    }

    [Test, Parallelizable]
    public void ExecuteTypes_ArrayParameter_ReturnsMatchingRows() {
        int[] result = LoadByArrayParameter(CreateValues()).ExecuteTypes(r => r.GetValue<int>(0), new[] { 1, 2, 3, 4, 5, 6 }, 6).ToArray();

        Assert.That(result, Is.EqualTo(new[] { 2, 5 }));
    }

    [Test, Parallelizable]
    public async Task ExecuteTypesAsync_ArrayParameter_ReturnsMatchingRows() {
        int[] result = await LoadByArrayParameter(CreateValues()).ExecuteTypesAsync(r => r.GetValue<int>(0), new[] { 1, 2, 3, 4, 5, 6 }, 6).ToArray();

        Assert.That(result, Is.EqualTo(new[] { 2, 5 }));
    }

    [Test, Parallelizable]
    public void ExecuteTypes_ArrayParameterInTransaction_ReturnsUncommittedRow() {
        string path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"{Guid.NewGuid():N}.db");
        try {
            EntityManager entitymanager = CreateValues(CreateFileDatabaseAccess(path));
            using Transaction transaction = entitymanager.Transaction();
            entitymanager.InsertEntities<ValueModel>().Execute(transaction, new ValueModel(4));

            int[] result = LoadByArrayParameter(entitymanager).ExecuteTypes(transaction, r => r.GetValue<int>(0), new[] { 1, 2, 3, 4, 5, 6 }, 6).ToArray();

            Assert.That(result, Is.EqualTo(new[] { 2, 5, 4 }));
        }
        finally {
            File.Delete(path);
        }
    }

    [Test, Parallelizable]
    public async Task ExecuteTypesAsync_ArrayParameterInTransaction_ReturnsUncommittedRow() {
        string path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"{Guid.NewGuid():N}.db");
        try {
            EntityManager entitymanager = CreateValues(CreateFileDatabaseAccess(path));
            using Transaction transaction = entitymanager.Transaction();
            entitymanager.InsertEntities<ValueModel>().Execute(transaction, new ValueModel(4));

            int[] result = await LoadByArrayParameter(entitymanager).ExecuteTypesAsync(transaction, r => r.GetValue<int>(0), new[] { 1, 2, 3, 4, 5, 6 }, 6).ToArray();

            Assert.That(result, Is.EqualTo(new[] { 2, 5, 4 }));
        }
        finally {
            File.Delete(path);
        }
    }

    [Test, Parallelizable]
    public void ExecuteReader_ArrayParameter_ReturnsMatchingRows() {
        using IDataReader reader = LoadByArrayParameter(CreateValues()).ExecuteReader(new[] { 1, 2, 3, 4, 5, 6 }, 6);

        Assert.That(reader.Read(), Is.True);
        Assert.That(reader.GetInt32(0), Is.EqualTo(2));
        Assert.That(reader.Read(), Is.True);
        Assert.That(reader.GetInt32(0), Is.EqualTo(5));
        Assert.That(reader.Read(), Is.False);
    }

    [Test, Parallelizable]
    public void ExecuteEntities_ArrayParameterOnPreparedOperation_ReturnsMatchingRows() {
        PreparedLoadOperation operation = LoadByArrayParameter(CreateValues()).Prepare();

        ValueModel[] result = operation.ExecuteEntities<ValueModel>(new[] { 1, 2, 3, 4, 5, 6 }, 6).ToArray();

        Assert.That(result.Select(m => m.Integer), Is.EqualTo(new[] { 2, 5 }));
    }

    [Test, Parallelizable]
    public void Execute_ArrayParameter_ReturnsMatchingRows() {
        DataTable data = LoadByArrayParameter(CreateValues()).Execute(new[] { 1, 2, 3, 4, 5, 6 }, 6);

        Assert.That(data.Rows.Select(r => r["integer"]), Is.EqualTo(new[] { 2, 5 }));
    }

    [Test, Parallelizable]
    public async Task ExecuteAsync_ArrayParameter_ReturnsMatchingRows() {
        DataTable data = await LoadByArrayParameter(CreateValues()).ExecuteAsync(new[] { 1, 2, 3, 4, 5, 6 }, 6);

        Assert.That(data.Rows.Select(r => r["integer"]), Is.EqualTo(new[] { 2, 5 }));
    }

    [Test, Parallelizable]
    public void ExecuteScalar_ArrayParameter_ReturnsFirstMatchingValue() {
        int result = LoadByArrayParameter(CreateValues()).ExecuteScalar<int>(new[] { 1, 2, 3, 4, 5, 6 }, 6);

        Assert.That(result, Is.EqualTo(2));
    }

    [Test, Parallelizable]
    public async Task ExecuteScalarAsync_ArrayParameter_ReturnsFirstMatchingValue() {
        int result = await LoadByArrayParameter(CreateValues()).ExecuteScalarAsync<int>(new[] { 1, 2, 3, 4, 5, 6 }, 6);

        Assert.That(result, Is.EqualTo(2));
    }

    [Test, Parallelizable]
    public void ExecuteSet_ArrayParameter_ReturnsMatchingRows() {
        int[] result = LoadByArrayParameter(CreateValues()).ExecuteSet<int>(new[] { 1, 2, 3, 4, 5, 6 }, 6).ToArray();

        Assert.That(result, Is.EqualTo(new[] { 2, 5 }));
    }

    [Test, Parallelizable]
    public async Task ExecuteSetAsync_ArrayParameter_ReturnsMatchingRows() {
        int[] result = await LoadByArrayParameter(CreateValues()).ExecuteSetAsync<int>(new[] { 1, 2, 3, 4, 5, 6 }, 6).ToArray();

        Assert.That(result, Is.EqualTo(new[] { 2, 5 }));
    }
}
