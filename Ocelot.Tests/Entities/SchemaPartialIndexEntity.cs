using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// table with a boolean column for bare index predicates
/// </summary>
public class SchemaPartialIndexEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// indexed column
    /// </summary>
    [Index("url")]
    public string Url { get; set; }

    /// <summary>
    /// boolean column
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// numeric column
    /// </summary>
    public int JobType { get; set; }
}
