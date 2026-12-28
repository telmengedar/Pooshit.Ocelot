using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.CustomTypes;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Entities.Operations.Tables;
using Pooshit.Ocelot.Extensions;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tests.Models;

namespace Pooshit.Ocelot.Tests.Postgres;

/// <summary>
/// only used for local tests to test against a real postgres
/// deactivated in repository
/// </summary>
[TestFixture, Parallelizable]
public class PostgresLocalTests {

    [Test]
    public async Task BigInteger() {
        
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        EntityManager entitymanager = new(dbclient);

        BigIntData entity = new() {
                                      Data = System.Numerics.BigInteger.Parse("92347657832742983982365723472321")
                                  };
        SchemaService schemaService = new(dbclient);
        await schemaService.CreateOrUpdateSchema<BigIntData>();

        PreparedOperation insertoperation = entitymanager.Insert<BigIntData>()
                                                         .Columns(d => d.Data)
                                                         .Prepare();

        await insertoperation.ExecuteAsync(entity.Data);

        BigIntData loadedData = await entitymanager.Load<BigIntData>()
                                                   .ExecuteEntityAsync();

        Assert.NotNull(loadedData);
        Assert.AreEqual(entity.Data, loadedData.Data);
    }

    [Test]
    public async Task BigIntegerRange() {
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        EntityManager entitymanager = new(dbclient);

        BigIntData entity = new() {
                                      Range = new Range<BigInteger>(new BigInteger(5), new BigInteger(120)) {
                                                                                                                LowerInclusive = true,
                                                                                                                UpperInclusive = false
                                                                                                            }
                                  };
        SchemaService schemaService = new(dbclient);
        await schemaService.CreateOrUpdateSchema<BigIntData>();
            
        await entitymanager.Truncate<BigIntData>();
            
        PreparedOperation insertoperation = entitymanager.Insert<BigIntData>()
                                                         .Columns(d=>d.Data, d => d.Range)
                                                         .Prepare();

        await insertoperation.ExecuteAsync(0, entity.Range);
        await insertoperation.ExecuteAsync(0, new Range<BigInteger>(6, 9));

        BigIntData[] loadedData = (await entitymanager.Load<BigIntData>()
                                                      .Where(d=>d.Range.Contains(11m))
                                                      .ExecuteEntitiesAsync().ToArray());

        Assert.AreEqual(1, loadedData.Length);
            
        Assert.NotNull(loadedData);
        Assert.AreEqual(entity.Range.Lower, loadedData[0].Range.Lower);
        Assert.AreEqual(entity.Range.Upper, loadedData[0].Range.Upper);
        Assert.AreEqual(entity.Range.LowerInclusive, loadedData[0].Range.LowerInclusive);
        Assert.AreEqual(entity.Range.UpperInclusive, loadedData[0].Range.UpperInclusive);

    }

    [Test, Parallelizable]
    public async Task Load_BigIntegerRangeBeyondDecimal_ReturnsStoredBounds() {
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        EntityManager entitymanager = new(dbclient);
        BigInteger lower = System.Numerics.BigInteger.Parse("123456789012345678901234567890123456789");
        await new SchemaService(dbclient).CreateOrUpdateSchema<BigIntData>();
        await entitymanager.Insert<BigIntData>()
                           .Columns(d => d.Data, d => d.Range)
                           .ExecuteAsync(0, new Range<BigInteger>(lower, lower + 10) { UpperInclusive = false });

        BigIntData asynchronous = (await entitymanager.Load<BigIntData>().ExecuteEntitiesAsync().ToArray()).Single();
        BigIntData synchronous = entitymanager.Load<BigIntData>().ExecuteEntities().Single();

        foreach (Range<BigInteger> range in new[] { asynchronous.Range, synchronous.Range }) {
            Assert.That(range.Lower, Is.EqualTo(lower));
            Assert.That(range.Upper, Is.EqualTo(lower + 10));
            Assert.That(range.LowerInclusive, Is.True);
            Assert.That(range.UpperInclusive, Is.False);
        }
    }

    [TestCase("(,5]"), TestCase("[5,)"), TestCase("(,)"), TestCase("empty"), Parallelizable]
    public async Task Load_UnboundedOrEmptyNumericRange_LeavesRangeNull(string range) {
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        EntityManager entitymanager = new(dbclient);
        await new SchemaService(dbclient).CreateOrUpdateSchema<BigIntData>();
        await dbclient.NonQueryAsync($"INSERT INTO bigintdata (data, range) VALUES (7, '{range}')");

        BigIntData asynchronous = (await entitymanager.Load<BigIntData>().ExecuteEntitiesAsync().ToArray()).Single();
        BigIntData synchronous = entitymanager.Load<BigIntData>().ExecuteEntities().Single();

        Assert.That(asynchronous.Data, Is.EqualTo(new BigInteger(7)));
        Assert.That(asynchronous.Range, Is.Null);
        Assert.That(synchronous.Range, Is.Null);
    }

    [Test]
    public async Task GenerateCreateStatement_AgainstRealPostgres_GeneratedDdlExecutesSuccessfully() {
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        SchemaService schemaService = new(dbclient);
        await schemaService.CreateOrUpdateSchema<BigIntData>();

        string statement = await dbclient.DBInfo.GenerateCreateStatement(dbclient, "bigintdata");

        using Transaction transaction = dbclient.Transaction();
        await dbclient.NonQueryAsync(transaction, "DROP TABLE bigintdata");
        await dbclient.NonQueryAsync(transaction, statement);
        transaction.Rollback();

        Assert.Pass();
    }

