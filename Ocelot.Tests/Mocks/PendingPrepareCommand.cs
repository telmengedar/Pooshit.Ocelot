using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace Pooshit.Ocelot.Tests.Mocks;

/// <summary>
/// sqlite command whose asynchronous preparation completes with a supplied task
/// </summary>
public class PendingPrepareCommand : SqliteCommand {
    readonly Task preparation;

    /// <summary>
    /// creates a new <see cref="PendingPrepareCommand"/>
    /// </summary>
    /// <param name="preparation">task which represents the preparation</param>
    public PendingPrepareCommand(Task preparation) {
        this.preparation = preparation;
    }

    /// <inheritdoc />
    public override Task PrepareAsync(CancellationToken cancellationToken = default) => preparation;
}
