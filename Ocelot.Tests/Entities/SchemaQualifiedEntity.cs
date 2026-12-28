using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// table in a named schema
/// </summary>
[Table("observed.Qualified")]
public class SchemaQualifiedEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// name column
    /// </summary>
    [Unique]
    public string Name { get; set; }
}
