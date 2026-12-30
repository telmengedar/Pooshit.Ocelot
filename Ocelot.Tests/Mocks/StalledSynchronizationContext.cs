using System.Threading;

namespace Pooshit.Ocelot.Tests.Mocks;

/// <summary>
/// synchronization context which never executes work posted to it
/// </summary>
public class StalledSynchronizationContext : SynchronizationContext {

    /// <inheritdoc />
    public override void Post(SendOrPostCallback d, object state) {
    }
}
