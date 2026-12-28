using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// entity declared as view which is backed by a materialized view
/// </summary>
[View("Pooshit.Ocelot.Tests.Entities.materializedview.sql")]
public class MaterializedView {

    /// <summary>
    /// first column
    /// </summary>
    public int First { get; set; }
}
