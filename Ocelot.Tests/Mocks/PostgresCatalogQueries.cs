using System.Linq;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Info;

namespace Pooshit.Ocelot.Tests.Mocks;

/// <summary>
/// answers of mocked clients to the postgres catalog queries which are not entity loads
/// </summary>
public static class PostgresCatalogQueries {

    /// <summary>
    /// answers the table resolution with no row and the unique constraint query with the given names
    /// </summary>
    /// <param name="command">command sent to the client</param>
    /// <param name="info">dialect of the client</param>
    /// <param name="uniqueConstraints">names of the unique constraints of the table</param>
    /// <returns>reader for one of the two queries, null for any other command</returns>
    public static Reader Answer(string command, PostgreInfo info, params string[] uniqueConstraints) {
        if (command.Contains(" pg_namespace "))
            return new(new FakeReader([], []), null, info);
        if (command.Contains(" pg_constraint "))
            return new(new FakeReader(["conname"], uniqueConstraints.Select(n => new object[] { n }).ToArray()), null, info);
        return null;
    }
}
