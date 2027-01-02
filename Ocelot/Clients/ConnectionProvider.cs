using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace Pooshit.Ocelot.Clients; 

/// <inheritdoc />
class ConnectionProvider : IConnectionProvider {
    readonly bool disposeconnection;
    readonly Func<DbConnection> provider;

    /// <summary>
    /// creates a new <see cref="ConnectionProvider" />
    /// </summary>
    /// <param name="provider">provides underlying db connections</param>
    /// <param name="disposeconnection">determines whether to dispose the underlying connection after usage</param>
    public ConnectionProvider(Func<DbConnection> provider, bool disposeconnection) {
        this.provider = provider;
        this.disposeconnection = disposeconnection;
    }

    /// <inheritdoc />
    public IConnection Connect() {
        DBConnection connection = new(provider(), disposeconnection);
        try {
            if (connection.Connection.State != ConnectionState.Open)
                connection.Connection.Open();
        }
        catch {
            connection.Dispose();
            throw;
        }
        return connection;
    }

    /// <inheritdoc />
    public Task<IConnection> ConnectAsync() => ConnectAsync(CancellationToken.None);

    /// <summary>
    /// connects to the database, ending the wait for a connection when cancelled
    /// </summary>
    /// <param name="cancellationToken">token which cancels opening the connection</param>
    /// <returns>open connection</returns>
    public async Task<IConnection> ConnectAsync(CancellationToken cancellationToken) {
        DBConnection connection = new(provider(), disposeconnection);
        try {
            if (connection.Connection.State != ConnectionState.Open)
                await connection.Connection.OpenAsync(cancellationToken);
        }
        catch {
            connection.Dispose();
            throw;
        }
        return connection;
    }
}