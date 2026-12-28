using System;
using Npgsql;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Info;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// empty PostgreSQL database owned by a single test, dropped on disposal
/// </summary>
public sealed class PostgresTestDatabase : IDisposable {
    readonly string administrationConnectionString;
    readonly string name = $"ocelot_test_{Guid.NewGuid():N}";

    /// <summary>
    /// creates a new <see cref="PostgresTestDatabase"/> on the server of POSTGRES_CONNECTION, marking the test inconclusive when that is not set
    /// </summary>
    public PostgresTestDatabase() {
        administrationConnectionString = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION");
        if (string.IsNullOrEmpty(administrationConnectionString))
            Assert.Inconclusive("POSTGRES_CONNECTION is required for real PostgreSQL tests.");

        Administrate($"CREATE DATABASE {name}");
        ConnectionString = new NpgsqlConnectionStringBuilder(administrationConnectionString) { Database = name }.ToString();
    }

    /// <summary>
    /// connection string of the test database
    /// </summary>
    public string ConnectionString { get; }

    /// <summary>
    /// creates a client accessing the test database
    /// </summary>
    /// <returns>new database client</returns>
    public IDBClient CreateClient() {
        return ClientFactory.Create(() => new NpgsqlConnection(ConnectionString), new PostgreInfo(), true);
    }

    /// <inheritdoc />
    public void Dispose() {
        using NpgsqlConnection pooled = new(ConnectionString);
        NpgsqlConnection.ClearPool(pooled);
        Administrate($"DROP DATABASE {name} WITH (FORCE)");
    }

    void Administrate(string statement) {
        using NpgsqlConnection connection = new(administrationConnectionString);
        connection.Open();
        using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = statement;
        command.ExecuteNonQuery();
    }
}
