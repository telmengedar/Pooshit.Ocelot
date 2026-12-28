using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Info;

namespace Pooshit.Ocelot.Tests.Mocks;

/// <summary>
/// creates client mocks which answer postgres catalog queries for one table and record issued statements
/// </summary>
public static class PostgresCatalogClient {

    /// <summary>
    /// creates a client for a table with a primary key on "id"
    /// </summary>
    /// <param name="table">name of the table</param>
    /// <param name="statements">receives every non query statement</param>
    /// <param name="columns">name, data type and nullability of the live columns</param>
    /// <returns>client mock</returns>
    public static Mock<IDBClient> Create(string table, List<string> statements, params (string Name, string Type, bool Nullable)[] columns) {
        PostgreInfo info = new();
        Mock<IDBClient> client = new();
        client.SetupGet(c => c.DBInfo).Returns(info);

        object[][] columnRows = columns.Select(c => new object[] {
                                           "db", "public", table, c.Name, c.Type, c.Nullable ? "YES" : "NO",
                                           c.Name == "id" ? $"nextval('{table}_id_seq'::regclass)" : DBNull.Value, "NO"
                                       })
                                       .ToArray();
        object[][] indexRows = [["public", table, $"{table}_pkey", $"CREATE UNIQUE INDEX {table}_pkey ON public.{table} USING btree (id)"]];

        Reader Answer(string text) {
            if (text.Contains(" information_schema.columns "))
                return new(new FakeReader(["table_catalog", "table_schema", "table_name", "column_name", "data_type", "is_nullable", "column_default", "is_identity"], columnRows), null, info);
            if (text.Contains(" pg_indexes "))
                return new(new FakeReader(["schemaname", "tablename", "indexname", "indexdef"], indexRows), null, info);
            return new(new FakeReader([], []), null, info);
        }

        int Record(string text) {
            statements.Add(text);
            return 0;
        }

        client.Setup(c => c.Reader(It.IsAny<Transaction>(), It.IsAny<string>(), It.IsAny<IEnumerable<object>>()))
              .Returns<Transaction, string, IEnumerable<object>>((_, text, _) => Answer(text));
        client.Setup(c => c.ReaderAsync(It.IsAny<Transaction>(), It.IsAny<string>(), It.IsAny<IEnumerable<object>>()))
              .Returns<Transaction, string, IEnumerable<object>>((_, text, _) => Task.FromResult(Answer(text)));
        client.Setup(c => c.Scalar(It.IsAny<Transaction>(), It.IsAny<string>(), It.IsAny<object[]>())).Returns(1L);
        client.Setup(c => c.NonQuery(It.IsAny<Transaction>(), It.IsAny<string>(), It.IsAny<object[]>()))
              .Returns<Transaction, string, object[]>((_, text, _) => Record(text));
        client.Setup(c => c.NonQuery(It.IsAny<Transaction>(), It.IsAny<string>(), It.IsAny<IEnumerable<object>>()))
              .Returns<Transaction, string, IEnumerable<object>>((_, text, _) => Record(text));
        client.Setup(c => c.NonQueryAsync(It.IsAny<Transaction>(), It.IsAny<string>(), It.IsAny<object[]>()))
              .Returns<Transaction, string, object[]>((_, text, _) => Task.FromResult(Record(text)));
        client.Setup(c => c.NonQueryAsync(It.IsAny<Transaction>(), It.IsAny<string>(), It.IsAny<IEnumerable<object>>()))
              .Returns<Transaction, string, IEnumerable<object>>((_, text, _) => Task.FromResult(Record(text)));
        return client;
    }
}
