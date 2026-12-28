using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// nullable value types as primary key and autoincrement
/// </summary>
public class SchemaNullableKeyEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [Unique]
    public long? Id { get; set; }

    /// <summary>
    /// name column
    /// </summary>
    public string Name { get; set; }
}