    [Test, Parallelizable]
    public async Task LoadArrayPrepared() {
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        EntityManager entitymanager = new(dbclient);

        string[] terms = ["motherfucker", "retard", "asshole", "bitch", "fuck"];
        await FillDictionary(entitymanager, terms);
        Word[] result = await entitymanager.Load<Word>()
                                           .Where(w => w.Text.In(DBParameter<string[]>.Value))
                                           .Prepare()
                                           .ExecuteEntitiesAsync([terms]).ToArray();
        Assert.AreEqual(5, result.Length);
    }

    [Test, Parallelizable]
    public async Task LoadArrayUnprepared() {
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        EntityManager entitymanager = new(dbclient);

        string[] terms = ["motherfucker", "retard", "asshole", "bitch", "fuck"];
        await FillDictionary(entitymanager, terms);
        Word[] result = await entitymanager.Load<Word>()
                                           .Where(w => w.Text.In(DBParameter<string[]>.Value))
                                           .ExecuteEntitiesAsync([terms]).ToArray();
        Assert.AreEqual(5, result.Length);
    }

    [Test, Parallelizable]
    public async Task LoadArrayUnpreparedNewArray() {
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        EntityManager entitymanager = new(dbclient);
        await FillDictionary(entitymanager, ["motherfucker", "retard", "asshole", "bitch", "fuck"]);

        Word[] result = await entitymanager.Load<Word>()
                                           .Where(w => w.Text.In(new[] { "motherfucker", "retard", "asshole", "bitch", "fuck" }))
                                           .ExecuteEntitiesAsync().ToArray();
        Assert.AreEqual(5, result.Length);
    }

    [Test, Parallelizable]
    public async Task LoadArrayWithoutParameterPrepared() {
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        EntityManager entitymanager = new(dbclient);

        string[] terms = ["motherfucker", "retard", "asshole", "bitch", "fuck"];
        await FillDictionary(entitymanager, terms);
        Word[] result = await entitymanager.Load<Word>()
                                           .Where(w => w.Text.In(terms))
                                           .Prepare()
                                           .ExecuteEntitiesAsync().ToArray();
        Assert.AreEqual(5, result.Length);
    }

    [Test, Parallelizable]
    public async Task LoadArrayWithoutParameterUnprepared() {
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        EntityManager entitymanager = new(dbclient);

        string[] terms = ["motherfucker", "retard", "asshole", "bitch", "fuck"];
        await FillDictionary(entitymanager, terms);
        Word[] result = await entitymanager.Load<Word>()
                                           .Where(w => w.Text.In(terms))
                                           .ExecuteEntitiesAsync().ToArray();
        Assert.AreEqual(5, result.Length);
    }

    [Test, Parallelizable]
    public async Task LoadNotInArrayPrepared() {
        using PostgresTestDatabase database = new();
        IDBClient dbclient = database.CreateClient();
        EntityManager entitymanager = new(dbclient);

        string[] terms = ["motherfucker", "retard", "asshole", "bitch", "fuck"];
        await FillDictionary(entitymanager, terms);
        Word[] result = await entitymanager.Load<Word>()
                                           .Where(w => !w.Text.In(DBParameter<string[]>.Value))
                                           .Limit(10)
                                           .ExecuteEntitiesAsync([terms]).ToArray();
        Assert.AreEqual(10, result.Length);
        Assert.That(result.Select(w => w.Text), Has.None.Matches<string>(text => terms.Contains(text)));
    }

    [Test, Parallelizable]
    public async Task TransferDoesntHang() {
        using PostgresTestDatabase database = new();

        IEntityManager sourceDatabase=new EntityManager(ClientFactory.Create(new SqliteConnection("Data Source=:memory:"), new SQLiteInfo()));
        sourceDatabase.Create<ValueModel>();
            
        IDBClient targetClient = database.CreateClient();
        IEntityManager targetDatabase = new EntityManager(targetClient);

        if (targetDatabase.Exists("valuemodel"))
            targetDatabase.Drop<ValueModel>();

        targetDatabase.Create<ValueModel>();
        await targetDatabase.Truncate<ValueModel>();

        PreparedOperation insert=sourceDatabase.Insert<ValueModel>().Columns(v => v.Integer).Prepare();
        for (int i = 0; i < 800; ++i)
            await insert.ExecuteAsync(i);

        long objectCount = sourceDatabase.LoadData("valuemodel").Columns(DataField.Raw("COUNT(*)")).ExecuteScalar<long>();
            
        List<object> parameters = new();

        PreparedOperation insertOperation=null;
        int offset = 0;
        while (offset<objectCount) {
            using IDataReader reader = await sourceDatabase.LoadData("valuemodel").Offset(offset).Limit(500).ExecuteReaderAsync();
            if (insertOperation == null) {
                List<string> columns = new();
                for (int i = 0; i < reader.FieldCount; ++i)
                    columns.Add(reader.GetName(i));

                insertOperation = targetDatabase.InsertData("valuemodel").Columns(columns.ToArray()).Prepare();
            }

            while (reader.Read()) {
                parameters.Clear();
                for (int i = 0; i < reader.FieldCount; ++i)
                    parameters.Add(reader.GetValue(i));
                await insertOperation.ExecuteAsync(parameters.ToArray());
            }

            offset += 500;
        }

        Assert.Pass();
    }

    static async Task FillDictionary(EntityManager entitymanager, string[] terms) {
        entitymanager.Create<Word>();
        PreparedOperation insert = entitymanager.Insert<Word>()
                                                .Columns(w => w.LanguageId, w => w.Text, w => w.Class, w => w.Flags)
                                                .Prepare();
        foreach (string text in terms.Concat(Enumerable.Range(0, 10).Select(i => $"word{i}")))
            await insert.ExecuteAsync(1L, text, 0, 0);
    }
}