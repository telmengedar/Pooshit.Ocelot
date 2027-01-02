using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Extensions;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// every asynchronous call of the database client as test cases
/// </summary>
public static class AsyncClientCalls {

    /// <summary>
    /// creates a test case for an asynchronous call executed against an exhausted pool
    /// </summary>
    /// <param name="method">name of the called method</param>
    /// <param name="call">executes the call and completes when its connection is no longer needed</param>
    /// <returns>test case</returns>
    public static TestCaseData Case(string method, Func<IDBClient, CancellationToken, Task> call) {
        return new TestCaseData(call).SetArgDisplayNames(method);
    }

    /// <summary>
    /// test cases of all asynchronous client methods
    /// </summary>
    /// <returns>test cases</returns>
    public static IEnumerable<TestCaseData> All() {
        object[] none = Array.Empty<object>();
        yield return Case("NonQueryAsync", (client, token) => client.NonQueryAsync(null, "SELECT 1", none, token));
        yield return Case("NonQueryPreparedAsync", (client, token) => client.NonQueryPreparedAsync(null, "SELECT 1", none, token));
        yield return Case("QueryAsync", (client, token) => client.QueryAsync(null, "SELECT 1", none, token));
        yield return Case("QueryPreparedAsync", (client, token) => client.QueryPreparedAsync(null, "SELECT 1", none, token));
        yield return Case("ScalarAsync", (client, token) => client.ScalarAsync(null, "SELECT 1", none, token));
        yield return Case("ScalarPreparedAsync", (client, token) => client.ScalarPreparedAsync(null, "SELECT 1", none, token));
        yield return Case("SetAsync", (client, token) => client.SetAsync(null, "SELECT 1", none, token).ToArray());
        yield return Case("SetPreparedAsync", (client, token) => client.SetPreparedAsync(null, "SELECT 1", none, token).ToArray());
        yield return Case("ReaderAsync", async (client, token) => (await client.ReaderAsync(null, "SELECT 1", none, token)).Dispose());
        yield return Case("ReaderPreparedAsync", async (client, token) => (await client.ReaderPreparedAsync(null, "SELECT 1", none, token)).Dispose());
    }

    /// <summary>
    /// test cases of the set methods which receive their token through the enumeration
    /// </summary>
    /// <returns>test cases</returns>
    public static IEnumerable<TestCaseData> EnumeratedWithToken() {
        IEnumerable<object> none = Array.Empty<object>();
        yield return Case("SetAsync.WithCancellation", (client, token) => Drain(client.SetAsync(null, "SELECT 1", none), token));
        yield return Case("SetPreparedAsync.WithCancellation", (client, token) => Drain(client.SetPreparedAsync(null, "SELECT 1", none), token));
    }

    static async Task Drain(IAsyncEnumerable<object> items, CancellationToken cancellationToken) {
        await foreach (object _ in items.WithCancellation(cancellationToken)) { }
    }
}
