using System;
using System.Collections.Generic;
using System.Linq;
using Npgsql;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// records every ddl statement of a database and holds read locks on its tables from a second session
/// </summary>
public sealed class PostgresSchemaObserver : IDisposable {
    readonly NpgsqlConnection connection;
    NpgsqlTransaction readLock;

    /// <summary>
    /// creates a new <see cref="PostgresSchemaObserver"/> and starts recording
    /// </summary>
    /// <param name="connectionString">connection string of the database to observe</param>
    public PostgresSchemaObserver(string connectionString) {
        connection = new NpgsqlConnection(connectionString);
        connection.Open();
        Execute("CREATE TABLE observed_ddl(id serial, tag text, query text)");
        Execute("CREATE FUNCTION observe_ddl() RETURNS event_trigger LANGUAGE plpgsql AS $$ BEGIN INSERT INTO observed_ddl(tag, query) VALUES (tg_tag, current_query()); END $$");
        Execute("CREATE EVENT TRIGGER observe_ddl_trigger ON ddl_command_start EXECUTE FUNCTION observe_ddl()");
    }

    /// <summary>
    /// takes a read lock on every table and view and keeps it until disposal
    /// </summary>
    public void LockAllForReading() {
        List<string> tables = Query("SELECT quote_ident(tablename) FROM pg_tables WHERE schemaname = 'public' UNION ALL SELECT quote_ident(viewname) FROM pg_views WHERE schemaname = 'public'");
        readLock = connection.BeginTransaction();
        foreach (string table in tables.Where(t => t != "observed_ddl"))
            Execute($"LOCK TABLE {table} IN ACCESS SHARE MODE");
    }

    /// <summary>
    /// ddl statements executed since recording started
    /// </summary>
    public List<string> Statements => Query("SELECT tag || ': ' || query FROM observed_ddl ORDER BY id");

    /// <inheritdoc />
    public void Dispose() {
        readLock?.Dispose();
        connection.Dispose();
    }

    List<string> Query(string text) {
        using NpgsqlCommand command = new(text, connection, readLock);
        using NpgsqlDataReader reader = command.ExecuteReader();
        List<string> result = [];
        while (reader.Read())
            result.Add(reader.GetString(0));
        return result;
    }

    void Execute(string text) {
        using NpgsqlCommand command = new(text, connection, readLock);
        command.ExecuteNonQuery();
    }
}
