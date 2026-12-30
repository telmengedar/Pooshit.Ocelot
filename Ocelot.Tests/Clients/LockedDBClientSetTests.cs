using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Extensions;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Mocks;

namespace Pooshit.Ocelot.Tests.Clients;

[TestFixture, Parallelizable]
public class LockedDBClientSetTests {

    static IDBClient CreateClient() {
        return ClientFactory.Create(new SqliteConnection("Data Source=:memory:"), new SQLiteInfo());
    }

    static CancellationTokenSource Deadline() => new(TimeSpan.FromSeconds(5));

    static Task<Reader> HoldLock(IDBClient client, CancellationToken cancellationToken) {
        return client.ReaderAsync(null, "SELECT 1", Array.Empty<object>(), cancellationToken);
    }

    static IAsyncEnumerable<object> CreateSet(IDBClient client, bool prepared, CancellationToken cancellationToken) {
        return prepared
            ? client.SetPreparedAsync(null, "SELECT 2", Array.Empty<object>(), cancellationToken)
            : client.SetAsync(null, "SELECT 2", Array.Empty<object>(), cancellationToken);
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public async Task SetAsync_ReaderOpenedBeforeEnumeration_EnumeratesWhileReaderIsOpen(bool prepared) {
        IDBClient client = CreateClient();
        using CancellationTokenSource deadline = Deadline();

        IAsyncEnumerable<object> set = CreateSet(client, prepared, deadline.Token);
        using Reader holder = await HoldLock(client, deadline.Token);

        Assert.That(await set.ToArray(), Is.EqualTo(new object[] { 2L }));
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public async Task SetAsync_ConnectionLockHeld_CompletesOnceLockIsReleased(bool prepared) {
        IDBClient client = CreateClient();
        using CancellationTokenSource deadline = Deadline();
        Reader holder = await HoldLock(client, deadline.Token);

        Task<object[]> task = CreateSet(client, prepared, deadline.Token).ToArray();
        Assert.That(task.IsCompleted, Is.False);

        holder.Dispose();

        Assert.That(await task, Is.EqualTo(new object[] { 2L }));
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public async Task SetAsync_SetEnumerated_ReleasesConnectionLock(bool prepared) {
        IDBClient client = CreateClient();
        using CancellationTokenSource deadline = Deadline();

        await CreateSet(client, prepared, deadline.Token).ToArray();

        Assert.That(await client.ScalarAsync(null, "SELECT 3", Array.Empty<object>(), deadline.Token), Is.EqualTo(3L));
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public async Task SetAsync_SetNeverEnumerated_LeavesConnectionLockFree(bool prepared) {
        IDBClient client = CreateClient();
        using CancellationTokenSource deadline = Deadline();
        Reader holder = await HoldLock(client, deadline.Token);

        CreateSet(client, prepared, deadline.Token);
        holder.Dispose();

        Assert.That(await client.ScalarAsync(null, "SELECT 3", Array.Empty<object>(), deadline.Token), Is.EqualTo(3L));
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public void SetAsync_PreCanceledToken_ThrowsAtCall(bool prepared) {
        IDBClient client = CreateClient();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        Assert.Catch<OperationCanceledException>(() => CreateSet(client, prepared, cancellation.Token));
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public async Task SetAsync_CanceledWhileLockHeld_ThrowsOperationCanceled(bool prepared) {
        IDBClient client = CreateClient();
        using CancellationTokenSource deadline = Deadline();
        using CancellationTokenSource cancellation = new();
        using Reader holder = await HoldLock(client, deadline.Token);

        Task<object[]> task = Task.Run(() => CreateSet(client, prepared, cancellation.Token).ToArray());
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));

        Assert.CatchAsync<OperationCanceledException>(() => task.WaitAsync(deadline.Token));
        Assert.That(deadline.IsCancellationRequested, Is.False);
    }

    [TestCase(false), TestCase(true), Parallelizable]
    public async Task SetAsync_CallerContextNeverRuns_StillReleasesConnectionLock(bool prepared) {
        IDBClient client = CreateClient();
        using CancellationTokenSource deadline = Deadline();
        Reader holder = await HoldLock(client, deadline.Token);

        SynchronizationContext previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new StalledSynchronizationContext());
        try {
            CreateSet(client, prepared, deadline.Token);
        }
        finally {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        holder.Dispose();

        Assert.That(await client.ScalarAsync(null, "SELECT 3", Array.Empty<object>(), deadline.Token), Is.EqualTo(3L));
    }

    [Test, Parallelizable]
    public async Task SetAsync_WithinTransaction_DoesNotWaitForConnectionLock() {
        IDBClient client = CreateClient();
        using CancellationTokenSource deadline = Deadline();
        using Reader holder = await HoldLock(client, deadline.Token);
        using Transaction transaction = client.Transaction();

        object[] result = await client.SetAsync(transaction, "SELECT 2", Array.Empty<object>(), deadline.Token).ToArray();

        Assert.That(result, Is.EqualTo(new object[] { 2L }));
    }
}
