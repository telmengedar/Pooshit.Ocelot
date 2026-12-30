using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace Pooshit.Ocelot.Tests.Mocks;

/// <summary>
/// in-memory sqlite connection which has to take a slot of a pool to get opened
/// </summary>
public class PooledSqliteConnection : SqliteConnection {
    static readonly TimeSpan PoolTimeout = TimeSpan.FromSeconds(2);

    readonly SemaphoreSlim pool;
    readonly Task preparation;
    bool pooled;

    /// <summary>
    /// creates a new <see cref="PooledSqliteConnection"/>
    /// </summary>
    /// <param name="pool">free slots of the pool</param>
    /// <param name="preparation">task which represents the asynchronous preparation of a command</param>
    public PooledSqliteConnection(SemaphoreSlim pool, Task preparation = null)
        : base("Data Source=:memory:") {
        this.pool = pool;
        this.preparation = preparation ?? Task.CompletedTask;
    }

    /// <inheritdoc />
    public override void Open() {
        if (!pool.Wait(PoolTimeout))
            throw new TimeoutException("connection pool exhausted");
        OpenPooled();
    }

    /// <inheritdoc />
    public override async Task OpenAsync(CancellationToken cancellationToken) {
        await pool.WaitAsync(cancellationToken);
        OpenPooled();
    }

    /// <inheritdoc />
    public override void Close() {
        base.Close();
        if (!pooled)
            return;

        pooled = false;
        pool.Release();
    }

    /// <inheritdoc />
    protected override DbCommand CreateDbCommand() => new PendingPrepareCommand(preparation) { Connection = this };

    void OpenPooled() {
        base.Open();
        pooled = true;
    }
}
