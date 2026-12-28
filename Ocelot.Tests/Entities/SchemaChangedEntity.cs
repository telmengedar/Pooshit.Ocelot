using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// table after the model changed
/// </summary>
[Table("schemachange")]
public class SchemaChangedEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// kept column
    /// </summary>
    public string Kept { get; set; }

    /// <summary>
    /// widened column
    /// </summary>
    public long Widened { get; set; }

    /// <summary>
    /// first column
    /// </summary>
    [Index("reindexed")]
    public string First { get; set; }

    /// <summary>
    /// second column
    /// </summary>
    [Index("reindexed")]
    public string Second { get; set; }

    /// <summary>
    /// third column
    /// </summary>
    public string Third { get; set; }

    /// <summary>
    /// typed column
    /// </summary>
    [Index("Typed", "hash")]
    public string Typed { get; set; }

    /// <summary>
    /// droppedunique column
    /// </summary>
    [Column("DroppedUnique")]
    public string DroppedUnique { get; set; }

    /// <summary>
    /// newunique column
    /// </summary>
    [Unique]
    public string NewUnique { get; set; }

    /// <summary>
    /// label column
    /// </summary>
    [DefaultValue("new")]
    public string Label { get; set; }

    /// <summary>
    /// required column
    /// </summary>
    [NotNull]
    public string Required { get; set; }

    /// <summary>
    /// added column
    /// </summary>
    [Index("ByAdded")]
    public string Added { get; set; }
}
