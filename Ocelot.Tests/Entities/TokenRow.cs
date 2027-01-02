using System;
using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// row of values which a database stores in another representation
/// </summary>
public class TokenRow {

    /// <summary>
    /// id
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// flags
    /// </summary>
    public SampleKind Kind { get; set; }

    /// <summary>
    /// point in time
    /// </summary>
    public DateTime Time { get; set; }

    /// <summary>
    /// unique key
    /// </summary>
    public Guid Key { get; set; }
}
