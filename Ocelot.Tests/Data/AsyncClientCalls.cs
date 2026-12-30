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
    public static TestCaseData Case(string method, Func<IDBClient, Task> call) {
        return new TestCaseData(call).SetName($"{method}_PoolExhausted_CompletesOnceConnectionFrees");
    }

    /// <summary>
    /// test cases of all asynchronous client methods
    /// </summary>
    /// <returns>test cases</returns>
    public static IEnumerable<TestCaseData> All() {
        object[] none = Array.Empty<object>();
        yield return Case("NonQueryAsync", client => client.NonQueryAsync(null, "SELECT 1", none, CancellationToken.None));
        yield return Case("NonQueryPreparedAsync", client => client.NonQueryPreparedAsync(null, "SELECT 1", none, CancellationToken.None));
        yield return Case("QueryAsync", client => client.QueryAsync(null, "SELECT 1", none, CancellationToken.None));
        yield return Case("QueryPreparedAsync", client => client.QueryPreparedAsync(null, "SELECT 1", none, CancellationToken.None));
        yield return Case("ScalarAsync", client => client.ScalarAsync(null, "SELECT 1", none, CancellationToken.None));
        yield return Case("ScalarPreparedAsync", client => client.ScalarPreparedAsync(null, "SELECT 1", none, CancellationToken.None));
        yield return Case("SetAsync", client => client.SetAsync(null, "SELECT 1", none, CancellationToken.None).ToArray());
        yield return Case("SetPreparedAsync", client => client.SetPreparedAsync(null, "SELECT 1", none, CancellationToken.None).ToArray());
        yield return Case("ReaderAsync", async client => (await client.ReaderAsync(null, "SELECT 1", none, CancellationToken.None)).Dispose());
        yield return Case("ReaderPreparedAsync", async client => (await client.ReaderPreparedAsync(null, "SELECT 1", none, CancellationToken.None)).Dispose());
    }
}
