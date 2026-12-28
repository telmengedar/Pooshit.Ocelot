using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// index names which postgresql folds to one
/// </summary>
public class SchemaFoldedIndexEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// first column
    /// </summary>
    [Index("Folded")]
    public string First { get; set; }

    /// <summary>
    /// second column
    /// </summary>
    [Index("folded")]
    public string Second { get; set; }
}
