using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// primary key and unique declarations without not null
/// </summary>
public class SchemaStringKeyEntity {

    /// <summary>
    /// key column
    /// </summary>
    [PrimaryKey]
    public string Key { get; set; }

    /// <summary>
    /// name column
    /// </summary>
    [Unique]
    public string Name { get; set; }
}
