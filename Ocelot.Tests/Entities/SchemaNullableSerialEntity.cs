using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// autoincrement key of a nullable type
/// </summary>
public class SchemaNullableSerialEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long? Id { get; set; }

    /// <summary>
    /// name column
    /// </summary>
    public string Name { get; set; }
}
