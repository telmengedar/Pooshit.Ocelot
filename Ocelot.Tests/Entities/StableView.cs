using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// view whose definition PostgreSQL reports unchanged apart from layout
/// </summary>
[View("Pooshit.Ocelot.Tests.Entities.stableview.sql")]
public class StableView {

    /// <summary>
    /// first column
    /// </summary>
    public int First { get; set; }

    /// <summary>
    /// second column
    /// </summary>
    public int Second { get; set; }
}
