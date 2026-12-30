using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Models;

/// <summary>
/// second table joined by join tests
/// </summary>
public class JoinedDetail {

    /// <summary>
    /// number identifying the row
    /// </summary>
    [DefaultValue(0)]
    public int Number { get; set; }

    /// <summary>
    /// value matched against other tables
    /// </summary>
    [DefaultValue(0)]
    public int Reference { get; set; }
}
